import collections
import json
from pathlib import Path

root = Path(__file__).resolve().parents[4] / "wagang-godot/game/assets/scripts"
attributes = collections.Counter()
for path in sorted(root.glob("[RS]_*.json")):
    source = json.loads(path.read_text(encoding="utf-8"))
    for scene in source["scenes"]:
        for section in scene["sections"]:
            for record in section["conditions"] + section["body"]:
                instruction = record.get("cond", record)
                if instruction["name"] == "test_attr":
                    attributes[instruction["args"][1]] += 1
print(dict(sorted(attributes.items())))
