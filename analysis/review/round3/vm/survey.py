from collections import Counter
import json
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(root / "wagang-godot/tools"))
from eex import parse_file, to_json

corpora = {
    "local": sorted((root / "game").glob("[RS]_*.wagan")),
    "port": sorted((root / "wagang-godot/game/assets/scripts").glob("[RS]_*.json")),
}
for name, paths in corpora.items():
    file_counts = Counter(path.stem[0] for path in paths)
    tests = Counter()
    hp_writes = 0
    for path in paths:
        if name == "local":
            data = to_json(path, parse_file(path))
        else:
            data = json.loads(path.read_text(encoding="utf-8"))
        for scene in data["scenes"]:
            for section in scene["sections"]:
                for wrapped in section["conditions"] + section["body"]:
                    ins = wrapped.get("cond", wrapped)
                    op, args = ins["op"], ins["args"]
                    if op == 0x37:
                        tests[str(args[0])] += 1
                    if op == 0x78 and args[1] == 1 and args[3] == 33:
                        hp_writes += 1
    print(f"{name}: {file_counts['R']} R + {file_counts['S']} S; "
          f"0x37 resource kinds: {dict(sorted(tests.items()))}; "
          f"0x78 field 33 writes: {hp_writes}")
