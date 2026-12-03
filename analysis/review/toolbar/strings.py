from disasm import *
import struct
for r in p.DIRECTORY_ENTRY_RESOURCE.entries:
    print('type',r.id,len(r.directory.entries))
    if r.id != 6: continue
    for e in r.directory.entries:
        q=e.directory.entries[0].data.struct
        dat=p.get_data(q.OffsetToData,q.Size)
        off=0
        for i in range(16):
            n, = struct.unpack_from('<H',dat,off)
            off+=2
            if n:
                print((e.id-1)*16+i,dat[off:off+2*n].decode('utf-16le'))
            off+=2*n
