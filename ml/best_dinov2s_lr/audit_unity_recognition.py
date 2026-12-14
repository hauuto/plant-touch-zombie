"""Compare actual Unity input tensors/probabilities with ONNX Runtime, retaining all replay outcomes."""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
import onnx
import onnxruntime as ort
from PIL import Image


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def main():
    root = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser()
    parser.add_argument("--run-dir", type=Path, default=root / ".utmp/ai/unity")
    parser.add_argument("--model", type=Path, default=root / "unity/Assets/Models/symbol_dinov2s.onnx")
    parser.add_argument("--prob-atol", type=float, default=1e-4)
    parser.add_argument("--distance-atol", type=float, default=1e-4)
    args = parser.parse_args()
    report = json.loads((args.run_dir / "ai-stroke-check.json").read_text(encoding="utf-8"))
    metadata = json.loads(args.model.with_suffix(".meta.json").read_text(encoding="utf-8"))
    model_hash = sha256(args.model)
    if not report.get("passed") or report.get("onnxSha256") != model_hash or metadata["onnx_sha256"] != model_hash:
        raise SystemExit("Finish a passing Unity run with the exact model before auditing.")

    graph = onnx.load(str(args.model))
    onnx.checker.check_model(graph)
    options = ort.SessionOptions()
    options.intra_op_num_threads = 4
    options.inter_op_num_threads = 1
    session = ort.InferenceSession(str(args.model), sess_options=options, providers=["CPUExecutionProvider"])
    shared = json.loads((root / "shared/symbols.json").read_text(encoding="utf-8"))["symbols"]
    slugs = ["gach", "I", "tron", "gon_song", "V", "L", "tim", "tam_giac", "N", "sam", "M", "vuong", "E", "sao", "hexagon"]
    canonical = dict(zip(slugs, (entry["id"] for entry in shared)))
    canonical.update({"2": "two", "3": "three", "4": "four", "5": "five", "6": "six"})
    rows = []
    for case in report["cases"]:
        tensor_path = args.run_dir / "rasters" / (case["name"] + ".f32")
        if not tensor_path.exists():
            if case["name"] != "single_tap":
                raise RuntimeError("Missing inference tensor: " + str(tensor_path))
            continue
        tensor = np.fromfile(tensor_path, dtype="<f4").reshape(1, 3, 224, 224)
        image = Image.open(args.run_dir / case["raster"]).convert("RGB")
        expected = np.asarray(image, dtype=np.float32).transpose(2, 0, 1)[None] / 255.0
        probabilities, distance = session.run(["probs", "knn_dist"], {"image": tensor})
        unity_probabilities = np.asarray(case["probabilities"], dtype=np.float32)
        baseline_id = canonical[metadata["classes"][int(probabilities.argmax())]]
        rows.append({
            "case": case["name"], "expected_id": case["expectedId"],
            "unity_id": case["predictedId"], "onnxruntime_id": baseline_id,
            "input_pixel_max_diff": float(np.max(np.abs(tensor - expected))),
            "probability_max_diff": float(np.max(np.abs(probabilities[0] - unity_probabilities))),
            "distance_diff": abs(float(distance[0]) - case["oodDistance"]),
            "unity_probability": case["confidence"], "onnxruntime_probability": float(probabilities.max()),
            "unity_distance": case["oodDistance"], "onnxruntime_distance": float(distance[0]),
            "gameplay_accepted": case["accepted"],
            "checkpoint_policy_would_accept": case["confidence"] >= metadata["reject"]["prob_thr"] and case["oodDistance"] <= metadata["reject"]["dist_thr"],
        })

    known = [case for case in report["cases"] if case["name"] == case["expectedId"]]
    measured = [case["inferenceMs"] for case in report["cases"] if case["inferenceMs"] > 0]
    max_probability_diff = max(row["probability_max_diff"] for row in rows)
    max_distance_diff = max(row["distance_diff"] for row in rows)
    result = {
        "scope": report["scope"], "onnx_sha256": model_hash,
        "onnx_bytes": args.model.stat().st_size,
        "onnx_resize_nodes": sum(node.op_type == "Resize" for node in graph.graph.node),
        "unity_backend": report["backend"],
        "parity": {
            "input_pixels_exact": all(row["input_pixel_max_diff"] == 0 for row in rows),
            "all_top1_match": all(row["unity_id"] == row["onnxruntime_id"] for row in rows),
            "max_probability_diff": max_probability_diff,
            "max_distance_diff": max_distance_diff,
            "probability_atol": args.prob_atol, "distance_atol": args.distance_atol,
        },
        "synthetic_quality": {
            "canonical_cases": len(known),
            "correct_top1": sum(case["top1Correct"] for case in known),
            "accepted_and_correct": sum(case["accepted"] and case["top1Correct"] for case in known),
            "rejected_canonical": [case["name"] for case in known if not case["accepted"]],
            "accepted_wrong": [{"case": case["name"], "predicted": case["predictedId"]} for case in known if case["accepted"] and not case["top1Correct"]],
            "unknown_scribble": next(case for case in report["cases"] if case["name"] == "unknown_scribble"),
        },
        "observed_desktop_inference_ms": {"median": float(np.median(measured)), "min": min(measured), "max": max(measured)},
        "diagnostic_input_readback_enabled": report["diagnosticInputReadback"],
        "human_handwriting_tested": False, "android_tested": False,
        "cases": rows,
    }
    result["parity"]["passed"] = result["parity"]["input_pixels_exact"] and result["parity"]["all_top1_match"] and max_probability_diff <= args.prob_atol and max_distance_diff <= args.distance_atol
    output = args.run_dir / "onnx-parity-audit.json"
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({key: value for key, value in result.items() if key != "cases"}, ensure_ascii=False, indent=2))
    if not result["parity"]["passed"]:
        raise SystemExit("Unity/ONNX Runtime parity did not meet the declared tolerances.")


if __name__ == "__main__":
    import sys
    sys.stdout.reconfigure(encoding="utf-8")
    main()
