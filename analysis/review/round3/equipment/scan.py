import sys
from pathlib import Path
from collections import Counter
ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / 'wagang-godot' / 'tools'))
from eex import parse_file, to_json

counts = Counter()
for path in sorted((ROOT / 'game').glob('[RS]_*.wagan')):
    data = to_json(path, parse_file(path))
    for scene in data['scenes']:
        for section in scene['sections']:
            def visit(ins):
                op, args = ins['op'], ins['args']
                if op == 0x3e or (op == 0x3d and (args[3] == 0x403 or args[2] == 0xffff)) or (op == 0x48 and (args[1] == 1 or args[3] == 1 or args[5] == 1)):
                    counts[op] += 1
                    print(path.name, scene['index'], section['index'], section['title'], f"{ins['off']:#06x}", f'{op:#04x}', args)
                if 'cond' in ins:
                    visit(ins['cond'])
            for ins in section['conditions'] + section['body']:
                visit(ins)
assert counts[0x3e] and counts[0x3d] and counts[0x48], counts
print(counts)


from ls12 import read_archive

print("\nNative item table")
item_data = read_archive(ROOT / "game" / "data.wa")[1]
for item_id in (23, 34, 52, 75, 98):
    record = item_data[item_id * 25:(item_id + 1) * 25]
    name = record[:17].split(b"\0", 1)[0].decode("gbk")
    print(f"id={item_id} name={name} type=0x{record[0x11]:02x} +0x18={record[0x18]}")

for file, scene_id, section_id, first, last in (
    ("R_00", 1, 0, 0x2050, 0x22c0),
    ("R_44", 0, 0, 0x48e0, 0x4a21),
    ("S_00", 1, 14, 0x91a0, 0x92a8),
    ("S_06", 0, 0, 0x16f8, 0x1700),
):
    path = ROOT / "game" / f"{file}.wagan"
    section = to_json(path, parse_file(path))["scenes"][scene_id]["sections"][section_id]
    print(f"\n{file} scene={scene_id} section={section_id} {section['title']}")
    if file == "S_00":
        print(f"conditions: {section['conditions']}")
    for ins in section["body"]:
        if first <= ins["off"] <= last:
            print(ins)
