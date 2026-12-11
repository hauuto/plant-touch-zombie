"""Trang web test model: vẽ hình hoặc tải ảnh lên -> top-3 lớp + level.

  python web_app.py --model runs/final_resnet50_lr.joblib --port 18100
Chỉ dùng thư viện chuẩn (http.server) + torch/sklearn đã có.
"""
import argparse, base64, io, json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

import joblib, numpy as np, torch
from PIL import Image
from torchvision import transforms

from common import MEAN, STD, Preprocess
from geom_features import geom_features
from features import build_backbone
from reject import decide, ink_pixels, knn_dist, l2n, softmax_T

ap = argparse.ArgumentParser()
ap.add_argument("--model", default="runs/final_resnet50_lr.joblib")
ap.add_argument("--host", default="127.0.0.1"); ap.add_argument("--port", type=int, default=18100)
a = ap.parse_args()

M = joblib.load(a.model)
dev = torch.device("cuda" if torch.cuda.is_available() else "cpu")
net = build_backbone(M["backbone"], dev)
pp = Preprocess(**{k: v for k, v in (M.get("preprocess") or {}).items() if k in ("enabled", "pad")})
to_t = transforms.Compose([transforms.Resize((M["img_size"], M["img_size"])), transforms.ToTensor(), transforms.Normalize(MEAN, STD)])
VI = {"gach": "Gạch", "I": "I", "tron": "Tròn", "gon_song": "Gợn sóng", "V": "V", "L": "L", "tim": "Tim",
      "tam_giac": "Tam giác", "N": "N", "sam": "Sấm", "M": "M", "vuong": "Vuông", "E": "E", "sao": "Sao", "hexagon": "Hexagon"}


@torch.no_grad()
def predict(img):
    g = pp(img); parts = []
    if net is not None: parts.append(net(to_t(g).unsqueeze(0).to(dev)).flatten(1)[0].cpu().numpy())
    if M["geom"]: parts.append(geom_features(g))
    f = np.concatenate(parts)[None]
    pr = softmax_T(M["clf"].decision_function(f), M.get("temperature", 1.0))[0]
    dist = float(knn_dist(l2n(f), M["train_feats"], M.get("knn", 5))[0]); ink = ink_pixels(g)
    rejected, reason = decide(float(pr.max()), dist, ink, M) if "reject" in M else (False, None)
    order = np.argsort(-pr)[:5]
    buf = io.BytesIO(); g.resize((160, 160)).save(buf, "PNG")
    return {"top": [{"cls": M["classes"][i], "name": VI.get(M["classes"][i], M["classes"][i]),
                     "level": M["class_to_level"][M["classes"][i]], "prob": float(pr[i])} for i in order],
            "rejected": rejected, "reason": reason, "dist": dist, "ink": ink,
            "preview": "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()}


PAGE = (Path(__file__).parent / "web" / "index.html").read_text(encoding="utf-8")
INFO = json.dumps({"backbone": M["backbone"], "geom": M["geom"], "lopo": M.get("lopo_accuracy"), "reject": M.get("reject"),
                   "levels": M["levels"], "names": VI}, ensure_ascii=False)


class H(BaseHTTPRequestHandler):
    def _send(self, code, body, ctype):
        b = body.encode() if isinstance(body, str) else body
        self.send_response(code); self.send_header("Content-Type", ctype); self.send_header("Content-Length", len(b))
        self.end_headers(); self.wfile.write(b)

    def do_GET(self):
        if self.path == "/": self._send(200, PAGE, "text/html; charset=utf-8")
        elif self.path == "/info": self._send(200, INFO, "application/json")
        else: self._send(404, "not found", "text/plain")

    def do_POST(self):
        if self.path != "/predict": return self._send(404, "not found", "text/plain")
        n = int(self.headers.get("Content-Length", 0))
        if n > 10_000_000: return self._send(413, "too large", "text/plain")
        try:
            img = Image.open(io.BytesIO(self.rfile.read(n))); img.load()
            self._send(200, json.dumps(predict(img), ensure_ascii=False), "application/json")
        except Exception as e:
            self._send(400, json.dumps({"error": str(e)}), "application/json")


print(f"Model {a.model} ({M['backbone']}, geom={M['geom']}) trên {dev}. Mở http://{a.host}:{a.port}")
ThreadingHTTPServer((a.host, a.port), H).serve_forever()
