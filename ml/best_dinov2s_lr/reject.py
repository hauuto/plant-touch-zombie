"""Cơ chế từ chối dự đoán: ảnh trống, độ tin cậy thấp, hoặc ngoài phân phối (xa mọi ảnh train)."""
import numpy as np

MIN_INK_PX = 40  # số pixel nét tối thiểu (ảnh 224px) để coi là có hình


def l2n(X):
    return X / (np.linalg.norm(X, axis=1, keepdims=True) + 1e-8)


def knn_dist(Q, R, k=5):
    """Khoảng cách cosine trung bình tới k ảnh train gần nhất (Q, R đã chuẩn hóa L2)."""
    d = 1 - Q @ R.T
    k = min(k, R.shape[0])
    return np.sort(d, axis=1)[:, :k].mean(1)


def ink_pixels(pil_rgb):
    g = np.asarray(pil_rgb.convert("L").resize((224, 224)))
    return int((g < 128).sum())


def decide(prob, dist, ink, cfg):
    """Trả về (rejected: bool, lý do tiếng Việt | None)."""
    r = cfg["reject"]
    if ink < MIN_INK_PX:
        return True, "Ảnh trống hoặc quá ít nét"
    if dist > r["dist_thr"]:
        return True, "Không giống hình nào trong 15 lớp (ngoài phân phối)"
    if prob < r["prob_thr"]:
        return True, "Độ tin cậy thấp, không chắc là hình nào"
    return False, None


def softmax_T(logits, T=1.0):
    z = logits / T; z = z - z.max(1, keepdims=True); e = np.exp(z)
    return e / e.sum(1, keepdims=True)


def fit_temperature(logits, y):
    """Temperature scaling: tìm T > 0 tối thiểu NLL trên dự đoán out-of-fold / validation."""
    from scipy.optimize import minimize_scalar
    nll = lambda lt: -np.log(softmax_T(logits, np.exp(lt))[np.arange(len(y)), y] + 1e-12).mean()
    lo, hi = np.log(0.25), np.log(5.0)  # giới hạn: val quá nhỏ/đúng 100% sẽ đẩy T về 0
    T = float(np.exp(minimize_scalar(nll, bounds=(lo, hi), method="bounded").x))
    if not 0.26 < T < 4.9:
        print(f"  [temperature] T={T:.3f} chạm biên — tập hiệu chỉnh quá nhỏ hoặc đúng 100%, nên tin T với dè dặt")
    return T


def ece(probs, y, bins=10):
    """Expected Calibration Error: chênh lệch trung bình giữa độ tin cậy và accuracy thật."""
    conf, pred = probs.max(1), probs.argmax(1); e = 0.0
    for lo in np.linspace(0, 1, bins + 1)[:-1]:
        m = (conf > lo) & (conf <= lo + 1 / bins)
        if m.any(): e += m.mean() * abs((pred[m] == y[m]).mean() - conf[m].mean())
    return float(e)
