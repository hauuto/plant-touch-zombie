"""Tiện ích dùng chung: config, tiền xử lý, augmentation, model, dataset."""
import random
from pathlib import Path

import numpy as np
import torch
import torch.nn as nn
import yaml
from PIL import Image, ImageFilter, ImageOps
from torchvision import datasets, models, transforms
import torchvision.transforms.functional as TF

IMG_EXTS = {".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif", ".tif", ".tiff"}
MEAN, STD = [0.485, 0.456, 0.406], [0.229, 0.224, 0.225]
WHITE = [(1 - m) / s for m, s in zip(MEAN, STD)]  # màu trắng sau Normalize


def load_config(path):
    with open(path, encoding="utf-8") as f:
        cfg = yaml.safe_load(f)
    cfg["class_to_level"] = {c: lv for lv, cs in cfg["levels"].items() for c in cs}
    cfg["classes"] = sorted(cfg["class_to_level"])  # thứ tự giống ImageFolder
    return cfg


def seed_all(seed):
    random.seed(seed); np.random.seed(seed); torch.manual_seed(seed)


def get_device(name="auto"):
    if name == "auto":
        return torch.device("cuda" if torch.cuda.is_available() else "cpu")
    return torch.device(name)


# ---------------- Tiền xử lý ----------------
class Preprocess:
    """Xám -> autocontrast -> nền trắng/nét đen -> cắt sát vùng nét -> đặt giữa ảnh vuông -> RGB."""

    def __init__(self, enabled=True, pad=0.12):
        self.enabled, self.pad = enabled, pad

    def __call__(self, im):
        if im.mode in ("RGBA", "LA", "P"):  # nền trong suốt -> trắng
            im = im.convert("RGBA"); bg = Image.new("RGBA", im.size, (255, 255, 255, 255))
            im = Image.alpha_composite(bg, im)
        if not self.enabled:
            return im.convert("RGB")
        g = ImageOps.autocontrast(im.convert("L"), cutoff=1)
        if np.ptp(np.asarray(g)) == 0:  # ảnh một màu (trống)
            return g.convert("RGB")
        a = np.asarray(g)
        if np.median(a) < 128:  # nền tối -> đảo màu
            g = ImageOps.invert(g); a = 255 - a
        thr = otsu(a)
        ys, xs = np.nonzero(a < thr)
        if len(xs) > 10:
            x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
            g = g.crop((x0, y0, x1 + 1, y1 + 1))
        side = int(max(g.size) * (1 + 2 * self.pad)) + 1
        canvas = Image.new("L", (side, side), 255)
        canvas.paste(g, ((side - g.size[0]) // 2, (side - g.size[1]) // 2))
        return canvas.convert("RGB")


def otsu(a):
    h = np.bincount(a.ravel(), minlength=256).astype(float); p = h / h.sum()
    w = np.cumsum(p); mu = np.cumsum(p * np.arange(256)); mt = mu[-1]
    with np.errstate(divide="ignore", invalid="ignore"):
        s = (mt * w - mu) ** 2 / (w * (1 - w))
    return int(np.nanargmax(s))


class StrokeJitter:
    """Làm dày (MinFilter) hoặc mỏng (MaxFilter) nét đen trên nền trắng."""

    def __init__(self, p=0.5):
        self.p = p

    def __call__(self, im):
        if random.random() >= self.p:
            return im
        k = random.choice([3, 3, 5])
        return im.filter(ImageFilter.MinFilter(k) if random.random() < 0.6 else ImageFilter.MaxFilter(3))


class TTAStack:
    """Sinh nhiều phiên bản ảnh (xoay/thu phóng nhẹ) -> tensor [V,C,H,W]."""
    VIEWS = [(0, 1.0), (-10, 1.0), (10, 1.0), (0, 0.9), (0, 1.1)]

    def __init__(self, size, n):
        self.size, self.views = size, self.VIEWS[:max(1, n)]
        self.post = transforms.Compose([transforms.ToTensor(), transforms.Normalize(MEAN, STD)])

    def __call__(self, im):
        out = []
        for ang, sc in self.views:
            v = TF.affine(im, angle=ang, translate=(0, 0), scale=sc, shear=0, fill=255) if (ang or sc != 1) else im
            out.append(self.post(v.resize((self.size, self.size))))
        return torch.stack(out)


def build_transforms(cfg, train, tta=0):
    s = cfg["img_size"]; pp = cfg.get("preprocess", {}) or {}
    t = [Preprocess(pp.get("enabled", False), pp.get("pad", 0.12))]
    if cfg.get("grayscale"):
        t.append(transforms.Grayscale(3))
    if tta and not train:
        return transforms.Compose(t + [TTAStack(s, tta)])
    a = cfg.get("augment", {}) or {}
    if train:
        t.append(transforms.Resize((s, s)))
        if a.get("stroke"):
            t.append(StrokeJitter(a["stroke"]))
        if a.get("perspective"):
            t.append(transforms.RandomPerspective(a["perspective"], p=0.5, fill=255))
        if a.get("elastic"):
            t.append(transforms.RandomApply([transforms.ElasticTransform(alpha=float(a["elastic"]), sigma=5.0, fill=255)], p=0.3))
        if a.get("rotation") or a.get("translate"):
            tr = a.get("translate", 0) or 0
            t.append(transforms.RandomAffine(a.get("rotation", 0), translate=(tr, tr) if tr else None, fill=255))
        t.append(transforms.RandomResizedCrop(s, scale=tuple(a.get("scale", [0.85, 1.0])), ratio=(0.9, 1.1)))
        if a.get("hflip"):
            t.append(transforms.RandomHorizontalFlip())
        if a.get("color_jitter"):
            j = a["color_jitter"]; t.append(transforms.ColorJitter(j, j, j))
    else:
        t.append(transforms.Resize((s, s)))
    t += [transforms.ToTensor(), transforms.Normalize(MEAN, STD)]
    if train and a.get("erasing"):
        t.append(transforms.RandomErasing(p=a["erasing"], scale=(0.02, 0.12), value=WHITE))
    return transforms.Compose(t)


def load_split(cfg, split, train=False, tta=0):
    d = Path(cfg["data_dir"]) / split
    if not d.is_dir():
        return None
    ds = datasets.ImageFolder(d, transform=build_transforms(cfg, train, tta))
    unknown = set(ds.classes) - set(cfg["classes"])
    if unknown:
        raise SystemExit(f"Thư mục lớp lạ trong {d}: {sorted(unknown)} (sửa config.levels)")
    remap = {i: cfg["classes"].index(c) for i, c in enumerate(ds.classes)}
    ds.samples = [(p, remap[y]) for p, y in ds.samples]
    ds.targets = [y for _, y in ds.samples]
    ds.classes, ds.class_to_idx = cfg["classes"], {c: i for i, c in enumerate(cfg["classes"])}
    return ds


# ---------------- Model ----------------
class SmallCNN(nn.Module):
    def __init__(self, n):
        super().__init__()
        def blk(i, o):
            return nn.Sequential(nn.Conv2d(i, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(True),
                                 nn.Conv2d(o, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(True), nn.MaxPool2d(2))
        self.features = nn.Sequential(blk(3, 32), blk(32, 64), blk(64, 128), blk(128, 256))
        self.head = nn.Sequential(nn.AdaptiveAvgPool2d(1), nn.Flatten(), nn.Dropout(0.3), nn.Linear(256, n))

    def forward(self, x):
        return self.head(self.features(x))


HEAD_PREFIX = {"small_cnn": "head", "resnet18": "fc", "mobilenet_v3_small": "classifier", "efficientnet_b0": "classifier", "vit_b_16": "heads"}


def build_model(name, n, pretrained=False):
    if name == "small_cnn":
        return SmallCNN(n)
    if name == "resnet18":
        m = models.resnet18(weights="DEFAULT" if pretrained else None)
        m.fc = nn.Linear(m.fc.in_features, n)
    elif name == "mobilenet_v3_small":
        m = models.mobilenet_v3_small(weights="DEFAULT" if pretrained else None)
        m.classifier[-1] = nn.Linear(m.classifier[-1].in_features, n)
    elif name == "efficientnet_b0":
        m = models.efficientnet_b0(weights="DEFAULT" if pretrained else None)
        m.classifier[-1] = nn.Linear(m.classifier[-1].in_features, n)
    elif name == "vit_b_16":  # cần img_size: 224
        m = models.vit_b_16(weights="DEFAULT" if pretrained else None)
        m.heads.head = nn.Linear(m.heads.head.in_features, n)
    else:
        raise SystemExit(f"model không hỗ trợ: {name}")
    return m


def param_groups(model, name, lr, mult):
    head, body = [], []
    for k, p in model.named_parameters():
        (head if k.startswith(HEAD_PREFIX[name]) else body).append(p)
    return [{"params": body, "lr": lr * mult}, {"params": head, "lr": lr}]


def load_checkpoint(path, device):
    ck = torch.load(path, map_location=device, weights_only=False)
    cfg = ck["config"]
    m = build_model(cfg["model"], len(cfg["classes"]), pretrained=False)
    m.load_state_dict(ck["state_dict"]); m.to(device).eval()
    m.T = float(ck.get("temperature", 1.0))  # temperature scaling (hiệu chỉnh trên val)
    return m, cfg


@torch.no_grad()
def predict_probs(model, x):
    """x: [B,C,H,W] hoặc [B,V,C,H,W] (TTA) -> xác suất [B,K] (trung bình qua các view)."""
    T = getattr(model, "T", 1.0)
    if x.dim() == 5:
        B, V = x.shape[:2]
        return (model(x.flatten(0, 1)) / T).softmax(1).view(B, V, -1).mean(1)
    return (model(x) / T).softmax(1)
