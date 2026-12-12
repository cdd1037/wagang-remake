"""Round-trip a synthetic R_44 town slot using the original engine in memory."""

from collections import Counter

import native_slot_probe as slots
from unicorn.x86_const import UC_X86_REG_ECX


class TownProbe(slots.SlotProbe):
    def __init__(self, files):
        super().__init__(files)
        self.writes = Counter()
        self.apis[0x71C100] = "WriteFile"
        self.put(0x48610C, 0x71C100)
        self.cpu.mem_map(0, 0x1000)

    def hook(self, cpu, address, size, user_data):
        sp = cpu.reg_read(slots.UC_X86_REG_ESP)

        def arg(n):
            return self.read(sp + n * 4)

        def finish(value, pop=0):
            cpu.reg_write(slots.UC_X86_REG_EAX, value)
            cpu.reg_write(slots.UC_X86_REG_ESP, sp + (1 + pop) * 4)
            cpu.reg_write(slots.UC_X86_REG_EIP, arg(0))

        if self.apis.get(address) == "WriteFile":
            key, offset = self.open_files[arg(1)]
            data = bytes(cpu.mem_read(arg(2), arg(3)))
            previous = self.files[key]
            self.files[key] = (
                previous[:offset].ljust(offset, b"\0") + data + previous[offset + len(data) :]
            )
            self.open_files[arg(1)] = (key, offset + len(data))
            self.put(arg(4), len(data))
            self.writes[key] += len(data)
            finish(1, 5)
        elif address == 0x417A54:
            self.calls.append(address)
        elif address == 0x47FA40 and arg(1) == 0x2DC:
            finish(slots.battle_buffer + 0x2DC, 3)
        elif address in (
            0x474619,
            0x4745FE,
            0x47650F,
            0x476612,
            0x42F699,
            0x4281B3,
            0x41E405,
            0x40C14F,
            0x42739B,
            0x419D22,
            0x428EB0,
        ):
            self.calls.append(
                (
                    hex(address),
                    tuple(arg(i) & 0xFFFF for i in range(1, 10)) if address == 0x428EB0 else arg(1),
                )
            )
            finish(1, int(address in (0x4745FE, 0x419D22)))
        else:
            super().hook(cpu, address, size, user_data)

    def run(self, start, end, call=False):
        cpu = self.cpu
        cpu.reg_write(slots.UC_X86_REG_EBP, slots.frame)
        cpu.reg_write(slots.UC_X86_REG_ESP, slots.frame - 0x150)
        if call:
            self.put(slots.frame - 0x150, end)
        try:
            cpu.emu_start(start, end, count=4_000_000)
        except slots.UcError:
            print(
                "fault",
                self.fault,
                "last calls",
                self.calls[-8:],
                "open",
                self.opens,
                "writes",
                self.writes,
            )
            raise
        assert cpu.reg_read(slots.UC_X86_REG_EIP) == end
        return cpu.reg_read(slots.UC_X86_REG_EAX)


reader = 0x492F90
gs = 0x4B0770
actor = 0x49CF68


def write_word(probe, address, value):
    probe.cpu.mem_write(address, value.to_bytes(2, "little"))


def main():
    # Construct an idle town checkpoint with actor 11 at (42, 76) on map 54.
    writer = TownProbe({})
    writer.put(slots.frame - 0x138, slots.ui)
    writer.put(0x4AC63C, 2 | 54 << 8)
    writer.put(gs, 1 << 16)
    writer.put(gs + 4, (88 << 24) | 255)
    writer.put(gs + 0xC, 12345)
    writer.cpu.mem_write(gs + 0x26B, b"\x04")
    write_word(writer, actor + 0x28, 0x8000)
    write_word(writer, actor + 0x3A, 0x100B)
    for offset, value in [
        (0, 0),
        (2, 22),
        (4, 42),
        (6, 76),
        (0x16, 55),
        (0x18, 66),
        (0x1A, 77),
        (0x1C, 88),
    ]:
        write_word(writer, actor + offset, value)
    writer.put(reader + 0x38 + 35 * 4, 1)
    writer.put(reader + 0x38 + 52 * 4, 1)
    writer.put(reader + 0x38 + 53 * 4, 1)
    writer.put(0x55E228, 1)
    writer.cpu.mem_write(0x55AC02, b"\x01")
    for offset, value in [(4, 1), (8, 0x4DFFF - 0x634B), (0x14, 0xFFFFFFFF), (0x24, 171)]:
        writer.put(reader + offset, value)
    write_word(writer, reader + 0x10, 0xFFFF)
    assert writer.run(0x4D0135, 0x41B50E) == 1
    assert writer.writes == {"B": 73728, "D": 43228, "E": 10330, "S": 30}
    print("files", {k: len(v) for k, v in writer.files.items()}, "writes", writer.writes)
    print(
        "actor disk",
        writer.files["D"][0x2DC:0x300].hex(),
        "cursor disk",
        writer.files["E"][0x2850:].hex(),
    )

    # Only the in-memory files carry state into this fresh engine instance.
    loaded = TownProbe(writer.files)
    assert loaded.run(0x4D0C29, slots.end) == 1
    assert loaded.read(0x4AC63C, 2) == 0x3602
    assert loaded.read(gs + 2, 2) == 1 and loaded.read(gs + 0xC) == 12345
    assert loaded.read(gs + 0x26B, 1) == 4
    assert all(loaded.read(reader + 0x38 + index * 4) == 1 for index in (35, 52, 53))
    assert loaded.read(0x55E228) == 1 and loaded.read(0x497738) == 0
    assert all(key != "S" for key, _ in loaded.opens)
    print("read bytes", Counter({key: sum(n for k, _, n in loaded.reads if k == key) for key in "BDES"}))
    assert loaded.read(reader + 8) == 0x7CB4
    assert loaded.read(actor + 0x28, 2) == 0x8000
    loaded.run(0x42A054, 0x70FFF0, True)
    assert ("0x428eb0", (4107, 42, 76, 0, 0, 0, 0, 0, 0)) in loaded.calls
    assert ("0x42739b", 1) in loaded.calls
    assert ("0x419d22", 0) in loaded.calls
    print("restore calls", loaded.calls[-15:])

    # Use the released scenario bytes with the stock reader's dispatch table.
    r44 = (slots.GAME / "R_44.wagan").read_bytes()
    script = 0x800000
    cpu = loaded.cpu
    cpu.mem_map(script, (len(r44) + 0xFFF) & ~0xFFF)
    cpu.mem_write(script, r44)
    loaded.put(reader, 0x486610)

    def reader_call(address, *args):
        cpu.reg_write(UC_X86_REG_ECX, reader)
        for n, arg in enumerate(args, 1):
            loaded.put(slots.frame - 0x150 + n * 4, arg)
        return loaded.run(address, 0x70FFF0, True)

    assert reader_call(0x410273, script) == 1
    assert loaded.read(reader + 0xC) - script == 0xDFFF
    print("EEX before selection", hex(loaded.read(reader + 0xC) - script))
    assert reader_call(0x4100A1) == 0
    print("EEX no-click scan finished with no candidate; cursor", hex(loaded.read(reader + 0xC) - script))
    loaded.put(reader + 0x38 + 53 * 4, 0)
    assert reader_call(0x4100A1) == 1
    assert loaded.read(reader + 0xC) - script == 0x4912D
    print("EEX clearing flag 53 chooses", hex(loaded.read(reader + 0xC) - script))

    loaded.put(reader + 0x38 + 53 * 4, 1)
    loaded.put(reader + 0x18, 8)
    loaded.put(reader + 0x1C, 0x722000)
    for register in range(8):
        loaded.put(0x722000 + register * 4, 0x722040 + register * 16)
    write_word(loaded, gs, 0x20)
    loaded.put(0x722050, 663)
    assert reader_call(0x4100A1) == 1
    assert loaded.read(reader + 0xC) - script == 0x5E27B
    print("EEX clicks 663 and selects", hex(loaded.read(reader + 0xC) - script))

    without_e = TownProbe({kind: data for kind, data in writer.files.items() if kind != "E"})
    without_e.put(reader + 0x38 + 52 * 4, 1)
    assert without_e.run(0x4D0C29, slots.end) == 1
    assert without_e.read(reader + 0x38 + 53 * 4) == 0
    assert without_e.read(reader + 4) == 0
    assert without_e.read(0x55E228) == 1
    print("Mode 2 without E reports success; missing flag 53 and scene 1, B flag preserved")


if __name__ == "__main__":
    main()
