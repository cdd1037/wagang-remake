"""Check the original random routine and trace its die-roll caller in the latest R_34."""
import json
from pathlib import Path
import struct
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.path.insert(0, str(ROOT / "analysis/review/toolbar"))
sys.path.insert(0, str(ROOT / "wagang-godot/tools"))
from disasm import base, p
import eex


def va(address, count):
    return p.get_data(address - base, count)


def main():
    # Verify the instructions before using their immediate operands as an arithmetic model.
    code = va(0x47fae7, 30)
    assert code[:7] == bytes.fromhex("a1 d4 ec 48 00 69 c0")
    assert code[11] == 0x05
    assert code[16:] == bytes.fromhex("a3 d4 ec 48 00 25 00 00 ff 7f c1 e8 10 c3")
    multiplier, = struct.unpack_from("<I", code, 7)
    increment, = struct.unpack_from("<I", code, 12)
    script = ROOT / "game/R_34.wagan"
    data = eex.to_json(str(script), eex.parse_file(str(script)))
    section = data["scenes"][1]["sections"][50]
    body = section["body"]
    assert body[98]["name"] == "int_var_op" and body[98]["args"] == [2, 4088, 2, 0, 6]
    assert body[99]["name"] == "special_func" and body[99]["args"] == [0]
    bundled = json.loads((ROOT / "wagang-godot/game/assets/scripts/R_34.json").read_text(encoding="utf8"))
    assert eex.to_json(str(script), eex.parse_file(str(script)), with_off=False) == bundled
    seed = 1
    rolls = []
    for _ in range(12):
        seed = (seed * multiplier + increment) & 0xffffffff
        rolls.append(((seed >> 16) & 0x7fff) % 6)
    print(section["title"], hex(body[98]["off"]), hex(body[99]["off"]))
    print("multiplier", hex(multiplier), "increment", hex(increment), "seed 1, EV[4088]", rolls)


if __name__ == "__main__":
    main()
