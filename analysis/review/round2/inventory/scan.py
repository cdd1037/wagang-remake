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
                if op == 0x6f or (op == 0x3b and args[1] in (0xff, 0xffff)):
                    counts[op] += 1
                    print(path.name, scene['index'], section['index'], section['title'], f"{ins['off']:#06x}", f'{op:#04x}', args)
                if 'cond' in ins:
                    visit(ins['cond'])
            for ins in section['conditions'] + section['body']:
                visit(ins)
assert counts[0x6f] and counts[0x3b], counts
print(counts)
