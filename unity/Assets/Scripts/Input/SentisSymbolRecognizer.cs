using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_SENTIS
using Unity.InferenceEngine;
#endif

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// On-device offline recognizer using Unity Inference Engine (Sentis) with the
    /// exported fused DINOv2-small + StandardScaler + LogisticRegression + kNN OOD ONNX model.
    /// Uses frame-sliced ScheduleIterable on CPU so 60 FPS animations never stutter during inference.
    /// </summary>
    public class SentisSymbolRecognizer : MonoBehaviour, ISymbolRecognizer
    {
        [Header("Rejection Thresholds (tuned for Sentis DINOv2-small)")]
        [Range(0.1f, 0.99f)] public float probThreshold = 0.70f;
        [Range(0.1f, 1.0f)] public float distThreshold = 0.35f;
        public int minInkPixels = 35;

        [Header("Performance (Non-blocking)")]
        [Tooltip("Run on GPU compute when the device supports it. Inference is scheduled once and the result is read back asynchronously, so the main thread never waits.")]
        public bool preferGpu = true;
        [Tooltip("Run one dummy inference at startup so shader compile / Burst warm-up doesn't hitch the first shot.")]
        public bool warmUpOnStart = true;
        [Tooltip("Main-thread ms per frame spent DISPATCHING layers. On GPU this is just command recording (cheap), so a small budget keeps every frame smooth while the GPU does the math in parallel.")]
        public float maxMsPerFrame = 2.5f;
        [Tooltip("Log per-inference timing (frames + ms) to diagnose hitches on device.")]
        public bool logTiming = true;

#if UNITY_SENTIS
        [Header("ONNX Model Asset")]
        public ModelAsset modelAsset;
        public BackendType backendType = BackendType.CPU;

        private Worker _worker;
        private Model _runtimeModel;

        private void Start()
        {
            if (modelAsset == null)
            {
                Debug.LogWarning("[SentisSymbolRecognizer] No ONNX ModelAsset assigned.");
                return;
            }
            _runtimeModel = ModelLoader.Load(modelAsset);
            var backend = (preferGpu && SystemInfo.supportsComputeShaders) ? BackendType.GPUCompute : backendType;
            _worker = new Worker(_runtimeModel, backend);
            Debug.Log($"[SentisSymbolRecognizer] backend={backend}");
            if (warmUpOnStart) StartCoroutine(WarmUp());
        }

        private IEnumerator WarmUp()
        {
            _busy = true;
            var input = new Tensor<float>(new TensorShape(1, 3, 224, 224));
            _worker.Schedule(input);
            var probs = _worker.PeekOutput("probs") as Tensor<float>;
            probs.ReadbackRequest();
            while (!probs.IsReadbackRequestDone()) yield return null;
            input.Dispose();
            _busy = false;
        }

        private bool _busy;

        private void OnDestroy()
        {
            _worker?.Dispose();
        }
#endif

        public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
        {
            if (raster == null)
            {
                onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Null raster" });
                return;
            }

            int inkCount = CountInkPixels(raster);
            if (inkCount < minInkPixels)
            {
                onResult?.Invoke(new RecognitionResult
                {
                    isValid = false,
                    rejectReason = "Ảnh trống hoặc quá ít nét"
                });
                return;
            }

#if UNITY_SENTIS
            if (_worker == null)
            {
                onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Sentis worker not initialized" });
                return;
            }
            StartCoroutine(RunInferenceCoroutine(raster, onResult));
#else
            onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "UNITY_SENTIS not enabled" });
#endif
        }

#if UNITY_SENTIS
        private IEnumerator RunInferenceCoroutine(Texture2D raster, Action<RecognitionResult> onResult)
        {
            var inputTensor = new Tensor<float>(new TensorShape(1, 3, 224, 224));
            TextureConverter.ToTensor(raster, inputTensor, new TextureTransform().SetCoordOrigin(CoordOrigin.TopLeft));

            while (_busy) yield return null; // warm-up still running
            _busy = true;

            // Schedule the whole graph at once (GPU queue / CPU worker-thread jobs), then poll an
            // async readback. The main thread never blocks, unlike the old time-sliced loop which
            // burned ~14ms of every frame and stalled when a single DINOv2 op exceeded the budget.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            double maxSlice = 0;
            var schedule = _worker.ScheduleIterable(inputTensor);
            double budget = Mathf.Clamp(maxMsPerFrame, 0.5f, 8f);
            while (schedule.MoveNext())
            {
                if (sw.Elapsed.TotalMilliseconds >= budget)
                {
                    maxSlice = System.Math.Max(maxSlice, sw.Elapsed.TotalMilliseconds);
                    frames++;
                    yield return null;
                    sw.Restart();
                }
            }
            maxSlice = System.Math.Max(maxSlice, sw.Elapsed.TotalMilliseconds);
            var probsT = _worker.PeekOutput("probs") as Tensor<float>;
            var distT = _worker.PeekOutput("knn_dist") as Tensor<float>;
            probsT.ReadbackRequest();
            distT.ReadbackRequest();
            while (!probsT.IsReadbackRequestDone() || !distT.IsReadbackRequestDone()) { frames++; yield return null; }
            if (logTiming)
                Debug.Log($"[Sentis] {(Time.realtimeSinceStartup - t0) * 1000f:F0}ms over {frames} frames, worst main-thread slice {maxSlice:F1}ms");

            inputTensor.Dispose();
            _busy = false;

            using (var probsOut = (_worker.PeekOutput("probs") as Tensor<float>).ReadbackAndClone())
            using (var distOut = (_worker.PeekOutput("knn_dist") as Tensor<float>).ReadbackAndClone())
            {
                int bestIdx = 0;
                float bestProb = probsOut[0];
                for (int i = 1; i < probsOut.count; i++)
                {
                    if (probsOut[i] > bestProb)
                    {
                        bestProb = probsOut[i];
                        bestIdx = i;
                    }
                }

                float knnDist = distOut[0];
                string canonicalId = SymbolSlugMapper.FromModelClassIndex(bestIdx);
                if (Debug.isDebugBuild) Debug.Log($"[Sentis] pred={canonicalId} prob={bestProb:F3} dist={knnDist:F3}");

                if (knnDist > distThreshold)
                {
                    onResult?.Invoke(new RecognitionResult
                    {
                        symbolId = canonicalId,
                        confidence = bestProb,
                        isValid = false,
                        rejectReason = $"Ngoài phân phối (dist={knnDist:F2})"
                    });
                    yield break;
                }

                if (bestProb < probThreshold)
                {
                    onResult?.Invoke(new RecognitionResult
                    {
                        symbolId = canonicalId,
                        confidence = bestProb,
                        isValid = false,
                        rejectReason = $"Độ tin cậy thấp ({bestProb * 100f:F0}%)"
                    });
                    yield break;
                }

                onResult?.Invoke(new RecognitionResult
                {
                    symbolId = canonicalId,
                    confidence = bestProb,
                    isValid = true
                });
            }
        }
#endif

        private static int CountInkPixels(Texture2D tex)
        {
            var pixels = tex.GetPixels32();
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].r < 128) count++;
            }
            return count;
        }
    }
}
