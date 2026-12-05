"""Recover the loaded MP3 service image without launching the service."""

import hashlib
import struct
import sys
from pathlib import Path

import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import UC_X86_REG_EIP, UC_X86_REG_ESP

SOURCE_SHA256 = "e344deaaff79c5a809788a64f31db232b09bb1f3c06b140a18dd2758307f924d"
IMAGE_SHA256 = "f552e1de3cc655b04267f55945d45a1351c835f641b9d15b948b6867e181148f"


def recover(source):
    if hashlib.sha256(source).hexdigest() != SOURCE_SHA256:
        raise ValueError("Unsupported mp3serv.dat")
    pe = pefile.PE(data=source)
    base = pe.OPTIONAL_HEADER.ImageBase
    size = pe.OPTIONAL_HEADER.SizeOfImage
    machine = Uc(UC_ARCH_X86, UC_MODE_32)
    machine.mem_map(base, size)
    machine.mem_write(base, pe.get_memory_mapped_image())
    stack = 0x700000
    machine.mem_map(stack, 0x10000)
    machine.reg_write(UC_X86_REG_ESP, stack + 0x8000)
    # End after decompression and branch filter, before the dynamic import loop.
    stop = 0x411766
    machine.emu_start(base + pe.OPTIONAL_HEADER.AddressOfEntryPoint, stop, count=2_000_000)
    image = bytes(machine.mem_read(base, size))
    if machine.reg_read(UC_X86_REG_EIP) != stop or hashlib.sha256(image).hexdigest() != IMAGE_SHA256:
        raise RuntimeError("Unexpected end state in the MP3 service unpacking stub")
    return image


def imports(image):
    def u32(offset):
        return struct.unpack_from("<I", image, offset)[0]

    def cstring(offset):
        return image[offset:image.index(0, offset)].decode("ascii")

    cursor = 0x10000
    while (library := u32(cursor)) != 0:
        slot = 0x401000 + u32(cursor + 4)
        cursor += 8
        name = cstring(0x12304 + library)
        while (tag := image[cursor]) != 0:
            cursor += 1
            if tag >= 0x80:
                ordinal = struct.unpack_from("<H", image, cursor)[0]
                symbol = f"Ordinal_{ordinal}"
                cursor += 2
            else:
                symbol = cstring(cursor)
                cursor += len(symbol) + 1
            yield f"{slot:08x}\t{name}\t{symbol}\n"
            slot += 4
        cursor += 1


if __name__ == "__main__":
    source, output = map(Path, sys.argv[1:])
    output.mkdir(parents=True, exist_ok=True)
    image = recover(source.read_bytes())
    (output / "mp3serv-unpacked.bin").write_bytes(image)
    (output / "mp3serv-imports.tsv").write_text("".join(imports(image)), encoding="ascii")
