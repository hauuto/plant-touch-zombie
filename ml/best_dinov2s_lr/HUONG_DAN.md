# Checkpoint nhẹ: DINOv2-small (đóng băng) + Logistic Regression

- LOPO 4 người: **98,8% ± 1,2%**; temperature scaling T≈0,93; khi bật từ chối: nhận 95,7% ảnh, đúng 99,75%; có ngưỡng từ chối (chi tiết: `lopo_summary.json`).
- `final_dinov2s_lr.joblib` chứa: Logistic Regression (+StandardScaler), temperature, ngưỡng từ chối, đặc trưng train (cho kNN/OOD), danh sách lớp + level.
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
