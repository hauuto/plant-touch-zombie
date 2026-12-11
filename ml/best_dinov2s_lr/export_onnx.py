"""Export DINOv2-small + StandardScaler + LogisticRegression + Temperature + kNN OOD
from final_dinov2s_lr.joblib into a single self-contained ONNX model for Unity Sentis.

Usage:
    python export_onnx.py --model final_dinov2s_lr.joblib --out ../../unity/Assets/Models/symbol_dinov2s.onnx
"""
import argparse
import json
import hashlib
import types
from importlib.metadata import version
from pathlib import Path

import joblib
import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F

from common import MEAN, STD
from features import build_backbone
from reject import MIN_INK_PX


class FusedViTSymbolNet(nn.Module):
    """Single-graph inference:
    Input:  image [1, 3, 224, 224] float32 in [0, 1] (RGB, white bg, black ink, pad=0.12)
    Output:
      - probs [1, 15]   : temperature-scaled softmax probabilities
      - knn_dist [1]    : mean cosine distance to k nearest training features (OOD score)
    """

    def __init__(self, backbone, clf_pipeline, temperature, train_feats, k=5):
        super().__init__()
        self.backbone = backbone
        self.k = int(min(k, train_feats.shape[0]))
        self.temperature = float(temperature)

        self.register_buffer("mean", torch.tensor(MEAN, dtype=torch.float32).view(1, 3, 1, 1))
        self.register_buffer("std", torch.tensor(STD, dtype=torch.float32).view(1, 3, 1, 1))

        # Fuse StandardScaler (if present in Pipeline) + LogisticRegression into one Linear layer
        if hasattr(clf_pipeline, "named_steps"):
            scaler = clf_pipeline.named_steps.get("standardscaler") or clf_pipeline.named_steps.get("scaler")
            lr = clf_pipeline.named_steps.get("logisticregression") or list(clf_pipeline.named_steps.values())[-1]
        else:
            scaler = None
            lr = clf_pipeline

        W = lr.coef_.astype(np.float32)       # [C, D]
        b = lr.intercept_.astype(np.float32)  # [C]
        if scaler is not None:
            mean_s = scaler.mean_.astype(np.float32)
            scale_s = scaler.scale_.astype(np.float32)
            W_fused = W / scale_s[None, :]
            b_fused = b - (W_fused * mean_s[None, :]).sum(axis=1)
        else:
            W_fused, b_fused = W, b

        self.head = nn.Linear(W_fused.shape[1], W_fused.shape[0])
        with torch.no_grad():
            self.head.weight.copy_(torch.from_numpy(W_fused))
            self.head.bias.copy_(torch.from_numpy(b_fused))

        # L2-normalized train features for exact cosine kNN OOD distance
        tf = train_feats.astype(np.float32)
        tf = tf / (np.linalg.norm(tf, axis=1, keepdims=True) + 1e-8)
        self.register_buffer("train_feats_t", torch.from_numpy(tf.T))  # [D, N]

    def forward(self, x):
        x_norm = (x - self.mean) / self.std
        feats = self.backbone(x_norm)  # [1, 768]
        logits = self.head(feats) / self.temperature
        probs = F.softmax(logits, dim=1)

        feats_l2 = feats / (torch.linalg.norm(feats, dim=1, keepdim=True) + 1e-8)
        cos_sim = torch.matmul(feats_l2, self.train_feats_t)  # [1, N]
        dists = 1.0 - cos_sim
        topk_dists, _ = torch.topk(dists, k=self.k, dim=1, largest=False)
        knn_mean_dist = topk_dists.mean(dim=1)
        return probs, knn_mean_dist


def freeze_dinov2_position_embeddings(backbone, image_size):
    """Evaluate input-independent bicubic interpolation once for the fixed export size.

    Unity Inference Engine 2.6.1 falls back to nearest for ONNX Resize(mode=cubic).
    Keeping that node would change the backbone's positional embeddings in Unity.
    """
    if not getattr(backbone, "hf", False) or "dinov2" not in backbone.name:
        return False
    embeddings = backbone.net.embeddings
    patch_size = backbone.net.config.patch_size
    token_count = (image_size // patch_size) ** 2 + 1
    dummy_tokens = torch.zeros(1, token_count, embeddings.position_embeddings.shape[-1])
    with torch.no_grad():
        positions = embeddings.interpolate_pos_encoding(dummy_tokens, image_size, image_size).detach().clone()
    embeddings.register_buffer("unity_position_embeddings", positions)

    def fixed_positions(self, tokens, height, width):
        return self.unity_position_embeddings

    embeddings.interpolate_pos_encoding = types.MethodType(fixed_positions, embeddings)
    return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", default="final_dinov2s_lr.joblib")
    ap.add_argument("--out", default="../../unity/Assets/Models/symbol_dinov2s.onnx")
    ap.add_argument("--backbone-revision", help="Hugging Face commit revision for a reproducible backbone download")
    ap.add_argument("--opset", type=int, default=15)
    ap.add_argument("--fp16", action="store_true", help="Convert ONNX weights to FP16 (~170MB instead of ~330MB)")
    args = ap.parse_args()

    M = joblib.load(args.model)
    backbone = build_backbone(M["backbone"], "cpu", revision=args.backbone_revision)
    fused = FusedViTSymbolNet(
        backbone=backbone,
        clf_pipeline=M["clf"],
        temperature=M.get("temperature", 1.0),
        train_feats=M["train_feats"],
        k=M.get("knn", 5),
    ).eval()

    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    dummy = torch.ones(1, 3, int(M.get("img_size", 224)), int(M.get("img_size", 224)), dtype=torch.float32)

    # Parity-gate the rewrite against the original PyTorch model before exporting.
    generator = torch.Generator().manual_seed(42)
    parity_inputs = [dummy, torch.zeros_like(dummy), torch.rand(dummy.shape, generator=generator)]
    with torch.no_grad():
        original_outputs = [(p.clone(), d.clone()) for p, d in (fused(x) for x in parity_inputs)]
    frozen_positions = freeze_dinov2_position_embeddings(backbone, int(M.get("img_size", 224)))
    with torch.no_grad():
        frozen_outputs = [fused(x) for x in parity_inputs]
    position_prob_diff = max(float((a[0]-b[0]).abs().max()) for a, b in zip(original_outputs, frozen_outputs))
    position_dist_diff = max(float((a[1]-b[1]).abs().max()) for a, b in zip(original_outputs, frozen_outputs))
    if position_prob_diff > 1e-6 or position_dist_diff > 1e-6:
        raise RuntimeError(f"Position-embedding freeze changed outputs: probs={position_prob_diff}, distance={position_dist_diff}")

    print(f"Exporting ONNX (opset {args.opset}) to {out_path} ...")
    # Disable PyTorch MHA fastpath so MultiheadAttention exports as standard MatMul+Softmax ops for Unity Sentis
    torch.backends.mha.set_fastpath_enabled(False)
    torch.onnx.export(
        fused,
        dummy,
        str(out_path),
        input_names=["image"],
        output_names=["probs", "knn_dist"],
        opset_version=args.opset,
        do_constant_folding=True,
        dynamo=False,
    )

    import onnx
    graph = onnx.load(str(out_path))
    onnx.checker.check_model(graph)
    if frozen_positions and any(node.op_type == "Resize" for node in graph.graph.node):
        raise RuntimeError("Fixed-size DINOv2 export still contains a Resize operation.")

    # Verify ONNX output matches PyTorch numerically
    import onnxruntime as ort
    with torch.no_grad():
        pt_probs, pt_dist = fused(dummy)
    sess = ort.InferenceSession(str(out_path), providers=["CPUExecutionProvider"])
    ort_probs, ort_dist = sess.run(None, {"image": dummy.numpy()})
    max_diff = float(np.max(np.abs(pt_probs.numpy() - ort_probs)))
    dist_diff = float(np.max(np.abs(pt_dist.numpy() - ort_dist)))
    print(f"Verified ONNX vs PyTorch: max_prob_diff={max_diff:.6f}, dist_diff={dist_diff:.6f}")

    if args.fp16:
        try:
            from onnxconverter_common import float16
            import onnx
            m_onnx = onnx.load(str(out_path))
            m_fp16 = float16.convert_float_to_float16(m_onnx, keep_io_types=True)
            onnx.save(m_fp16, str(out_path))
            print("Converted ONNX model to FP16.")
        except Exception as e:
            print(f"FP16 conversion skipped ({e}); keeping FP32.")

    meta = {
        "backbone": M["backbone"],
        "img_size": int(M.get("img_size", 224)),
        "classes": list(M["classes"]),
        "temperature": float(M.get("temperature", 1.0)),
        "knn": int(M.get("knn", 5)),
        "reject": M.get("reject", {}),
        "preprocess": M.get("preprocess", {"enabled": True, "pad": 0.12}),
        "min_ink_pixels": MIN_INK_PX,
        "backbone_revision": getattr(getattr(getattr(backbone, "net", None), "config", None), "_commit_hash", None),
        "checkpoint_sha256": hashlib.sha256(Path(args.model).read_bytes()).hexdigest(),
        "onnx_sha256": hashlib.sha256(out_path.read_bytes()).hexdigest(),
        "export_versions": {package: version(package) for package in ("torch", "torchvision", "transformers", "scikit-learn", "onnx", "onnxruntime")},
        "fp32_export_smoke": {"max_prob_diff": max_diff, "dist_diff": dist_diff, "input": "single all-white tensor"},
        "fixed_position_embeddings": {
            "enabled": frozen_positions,
            "image_size": int(M.get("img_size", 224)),
            "parity_inputs": ["white", "black", "seeded_random"],
            "max_prob_diff": position_prob_diff,
            "max_distance_diff": position_dist_diff,
        },
    }
    meta_path = out_path.with_suffix(".meta.json")
    meta_path.write_text(json.dumps(meta, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Wrote metadata: {meta_path}")


if __name__ == "__main__":
    main()
