"""Collect pinned upstream citations into one Ghidra source bookmark per address."""
import io
import re
import struct
import subprocess
import tarfile
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parent
SOURCE = ROOT.parents[1] / "wagang-godot"
REV = "bb4237d1ecf651dbda1041c66223d6fd45e7ddae"
INPUTS = ["README.md", "README.en.md", "docs", "tools", "game/src", "game/assets/data"]
TEXT = {".md", ".gd", ".gdshader", ".py", ".java", ".sh", ".json", ".tscn"}
# Both prose and disassembler symbols occur in the upstream material.
ADDRESS = re.compile(
    r"(?<![A-Za-z0-9_])(?:0x|(?:FUN|LAB|DAT|PTR|sub|loc)_)?0*([45][0-9a-f]{5})(?![A-Za-z0-9_])",
    re.I,
)


def git(*args):
    return subprocess.check_output(["git", "-C", str(SOURCE), *args])


def sections(program):
    image = (ROOT.parents[1] / "game" / program).read_bytes()
    pe, = struct.unpack_from("<I", image, 0x3c)
    count, = struct.unpack_from("<H", image, pe + 6)
    optional_size, = struct.unpack_from("<H", image, pe + 20)
    base, = struct.unpack_from("<I", image, pe + 52)
    ranges = []
    for index in range(count):
        start = pe + 24 + optional_size + index * 40
        size, rva, raw_size = struct.unpack_from("<III", image, start + 8)
        ranges.append(range(base + rva, base + rva + (size or raw_size)))
    return ranges


def main():
    bounds = {name: sections(name) for name in ("wagan.wa", "wg.exe")}
    refs = defaultdict(list)
    with tarfile.open(fileobj=io.BytesIO(git("archive", REV, *INPUTS))) as archive:
        for member in archive:
            path = member.name
            if not member.isfile() or Path(path).suffix not in TEXT:
                continue
            lines = archive.extractfile(member).read().decode("utf-8-sig").splitlines()
            for number, line in enumerate(lines, 1):
                program = "wg.exe" if "wg.exe" in line.lower() else "wagan.wa"
                addresses = set()
                for match in ADDRESS.finditer(line):
                    # JSON contains large decimal game values. Its VA citations carry 0x.
                    if path.endswith(".json") and not match.group(0).lower().startswith("0x"):
                        continue
                    address = int(match.group(1), 16)
                    if any(address in interval for interval in bounds[program]):
                        addresses.add(address)
                for address in addresses:
                    refs[program, address].append((path, number, " ".join(line.split())))
    with (ROOT / "upstream-bookmarks.tsv").open("w", encoding="utf-8", newline="\n") as out:
        print("program", "va", "comment", sep="\t", file=out)
        for (program, address), citations in sorted(refs.items()):
            # Prefer the published specification for the preview. Retain every location.
            ranked = sorted(citations, key=lambda item: not item[0].startswith("docs/"))
            by_path = defaultdict(list)
            for path, number, _ in ranked:
                by_path[path].append(str(number))
            locations = " | ".join(f"{path}:{','.join(numbers)}" for path, numbers in by_path.items())
            excerpt = ranked[0][2]
            preview = excerpt[:360] + ("…" if len(excerpt) > 360 else "")
            print(program, hex(address), f"{locations} | {preview}", sep="\t", file=out)
    print(f"{len(refs)} upstream source bookmarks at {REV[:7]}")


if __name__ == "__main__":
    main()
