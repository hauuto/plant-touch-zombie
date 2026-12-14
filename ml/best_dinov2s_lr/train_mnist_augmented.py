"""Train and evaluate the CX-16 twenty-class recognition candidate."""
import argparse
from collections import Counter
import hashlib
from importlib.metadata import version
import json
import math
from pathlib import Path
import random
import subprocess
import sys
import time

import cv2
import joblib
import numpy as np
from PIL import Image
import torch
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import confusion_matrix
from sklearn.model_selection import LeaveOneGroupOut, StratifiedKFold
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler
from torchvision.datasets import MNIST

from common import IMG_EXTS, MEAN, STD, build_transforms, load_config, seed_all
from features import build_backbone
from reject import MIN_INK_PX, ece, fit_temperature, ink_pixels, knn_dist, l2n, softmax_T

HERE = Path(__file__).resolve().parent
REVISION = "ed25f3a31f01632728cabb09d1542f84ab7b0056"
CLASSES = "2 3 4 5 E I L M N V gach gon_song hexagon sam sao tam_giac tim tron vuong".split()
PHONE_LEGACY = ("6", "1_flag", "2", "3", "4", "5", "I", "gach")
PHONE_CIRCLE = ("tron", "tron_open", "9", "hexagon", "sao", "tim", "sam", "tam_giac", "vuong")
PHONE_MAP = {"1_flag": "I", "tron_open": "tron"}
ALIASES = {label.lower().replace("_", "-"): label for label in CLASSES}
ALIASES.update({label.lower(): label for label in CLASSES})


def read_image(path):
    with Image.open(path) as image:
        if image.mode in ("RGBA", "LA", "P"):
            foreground = image.convert("RGBA")
            return Image.alpha_composite(Image.new("RGBA", image.size, "white"), foreground).convert("RGB")
        return image.convert("RGB")


def discover(root, layout):
    rows = []
    detected = Counter()
    for path in sorted(root.rglob("*")):
        if path.suffix.lower() not in IMG_EXTS or not path.is_file():
            continue
        parts = path.relative_to(root).parts
        label, group = None, None
        if len(parts) == 3:
            if layout in ("auto", "person_class") and parts[1].lower() in ALIASES:
                label, group = ALIASES[parts[1].lower()], parts[0]
                detected["person_class"] += 1
            elif layout in ("auto", "class_person") and parts[0].lower() in ALIASES:
                label, group = ALIASES[parts[0].lower()], parts[1]
                detected["class_person"] += 1
        elif len(parts) == 2 and layout == "auto":
            label = ALIASES.get(parts[0].lower())
            prefix, separator, _ = path.stem.replace("-", "_").partition("_")
            group = prefix if separator and prefix.isalpha() else None
            if label:
                detected["class_file"] += 1
        if label:
            rows.append((path, label, group))
    if set(label for _, label, _ in rows) != set(CLASSES):
        raise ValueError(f"Thiếu lớp thật tại {root}: {set(CLASSES) - {label for _, label, _ in rows}}")
    counts = {str(group): dict(Counter(label for _, label, person in rows if person == group))
              for group in sorted({person for _, _, person in rows}, key=str)}
    print("Dữ liệu thật:", root, dict(detected), counts, flush=True)
    return rows, dict(detected), counts


def width(mask):
    contours, _ = cv2.findContours(mask, cv2.RETR_LIST, cv2.CHAIN_APPROX_SIMPLE)
    perimeter = sum(cv2.arcLength(contour, True) for contour in contours)
    return 2 * mask.sum() / max(perimeter, 1)


def ink_mask(image):
    grey = np.asarray(image.convert("L").resize((224, 224)))
    return (grey < 128).astype(np.uint8)


def audit_lines(images, labels, out):
    result = {}
    for label in ("I", "gach"):
        samples = [image for image, name in zip(images, labels) if name == label][:8]
        grid = Image.new("RGB", (896, 448), "white")
        angles = []
        for index, image in enumerate(samples):
            grid.paste(image.resize((224, 224)), (224 * (index % 4), 224 * (index // 4)))
            y, x = np.where(ink_mask(image))
            if len(x) > 1:
                _, vectors = np.linalg.eigh(np.cov(np.stack([x, y])))
                vx, vy = np.abs(vectors[:, -1])
                angles.append(round(float(np.degrees(np.arctan2(vy, vx))), 2))
        grid.save(out / f"audit_{label}.png")
        result[label] = angles
    return result


def flagged(image):
    ys, xs = np.where(np.asarray(image) >= 96)
    if not len(xs):
        return False
    position = (ys - ys.min()) / max(np.ptp(ys), 1)
    top = xs[(position > .08) & (position < .30)]
    middle = xs[(position > .35) & (position < .65)]
    return bool(len(top) and len(middle) and np.median(middle) - np.percentile(top, 15) >= 2)


def adapt(image, target, rng=None, mnist_bbox=None):
    if mnist_bbox is not None:
        grey = np.asarray(image)
        x, y, w, h = cv2.boundingRect((grey >= 96).astype(np.uint8))
        scale = mnist_bbox / max(w, h)
        new_w, new_h = max(1, round(w * scale)), max(1, round(h * scale))
        digit = cv2.resize(grey[y:y + h, x:x + w], (new_w, new_h), interpolation=cv2.INTER_CUBIC)
        mask = np.zeros((224, 224), np.uint8)
        left, top = (224 - new_w) // 2, (224 - new_h) // 2
        mask[top:top + new_h, left:left + new_w] = digit >= 96
    else:
        mask = ink_mask(image)
    if rng is not None:
        target = float(np.clip(target + rng.uniform(-2, 2), 4, 8))
    for _ in range(12):
        current = width(mask)
        if abs(current - target) <= 1:
            break
        kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
        adjusted = cv2.erode(mask, kernel) if current > target else cv2.dilate(mask, kernel)
        if not adjusted.any() or abs(width(adjusted) - target) >= abs(current - target):
            break
        mask = adjusted
    grey = cv2.GaussianBlur((1 - mask) * 255, (3, 3), .65)
    if rng is not None:
        matrix = cv2.getRotationMatrix2D((112, 112), rng.uniform(-15, 15), 1)
        shear = rng.uniform(-.12, .12)
        matrix[0, 1] += shear
        matrix[0, 2] += rng.uniform(-8, 8) - 112 * shear
        matrix[1, 2] += rng.uniform(-8, 8)
        grey = cv2.warpAffine(grey, matrix, (224, 224), borderValue=255)
    return Image.fromarray(grey).convert("RGB")


def probes(fixtures):
    mapping = dict(zip(("two", "three", "four", "five", "I", "dash"), ("2", "3", "4", "5", "I", "gach")))
    cases = []
    for case in json.loads(fixtures.read_text(encoding="utf-8"))["cases"]:
        label = mapping.get(case["expectedId"])
        if label:
            strokes = [[(p["x"], p["y"]) for p in s["points"]] for s in case["strokes"]]
            cases.append((case["name"], label, strokes))
    cases += [
        ("six_loop", "6", [[(.73,.16),(.52,.23),(.36,.4),(.27,.63),(.3,.78),(.43,.85),(.62,.84),
                          (.73,.73),(.7,.59),(.58,.52),(.42,.53),(.28,.65)]]),
        ("six_open", "6", [[(.67,.12),(.46,.29),(.31,.54),(.29,.72),(.42,.84),(.63,.81),
                          (.73,.66),(.65,.53),(.49,.5),(.32,.58)]]),
        ("flagged_one", "I", [[(.34,.37),(.53,.18),(.53,.83)]]),
    ]
    rows = []
    for name, label, strokes in cases:
        paths = [np.rint(np.asarray(s) * 223).astype(np.int32) for s in strokes]
        long_side = np.ptp(np.concatenate(paths), axis=0).max()
        for thickness in sorted({3, 9, *(round(long_side * fraction) for fraction in (.04, .06, .09))}):
            canvas = np.full((224, 224), 255, np.uint8)
            cv2.polylines(canvas, paths, False, 0, thickness, cv2.LINE_AA)
            rows.append((name, label, thickness, Image.fromarray(canvas).convert("RGB")))
    return rows


def encode(images, transform, backbone, device, batch_size):
    rows = []
    with torch.inference_mode():
        for start in range(0, len(images), batch_size):
            batch = torch.stack([transform(image) for image in images[start:start + batch_size]])
            if backbone is None:
                feature = torch.nn.functional.adaptive_avg_pool2d(batch[:, :1], (8, 8)).flatten(1)
            else:
                feature = backbone(batch.to(device)).cpu()
            rows.append(feature.numpy())
    return np.concatenate(rows)


def calibrate(logits, truth, labels, distances, ink):
    target = np.searchsorted(labels, truth)
    temperature = fit_temperature(logits, target)
    calibrated = softmax_T(logits, temperature)
    prob = calibrated.max(1).astype(np.float32)
    distances = distances.astype(np.float32)
    good = np.asarray(labels)[logits.argmax(1)] == truth
    enough = ink >= MIN_INK_PX
    best = None
    max_p = np.nextafter(prob.max(), np.float32(np.inf))
    for p in np.unique(np.r_[np.float32(0), prob, max_p]):
        eligible = enough & (prob >= p)
        bad = distances[eligible & ~good]
        d = float(np.nextafter(bad.min(), np.float32(-np.inf))) if len(bad) else float(distances.max())
        accepted = eligible & (distances <= d)
        score = (int(accepted.sum()), -float(p), d)
        if best is None or score > best[0]:
            best = (score, accepted)
    (count, negative_probability, distance), accepted = best
    accepted_accuracy = float(good[accepted].mean()) if count else None
    return dict(temperature=temperature, prob_thr=-negative_probability, dist_thr=distance,
                min_ink_pixels=MIN_INK_PX, coverage=count / len(truth),
                accepted_errors=int((accepted & ~good).sum()),
                accepted_accuracy=accepted_accuracy, acc_accepted=accepted_accuracy,
                acc_all=float(good.mean()), wrong_total=int((~good).sum()),
                wrong_rejected=int((~accepted & ~good).sum()), correct_rejected=int((~accepted & good).sum()),
                ece_before=float(ece(softmax_T(logits), target)), ece_after=float(ece(calibrated, target)))


def phone_report(clf, reference, reject, phone_test, model_classes=None):
    x, y, ink, original_labels = phone_test
    class_order = np.asarray(clf.classes_ if model_classes is None else model_classes, dtype=str)
    labels = sorted(set(class_order) | set(y))
    probabilities = softmax_T(clf.decision_function(x), reject["temperature"])
    pred = class_order[probabilities.argmax(1)]
    distance = knn_dist(l2n(x), l2n(reference), 5)
    accepted = ((ink >= MIN_INK_PX) & (distance <= reject["dist_thr"]) &
                (probabilities.max(1) >= reject["prob_thr"]))
    accepted_pred = np.where(accepted, pred, "rejected")
    return dict(labels=labels, matrix=confusion_matrix(y, pred, labels=labels).tolist(),
                accepted_labels=[*labels, "rejected"],
                accepted_matrix=confusion_matrix(y, accepted_pred, labels=[*labels, "rejected"]).tolist(),
                coverage=float(accepted.mean()),
                recall={str(c): float((pred[original_labels == c] == y[original_labels == c]).mean())
                        for c in sorted(set(original_labels))},
                recall_with_reject={
                    str(c): float((accepted_pred[original_labels == c] == y[original_labels == c]).mean())
                    for c in sorted(set(original_labels))},
                by_source={str(c): dict(Counter(pred[original_labels == c])) for c in set(original_labels)},
                accepted_by_source={str(c): dict(Counter(accepted_pred[original_labels == c]))
                                    for c in set(original_labels)})


def evaluate(real, y, ink, folds, extra, extra_y, extra_weights, probe_features, probe_rows,
             tests, normalize_reference, true_six=None, phone=None, include_phone_flag=False, phone_cv_seed=None):
    labels = sorted(set(y) | set(extra_y))
    views = real.shape[1]
    dist = np.empty(len(y), dtype=np.float64)
    logits = np.empty((len(y), len(labels)))
    auxiliary = None
    def train(train_x, train_y, train_weight):
        x = np.concatenate([train_x, extra])
        target = np.concatenate([train_y, extra_y])
        weights = np.r_[train_weight, extra_weights]
        clf = make_pipeline(StandardScaler(), LogisticRegression(max_iter=5000))
        clf.fit(x, target, logisticregression__sample_weight=weights)
        return clf, x
    for train_idx, test_idx in folds:
        train_x = real[train_idx].reshape(-1, real.shape[2])
        train_y = np.repeat(y[train_idx], views)
        if true_six is not None:
            six_features, six_people, people = true_six
            in_training = np.isin(six_people, people[train_idx]) & ~np.isin(six_people, people[test_idx])
            valid_six = six_features[in_training]
            train_x = np.concatenate([train_x, valid_six])
            train_y = np.r_[train_y, np.repeat("6", len(valid_six))]
        if phone is not None:
            if "hau" not in set(phone["groups"][test_idx]):
                train_x, train_y = append_phone(train_x, train_y, phone, include_phone_flag)
        clf, ref = train(train_x, train_y, np.ones(len(train_x)))
        if phone is not None and "hau" in set(phone["groups"][test_idx]):
            auxiliary = (clf, ref)
        test_x = real[test_idx, 0]
        logits[test_idx] = clf.decision_function(test_x)
        dist[test_idx] = knn_dist(l2n(test_x), l2n(ref), 5)
    reject = calibrate(logits, y, labels, dist, ink)
    pred = np.asarray(labels)[logits.argmax(1)]
    matrix = confusion_matrix(y, pred, labels=labels)
    full_real = real.reshape(-1, real.shape[2])
    full_labels = np.repeat(y, views)
    if true_six is not None:
        six_features = true_six[0]
        full_real = np.concatenate([full_real, six_features])
        full_labels = np.r_[full_labels, np.repeat("6", len(six_features))]
    if phone is not None:
        full_real, full_labels = append_phone(full_real, full_labels, phone, include_phone_flag)
    clf, ref = train(full_real, full_labels, np.ones(len(full_real)))
    probe_result = [dict(case=name, expected=label, width_px=px, predicted=str(p))
                    for (name, label, px, _), p in zip(probe_rows, clf.predict(probe_features))]
    holdout = {}
    for source, (features, truth) in tests.items():
        result = clf.predict(features)
        holdout[source] = dict(n=len(truth), accuracy=float(np.mean(result == truth)),
                               predictions=dict(Counter(result)))
    result = dict(accuracy=float(np.mean(y == pred)), classes=labels, matrix=matrix.tolist(), reject=reject,
                  recall={label: float(matrix[i, i] / matrix[i].sum()) for i, label in enumerate(labels)
                          if matrix[i].sum()}, probes=probe_result, holdout=holdout,
                  digits_correct=sum(r["expected"] in "23456" and r["predicted"] == r["expected"]
                                     for r in probe_result), real_predicted_six=int((pred == "6").sum()))
    if phone is not None:
        result["phone_holdout"] = phone_report(clf, ref, reject, phone["test"])
        result["phone_aux_lopo"] = phone_report(*auxiliary, reject, phone["test"])
        result["external"] = {person: phone_report(clf, ref, reject, test)
                              for person, test in phone["external"].items()}
        if phone_cv_seed is not None:
            result["phone_training_cv"] = phone_training_cv(real, y, phone, train, phone_cv_seed)
    return result, clf, l2n(ref) if normalize_reference else ref


def append_phone(x, y, phone, include_flag):
    use = (phone["source"] != "1_flag") | include_flag
    views = phone["train"][use]
    source = phone["source"][use]
    labels = np.asarray([PHONE_MAP.get(label, label) for label in source])
    if phone["circle_repeat"] > 1:
        repeat = np.where(labels == "tron", phone["circle_repeat"], 1)
        views, labels = np.repeat(views, repeat, axis=0), np.repeat(labels, repeat)
    return np.concatenate([x, views.reshape(-1, x.shape[1])]), np.r_[y, np.repeat(labels, views.shape[1])]


def phone_training_cv(real, y, phone, fit, seed):
    """Cross-validate the 80% development partition without using any primary holdout samples."""
    views = phone["train"]
    source = phone["source"]
    counts = Counter(source)
    eligible = np.flatnonzero([label != "1_flag" and counts[label] >= 5 for label in source])
    if not len(eligible):
        return {"reason": "Cần ít nhất 5 mẫu trong phần huấn luyện của một lớp"}
    sparse = np.flatnonzero([label != "1_flag" and counts[label] < 5 for label in source])
    old = real.reshape(-1, real.shape[2])
    old_y = np.repeat(y, real.shape[1])
    predicted = np.empty(len(eligible), dtype=np.result_type(y.dtype, source.dtype))
    folds = StratifiedKFold(5, shuffle=True, random_state=seed)
    for train_idx, test_idx in folds.split(views[eligible], source[eligible]):
        idx = np.r_[eligible[train_idx], sparse]
        x = np.concatenate([old, views[idx].reshape(-1, old.shape[1])])
        mapped = [PHONE_MAP.get(label, label) for label in source[idx]]
        labels = np.r_[old_y, np.repeat(mapped, views.shape[1])]
        clf, _ = fit(x, labels, np.ones(len(x)))
        predicted[test_idx] = clf.predict(views[eligible[test_idx], 0])
    truth = np.asarray([PHONE_MAP.get(label, label) for label in source[eligible]])
    return {"n": len(truth), "recall": {str(c): float((predicted[truth == c] == c).mean())
                                         for c in sorted(set(truth))}}


def phone_paths(root, label):
    return [p for p in sorted((root / label).glob("*.png"))
            if p.stem.isdecimal() and (root / "strokes" / label / (p.stem + ".json")).is_file()]


def phone_data(args, cfg, groups, encode_images):
    if set(groups) != {"hau", "dai", "khoi", "vy"}:
        raise ValueError("--self-data cần đúng bốn ID người vẽ cho LOPO")
    rng = np.random.default_rng(args.seed)
    train, test, train_y, test_y, counts = [], [], [], [], {}
    for label in PHONE_LEGACY + (PHONE_CIRCLE if args.circle else ()):
        paths = phone_paths(args.self_data, label)
        if len(paths) < 2:
            if label == "6":
                raise ValueError("Cần ít nhất hai mẫu số 6 hoàn chỉnh để chia tập kiểm")
            counts[label] = dict(train=0, test=0, skipped=len(paths))
            continue
        split = math.ceil(len(paths) * .2)
        shuffled = rng.permutation(len(paths))
        test.extend(read_image(paths[i]) for i in shuffled[:split])
        test_y.extend([label] * split)
        if label != "9":
            train.extend(read_image(paths[i]) for i in shuffled[split:])
            train_y.extend([label] * (len(paths) - split))
        counts[label] = dict(train=0 if label == "9" else len(paths) - split, test=split,
                             skipped=len(paths) - split if label == "9" else 0)
    phone_cfg = {**cfg, "preprocess": {"enabled": False}}
    inference = build_transforms(phone_cfg, False)
    augment = build_transforms(phone_cfg, True)
    features = [encode_images(train, inference)]
    for _ in range(args.aug_copies):
        features.append(encode_images(train, augment))
    def test_set(images, labels):
        return (encode_images(images, inference), np.asarray([PHONE_MAP.get(c, c) for c in labels]),
                np.asarray([ink_pixels(image) for image in images]), np.asarray(labels))
    external = {}
    for root in args.external_data:
        if root.resolve() == args.self_data.resolve() or root.name in external:
            raise ValueError(f"Thư mục tập kiểm ngoài trùng: {root}")
        external_paths = [(label, path) for label in ("tron", "tron_open", "6", "9")
                          for path in phone_paths(root, label)]
        if external_paths:
            external[root.name] = test_set([read_image(path) for _, path in external_paths],
                                           [label for label, _ in external_paths])
    return dict(groups=groups, source=np.asarray(train_y), train=np.stack(features, axis=1),
                counts=counts, images=test, transform=inference,
                test=test_set(test, test_y), external=external, circle_repeat=args.circle_repeat)


def phone_gate(result, baseline):
    def correct(run, label):
        idx = run["classes"].index(label)
        return run["matrix"][idx][idx]
    return {
        "a. LOPO -0,5 điểm": result["accuracy"] >= baseline["accuracy"] - .005,
        "b. Mỗi lớp mất tối đa một ảnh đúng": all(correct(result, c) >= correct(baseline, c) - 1 for c in CLASSES),
        "c. Recall 6 trên nét ngón tay ≥80%": result["phone_holdout"]["recall"]["6"] >= .8,
        "d. Tối đa hai ảnh thật bị đoán thành 6": result["real_predicted_six"] <= 2,
        "e. Không có ca LOPO sai được chấp nhận": result["reject"]["accepted_errors"] == 0,
        "f. Hiệu chuẩn lại nhiệt độ và ngưỡng": all(math.isfinite(result["reject"][key])
                                                   for key in ("temperature", "prob_thr", "dist_thr")),
    }


def circle_gate(result, baseline):
    common = list(phone_gate(result, baseline).values())
    phone = result["phone_holdout"]

    def circle_counts(table, labels):
        rows = [table["by_source"].get(label, {}) for label in labels]
        return sum(row.get("6", 0) for row in rows), sum(sum(row.values()) for row in rows)

    normal_bad, normal_n = circle_counts(phone, ["tron"])
    open_bad, open_n = circle_counts(phone, ["tron_open"])
    other_bad, _ = circle_counts(phone, set(PHONE_LEGACY + PHONE_CIRCLE) -
                                 {"6", "1_flag", "9", "tron", "tron_open"})
    gate = {
        "1. LOPO tổng và từng lớp": common[0] and common[1],
        "2. Recall 6 ≥80%": common[2],
        "3. tron ≥90%, nhầm 6 ≤10%": bool(normal_n and phone["recall"]["tron"] >= .9 and normal_bad / normal_n <= .1),
        "4. tron_open ≥80%, nhầm 6 ≤15%": bool(open_n and phone["recall"]["tron_open"] >= .8 and open_bad / open_n <= .15),
        "5. Các lớp khác nhầm 6 ≤2": other_bad <= 2,
        "6. LOPO sai được chấp nhận = 0": common[4],
        "7. Hiệu chuẩn và ONNX 200/200": False,
    }
    if result["external"]:
        counts = [circle_counts(table, ["tron", "tron_open"]) for table in result["external"].values()]
        bad, total = map(sum, zip(*counts))
        gate["8. Vòng tròn người ngoài nhầm 6 ≤15%"] = bool(total and bad / total <= .15)
    return gate


def gate(result, baseline):
    recall = result["recall"]
    old = baseline["recall"]
    into_i = lambda r, label: r["matrix"][r["classes"].index(label)][r["classes"].index("I")]
    same_digits = lambda r: sum(p["expected"] in "2345" and p["expected"] == p["predicted"] for p in r["probes"])
    return {
        "LOPO -0,5 điểm": result["accuracy"] >= baseline["accuracy"] - .005,
        "Recall 2,3,4,5,I": all(recall[c] >= old[c] for c in "2345I"),
        "Recall từng lớp thật -3 điểm": all(recall[c] >= old[c] - .03 for c in CLASSES),
        "Thăm dò 2–5 tốt hơn": same_digits(result) > same_digits(baseline),
        "Từ chối LOPO": result["reject"]["accepted_errors"] == 0 and
                        result["reject"]["coverage"] >= baseline["reject"]["coverage"] - .03,
        "Tối đa hai ảnh thật bị đoán thành 6": result["real_predicted_six"] <= 2,
        "MNIST giữ lại recall 6 ≥90%": result["holdout"].get("mnist6", {}).get("accuracy", 0) >= .90,
        "Không tăng nhầm lớp thật khác sang I": all(into_i(result, c) <= into_i(baseline, c)
                                                   for c in CLASSES if c != "I"),
    }


def onnx_check(args, checkpoint_path, clf, temperature, image_inputs, features):
    onnx_file = args.out / "candidate.onnx"
    subprocess.run([sys.executable, str(HERE / "export_onnx.py"), "--model", str(checkpoint_path),
                    "--out", str(onnx_file), "--backbone-revision", REVISION], check=True)
    import onnxruntime as ort
    options = ort.SessionOptions()
    options.intra_op_num_threads = 4
    session = ort.InferenceSession(str(onnx_file), sess_options=options, providers=["CPUExecutionProvider"])
    mean = torch.tensor(MEAN).view(3, 1, 1)
    std = torch.tensor(STD).view(3, 1, 1)
    expected = softmax_T(clf.decision_function(features), temperature)
    actual = np.concatenate([session.run(["probs"], {"image": (image * std + mean)[None].numpy()})[0]
                             for image in image_inputs])
    error = float(np.abs(actual - expected).max())
    matches = int((actual.argmax(1) == expected.argmax(1)).sum())
    return dict(n=len(actual), matches=matches, max_probability_error=error,
                passed=len(actual) >= 200 and matches == len(actual) and error < .001,
                sha256=hashlib.sha256(onnx_file.read_bytes()).hexdigest(), bytes=onnx_file.stat().st_size)


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", type=Path)
    parser.add_argument("--layout", choices=["auto", "person_class", "class_person"], default="auto")
    parser.add_argument("--mnist-root", type=Path, default=Path("mnist"))
    parser.add_argument("--out", type=Path, default=Path("runs/mnist_aug"))
    parser.add_argument("--synthetic", type=Path)
    parser.add_argument("--extra-real-six", type=Path, help="Ảnh lớp 6 theo thư mục người; dùng khi fit cuối")
    parser.add_argument("--extra-real-one", type=Path, help="Ảnh số 1 theo thư mục người, gộp I")
    parser.add_argument("--self-data", type=Path, help="Thư mục collect_strokes chứa PNG và JSON của Hậu")
    parser.add_argument("--self-flag-sweep", action="store_true", help="Đo riêng lượt bổ sung 1_flag vào I")
    parser.add_argument("--self-5fold", action="store_true", help="5-fold trên phần 80% phát triển của Hậu")
    parser.add_argument("--previous-candidate", type=Path, default=HERE / "final20_v4_mnist_only.joblib")
    parser.add_argument("--circle", action="store_true", help="Đánh giá và huấn luyện CX-19")
    parser.add_argument("--circle-repeat", type=int, choices=[1, 2], default=1)
    parser.add_argument("--external-data", type=Path, action="append", default=[])
    parser.add_argument("--mnist-per-class", type=int, default=150)
    parser.add_argument("--mnist-weight", type=float, default=.5)
    parser.add_argument("--one-per-class", type=int, default=0)
    parser.add_argument("--one-sweep", action="store_true")
    parser.add_argument("--aug-copies", type=int, default=5)
    parser.add_argument("--batch-size", type=int, default=16)
    parser.add_argument("--sweep", action="store_true")
    parser.add_argument("--device", default="cuda")
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--export-onnx", action="store_true")
    parser.add_argument("--fixtures", type=Path, default=HERE.parents[1] /
                        "unity/Assets/Editor/Fixtures/ai-stroke-cases.json")
    args = parser.parse_args()
    if not args.dry_run and not args.data:
        parser.error("--data bắt buộc khi chạy thật")
    if (args.self_flag_sweep or args.self_5fold) and not args.self_data:
        parser.error("--self-flag-sweep và --self-5fold cần --self-data")
    if args.circle and (not args.self_data or (not args.dry_run and
                       (not args.previous_candidate.is_file() or not args.export_onnx))):
        parser.error("--circle cần --self-data, checkpoint CX-17 và --export-onnx")
    if args.mnist_per_class < 1 or args.mnist_weight <= 0 or args.aug_copies < 0 or args.batch_size < 1:
        parser.error("Số mẫu, trọng số và batch phải hợp lệ")
    return args


def main():
    args = arguments()
    started = time.monotonic()
    seed_all(args.seed)
    rng = np.random.default_rng(args.seed)
    jitter = random.Random(args.seed)
    args.out.mkdir(parents=True, exist_ok=True)
    cfg = load_config(HERE / "config.yaml")
    old = None if args.dry_run else joblib.load(HERE / "final19_dinov2s_lr.joblib")
    cfg["img_size"] = 224 if old is None else old["img_size"]
    if old:
        cfg["preprocess"] = old["preprocess"]
    test_transform = build_transforms(cfg, False)
    train_transform = build_transforms(cfg, True)
    probe_rows = probes(args.fixtures)
    groups, layout, counts = [], {}, {}
    if args.dry_run:
        rows = [(label, person) for person in ("dai", "hau", "khoi", "vy") for label in CLASSES]
        raw = [Image.fromarray(np.uint8(rng.random((224, 224)) * 255)).convert("RGB") for _ in rows]
        y, groups = map(np.asarray, zip(*rows))
        backbone, device = None, "cpu"
    else:
        rows, layout, counts = discover(args.data, args.layout)
        if args.extra_real_one:
            for path in sorted(args.extra_real_one.rglob("*")):
                if path.is_file() and path.suffix.lower() in IMG_EXTS:
                    person = path.relative_to(args.extra_real_one).parts[0]
                    if person not in counts:
                        raise ValueError(f"Không xác định người vẽ ảnh số 1: {path}")
                    rows.append((path, "I", person))
        raw = [read_image(path) for path, _, _ in rows]
        y = np.asarray([label for _, label, _ in rows])
        groups = np.asarray([group for _, _, group in rows], dtype=object)
        device = args.device
        if device.startswith("cuda") and not torch.cuda.is_available():
            raise RuntimeError("CUDA không khả dụng")
        print("Phiên bản:", packages(), "CUDA:", torch.version.cuda, flush=True)
        backbone = build_backbone(old["backbone"], device, revision=REVISION)
    encode_images = lambda images, transform=test_transform: encode(
        images, transform, backbone, device, args.batch_size)
    print("Trích đặc trưng ảnh thật", flush=True)
    views = [encode_images(raw)]
    for _ in range(min(args.aug_copies, 1) if args.dry_run else args.aug_copies):
        views.append(encode_images(raw, train_transform))
    real = np.stack(views, axis=1)
    if all(group is not None for group in groups) and len(set(groups)) >= 2:
        folds = list(LeaveOneGroupOut().split(real, y, groups))
        protocol = "leave-one-person-out"
    else:
        folds = list(StratifiedKFold(4, shuffle=True, random_state=args.seed).split(real, y))
        protocol = "4-fold phân tầng do thiếu ID người vẽ"
    print(protocol, [len(test) for _, test in folds], flush=True)
    ink = np.asarray([ink_pixels(image) for image in raw])
    phone = phone_data(args, cfg, groups, encode_images) if args.self_data else None
    audit = {} if args.dry_run else audit_lines(raw, y, args.out)
    digit_masks = [ink_mask(im) for im, c in zip(raw, y) if c in "2345I"]
    target = float(np.clip(np.median([width(mask) for mask in digit_masks]), 4, 8))
    digit_bbox = int(np.clip(np.median([max(cv2.boundingRect(mask)[2:]) for mask in digit_masks]), 40, 200))
    probe_features = encode_images([row[-1] for row in probe_rows])
    max_count = max(args.mnist_per_class, 400 if args.sweep else 0, args.one_per_class,
                    150 if args.one_sweep else 0)
    pools, tests, one_counts = {}, {}, {}
    if args.dry_run:
        pools = {key: rng.normal(size=(8, real.shape[2])) for key in "23456I"}
        tests["mnist6"] = (pools["6"][:4].copy(), np.repeat("6", 4))
    else:
        train_digits = MNIST(args.mnist_root, train=True, download=True)
        test_digits = MNIST(args.mnist_root, train=False, download=True)
        for key in "23456":
            indices = rng.permutation(np.flatnonzero(np.asarray(train_digits.targets) == int(key)))[:max_count]
            pools[key] = encode_images([adapt(train_digits[int(i)][0], target, jitter, digit_bbox) for i in indices])
        indices = np.flatnonzero(np.asarray(train_digits.targets) == 1)
        flags = [int(i) for i in indices if flagged(train_digits[int(i)][0])]
        one_counts = {"flagged": len(flags), "plain": len(indices) - len(flags)}
        one_limit = max(args.one_per_class, 150 if args.one_sweep else 0)
        if one_limit:
            pools["I"] = encode_images([adapt(train_digits[int(i)][0], target, jitter, digit_bbox)
                                        for i in rng.permutation(flags)[:one_limit]])
        ix = np.flatnonzero(np.asarray(test_digits.targets) == 6)
        tests["mnist6"] = (encode_images([adapt(test_digits[int(i)][0], target, mnist_bbox=digit_bbox) for i in ix]),
                            np.repeat("6", len(ix)))
        one_test = [test_digits[int(i)][0] for i in
                    np.flatnonzero(np.asarray(test_digits.targets) == 1)]
        for flag_value, name in ((True, "flag"), (False, "plain")):
            subset = [adapt(image, target, mnist_bbox=digit_bbox) for image in one_test if flagged(image) == flag_value]
            if subset:
                tests[name] = (encode_images(subset), np.repeat("I", len(subset)))
        if args.synthetic:
            paths = sorted((args.synthetic / "6").glob("*.png"))
            permutation = rng.permutation(len(paths))
            holdout = max(1, len(paths) // 5)
            if len(paths) < 2:
                raise ValueError("Cần ít nhất hai ảnh tổng hợp lớp 6")
            images = [read_image(paths[i]) for i in permutation]
            tests["synthetic6"] = (encode_images(images[:holdout]), np.repeat("6", holdout))
            pools["synth6"] = encode_images([adapt(image, target, jitter) for image in images[holdout:]])
            if args.one_sweep:
                paths = sorted((args.synthetic / "1_flag").glob("*.png"))
                if paths:
                    pools["synthI"] = encode_images([adapt(read_image(paths[i]), target, jitter)
                                                     for i in rng.permutation(len(paths))[:150]])
    norm = [] if old is None else np.linalg.norm(old["train_feats"], axis=1)
    normalize_reference = old is None or bool(np.allclose(norm, 1, atol=1e-4))
    true_six = None
    if args.extra_real_six and not args.dry_run:
        paths = [path for path in sorted(args.extra_real_six.rglob("*"))
                 if path.is_file() and path.suffix.lower() in IMG_EXTS]
        six_people = np.asarray([path.relative_to(args.extra_real_six).parts[0] for path in paths])
        if not paths:
            raise ValueError("--extra-real-six không có ảnh")
        if protocol != "leave-one-person-out" or not set(six_people).issubset(groups):
            raise ValueError("--extra-real-six cần thư mục theo người vẽ đã có ID trong LOPO")
        true_six = (encode_images([read_image(path) for path in paths]), six_people, groups)
    print("Fit baseline", flush=True)
    baseline, _, _ = evaluate(real, y, ink, folds, np.empty((0, real.shape[2])), np.array([], dtype=str),
                              np.empty(0), probe_features, probe_rows, tests, normalize_reference)
    if not args.dry_run and abs(baseline["accuracy"] - .977) > .011:
        print(f"CẢNH BÁO baseline {baseline['accuracy']:.2%} ngoài 97,7% ±1,1 điểm", flush=True)
    runs = {}
    best = None
    report = dict(protocol=protocol, layout=layout, counts=counts, input_path=str(args.data),
                  versions=packages(), python=sys.version.split()[0], seed=args.seed, dry_run=args.dry_run,
                  fold_sizes=[len(test) for _, test in folds], audit_angles=audit, fitted_width=target,
                  fitted_digit_bbox=digit_bbox,
                  one_geometry_counts=one_counts, checkpoint_old_keys=[] if old is None else sorted(old),
                  old_feature_norm=[] if old is None else [float(norm.min()), float(norm.max())],
                  real_six_training_count=0 if true_six is None else len(true_six[0]),
                  baseline=baseline, runs=runs)
    if phone is not None:
        report["self_counts"] = phone["counts"]
        if args.circle and not args.dry_run:
            report["circle_repeat"] = args.circle_repeat
            report["external_people"] = list(phone["external"])
            report["before"] = {}
            for name, model in (("baseline19", old), ("cx17", joblib.load(args.previous_candidate))):
                summarize = lambda split: phone_report(
                    model["clf"], model["train_feats"], model["reject"], split, model["classes"])
                report["before"][name] = dict(phone_holdout=summarize(phone["test"]),
                                              external={person: summarize(test)
                                                        for person, test in phone["external"].items()})
            (args.out / "before_cx19.json").write_text(
                json.dumps(report["before"], ensure_ascii=False, indent=2), encoding="utf-8")
        if args.previous_candidate.is_file():
            previous = joblib.load(args.previous_candidate)
            old_predictions = previous["clf"].predict(probe_features)
            report["previous20"] = dict(
                phone_holdout=phone_report(previous["clf"], previous["train_feats"], previous["reject"], phone["test"]),
                probes=[dict(case=name, expected=label, width_px=px, predicted=str(pred))
                        for (name, label, px, _), pred in zip(probe_rows, old_predictions)])
    modes = ["mnist", "synth", "both"] if "synth6" in pools else ["mnist"]
    if phone is not None and "both" in modes:
        modes = ["both"]
    levels = [args.mnist_per_class]
    if args.sweep:
        levels = sorted(set(levels + [0, 50, 150, 400]))
    settings = [(args.mnist_per_class, mode, 0, False) for mode in reversed(modes)]
    settings.extend((n, mode, args.one_per_class, False) for n in levels for mode in modes)
    if args.one_sweep:
        mode = "both" if "both" in modes else "mnist"
        settings.extend((args.mnist_per_class, mode, n, False) for n in (0, 50, 150))
        if "synthI" in pools:
            settings.extend((args.mnist_per_class, mode, n, True) for n in (50, 150))
    phone_flag_setting = None
    if phone is not None and args.self_flag_sweep and "1_flag" in phone["source"]:
        mode = "both" if "both" in modes else "mnist"
        phone_flag_setting = (args.mnist_per_class, mode, 0, False)
    scheduled = [(*setting, False) for setting in dict.fromkeys(settings)]
    if phone_flag_setting is not None:
        scheduled.append((*phone_flag_setting, True))
    for count, mode, ones, synth_one, phone_flag in scheduled:
        key = f"{mode}:2-5={count}:I={ones}" + (":synthI" if synth_one else "") + (":selfFlag" if phone_flag else "")
        print("Fit", key, flush=True)
        samples = {label: pools[label][:count] for label in "2345"}
        sources = []
        if mode in ("mnist", "both"):
            sources.append(pools["6"][:max(count, args.mnist_per_class)])
        if mode in ("synth", "both"):
            sources.append(pools["synth6"])
        samples["6"] = np.concatenate(sources)
        if ones:
            samples["I"] = pools["synthI" if synth_one else "I"][:ones]
        x = np.concatenate(list(samples.values()))
        extra_y = np.concatenate([np.repeat(label, len(array)) for label, array in samples.items()])
        result, clf, reference = evaluate(real, y, ink, folds, x, extra_y,
                                          np.full(len(x), args.mnist_weight), probe_features,
                                          probe_rows, tests, normalize_reference, true_six, phone, phone_flag,
                                          args.seed if args.self_5fold and not phone_flag and not ones else None)
        if args.circle:
            result["gate"] = circle_gate(result, baseline)
        else:
            result["gate"] = phone_gate(result, baseline) if phone is not None else gate(result, baseline)
        result["sample_counts"] = {label: len(array) for label, array in samples.items()}
        runs[key] = result
        verdict = "PASS" if all(result["gate"].values()) else "FAIL"
        print(key, "Tạm thời" if args.circle else "", verdict, f"LOPO={result['accuracy']:.2%}",
              result["gate"], flush=True)
        safe_one = not ones or all(result["gate"].values())
        rank = (verdict == "PASS", sum(result["gate"].values()), result["accuracy"],
                result["digits_correct"], result["holdout"]["mnist6"]["accuracy"])
        if phone is not None:
            # Rank using old-set LOPO only. Phone holdout remains a final evaluation.
            rank = (sum(passed for name, passed in result["gate"].items() if not name.startswith("c.")),
                    result["accuracy"], -result["real_predicted_six"])
        if safe_one and not phone_flag and (best is None or rank > best[0]):
            best = (rank, key, result, clf)
            if not args.dry_run:
                checkpoint = old.copy()
                class_levels = {**old["class_to_level"], "6": "So"}
                levels_dict = {**old["levels"], "So": sorted([*old["levels"]["So"], "6"])}
                checkpoint.update(clf=clf, classes=clf.classes_.tolist(), train_feats=reference,
                                  class_to_level=class_levels, levels=levels_dict,
                                  lopo_accuracy=result["accuracy"], reject=result["reject"],
                                  temperature=result["reject"]["temperature"])
                path = args.out / "final20_dinov2s_lr.joblib"
                temporary = path.with_suffix(".tmp")
                joblib.dump(checkpoint, temporary, compress=3)
                loaded = joblib.load(temporary)
                assert list(loaded["clf"].classes_) == sorted([*CLASSES, "6"])
                np.testing.assert_array_equal(loaded["clf"].predict(probe_features), clf.predict(probe_features))
                temporary.replace(path)
                report["sha256"] = hashlib.sha256(path.read_bytes()).hexdigest()
                print("ỨNG VIÊN", path, report["sha256"], verdict, flush=True)
        report["candidate"] = best[1]
        report["seconds"] = time.monotonic() - started
        write_reports(args.out, report)
    if args.export_onnx and not args.dry_run:
        try:
            phone_images = [] if phone is None else phone["images"][:100]
            legacy_count = min(200 - len(phone_images), len(raw))
            parity_indices = np.linspace(0, len(raw) - 1, legacy_count, dtype=int)
            parity_images = [test_transform(raw[i]) for i in parity_indices]
            parity_features = real[parity_indices, 0]
            if phone_images:
                parity_images.extend(phone["transform"](image) for image in phone_images)
                parity_features = np.concatenate([parity_features, phone["test"][0][:len(phone_images)]])
            report["onnx"] = onnx_check(args, path, best[3], best[2]["reject"]["temperature"],
                                        parity_images, parity_features)
        except (RuntimeError, subprocess.CalledProcessError) as error:
            report["onnx"] = {"passed": False, "error": str(error)}
        if args.circle:
            key = "7. Hiệu chuẩn và ONNX 200/200"
            candidate = runs[report["candidate"]]
            calibrated = phone_gate(candidate, baseline)["f. Hiệu chuẩn lại nhiệt độ và ngưỡng"]
            candidate["gate"][key] = calibrated and report["onnx"]["passed"]
            print("CX-19", "PASS" if all(candidate["gate"].values()) else "FAIL", candidate["gate"], flush=True)
        report["seconds"] = time.monotonic() - started
        write_reports(args.out, report)
        if not report["onnx"]["passed"]:
            raise RuntimeError(f"Kiểm tra ONNX thất bại: {report['onnx']}")


def packages():
    return {package: version(package) for package in
            ("torch", "torchvision", "scikit-learn", "numpy", "joblib", "pillow")}


def write_reports(out, report):
    (out / "report_mnist.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    metrics = report["runs"]
    baseline = report["baseline"]
    lines = ["# CX-16", "", f"- Giao thức {report['protocol']}.",
             f"- Dữ liệu {report['input_path']}.",
             f"- Ứng viên {report['candidate']}.",
             f"- SHA-256 {report.get('sha256', 'NOT RUN')}.",
             "- Lớp 6 chưa kiểm chứng bằng nét ngón tay thật. Tập tổng hợp giữ lại và nét vẽ mô phỏng "
             "là hai phép đo riêng.",
             "- Ngưỡng chung tối đa hóa độ phủ OOF với 0 ca sai được nhận; cùng OOF dùng để đo độ phủ.",
             "- JSON chứa từng ca mô phỏng, các ma trận đếm đầy đủ, nhiệt độ và ngưỡng.",
             "", "| Lượt | LOPO | I | 2 | 3 | 4 | 5 | gach | Recall 6 MNIST | Recall 6 tổng hợp | "
             "Ảnh thật → 6 | Nét số đúng | Độ phủ | Duyệt |",
             "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|"]
    for name, run in {"baseline19": baseline, **metrics}.items():
        recall = " | ".join(f"{run['recall'][c]:.2%}" for c in ("I", "2", "3", "4", "5", "gach"))
        held = " | ".join(f"{run['holdout'][s]['accuracy']:.2%}" if s in run["holdout"] else "—"
                          for s in ("mnist6", "synthetic6"))
        verdict = ("PASS" if all(run["gate"].values()) else "FAIL") if "gate" in run else "—"
        lines.append(f"| {name} | {run['accuracy']:.2%} | {recall} | {held} | "
                     f"{run['real_predicted_six']} | {run['digits_correct']} | {run['reject']['coverage']:.2%} | {verdict} |")
    chosen = metrics[report["candidate"]]
    lines.extend(["", "## Tiêu chí của ứng viên", ""])
    lines.extend(f"- {'PASS' if passed else 'FAIL'} — {name}" for name, passed in chosen["gate"].items())
    lines.extend(["", f"- Thời gian {report['seconds']:.1f} giây.",
                  f"- ONNX {report.get('onnx', 'NOT RUN')}."])
    if "phone_holdout" in chosen:
        lines.extend(["", "## Nét ngón tay của Hậu", "",
                      "| Lớp | Học | Kiểm | Recall | Recall tính cả từ chối | LOPO phụ |",
                      "|---|---:|---:|---:|---:|---:|"])
        phone = chosen["phone_holdout"]
        aux = chosen["phone_aux_lopo"]
        for label, counts in report["self_counts"].items():
            if label in phone["recall"]:
                lines.append(f"| {label} | {0 if label == '1_flag' else counts['train']} | {counts['test']} | "
                             f"{phone['recall'][label]:.2%} | {phone['recall_with_reject'][label]:.2%} | "
                             f"{aux['recall'][label]:.2%} |")
        lines.extend(["", "LOPO phụ loại toàn bộ ảnh của Hậu khỏi tập huấn luyện của fold dùng để đo nét mới.",
                      "Nét ngón tay chỉ từ một người. Chưa kiểm chứng bằng người khác."])
    (out / "report_mnist.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
