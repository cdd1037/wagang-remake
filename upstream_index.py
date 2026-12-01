"""Index upstream address mentions that coincide with local engine function entries."""
import csv
import io
import re
import subprocess
import tarfile
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[1] / "wagang-godot"
REV = "bb4237d1ecf651dbda1041c66223d6fd45e7ddae"
SPECS = {f"docs/{name}.md" for name in
         ["NOTES", "gfx", "eex", "rules", "engine_notes", "duel", "mod_patches"]}
ADDRESS = re.compile(r"(?<![\w])(?:0x0*([4-5][0-9a-f]{5})|([4-5][0-9a-f]{5}))(?![\w])", re.I)


def main():
    entries = {int(s, 16) for s in (ROOT / ".work/wagan-function-starts.txt").read_text().splitlines()}
    names = {}
    for path in sorted((ROOT / "annotations").glob("*.tsv")):
        with path.open(encoding="utf-8") as stream:
            for row in csv.DictReader(stream, delimiter="\t"):
                if row["program"] == "wagan.wa" and row["kind"] == "function":
                    names[int(row["va"], 16)] = row["name"]
    archive = subprocess.check_output(["git", "-C", str(REPO), "archive", REV, "docs", "tools", "game/src"])
    refs = defaultdict(lambda: defaultdict(list))
    with tarfile.open(fileobj=io.BytesIO(archive)) as files:
        for member in files:
            path = member.name
            script = path.startswith("game/src/") and "/debug/" not in path and path.endswith(".gd")
            tool = path.startswith("tools/") and path.endswith(".py")
            if not member.isfile() or not (path in SPECS or script or tool):
                continue
            lines = files.extractfile(member).read().decode("utf-8-sig").splitlines()
            for line_number, line in enumerate(lines, 1):
                if "wg.exe" in line.lower():
                    continue
                if script:
                    line = line.partition("#")[2]
                candidates = {int(a or b, 16) for a, b in ADDRESS.findall(line)}
                for address in candidates & entries:
                    refs[address][path].append(str(line_number))
    with (ROOT / "upstream-functions.tsv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(["va", "local_research_name", "upstream_locations"])
        for address, locations in sorted(refs.items()):
            links = [f"{file}:{','.join(lines)}" for file, lines in sorted(locations.items())]
            writer.writerow([hex(address), names.get(address, ""), " | ".join(links)])
    in_specs = {a for a, locations in refs.items() if SPECS.intersection(locations)}
    named = names.keys() & refs.keys()
    print(f"Entry matches: {len(refs)}, in seven specs: {len(in_specs)}, only in code/tools: {len(refs)-len(in_specs)}")
    print(f"With local research name: {len(named)}, without: {len(refs)-len(named)}")


if __name__ == "__main__":
    main()
