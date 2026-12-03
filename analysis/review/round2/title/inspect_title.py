"""Measure dialog 193 and render its four native-size palette-stage skin swatches."""
import ctypes
import json
from pathlib import Path
import sys

from PIL import Image

HERE = Path(__file__).resolve().parent
REVIEW = HERE.parents[1]
ROOT = REVIEW.parents[1]
sys.path.insert(0, str(REVIEW))
sys.path.insert(0, str(ROOT / "wagang-godot/tools"))
from probe_command_dialog import measure_template
from gfxpal import decode_palette
from ls12 import read_archive


def main():
    resources = json.loads((ROOT / "analysis/original-ui/resources.json").read_text(encoding="utf-8"))
    controls = resources["dialogs"]["193"]["controls"]
    layout = measure_template(193, [control["id"] for control in controls])
    base_color = ctypes.windll.user32.GetSysColor(15)
    face = [(base_color >> shift) & 255 for shift in (0, 8, 16)]
    palette = decode_palette(read_archive(ROOT / "game/DeDe.WA")[0], quantize=True)
    tiles = read_archive(ROOT / "game/Ghai.wa")[8:12]
    assert len(tiles) == 4 and all(len(tile) == 48 * 48 for tile in tiles)
    indices = sorted(set(b"".join(tiles)))
    assert indices == [20, 21, 22, 23]
    reference = sum(palette[22])
    colors = {i: tuple(min(255, v * sum(palette[i]) // reference) for v in face) for i in indices}
    sheet = Image.new("RGB", (96 * 4 + 4 * 3, 96), "white")
    for column, pixels in enumerate(tiles):
        image = Image.new("RGB", (48, 48))
        image.putdata([colors[index] for index in pixels])
        for dx in [0, 48]:
            for dy in [0, 48]:
                sheet.paste(image, (column * 100 + dx, dy))
    sheet.save(HERE / "skins.png")
    result = dict(dialog=193, layout=layout, system_button_face_rgb=face,
                  title_palette_rgb={i: palette[i] for i in indices}, mapped_rgb=colors)
    (HERE / "measurement.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result))


if __name__ == "__main__":
    main()
