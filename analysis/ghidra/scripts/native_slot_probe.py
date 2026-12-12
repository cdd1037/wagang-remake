"""Execute the pinned original's save reader with in-memory file I/O."""

import hashlib
import struct
from functools import cache
from pathlib import Path

import pefile
from unicorn import (
    UC_ARCH_X86,
    UC_HOOK_CODE,
    UC_HOOK_MEM_INVALID,
    UC_MODE_32,
    Uc,
    UcError,
)
from unicorn.x86_const import (
    UC_X86_REG_EAX,
    UC_X86_REG_EBP,
    UC_X86_REG_EIP,
    UC_X86_REG_ESP,
)

GAME = Path(__file__).resolve().parents[3] / "game"


@cache
def engine_image():
    source = (GAME / "wagan.wa").read_bytes()
    if (
        hashlib.sha256(source).hexdigest()
        != "d1c1a69c3feec6b32a753fce81701abfc33672a503e896e20dc2b861f46f3520"
    ):
        raise ValueError("Unsupported wagan.wa")
    return pefile.PE(data=source)


end = 0x41B15A
frame = 0x740000
main_buffer = 0x700000
battle_buffer = 0x710000
map_buffer = 0x71A000
ui = 0x71B000


class SlotProbe:
    def __init__(self, files, previous_d=None):
        image = engine_image()
        self.cpu = Uc(UC_ARCH_X86, UC_MODE_32)
        self.cpu.mem_map(0x400000, image.OPTIONAL_HEADER.SizeOfImage)
        self.cpu.mem_write(0x400000, image.get_memory_mapped_image())
        self.cpu.mem_map(0x700000, 0x50000)
        self.files = dict(files)
        self.open_files = {}
        self.reads = []
        self.opens = []
        self.calls = []
        self.fault = None
        self.dialog = None
        self.s_data = []
        self.put(0x496F60, main_buffer)
        self.put(0x4D0048, 0x721000)
        self.put(frame + 8, 5)
        self.put(frame - 0x144, ui)
        self.cpu.mem_write(0x55A000, bytes([0xA6]) * 0x12000)
        if previous_d:
            self.cpu.mem_write(main_buffer, previous_d)
        self.apis = {}
        names = (
            ("CreateFileA", 0x486118),
            ("ReadFile", 0x486114),
            ("CloseHandle", 0x486108),
            ("SetFilePointer", 0x486104),
            ("wsprintfA", 0x4862C0),
        )
        for index, (name, address) in enumerate(names):
            handler = 0x71C000 + index * 16
            self.apis[handler] = name
            self.put(address, handler)
        self.cpu.hook_add(UC_HOOK_CODE, self.hook)
        self.cpu.hook_add(UC_HOOK_MEM_INVALID, self.record_fault)

    def put(self, address, value):
        self.cpu.mem_write(address, struct.pack("<I", value))

    def read(self, address, size=4):
        return int.from_bytes(self.cpu.mem_read(address, size), "little")

    def hook(self, cpu, address, size, user_data):
        sp = cpu.reg_read(UC_X86_REG_ESP)

        def arg(index):
            return self.read(sp + index * 4)

        def finish(value, pop=0):
            cpu.reg_write(UC_X86_REG_EAX, value)
            cpu.reg_write(UC_X86_REG_ESP, sp + (1 + pop) * 4)
            cpu.reg_write(UC_X86_REG_EIP, arg(0))

        api = self.apis.get(address)
        if api == "wsprintfA":
            cpu.mem_write(arg(1), b"savedata\\Sv05b.WAs\x00")
            finish(18)
        elif api == "CreateFileA":
            raw = bytes(cpu.mem_read(arg(1), 100)).split(b"\x00")[0]
            key = chr(raw[-5]).upper()
            disposition = arg(5)
            self.opens.append((key, disposition))
            if key not in self.files and disposition in (1, 2, 4):
                self.files[key] = b""
            if key not in self.files:
                finish(0xFFFFFFFF, 7)
            else:
                handle = len(self.opens) + 1
                self.open_files[handle] = (key, 0)
                finish(handle, 7)
        elif api == "ReadFile":
            key, offset = self.open_files[arg(1)]
            data = self.files[key][offset : offset + arg(3)]
            self.reads.append((key, offset, len(data)))
            cpu.mem_write(arg(2), data)
            self.open_files[arg(1)] = (key, offset + len(data))
            self.put(arg(4), len(data))
            finish(1, 5)
        elif api == "CloseHandle":
            finish(int(self.open_files.pop(arg(1), None) is not None), 1)
        elif api == "SetFilePointer":
            key, _ = self.open_files[arg(1)]
            self.open_files[arg(1)] = (key, arg(2))
            finish(arg(2), 4)
        elif address == 0x418F06 or address == 0x418ED4:
            finish(arg(1))
        elif address == 0x474B78:
            self.dialog = bytes(cpu.mem_read(arg(2), 55)).split(b"\x00")[0]
            finish(1)
        elif address in (0x42B81B, 0x426C32):
            finish(0)
        elif address == 0x40E090:
            finish(battle_buffer)
        elif address == 0x47FA40:
            finish(map_buffer if arg(1) == 0xC80 else battle_buffer, 3)
        elif address == 0x417A54:
            self.calls.append(address)
            cpu.mem_map(0, 0x1000)  # Required by the original reader's fs:[0] frame.
        elif address == 0x44F6E6:
            self.calls.append(address)
        elif address in (0x44F734, 0x44F764):
            self.s_data.append((address, cpu.reg_read(UC_X86_REG_EAX) - battle_buffer))
        elif address == 0x44F769:
            self.s_data.append((address, self.read(cpu.reg_read(UC_X86_REG_EBP) - 4) - battle_buffer))

    def record_fault(self, cpu, access, address, size, value, user_data):
        self.fault = cpu.reg_read(UC_X86_REG_EIP), address
        return False

    def load(self):
        self.cpu.reg_write(UC_X86_REG_EBP, frame)
        self.cpu.reg_write(UC_X86_REG_ESP, frame - 0x144)
        try:
            self.cpu.emu_start(0x4D0C29, end, count=4_000_000)
        except UcError:
            if self.fault == (0x4D0C55, 0):
                return None
            raise
        assert self.cpu.reg_read(UC_X86_REG_EIP) == end
        return self.cpu.reg_read(UC_X86_REG_EAX)

    def first_unit(self):
        return (self.read(0x4B2C50), self.read(0x4B2C56, 2), self.read(0x4B2C5C, 1), self.read(0x4B2C60))


def main():
    sample = {kind: (GAME / "savedata" / f"SV05{kind}.WAS").read_bytes() for kind in "BDES"}
    sizes = {"B": 0x12000, "D": 0xA8DC, "E": 0x285A, "S": 0x1703}
    if sample["D"][:2] != bytes([5, 3]) or any(len(sample[k]) != size for k, size in sizes.items()):
        raise ValueError("SV05 must be a complete version 5 battle save")
    # The first unit's ID, position, presence and HP vary across copies of SV05.
    unit = sample["S"][0x515 : 0x515 + 26]
    expected_unit = (
        int.from_bytes(unit[:2], "little"),
        int.from_bytes(unit[8:10], "little"),
        unit[14],
        int.from_bytes(unit[2:4], "little"),
    )
    reader = 0x492F90
    # Seed flags 5 and 6 with values that differ from the saved ones.
    flags = {
        reader + 0x38 + i * 4: struct.unpack_from("<I", sample["E"], 0x848 + i * 4)[0] for i in (5, 6)
    }
    for description, replacements, removed, expected in (
        ("complete slot", {}, "", 1),
        ("missing B", {}, "B", None),
        ("empty B", {"B": b""}, "", None),
        ("short B", {"B": sample["B"][:16]}, "", 1),
        ("missing D", {}, "D", 0),
        ("empty D with old buffer", {"D": b""}, "", 1),
        ("missing E", {}, "E", 1),
        ("missing S", {}, "S", 1),
    ):
        files = {key: replacements.get(key, data) for key, data in sample.items() if key not in removed}
        probe = SlotProbe(files, previous_d=sample["D"] if replacements.get("D") == b"" else None)
        for address, value in flags.items():
            probe.put(address, int(not value))
        result = probe.load()
        assert result == expected, description
        if description == "complete slot":
            assert probe.first_unit() == expected_unit, (probe.first_unit(), expected_unit)
            assert all(probe.read(address) == value for address, value in flags.items())
            assert probe.read(reader + 8) == int.from_bytes(sample["E"][0x2852:0x2854], "little")
            # After the last increment, the reader reuses the final offset for the map.
            assert [offset for _, offset in probe.s_data[:-1]] == list(range(0x515, 0x10C3 + 1, 26))
            assert probe.s_data[-1] == (0x44F769, 0x10C3)
        if removed == "E":
            assert all(probe.read(address) == int(not value) for address, value in flags.items())
            assert probe.read(reader + 8) == 0
        if removed == "S":
            assert (probe.first_unit(), probe.read(0x497738)) == ((1024, 0, 0, 0), 1)
        if description == "short B":
            assert probe.read(0x55A010) == 0xA6A6A6A6
        print(
            f"{description}: result={result}, fault={probe.fault}, first unit={probe.first_unit()}, "
            f"flags={[probe.read(addr) for addr in flags]}, cursor={probe.read(reader + 8):#x}"
        )


if __name__ == "__main__":
    main()
