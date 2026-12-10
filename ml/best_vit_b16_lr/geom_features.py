"""Đặc trưng hình học (OpenCV) từ ảnh đã tiền xử lý: số đỉnh, độ tròn, độ đặc, Hu moments, số lỗ..."""
import cv2
import numpy as np

N_GEOM = 7 + 13


def geom_features(pil_rgb):
    g = np.asarray(pil_rgb.convert("L").resize((128, 128)))
    _, b = cv2.threshold(g, 0, 255, cv2.THRESH_BINARY_INV + cv2.THRESH_OTSU)  # nét = 255
    b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    cs, hier = cv2.findContours(b, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    hu = cv2.HuMoments(cv2.moments(b, True)).ravel()
    hu = -np.sign(hu) * np.log10(np.abs(hu) + 1e-30)
    if not cs:
        return np.concatenate([hu, np.zeros(13)]).astype(np.float32)
    pts = np.vstack(cs); hull = cv2.convexHull(pts)
    outer = [c for c, h in zip(cs, hier[0]) if h[3] == -1]
    holes = sum(1 for c, h in zip(cs, hier[0]) if h[3] != -1 and cv2.contourArea(c) > 30)
    big = max(outer, key=cv2.contourArea)
    filled = np.zeros_like(b); cv2.drawContours(filled, outer, -1, 255, -1)
    A = filled.sum() / 255; P = cv2.arcLength(hull, True); HA = cv2.contourArea(hull) + 1e-6
    x, y, w, h = cv2.boundingRect(pts)
    verts = [len(cv2.approxPolyDP(hull, e * P, True)) for e in (0.02, 0.04, 0.08)]
    skel_len = b.sum() / 255 / max(w, h, 1)  # độ dài nét chuẩn hóa
    f = [4 * np.pi * HA / (P * P + 1e-6),  # độ tròn của bao lồi
         A / HA,                            # độ đặc (hình kín đầy, nét hở rỗng)
         (b.sum() / 255) / HA,              # mật độ mực trong bao lồi
         w / (h + 1e-6), holes, len(outer), skel_len, *verts,
         cv2.contourArea(big) / HA, A / (w * h + 1e-6), min(holes, 1)]
    return np.concatenate([hu, np.array(f, dtype=float)]).astype(np.float32)
