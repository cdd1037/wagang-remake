"""Create, update, verify or export coverage for the local Wagang Ghidra project on Windows."""
import argparse
import csv
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
WORKSPACE = ROOT.parents[1]
PROJECT = ROOT / "project"
WORK = ROOT / ".work"
PROJECT_NAME = "Wagang"


def read_table(path, columns, quoting=csv.QUOTE_MINIMAL):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream, delimiter="\t", quoting=quoting)
        if reader.fieldnames != columns.split():
            raise ValueError(f"Unexpected columns in {path.name}: {reader.fieldnames}")
        return list(reader)


def validate_inputs():
    programs = {}
    for row in read_table(ROOT / "programs.tsv", "program sha256"):
        name = row["program"]
        digest = hashlib.sha256((WORKSPACE / "game" / name).read_bytes()).hexdigest()
        if digest != row["sha256"]:
            raise ValueError(f"{name}: expected {row['sha256']}, got {digest}")
        programs[name] = digest
    addresses = {name: set() for name in programs}
    names = {name: set() for name in programs}
    for table in sorted((ROOT / "annotations").glob("*.tsv")):
        for row in read_table(table, "program va kind name comment source"):
            name, va, kind = row["program"], int(row["va"], 16), row["kind"]
            symbol = row["name"]
            source = row["source"].split("#", 1)[0]
            if name not in programs or va in addresses[name] or kind not in {"comment", "function", "label"}:
                raise ValueError(f"Invalid or duplicate annotation: {table.name} {row}")
            if (kind == "comment") != (symbol == "") or symbol in names[name]:
                raise ValueError(f"Invalid or duplicate symbol: {table.name} {row}")
            if not row["comment"] or not source:
                raise ValueError(f"Missing comment or source: {table.name} {row}")
            addresses[name].add(va)
            if symbol:
                names[name].add(symbol)
    bookmarks = {name: set() for name in programs}
    for row in read_table(ROOT / "upstream-bookmarks.tsv", "program va comment", csv.QUOTE_NONE):
        name = row["program"]
        if None in row or not row["comment"] or name not in programs:
            raise ValueError(f"Invalid upstream bookmark: {row}")
        va = int(row["va"], 16)
        if va in bookmarks[name]:
            raise ValueError(f"Duplicate upstream bookmark: {name} {row['va']}")
        bookmarks[name].add(va)
    references = {name: set() for name in programs}
    for row in read_table(ROOT / "ui-references.tsv", "program from to"):
        name = row["program"]
        pair = (int(row["from"], 16), int(row["to"], 16))
        if name not in programs or pair[1] not in addresses[name] or pair in references[name]:
            raise ValueError(f"Invalid or duplicate UI reference: {row}")
        references[name].add(pair)
    jumps = {name: {} for name in programs}
    for row in read_table(ROOT / "jump-tables.tsv", "program function jump table entries"):
        name, jump, count = row["program"], int(row["jump"], 16), int(row["entries"])
        if name not in programs or jump in jumps[name] or count < 1:
            raise ValueError(f"Invalid or duplicate jump table: {row}")
        jumps[name][jump] = count
    return {name: (digest, len(addresses[name]), len(bookmarks[name]), len(references[name]), sum(jumps[name].values()))
            for name, digest in programs.items()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["sync", "verify", "coverage"])
    parser.add_argument("--headless", help="Path to Ghidra support/analyzeHeadless.bat")
    parser.add_argument("--program", help="Process a single program from programs.tsv")
    args = parser.parse_args()
    if args.action == "coverage":
        # The exporter only needs the saved programs and the research tables.
        programs = {row["program"]: () for row in read_table(ROOT / "programs.tsv", "program sha256")}
    else:
        programs = validate_inputs()
    if args.program:
        if args.program not in programs:
            parser.error(f"Unknown program: {args.program}")
        programs = {args.program: programs[args.program]}
    headless = args.headless or shutil.which("analyzeHeadless")
    if not headless:
        parser.error("Specify --headless with the path to analyzeHeadless.bat")
    if args.action != "sync" and not (PROJECT / (PROJECT_NAME + ".gpr")).is_file():
        parser.error("No saved Wagang project")
    PROJECT.mkdir(exist_ok=True)
    for part in ["tmp", "settings", "cache"]:
        (WORK / part).mkdir(parents=True, exist_ok=True)
    env = os.environ.copy()
    env["TMP"] = env["TEMP"] = str(WORK / "tmp")
    options = [f'-D{key}="{WORK / part}"' for key, part in [
        ("java.io.tmpdir", "tmp"), ("application.tempdir", "tmp"),
        ("application.settingsdir", "settings"), ("application.cachedir", "cache")]]
    env["GHIDRA_HEADLESS_JAVA_OPTIONS"] = " ".join([env.get("GHIDRA_HEADLESS_JAVA_OPTIONS", ""), *options])

    with tempfile.TemporaryDirectory(dir=WORK) as receipt_dir:
        def run(mode, flags, name, targets=()):
            receipt = Path(receipt_dir) / f"{mode}-{name}.txt"
            log = WORK / f"{mode}-{name}.log"
            command = [headless, str(PROJECT), PROJECT_NAME, *flags, "-scriptPath", str(ROOT / "scripts"),
                       "-postScript", "WagangResearch.java", mode, str(ROOT), str(receipt), *targets,
                       "-max-cpu", "4", "-scriptlog", str(WORK / "scripts.log")]
            with log.open("w", encoding="utf-8") as output:
                result = subprocess.run(command, env=env, stdout=output, stderr=subprocess.STDOUT, check=False)
            if result.returncode or not receipt.is_file():
                raise RuntimeError(f"Ghidra could not finish {mode} ({name}). See {log}")
            return receipt.read_text(encoding="utf-8").splitlines()

        # No -process here: Ghidra opens each selected program through the read-only API.
        mode = "plan" if args.action == "sync" else args.action
        rows = run(mode, ["-noanalysis"], "project", programs)
        if mode == "coverage":
            if rows != [f"coverage\t{name}" for name in programs]:
                raise RuntimeError(f"Incomplete coverage export: {rows}")
            print(f"Exported coverage for {len(rows)} program(s) to {WORK / 'coverage'}")
            return

        pending = []
        for (name, stats), row in zip(programs.items(), rows, strict=True):
            expected = "\t".join(map(str, (name, *stats)))
            if row == f"verify\t{expected}":
                _, annotations, bookmarks, references, jumps = stats
                print(f"{name}: verified {annotations} annotations, {bookmarks} upstream bookmarks, "
                      f"{references} UI references and {jumps} switch cases; no write needed")
            elif mode == "plan" and row in (f"apply\t{name}", f"import\t{name}"):
                pending.append((name, row == f"import\t{name}", expected))
            else:
                raise RuntimeError(f"Unexpected {mode} result for {name}: {row}")

        for name, new, expected in pending:
            print(f"Applying annotations and bookmarks to {name}...", flush=True)
            source = WORKSPACE / "game" / name
            flags = ["-import", str(source)] if new else ["-process", name, "-noanalysis"]
            if name == "mp3serv.dat" and new:
                recovered = WORK / "mp3serv"
                subprocess.run([sys.executable, str(ROOT / "scripts" / "recover_mp3_service.py"),
                                str(source), str(recovered)], check=True)
                flags += ["-preScript", "WagangLoadMp3Service.java", str(recovered)]
            rows = run("apply", flags, name)
            if rows != [f"apply\t{expected}"]:
                raise RuntimeError(f"Incomplete import for {name}: {rows}")
            print(f"{name}: applied annotations and bookmarks")


if __name__ == "__main__":
    main()
