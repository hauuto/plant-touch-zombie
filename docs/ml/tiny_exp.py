"""Large vs tiny recognizers on the PTZ real dataset (19 classes, 4 people, LOPO).

Experiments (each evaluated leave-one-person-out):
  dino_s_lr   : DINOv2-small frozen (CLS+mean patch) + StandardScaler + LogisticRegression
  dino_b_lr   : DINOv2-base  frozen + LR
  resnet18_ft : ResNet18 ImageNet, fully fine-tuned at 128px
  tiny_scratch: TinyCNN 64x64 gray trained from scratch
  tiny_kd     : TinyCNN distilled from the best large model (soft targets) + hard labels

Outputs (small): results.json, per-fold predictions, tiny_kd.onnx (trained on all 4 people).
"""
import argparse, json, math, os, random, time
from pathlib import Path

import numpy as np
import torch, torch.nn as nn, torch.nn.functional as F
from PIL import Image, ImageFilter, ImageOps
import torchvision.transforms as T
import torchvision.transforms.functional as TF
from torchvision import models
from sklearn.linear_model import LogisticRegression
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler

CLASSES = "2 3 4 5 6 E I L M N V gach gon_song hexagon sam sao tam_giac tim tron vuong".split()  # 20 classes, ImageFolder order
ALIAS = {c.lower().replace("_", "-"): c for c in CLASSES}
PEOPLE = ["dai", "hau", "khoi", "vy"]
MEAN, STD = [0.485, 0.456, 0.406], [0.229, 0.224, 0.225]
DEV = torch.device("cuda")


def seed_all(s):
    random.seed(s); np.random.seed(s); torch.manual_seed(s); torch.cuda.manual_seed_all(s)


# ---------------- preprocessing (same as onnx_predict.preprocess) ----------------
def otsu(a):
    h = np.bincount(a.ravel(), minlength=256).astype(float); p = h / h.sum()
    w = np.cumsum(p); mu = np.cumsum(p * np.arange(256))
    with np.errstate(divide="ignore", invalid="ignore"):
        s = (mu[-1] * w - mu) ** 2 / (w * (1 - w))
    return int(np.nanargmax(s))


def preprocess(im, pad=0.12):
    if im.mode in ("RGBA", "LA", "P"):
        im = im.convert("RGBA"); bg = Image.new("RGBA", im.size, (255, 255, 255, 255)); im = Image.alpha_composite(bg, im)
    g = ImageOps.autocontrast(im.convert("L"), cutoff=1); a = np.asarray(g)
    if np.ptp(a) == 0: return g
    if np.median(a) < 128: g = ImageOps.invert(g); a = 255 - a
    ys, xs = np.nonzero(a < otsu(a))
    if len(xs) > 10: g = g.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    side = int(max(g.size) * (1 + 2 * pad)) + 1
    c = Image.new("L", (side, side), 255); c.paste(g, ((side - g.size[0]) // 2, (side - g.size[1]) // 2))
    return c.resize((224, 224), Image.BILINEAR)


def load_data(root, six_dir=None):
    X, y, grp = [], [], []
    for gi, person in enumerate(PEOPLE):
        for cdir in sorted((root / person).iterdir()):
            if cdir.name.lower() not in ALIAS: continue
            for f in sorted(cdir.iterdir()):
                if f.suffix.lower() not in {".png", ".jpg", ".jpeg", ".webp", ".bmp"}: continue
                X.append(preprocess(Image.open(f))); y.append(CLASSES.index(ALIAS[cdir.name.lower()])); grp.append(gi)
    if six_dir:  # class "6" exists for one writer only: spread its images over the 4 folds so each fold tests a quarter
        files = sorted(f for f in Path(six_dir).iterdir() if f.suffix.lower() in {".png", ".jpg", ".jpeg"})
        for k, f in enumerate(files):
            X.append(preprocess(Image.open(f))); y.append(CLASSES.index("6")); grp.append(k % len(PEOPLE))
    return X, np.array(y), np.array(grp)


# ---------------- augmentation (grayscale PIL 224, white bg) ----------------
def augment(img, rng):
    g = img
    if rng.random() < 0.5:  # stroke thickness
        g = g.filter(ImageFilter.MinFilter(3) if rng.random() < 0.6 else ImageFilter.MaxFilter(3))
    ang = rng.uniform(-15, 15); sc = rng.uniform(0.85, 1.05)
    tx, ty = rng.uniform(-0.05, 0.05) * 224, rng.uniform(-0.05, 0.05) * 224
    shear = rng.uniform(-8, 8)
    g = TF.affine(g, angle=ang, translate=(int(tx), int(ty)), scale=sc, shear=shear, fill=255)
    if rng.random() < 0.3:
        sp = T.RandomPerspective.get_params(224, 224, 0.15)
        g = TF.perspective(g, sp[0], sp[1], fill=255)
    return g


def to_rgb_tensor(gs, size):
    arr = np.stack([np.asarray(g.resize((size, size), Image.BILINEAR), np.float32) / 255 for g in gs])
    x = torch.from_numpy(arr)[:, None].repeat(1, 3, 1, 1)
    m = torch.tensor(MEAN)[None, :, None, None]; s = torch.tensor(STD)[None, :, None, None]
    return (x - m) / s


def to_gray_tensor(gs, size=64):
    arr = np.stack([np.asarray(g.resize((size, size), Image.BILINEAR), np.float32) / 255 for g in gs])
    return torch.from_numpy(1.0 - arr)[:, None]  # ink = 1


# ---------------- large models ----------------
class Dino(nn.Module):
    def __init__(self, name):
        super().__init__()
        from transformers import AutoModel
        self.net = AutoModel.from_pretrained(name).eval()

    @torch.no_grad()
    def forward(self, x):
        h = self.net(pixel_values=x).last_hidden_state
        f = torch.cat([h[:, 0], h[:, 1:].mean(1)], 1)
        return F.normalize(f, dim=1)


@torch.no_grad()
def feats(model, gs, bs=64):
    out = []
    for i in range(0, len(gs), bs):
        x = to_rgb_tensor(gs[i:i + bs], 224).to(DEV)
        with torch.autocast("cuda", dtype=torch.float16):
            out.append(model(x).float().cpu())
    return torch.cat(out).numpy()


def run_dino(name, X, y, grp, aug_bank):
    model = Dino(name).to(DEV)
    F_clean = feats(model, X)
    F_aug = [feats(model, bank) for bank in aug_bank]  # list over copies, each [N,D]
    probs = np.zeros((len(X), len(CLASSES)), np.float32); teachers = {}
    for g in range(len(PEOPLE)):
        tr, te = grp != g, grp == g
        Xtr = np.concatenate([F_clean[tr]] + [fa[tr] for fa in F_aug]); ytr = np.concatenate([y[tr]] * (1 + len(F_aug)))
        clf = make_pipeline(StandardScaler(), LogisticRegression(C=1.0, max_iter=3000))
        clf.fit(Xtr, ytr)
        probs[te] = clf.predict_proba(F_clean[te])
        teachers[g] = clf
    del model; torch.cuda.empty_cache()
    return probs, teachers, F_aug


class TrainSet(torch.utils.data.Dataset):
    def __init__(self, imgs, labels, size, gray, seed, soft=None):
        self.imgs, self.labels, self.size, self.gray, self.soft = imgs, labels, size, gray, soft
        self.rng = random.Random(seed)

    def __len__(self): return len(self.imgs)

    def __getitem__(self, i):
        g = augment(self.imgs[i], self.rng) if self.rng.random() < 0.9 else self.imgs[i]
        x = to_gray_tensor([g], self.size)[0] if self.gray else to_rgb_tensor([g], self.size)[0]
        s = torch.from_numpy(self.soft[i]) if self.soft is not None else torch.zeros(len(CLASSES))
        return x, self.labels[i], s


def train_net(net, imgs, labels, size, gray, epochs, lr, bs=64, soft=None, alpha=0.0, Tkd=4.0, seed=0):
    net = net.to(DEV)
    ds = TrainSet(imgs, labels, size, gray, seed, soft)
    dl = torch.utils.data.DataLoader(ds, batch_size=bs, shuffle=True, num_workers=8, drop_last=True, persistent_workers=True)
    opt = torch.optim.AdamW(net.parameters(), lr=lr, weight_decay=1e-4)
    steps = epochs * len(dl); sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=lr, total_steps=steps, pct_start=0.15)
    net.train()
    for ep in range(epochs):
        for x, yb, sb in dl:
            x, yb, sb = x.to(DEV), yb.to(DEV), sb.to(DEV)
            logits = net(x)
            loss = F.cross_entropy(logits, yb, label_smoothing=0.05)
            if soft is not None and alpha > 0:
                kd = F.kl_div(F.log_softmax(logits / Tkd, 1), sb, reduction="batchmean") * Tkd * Tkd
                loss = (1 - alpha) * loss + alpha * kd
            opt.zero_grad(); loss.backward(); opt.step(); sched.step()
    net.eval()
    return net


@torch.no_grad()
def predict(net, imgs, size, gray):
    x = (to_gray_tensor(imgs, size) if gray else to_rgb_tensor(imgs, size)).to(DEV)
    return torch.cat([F.softmax(net(x[i:i + 128]), 1) for i in range(0, len(x), 128)]).cpu().numpy()


def resnet18():
    m = models.resnet18(weights="DEFAULT"); m.fc = nn.Linear(512, len(CLASSES)); return m


class TinyCNN(nn.Module):
    """~95k params, 64x64 gray. Depthwise-separable blocks, GAP head."""
    def __init__(self, n=len(CLASSES), w=(24, 48, 96, 160)):
        super().__init__()
        def block(cin, cout):
            return nn.Sequential(
                nn.Conv2d(cin, cin, 3, padding=1, groups=cin, bias=False), nn.BatchNorm2d(cin), nn.ReLU(inplace=True),
                nn.Conv2d(cin, cout, 1, bias=False), nn.BatchNorm2d(cout), nn.ReLU(inplace=True),
                nn.Conv2d(cout, cout, 3, padding=1, groups=cout, bias=False), nn.BatchNorm2d(cout), nn.ReLU(inplace=True),
                nn.Conv2d(cout, cout, 1, bias=False), nn.BatchNorm2d(cout), nn.ReLU(inplace=True),
                nn.MaxPool2d(2))
        self.stem = nn.Sequential(nn.Conv2d(1, w[0], 3, padding=1, bias=False), nn.BatchNorm2d(w[0]), nn.ReLU(inplace=True))
        self.body = nn.Sequential(block(w[0], w[1]), block(w[1], w[2]), block(w[2], w[3]), block(w[3], w[3]))
        self.head = nn.Sequential(nn.AdaptiveAvgPool2d(1), nn.Flatten(), nn.Dropout(0.2), nn.Linear(w[3], n))

    def forward(self, x): return self.head(self.body(self.stem(x)))


def lopo_net(make, X, y, grp, size, gray, epochs, lr, soft_fn=None, alpha=0.0, tag=""):
    probs = np.zeros((len(X), len(CLASSES)), np.float32)
    for g in range(len(PEOPLE)):
        seed_all(100 + g)
        tr = np.where(grp != g)[0]; te = np.where(grp == g)[0]
        imgs = [X[i] for i in tr]; labels = y[tr]
        soft = soft_fn(g, tr) if soft_fn else None
        t0 = time.time()
        net = train_net(make(), imgs, labels, size, gray, epochs, lr, soft=soft, alpha=alpha, seed=g)
        probs[te] = predict(net, [X[i] for i in te], size, gray)
        print(f"  [{tag}] fold {PEOPLE[g]}: acc={(probs[te].argmax(1) == y[te]).mean():.3f} ({time.time()-t0:.0f}s)", flush=True)
        del net; torch.cuda.empty_cache()
    return probs


# ---------------- metrics ----------------
def metrics(probs, y, grp, rng_seed=0):
    pred = probs.argmax(1)
    per_fold = [float((pred[grp == g] == y[grp == g]).mean()) for g in range(len(PEOPLE))]
    per_class = {c: float((pred[y == k] == k).mean()) for k, c in enumerate(CLASSES)}
    conf = np.zeros((len(CLASSES), len(CLASSES)), int)
    for t, p in zip(y, pred): conf[t, p] += 1
    rng = np.random.default_rng(rng_seed); masked = {}
    for k in (3, 5):  # true symbol + (k-1) random others on screen
        hits = 0; n = 0
        for _ in range(20):
            for i in range(len(y)):
                cand = [y[i]] + list(rng.choice([c for c in range(len(CLASSES)) if c != y[i]], k - 1, replace=False))
                hits += int(cand[int(np.argmax(probs[i, cand]))] == y[i]); n += 1
        masked[f"onscreen_{k}"] = hits / n
    wv, nn_ = CLASSES.index("gon_song"), CLASSES.index("N")
    pairs = {"gon_song->N": int(conf[wv, nn_]), "N->gon_song": int(conf[nn_, wv])}
    top_conf = sorted(((int(conf[a, b]), f"{CLASSES[a]}->{CLASSES[b]}") for a in range(len(CLASSES)) for b in range(len(CLASSES)) if a != b and conf[a, b]), reverse=True)[:8]
    return {"acc_mean": float(np.mean(per_fold)), "acc_std": float(np.std(per_fold)), "per_fold": dict(zip(PEOPLE, per_fold)),
            "per_class": per_class, "masked": masked, "wave_N": pairs, "top_confusions": top_conf}


def cpu_latency(net, size, gray, reps=200):
    torch.set_num_threads(1); net = net.cpu().eval()
    x = torch.randn(1, 1 if gray else 3, size, size)
    with torch.no_grad():
        for _ in range(20): net(x)
        t = time.perf_counter()
        for _ in range(reps): net(x)
    torch.set_num_threads(os.cpu_count()); return (time.perf_counter() - t) / reps * 1000


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default=str(Path.home() / "ptz-mnist/real"))
    ap.add_argument("--out", default="/dev/shm/ptz-tiny-out")
    ap.add_argument("--aug_copies", type=int, default=5)
    ap.add_argument("--quick", action="store_true")
    ap.add_argument("--six_dir", default=str(Path.home() / "ptz-mnist/cx19-data/hau/6"))
    ap.add_argument("--skip_dino", action="store_true")
    a = ap.parse_args()
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
    seed_all(0)
    X, y, grp = load_data(Path(a.data), a.six_dir)
    print(f"data: {len(X)} images, {len(CLASSES)} classes, per person {np.bincount(grp)}", flush=True)
    rng = random.Random(7)
    aug_bank = [[augment(x, rng) for x in X] for _ in range(a.aug_copies)]
    E = 3 if a.quick else 1
    R = {}; P = {}

    def record(name, probs, extra=None):
        m = metrics(probs, y, grp); m.update(extra or {}); R[name] = m; P[name] = probs
        print(f"== {name}: LOPO {m['acc_mean']*100:.1f}% ± {m['acc_std']*100:.1f} | on-screen 3: {m['masked']['onscreen_3']*100:.1f}% "
              f"| wave<->N {m['wave_N']}", flush=True)
        json.dump(R, open(out / "results.json", "w"), indent=2, ensure_ascii=False)
        np.save(out / f"probs_{name}.npy", probs)

    # 1) large models
    teachers = {}
    for name, hf in ([] if a.skip_dino else [("dino_s_lr", "facebook/dinov2-small"), ("dino_b_lr", "facebook/dinov2-base")]):
        t0 = time.time(); probs, tch, faug = run_dino(hf, X, y, grp, aug_bank)
        teachers[name] = (hf, tch); record(name, probs, {"train_s": time.time() - t0, "params_M": 22.1 if "small" in hf else 86.6})
    t0 = time.time()
    probs = lopo_net(resnet18, X, y, grp, 128, False, max(1, 30 // E), 1e-3, tag="resnet18")
    record("resnet18_ft", probs, {"train_s": time.time() - t0, "params_M": 11.2})

    best_large = max([k for k in ["dino_s_lr", "dino_b_lr", "resnet18_ft"] if k in R], key=lambda k: R[k]["acc_mean"])
    print("best large:", best_large, flush=True)

    # 2) tiny CNN scratch
    n_params = sum(p.numel() for p in TinyCNN().parameters())
    lat = cpu_latency(TinyCNN(), 64, True)
    t0 = time.time()
    probs = lopo_net(TinyCNN, X, y, grp, 64, True, max(1, 150 // E), 3e-3, tag="tiny_scratch")
    record("tiny_scratch", probs, {"train_s": time.time() - t0, "params": n_params, "cpu_ms_1thread": lat})

    # 3) tiny CNN distilled from best large. Teacher soft targets come from the teacher trained WITHOUT the
    #    held-out person (fold teacher), evaluated on clean train images (temperature-softened).
    Tkd = 4.0
    if best_large.startswith("dino"):
        hf, tch = teachers[best_large]
        model = Dino(hf).to(DEV); F_clean = feats(model, X); del model; torch.cuda.empty_cache()
        def soft_fn(g, tr):
            clf = tch[g]; logp = np.log(np.clip(clf.predict_proba(F_clean[tr]), 1e-8, 1))
            z = logp / Tkd; z = z - z.max(1, keepdims=True); e = np.exp(z); return (e / e.sum(1, keepdims=True)).astype(np.float32)
    else:
        fold_t = {}
        def soft_fn(g, tr):
            if g not in fold_t:
                seed_all(100 + g)
                fold_t[g] = train_net(resnet18(), [X[i] for i in tr], y[tr], 128, False, max(1, 30 // E), 1e-3, seed=g)
            x = to_rgb_tensor([X[i] for i in tr], 128).to(DEV)
            with torch.no_grad(): logits = torch.cat([fold_t[g](x[i:i + 128]) for i in range(0, len(x), 128)])
            return F.softmax(logits / Tkd, 1).cpu().numpy().astype(np.float32)
    t0 = time.time()
    probs = lopo_net(TinyCNN, X, y, grp, 64, True, max(1, 150 // E), 3e-3, soft_fn=soft_fn, alpha=0.7, tag="tiny_kd")
    record("tiny_kd", probs, {"train_s": time.time() - t0, "params": n_params, "cpu_ms_1thread": lat, "teacher": best_large})

    # 4) two-tier simulation: tiny_kd fires when confident, else fall back to best large
    tiny, big = P["tiny_kd"], P[best_large]
    for thr in (0.6, 0.7, 0.8, 0.9):
        conf = tiny.max(1); use_tiny = conf >= thr
        comb = np.where(use_tiny[:, None], tiny, big)
        m = metrics(comb, y, grp); R[f"two_tier@{thr}"] = {"acc_mean": m["acc_mean"], "acc_std": m["acc_std"],
            "tiny_share": float(use_tiny.mean()), "tiny_acc_when_used": float((tiny.argmax(1)[use_tiny] == y[use_tiny]).mean()),
            "masked": m["masked"]}
        print(f"== two_tier@{thr}: {m['acc_mean']*100:.1f}% , tiny handles {use_tiny.mean()*100:.0f}%", flush=True)
    json.dump(R, open(out / "results.json", "w"), indent=2, ensure_ascii=False)

    # 5) final tiny_kd on all people -> ONNX (for Unity)
    if best_large.startswith("dino"):
        hf, _ = teachers[best_large]
        Xa = np.concatenate([F_clean] + [feats(Dino(hf).to(DEV), b) for b in aug_bank[:1]])
        clf = make_pipeline(StandardScaler(), LogisticRegression(C=1.0, max_iter=3000)).fit(Xa, np.concatenate([y, y]))
        logp = np.log(np.clip(clf.predict_proba(F_clean), 1e-8, 1)); z = logp / Tkd; z -= z.max(1, keepdims=True); soft = (np.exp(z) / np.exp(z).sum(1, keepdims=True)).astype(np.float32)
    else:
        tnet = train_net(resnet18(), X, y, 128, False, max(1, 30 // E), 1e-3)
        with torch.no_grad(): soft = F.softmax(torch.cat([tnet(to_rgb_tensor(X[i:i+128], 128).to(DEV)) for i in range(0, len(X), 128)]) / Tkd, 1).cpu().numpy()
    seed_all(1)
    final = train_net(TinyCNN(), X, y, 64, True, max(1, 150 // E), 3e-3, soft=soft, alpha=0.7).cpu().eval()
    torch.onnx.export(final, torch.zeros(1, 1, 64, 64), str(out / "tiny_kd.onnx"), input_names=["image"], output_names=["logits"], opset_version=17, dynamo=False)
    json.dump({"classes": CLASSES, "input": "[1,1,64,64] float, ink=1 background=0 (1 - gray/255), same crop+pad 0.12 preprocessing",
               "output": "logits[1,19] (softmax for probs)", "teacher": best_large}, open(out / "tiny_kd.meta.json", "w"), indent=2)
    print("done", flush=True)


if __name__ == "__main__":
    main()
