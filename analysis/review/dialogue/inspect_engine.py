import sys
from pathlib import Path
sys.dont_write_bytecode = True
root = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(root / 'analysis/review/toolbar/vendor'))
import pefile
from capstone import *
p = pefile.PE(str(root / 'game/wagan.wa'))
md = Cs(CS_ARCH_X86, CS_MODE_32)
for spec in sys.argv[1:]:
    addr, _, amount = spec.partition(':')
    a = int(addr,16)
    for i in md.disasm(p.get_data(a-p.OPTIONAL_HEADER.ImageBase,int(amount,16)),a):
        print(f'{i.address:08x}  {i.mnemonic:8} {i.op_str}')
