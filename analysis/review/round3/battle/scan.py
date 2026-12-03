from collections import Counter
from hashlib import sha256
from pathlib import Path
import json
import sys

root = Path(__file__).resolve().parents[4]
sys.path[:0] = [
    str(root / "wagang-godot/tools"),
    str(root / "analysis/review/toolbar/vendor"),
]
import eex
from pe import PE

counts = Counter()
for path in sorted((root / "game").glob("S_*.wagan")):
    original = eex.to_json(path, eex.parse_file(path))
    for scene in original["scenes"]:
        for section in scene["sections"]:
            rows = []
            for index, op in enumerate(section["body"]):
                if op["op"] != 0x4D or op["args"][0] != 2:
                    continue
                x1, y1, x2, y2 = op["args"][3:7]
                if all(isinstance(v, int) for v in (x1, y1, x2, y2)) and x1 <= x2 and y1 <= y2:
                    continue
                rows.append((index, op))
            if not rows:
                continue
            port_path = root / "wagang-godot/game/assets/scripts" / (path.stem + ".json")
            port = json.loads(port_path.read_text(encoding="utf-8"))
            port_section = port["scenes"][scene["index"]]["sections"][section["index"]]
            print(path.stem, "scene", scene["index"], "section", section["index"], section["title"])
            for index, op in rows:
                assert port_section["body"][index]["args"] == op["args"]
                assert op["args"][3:7] == [14, 16, 22, 14]
                assert path.stem == "S_44"
                print(f"  body[{index}] offset={op['off']:#x} args={op['args']}")
                counts[path.stem] += 1
print("reversed op 0x4d count:", dict(counts))
assert counts == {"S_44": 70}, counts

path = root / "game/wagan.wa"
print("wagan.wa sha256", sha256(path.read_bytes()).hexdigest())
pe = PE(path)
assert pe.read(0x41542D, 5).hex() == "e8b3590400"
assert pe.read(0x45AE18, 8).hex() == "3bd00f8f88010000"
for addr, length in ((0x41540C, 15), (0x45ADF6, 31), (0x45AF88, 12)):
    print()
    print(pe.dis(addr, length))


