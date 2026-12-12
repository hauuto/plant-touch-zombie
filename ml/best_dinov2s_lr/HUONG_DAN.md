# Checkpoint nhẹ: DINOv2-small (đóng băng) + Logistic Regression

- **Model mặc định hiện tại (19 lớp = 15 ký hiệu + 4 chữ số lệnh làn `2, 3, 4, 5`)**: `final19_dinov2s_lr.joblib` (thứ tự lớp ASCII: `2, 3, 4, 5, E, I, L, M, N, V, gach, gon_song, hexagon, sam, sao, tam_giac, tim, tron, vuong`).
  - Kết quả LOPO 4 người (theo báo cáo của Khôi, chi tiết trong `lopo_summary_19.json`, chưa kiểm chứng độc lập trong repo): **97,7% ± 1,1%**; temperature scaling `T = 0.9815`, `knn = 5`; bật từ chối (`prob_thr = 0.9223`, `dist_thr = 0.1437`): nhận 94,5% ảnh và đúng 100% (chặn 12/12 dự đoán sai, từ chối nhầm 17 ảnh đúng).
- **Model cũ (15 lớp, giữ lại để quay lại khi cần)**: `final_dinov2s_lr.joblib` (LOPO 4 người: 98,8% ± 1,2%, chi tiết `lopo_summary.json`).
- Xuất ONNX cho Unity Sentis (mặc định dùng `final19_dinov2s_lr.joblib`):
  ```powershell
  .\ml\best_dinov2s_lr\prepare_unity_model.ps1
  # Hoặc chỉ định checkpoint khác:
  .\ml\best_dinov2s_lr\prepare_unity_model.ps1 -Model final_dinov2s_lr.joblib
  ```
- Trọng số DINOv2-small (facebook/dinov2-small) tự tải từ Hugging Face lần đầu (~88 MB, cần `transformers`) — không nằm trong file.

## Chạy web
```bash
pip install -r requirements.txt
python web_app.py --model final_dinov2s_lr.joblib --port 18100
```

## Dùng trong code
```python
import joblib, numpy as np, torch
from PIL import Image
from torchvision import transforms
from common import MEAN, STD, Preprocess
from features import build_backbone
from reject import softmax_T, knn_dist, l2n, ink_pixels, decide

M = joblib.load("final_dinov2s_lr.joblib")
net = build_backbone(M["backbone"], "cpu")
pp = Preprocess(**{k: v for k, v in M["preprocess"].items() if k in ("enabled", "pad")})
tf = transforms.Compose([transforms.Resize((224, 224)), transforms.ToTensor(), transforms.Normalize(MEAN, STD)])
g = pp(Image.open("anh.png"))
f = net(tf(g)[None]).numpy()
p = softmax_T(M["clf"].decision_function(f), M["temperature"])[0]
rej, why = decide(p.max(), knn_dist(l2n(f), M["train_feats"], M["knn"])[0], ink_pixels(g), M)
print("Từ chối: " + why if rej else (M["classes"][p.argmax()], M["class_to_level"][M["classes"][p.argmax()]], p.max()))
```
Lưu ý: file .joblib được tạo bằng scikit-learn 1.x / Python 3.13; nên dùng cùng phiên bản scikit-learn khi load.
