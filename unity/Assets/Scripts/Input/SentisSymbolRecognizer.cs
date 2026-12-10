using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_SENTIS
using Unity.InferenceEngine;
#endif

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// On-device offline recognizer using Unity Inference Engine (Sentis) with the
    /// exported fused ViT-B/16 + StandardScaler + LogisticRegression + kNN OOD ONNX model.
    /// Install package `com.unity.ai.inference` (or `com.unity.sentis`) and add `UNITY_SENTIS`
    /// Scripting Define Symbol to activate.
    /// </summary>
    public class SentisSymbolRecognizer : MonoBehaviour, ISymbolRecognizer
    {
        [Header("Rejection Thresholds (from DINOv2-small lopo_summary.json)")]
        public float probThreshold = 0.9431f;
        public float distThreshold = 0.1494f;
        public int minInkPixels = 40;

#if UNITY_SENTIS
        [Header("ONNX Model Asset")]
        public ModelAsset modelAsset;
        public BackendType backendType = BackendType.GPUCompute;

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

            // Ink pixel check matching reject.py (g < 128)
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

            using (var inputTensor = new Tensor<float>(new TensorShape(1, 3, 224, 224)))
            {
                TextureConverter.ToTensor(raster, inputTensor, new TextureTransform());
                _worker.Schedule(inputTensor);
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

                    if (knnDist > distThreshold)
                    {
                        onResult?.Invoke(new RecognitionResult
                        {
                            symbolId = canonicalId,
                            confidence = bestProb,
                            isValid = false,
                            rejectReason = "Ngoài phân phối (OOD)"
                        });
                        return;
                    }

                    if (bestProb < probThreshold)
                    {
                        onResult?.Invoke(new RecognitionResult
                        {
                            symbolId = canonicalId,
                            confidence = bestProb,
                            isValid = false,
                            rejectReason = "Độ tin cậy thấp"
                        });
                        return;
                    }

                    onResult?.Invoke(new RecognitionResult
                    {
                        symbolId = canonicalId,
                        confidence = bestProb,
                        isValid = true
                    });
                }
            }
#else
            Debug.LogWarning("[SentisSymbolRecognizer] UNITY_SENTIS define not enabled; install com.unity.ai.inference first.");
            onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "UNITY_SENTIS not enabled" });
#endif
        }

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
