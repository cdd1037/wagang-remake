import sys
from pathlib import Path
from collections import Counter
sys.path.insert(0, str(Path(__file__).parent/'vendor'))
import pefile
from capstone import *
p=pefile.PE(str(Path(__file__).resolve().parents[3]/'game'/'wagan.wa'))
base=p.OPTIONAL_HEADER.ImageBase
cs=Cs(CS_ARCH_X86, CS_MODE_32)
imports={i.address:i.name.decode() if i.name else f'ordinal_{i.ordinal}' for d in p.DIRECTORY_ENTRY_IMPORT for i in d.imports}
for spec in (sys.argv[1:] if __name__ == "__main__" else []):
    a,_,b=spec.partition(':')
    a=int(a,16)
    b=int(b,16) if b else a+0x100
    for i in cs.disasm(p.get_data(a-base,b-a),a):
        extra=''
        if i.mnemonic in ('call','jmp') and i.op_str.startswith('dword ptr [0x'):
            extra=' '+imports.get(int(i.op_str[11:-1],16),'')
        print(f'{i.address:08x}  {i.mnemonic:7s} {i.op_str}{extra}')

