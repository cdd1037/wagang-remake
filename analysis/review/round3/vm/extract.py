import json
import sys
from pathlib import Path
root = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(root / "wagang-godot/tools"))
from eex import parse_file, to_json
source = root / "game/S_11.wagan"
local = to_json(source, parse_file(source))
out = Path(__file__).parent / "S_11.json"
port = json.loads((root / "wagang-godot/game/assets/scripts/S_11.json").read_text(encoding="utf-8"))
section = local["scenes"][1]["sections"][9]
body = section["body"]
out.write_text(json.dumps({"sequence": body[300:303]}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(section["title"], section["conditions"])
for position in [*range(294, 303), *range(309, 318)]:
    authored = body[position]
    shipped = port["scenes"][1]["sections"][9]["body"][position]
    assert all(authored.get(key) == shipped.get(key) for key in ("op", "name", "args", "end"))
    condition = authored.get("cond")
    if condition:
        assert all(condition[key] == shipped["cond"][key] for key in ("op", "name", "args"))
    print(position, hex(authored["off"]), authored["name"], repr(authored["args"]),
          f"IF {condition['name']} {condition['args']}" if condition else "")
