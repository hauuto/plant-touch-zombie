"""Export Basic_Walk frames and shoe centroids (requires Pillow, OpenCV and PyYAML)."""

from pathlib import Path
import re

import cv2
import numpy as np
from PIL import Image, ImageDraw
import yaml


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "unity/Assets"
EVIDENCE = ROOT / "docs/evidence"


def main():
    path = ASSETS / "Art/Zombies/Basic/Basic_Walk.png"
    sprites = yaml.safe_load(path.with_suffix(".png.meta").read_text(encoding="utf-8"))
    rects = {str(s["internalID"]): s["rect"] for s in sprites["TextureImporter"]["spriteSheet"]["sprites"]}
    clip = (ASSETS / "Animations/Basic/Basic_Walk.anim").read_text(encoding="utf-8")
    order = re.findall(r"      value: \{fileID: (-?\d+),", clip.split("  m_SampleRate:")[0])
    assert len(order) == 46 and len(rects) == 46
    assert "  m_SampleRate: 24\n" in clip and "    m_StopTime: 1.9166666\n" in clip

    sheet = Image.open(path).convert("RGBA")
    contact = Image.new("RGB", (928, 870), "#e8e8e0")
    labels = ImageDraw.Draw(contact)
    graph = Image.new("RGB", (900, 360), "white")
    draw = ImageDraw.Draw(graph)
    draw.text((54, 12), "Basic_Walk: shoe centroid x in each frame (px)", fill="black")
    draw.text((54, 30), "Blue: lowest component. Orange: higher component(s). Overlap may merge shoes.", fill="black")
    draw.rectangle((54, 58, 870, 312), outline="#9b9b9b")
    for x_pixel in (80, 90, 100, 110, 120, 130):
        y = 312 - (x_pixel - 80) * 5
        draw.text((25, y - 6), str(x_pixel), fill="black")
        draw.line((54, y, 870, y), fill="#dedede")

    for i, key in enumerate(order):
        x, y, w, h = (int(rects[key][axis]) for axis in ("x", "y", "width", "height"))
        top = sheet.height - y - h
        frame = sheet.crop((x, top, x + w, top + h))
        pixels = np.asarray(frame).astype("int16")
        r, g, b, alpha = np.moveaxis(pixels, -1, 0)
        bottom = np.arange(h)[:, None] >= h * 0.76
        mask = (bottom & (alpha > 180) & (r >= g + 8) & (g >= b + 5) & (r < 155) & (r > 25)).astype("uint8")
        count, _, stats, centroids = cv2.connectedComponentsWithStats(mask)
        shoes = sorted(
            (centroids[j] for j in range(1, count) if stats[j, cv2.CC_STAT_AREA] >= 15),
            key=lambda point: point[1],
        )
        gx = 62 + i * 17.7
        for j, (cx, _) in enumerate(shoes):
            gy = 312 - (cx - 80) * 5
            color = "#0f62a5" if j == len(shoes) - 1 else "#c35400"
            draw.ellipse((gx - 3, gy - 3, gx + 3, gy + 3), fill=color)
        if i == 0 or (i + 1) % 5 == 0 or i == 45:
            draw.text((gx - 6, 320), str(i + 1), fill="black")
        frame.thumbnail((110, 123))
        dx, dy = i % 8 * 116, i // 8 * 145
        contact.paste(frame, (dx + (116 - frame.width) // 2, dy + 126 - frame.height), frame)
        labels.text((dx + 6, dy + 129), f"{i + 1:02d}", fill="black")

    EVIDENCE.mkdir(exist_ok=True)
    contact.save(EVIDENCE / "basic-walk-contact-sheet.png")
    graph.save(EVIDENCE / "basic-walk-shoe-centroids.png")
    print(f"Plotted shoe centroids and exported {len(order)} frames at 24 fps.")


if __name__ == "__main__":
    main()
