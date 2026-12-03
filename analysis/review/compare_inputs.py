"""Compare local EEX scripts and native-size UI bitmaps with the checked-out port."""

import hashlib
import json
from pathlib import Path
import sys

from PIL import Image, ImageChops


ROOT = Path(__file__).resolve().parents[2]
PORT = ROOT / "wagang-godot"
sys.dont_write_bytecode = True
sys.path.insert(0, str(PORT / "tools"))
import eex


def instruction(ins):
    if ins is None:
        return None
    result = {"op": hex(ins["op"]), "args": ins["args"]}
    if "cond" in ins:
        result["condition"] = instruction(ins["cond"])
    return result


def first_body_change(native, converted):
    # Derived offsets and IF end indices shift when an earlier section changes.
    # This sample is for inspection; exact equality below includes all fields.
    for si, (scene, other_scene) in enumerate(zip(native["scenes"], converted["scenes"])):
        for k, (s, t) in enumerate(zip(scene["sections"], other_scene["sections"])):
            for i in range(max(len(s["body"]), len(t["body"]))):
                a = s["body"][i] if i < len(s["body"]) else None
                b = t["body"][i] if i < len(t["body"]) else None
                if instruction(a) != instruction(b):
                    return dict(scene=si, section=k, index=i, native_offset=hex(a["_off"]) if a else None,
                                native=instruction(a), port=instruction(b))
    return None


def scenario_results():
    originals = {p.stem: p for p in (ROOT / "game").glob("[RS]_*.wagan")}
    bundled = {p.stem: p for p in (PORT / "game/assets/scripts").glob("[RS]_*.json")}
    matching = []
    different = {}
    for name in sorted(originals.keys() & bundled.keys()):
        path = originals[name]
        native = eex.parse_file(str(path))
        converted = json.loads(bundled[name].read_text("utf-8"))
        if eex.to_json(str(path), native, with_off=False) == converted:
            matching.append(name)
        else:
            different[name] = dict(native_sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                                   first_body_change=first_body_change(native, converted))
    return dict(matching=matching, different=different, only_native=sorted(originals.keys() - bundled.keys()),
                only_port=sorted(bundled.keys() - originals.keys()))


def bitmap_results():
    extracted = ROOT / "analysis/original-ui"
    order = (341, 344, 343, 342)
    results = {}
    with Image.open(extracted / "town-actions.png") as strip:
        for rid in (106, 302, *order):
            if rid in order:
                x = 50 * order.index(rid) + 1
                expected = strip.crop((x, 1, x + 48, 49))
            else:
                with Image.open(extracted / f"toolbar-{rid}.png") as source:
                    expected = source.copy()
            with Image.open(PORT / f"game/assets/gfx/ui/exe/{rid}.png") as image:
                equal = expected.size == image.size and ImageChops.difference(
                    expected.convert("RGB"), image.convert("RGB")).getbbox() is None
                results[rid] = dict(size=image.size, rgb_equal=equal,
                                    opaque=image.convert("RGBA").getchannel("A").getextrema() == (255, 255))
    return results


if __name__ == "__main__":
    print(json.dumps(dict(scripts=scenario_results(), bitmaps=bitmap_results()), indent=2, ensure_ascii=False))
