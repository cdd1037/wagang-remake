import json
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(root / "wagang-godot/tools"))
from eex import parse_file, to_json

samples = {
    "R_04": [(1, 0, -8, None), (2, 0, 0, None), (3, 0, 0, 12)],
    "S_44": [(0, 0, -8, None), (1, 0, 0, 7)],
}
for name, ranges in samples.items():
    path = root / "game" / f"{name}.wagan"
    original = to_json(path, parse_file(path))
    port = json.loads((root / "wagang-godot/game/assets/scripts" / f"{name}.json").read_text(encoding="utf-8"))
    for si, ki, start, stop in ranges:
        section = original["scenes"][si]["sections"][ki]
        shipped = port["scenes"][si]["sections"][ki]
        print(name, si, ki, section["title"])
        conditions = [(item["op"], item["args"]) for item in section["conditions"]]
        assert conditions == [(item["op"], item["args"]) for item in shipped["conditions"]]
        print("conditions:", conditions)
        body = section["body"]
        for ii in range(*slice(start, stop).indices(len(body))):
            item = body[ii]
            assert all(item.get(k) == shipped["body"][ii].get(k) for k in ("op", "args", "end"))
            if "cond" in item:
                cond = item["cond"]
                assert all(cond[k] == shipped["body"][ii]["cond"][k] for k in ("op", "args"))
                print("    IF", cond["name"], cond["args"])
            args = [arg if not isinstance(arg, str) or len(arg) < 120 else arg[:120] + "…" for arg in item["args"]]
            print(f"#{ii} {item['off']:#x} {item['op']:#04x} {item['name']}", repr(args))

path = root / "game/S_44.wagan"
original = to_json(path, parse_file(path))
port = json.loads((root / "wagang-godot/game/assets/scripts/S_44.json").read_text(encoding="utf-8"))
for si, scene in enumerate(original["scenes"]):
    for ki, section in enumerate(scene["sections"]):
        for ii, item in enumerate(section["body"]):
            if item["op"] == 8:
                assert all(item[k] == port["scenes"][si]["sections"][ki]["body"][ii][k] for k in ("op", "args"))
                print("S_44 0x08", si, ki, ii, f"{item['off']:#x}", item["args"])

