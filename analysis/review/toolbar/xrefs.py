"""Find candidate direct call/jump references across all executable PE sections."""

import struct
import sys

from disasm import base, p

targets = {int(value, 16) for value in sys.argv[1:]}
for section in p.sections:
    if not section.Characteristics & 0x20000000:  # IMAGE_SCN_MEM_EXECUTE
        continue
    data = section.get_data()
    for pos in range(len(data) - 4):
        if data[pos] not in (0xe8, 0xe9):
            continue
        va = base + section.VirtualAddress + pos
        target = va + 5 + struct.unpack_from("<i", data, pos + 1)[0]
        if target in targets:
            print(hex(target), hex(va), data[max(0, pos-12):pos+5].hex(" "))
