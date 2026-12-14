#!/usr/bin/env python3
"""CD-01: build the 6-lane pool backgrounds (2 grass / 2 water / 2 grass) from the 5-lane originals.

Usage: make_pool_6lane_bg.py <original_1400x600.jpg> <out_1560x650.jpg>
Rows above y=474 are copied unchanged (inside x 0..1400). The two bottom rows are composed from clean cells of the
upper lawn row (same column width), then the canvas is mirror-padded by 80 px left/right.
"""
import sys
import numpy as np
from PIL import Image, ImageFilter

H, PAD = 650, 80
SRC_EDGES = [255, 333, 413, 496, 579, 653, 741, 811, 895, 977]   # upper lawn column seams
DST_EDGES = [258, 340, 422, 501, 580, 662, 744, 826, 907, 990]   # lower lawn column seams
SRC_Y = (176, 256)                                               # clean strip of upper row 1
# Source column per destination column. Cells 0/8 (side tufts) and 6/7 (sun glow) are not reused.
ROW4 = [4, 5, 2, 1, 4, 3, 2, 5, 4]   # same parity as the existing lower-lawn top half
ROW5 = [1, 2, 3, 4, 5, 2, 1, 4, 3]   # opposite parity
ROW4_Y, ROW5_Y, END_Y = 465, 547, 629


def row(src, order, height):
    out = np.zeros((height, DST_EDGES[-1] - DST_EDGES[0], 3), np.uint8)
    for c, s in enumerate(order):
        cell = Image.fromarray(src[SRC_Y[0]:SRC_Y[1], SRC_EDGES[s] + 1:SRC_EDGES[s + 1] - 1])
        w = DST_EDGES[c + 1] - DST_EDGES[c]
        x = DST_EDGES[c] - DST_EDGES[0]
        out[:, x:x + w] = np.asarray(cell.resize((w, height), Image.LANCZOS))
    return out


def blend(canvas, patch, y, x, alpha):
    h, w = patch.shape[:2]
    a = alpha[..., None]
    canvas[y:y + h, x:x + w] = np.round(canvas[y:y + h, x:x + w] * (1 - a) + patch * a).astype(np.uint8)


def main(src_path, dst_path):
    src = np.asarray(Image.open(src_path).convert("RGB"))
    assert src.shape == (600, 1400, 3), src.shape
    canvas = np.zeros((H, 1400, 3), np.uint8)
    canvas[:600] = src
    canvas[600:] = src[550:600][::-1]                            # sides: continuation below the old edge
    bush = src[530:600, 0:176]                                   # bottom-left bush, moved down
    by_, bx_ = np.mgrid[0:70, 0:176]
    blend(canvas, bush, 580, 0, np.clip(by_ / 18.0, 0, 1) * np.clip((175 - bx_) / 24.0, 0, 1))

    upper = row(src, ROW4, ROW5_Y - ROW4_Y + 4)
    lower = row(src, ROW5, END_Y - ROW5_Y + 4)
    ramp = ((np.arange(8) + 0.5) / 8.0)[:, None, None]           # 8 px crossfade, seam stays at y=547
    seam = np.round(upper[-8:] * (1 - ramp) + lower[:8] * ramp).astype(np.uint8)
    lawn = np.concatenate([upper[:-8], seam, lower[8:]])
    x0, x1 = DST_EDGES[0], DST_EDGES[-1]
    h, w = lawn.shape[:2]
    ys, xs = np.mgrid[0:h, 0:w]
    alpha = np.clip((ys - 9) / 12.0, 0, 1)                       # keep the pool-edge tufts
    alpha *= np.clip((xs - 8) / 10.0, 0, 1) * np.clip((w - 9 - xs) / 10.0, 0, 1)
    # side tufts of the original lawn, repeated downwards
    for sx0, sx1 in ((x0 - 8, x0 + 20), (x1 - 20, x1 + 8)):
        strip = src[480:580, sx0:sx1]
        canvas[580:END_Y, sx0:sx1] = np.concatenate([strip[::-1], strip])[:END_Y - 580]
    blend(canvas, lawn, ROW4_Y, x0, alpha)

    # lower border: the original ragged grass edge + paving
    edge = src[581:600, x0 - 8:x1 + 8]
    ey = np.mgrid[0:edge.shape[0], 0:edge.shape[1]][0]
    blend(canvas, edge, END_Y - 9, x0 - 8, np.clip(ey / 6.0, 0, 1))
    strip = np.rot90(src[96:596, 998:1020])                      # vertical paving strip laid flat
    band = np.concatenate([strip, strip[:, ::-1]], axis=1)[:H - (END_Y + 8), :x1 - x0 + 16]
    by = np.mgrid[0:band.shape[0], 0:band.shape[1]][0]
    blend(canvas, band, END_Y + 8, x0 - 8, np.clip(by / 3.0, 0, 1))
    fade = 1 - 0.30 * np.clip((np.arange(H) - 634) / 16.0, 0, 1)  # soft shade on the last rows
    canvas = np.round(canvas * fade[:, None, None]).astype(np.uint8)

    # side margins (only seen on screens wider than 2.222:1): blurred, shaded continuation
    out = np.pad(canvas, ((0, 0), (PAD, PAD), (0, 0)), mode="symmetric")
    soft = np.asarray(Image.fromarray(out).filter(ImageFilter.GaussianBlur(9)))
    x = np.arange(out.shape[1])
    dist = np.maximum(PAD - x, x - (out.shape[1] - 1 - PAD))     # >0 inside the margins
    mix = np.clip((dist + 6) / 24.0, 0, 1)
    shade = 1 - 0.38 * np.clip(dist / float(PAD), 0, 1)
    out = np.round((out * (1 - mix[None, :, None]) + soft * mix[None, :, None]) * shade[None, :, None]).astype(np.uint8)
    Image.fromarray(out).save(dst_path, quality=93, subsampling=0)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
