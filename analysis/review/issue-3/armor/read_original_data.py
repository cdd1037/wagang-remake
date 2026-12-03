import sys
sys.path.insert(0, 'wagang-godot/tools')
from ls12 import read_archive

entries = read_archive('game/data.wa')
person = entries[0][:32]
print('Person', person[:13].split(b'\0')[0].decode('gbk'),
      'member, class, level, weapon, armour =',
      *(hex(person[i]) for i in (0x11, 0x1a, 0x1b, 0x1d, 0x1e)))
available = [index for index, value in enumerate(entries[3][9:27]) if value]
print('Class 0 permitted equipment types:', available)
for item_id in (3,23,38):
    start = item_id * 25
    item = entries[1][start:start+25]
    print(f'Item {item_id} (0x{item_id:x}),',
          item[:17].split(b'\0')[0].decode('gbk'), 'type', item[0x11])
