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

        [Header("Performance (Time-Budgeted Slicing)")]
        [Tooltip("Max milliseconds spent per frame running ONNX ops. 14ms keeps 60 FPS while finishing in ~0.2s.")]
        public float maxMsPerFrame = 14f;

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
            _worker = new Worker(_runtimeModel, backendType);
        }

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

            var schedule = _worker.ScheduleIterable(inputTensor);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double budgetMs = Mathf.Max(4f, maxMsPerFrame);
            while (schedule.MoveNext())
            {
                if (sw.Elapsed.TotalMilliseconds >= budgetMs)
                {
                    yield return null;
                    sw.Restart();
                }
            }

            inputTensor.Dispose();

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
                Debug.Log($"[Sentis] pred={canonicalId} prob={bestProb:F3} dist={knnDist:F3}");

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
