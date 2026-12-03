"""Read the local release archives and disassemble the strategy result paths."""

from hashlib import sha256
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[4]
sys.path[:0] = [
    str(root / "wagang-godot/tools"),
    str(root / "analysis/review/toolbar/vendor"),
]
import eex
from ls12 import read_archive
from pe import PE


def hash_file(path):
    print(path.name, "SHA-256", sha256(path.read_bytes()).hexdigest())


def name(record, width):
    return record[:width].split(b"\0")[0].decode("gbk")


def branch(byte_table, jump_table, key):
    index = engine.read(byte_table + key, 1)[0]
    return f"{engine.u32(jump_table + index * 4):#x}"


data_path = root / "game/data.wa"
hash_file(data_path)
data = read_archive(data_path)
person = data[0][23 * 32 : 24 * 32]
print(f"person 23 {name(person, 13)} class={person[26]} level={person[27]} base MP={person[25]}")
for sid in range(33, 37):
    record = data[5][sid * 70 : (sid + 1) * 70]
    learned = [(cls, level) for cls, level in enumerate(record[17:70]) if level]
    print(f"strategy {sid} {name(record, 10)} side/range/area/MP={list(record[12:16])} learn={learned}")

script_path = root / "game/R_03.wagan"
hash_file(script_path)
script = eex.to_json(script_path, eex.parse_file(script_path))
section = script["scenes"][4]["sections"][0]
print("R_03 scene 4 section 0", section["title"], "conditions", section["conditions"])
print("body[664]", section["body"][664])
print("enclosing branches", [
    (i, op["cond"]) for i, op in enumerate(section["body"][:664])
    if op["op"] == 1 and op["end"] >= 664
])

engine_path = root / "game/wagan.wa"
hash_file(engine_path)
engine = PE(str(engine_path))
for sid in range(33, 37):
    print("strategy", sid,
          "dispatcher", branch(0x425A3F, 0x4259C3, sid),
          "damage classification", branch(0x449BF4, 0x449BE0, sid),
          "HP result", branch(0x422EE4, 0x422ED4, sid - 0x16))
for code in (0, 0x70, 0x72):
    print("result", hex(code), branch(0x422E14, 0x422DC8, code))
for code in (0x21, 0x23):
    print("status", hex(code), branch(0x420ED6, 0x420EBA, code - 0x1F))

for start, end in (
    (0x4257A7, 0x4257BB), (0x4257D9, 0x4257ED),
    (0x42361E, 0x4236CE), (0x43BFAA, 0x43C002),
    (0x43B4E6, 0x43B509), (0x4D96BD, 0x4D96D1),
    (0x47FAE7, 0x47FB05), (0x47FB1B, 0x47FB4C),
    (0x42286B, 0x422929), (0x42298B, 0x4229C6),
    (0x420E6B, 0x420E8F), (0x422ADD, 0x422B21),
    (0x422B71, 0x422BAA), (0x422BFD, 0x422C2F),
    (0x43F6FF, 0x43F708),
):
    print()
    for insn in engine.md.disasm(engine.read(start, end - start), start):
        print(f"{insn.address:08x} {insn.mnemonic:7s} {insn.op_str}")

for initial_state in (0xE5D, 0x67E2):
    state = initial_state
    rolls = []
    for _ in range(2):
        state = (state * 0x41C64E6D + 0x3039) & 0xFFFFFFFF
        rolls.append(((state >> 16) & 0x7FFF) % 100)
    print(f"RNG state {initial_state:#x} rolls {rolls}")
