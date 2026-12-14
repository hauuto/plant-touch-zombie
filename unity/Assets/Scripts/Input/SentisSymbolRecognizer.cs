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
    /// fused DINOv2-small classifier + kNN OOD ONNX model (15, 19, or 20 metadata classes).
    /// Schedules inference over multiple frames and reads GPU results asynchronously.
    /// </summary>
    public class SentisSymbolRecognizer : MonoBehaviour, ISymbolRecognizer
    {
        [Header("Rejection Thresholds (tuned for Sentis DINOv2-small)")]
        [Range(0.1f, 0.99f)] public float probThreshold = 0.70f;
        [Range(0.1f, 1.0f)] public float distThreshold = 0.35f;
        public int minInkPixels = 35;

        [Header("Model Metadata")]
        public TextAsset modelMetadata;
        [Tooltip("Opt in to checkpoint rejection thresholds. Off preserves the game's existing canvas thresholds.")]
        public bool useModelRejectionThresholds = false;
#if UNITY_EDITOR
        /// <summary>Optional input readback for parity checks; absent from Android builds.</summary>
        public event Action<float[]> OnDiagnosticInput;
        public event Action<float[], float> OnDiagnosticOutput;
#endif
        /// <summary>Optional: only these canonical symbol ids may win (set by the two-tier recognizer).</summary>
        public Func<string, bool> CandidateFilter { get; set; }
        [Tooltip("On-screen filter is ignored when the model's unfiltered top-1 is an off-screen symbol at least this sure.")]
        [Range(0.2f, 0.95f)] public float filterOverrideMaxProb = 0.5f;
        [Tooltip("An on-screen symbol can only win through the filter if the model already gave it at least this probability.")]
        [Range(0.01f, 0.5f)] public float filterMinCandidateProb = 0.2f;
        public string InitializationError { get; private set; }
        public string ActiveBackend { get; private set; }
        private string[] _modelClassSlugs;
        public int ConfiguredClassCount => _modelClassSlugs != null ? _modelClassSlugs.Length : 0;

        [Serializable] private sealed class RejectionSettings { public float prob_thr; public float dist_thr; }
        [Serializable] private sealed class Metadata
        {
            public int img_size;
            public string[] classes;
            public int min_ink_pixels;
            public RejectionSettings reject;
        }

        private bool ApplyMetadata()
        {
            if (modelMetadata == null) { InitializationError = "Model metadata is not assigned."; return false; }
            Metadata metadata;
            try { metadata = JsonUtility.FromJson<Metadata>(modelMetadata.text); }
            catch (Exception exception) { InitializationError = "Invalid model metadata: " + exception.Message; return false; }
            if (metadata == null || metadata.img_size != 224 || !SymbolSlugMapper.IsSupportedClassOrder(metadata.classes))
            { InitializationError = "Model metadata must describe 224x224 input and a supported 15-, 19- or 20-class order."; return false; }
            _modelClassSlugs = (string[])metadata.classes.Clone();
            if (useModelRejectionThresholds)
            {
                if (metadata.reject == null || metadata.reject.prob_thr <= 0f || metadata.reject.prob_thr > 1f || metadata.reject.dist_thr <= 0f || metadata.reject.dist_thr > 2f)
                { InitializationError = "Model rejection thresholds are missing or invalid."; return false; }
                probThreshold = metadata.reject.prob_thr;
                distThreshold = metadata.reject.dist_thr;
                minInkPixels = metadata.min_ink_pixels > 0 ? metadata.min_ink_pixels : 40;
            }
            return true;
        }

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
        public bool IsInitialized => _worker != null;
        public bool IsBusy => _busy;
        public bool IsReady { get; private set; }
        public float LoadProgress { get; private set; }

        private void Start()
        {
            StartCoroutine(InitializeAsync());
        }

        private IEnumerator InitializeAsync()
        {
            IsReady = false;
            LoadProgress = 0f;

            // Yield first so the loading overlay renders before model loading starts.
            yield return null;

            if (modelAsset == null)
            {
                InitializationError = "ONNX ModelAsset is not assigned.";
                Debug.LogWarning("[SentisSymbolRecognizer] No ONNX ModelAsset assigned.");
                LoadProgress = 1f;
                IsReady = true;
                yield break;
            }

            if (!ApplyMetadata())
            {
                Debug.LogWarning("[SentisSymbolRecognizer] " + InitializationError);
                LoadProgress = 1f;
                IsReady = true;
                yield break;
            }

            LoadProgress = 0.25f;
            yield return null;

            try
            {
                _runtimeModel = ModelLoader.Load(modelAsset);
            }
            catch (Exception exception)
            {
                InitializationError = exception.Message;
                _worker?.Dispose(); _worker = null;
                Debug.LogWarning("[SentisSymbolRecognizer] " + InitializationError);
                LoadProgress = 1f;
                IsReady = true;
                yield break;
            }

            LoadProgress = 0.55f;
            yield return null;

            try
            {
                var backend = (preferGpu && SystemInfo.supportsComputeShaders) ? BackendType.GPUCompute : backendType;
                _worker = new Worker(_runtimeModel, backend);
                ActiveBackend = backend.ToString();
                Debug.Log($"[SentisSymbolRecognizer] backend={backend}, prob={probThreshold:F4}, distance={distThreshold:F4}");
            }
            catch (Exception exception)
            {
                InitializationError = exception.Message;
                _worker?.Dispose(); _worker = null;
                Debug.LogWarning("[SentisSymbolRecognizer] " + InitializationError);
                LoadProgress = 1f;
                IsReady = true;
                yield break;
            }

            LoadProgress = 0.80f;
            yield return null;

            if (warmUpOnStart)
            {
                yield return StartCoroutine(Guarded(WarmUp(), message =>
                {
                    InitializationError = message;
                    _worker?.Dispose(); _worker = null;
                    Debug.LogWarning("[SentisSymbolRecognizer] " + message);
                }));
            }

            LoadProgress = 1f;
            IsReady = true;
        }

        private IEnumerator WarmUp()
        {
            _busy = true;
            using (var input = new Tensor<float>(new TensorShape(1, 3, 224, 224)))
            {
                try
                {
                    _worker.Schedule(input);
                    var probs = _worker.PeekOutput("probs") as Tensor<float>;
                    if (probs == null || probs.count != ConfiguredClassCount)
                        throw new InvalidOperationException("ONNX probability count does not match model metadata.");
                    probs.ReadbackRequest();
                    while (!probs.IsReadbackRequestDone()) yield return null;
                }
                finally { _busy = false; }
            }
        }

        private bool _busy;

        private void OnDestroy()
        {
            _worker?.Dispose();
        }
#else
        public bool IsInitialized => false;
        public bool IsBusy => false;
        public bool IsReady => true;
        public float LoadProgress => 1f;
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
                onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = InitializationError ?? "Sentis worker not initialized" });
                return;
            }
            StartCoroutine(Guarded(RunInferenceCoroutine(raster, onResult), message =>
            {
                Debug.LogWarning("[SentisSymbolRecognizer] " + message);
                onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = message });
            }));
#else
            onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "UNITY_SENTIS not enabled" });
#endif
        }

#if UNITY_SENTIS
        private IEnumerator RunInferenceCoroutine(Texture2D raster, Action<RecognitionResult> onResult)
        {
            while (_busy) yield return null; // warm-up still running
            _busy = true;
            Tensor<float> inputTensor = null;
            try
            {
            inputTensor = new Tensor<float>(new TensorShape(1, 3, 224, 224));
            TextureConverter.ToTensor(raster, inputTensor, new TextureTransform().SetCoordOrigin(CoordOrigin.TopLeft));
#if UNITY_EDITOR
            if (OnDiagnosticInput != null)
            {
                inputTensor.ReadbackRequest();
                while (!inputTensor.IsReadbackRequestDone()) yield return null;
                using (var copy = inputTensor.ReadbackAndClone())
                {
                    var values = new float[copy.count];
                    for (int i = 0; i < values.Length; i++) values[i] = copy[i];
                    OnDiagnosticInput.Invoke(values);
                }
            }
#endif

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

            using (var probsOut = (_worker.PeekOutput("probs") as Tensor<float>).ReadbackAndClone())
            using (var distOut = (_worker.PeekOutput("knn_dist") as Tensor<float>).ReadbackAndClone())
            {
                if (probsOut.count != ConfiguredClassCount || distOut.count != 1)
                {
                    onResult?.Invoke(new RecognitionResult
                    {
                        isValid = false,
                        rejectReason = $"Model output dimensions mismatch: got {probsOut.count} probabilities and {distOut.count} distances, expected {ConfiguredClassCount} and 1"
                    });
                    yield break;
                }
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

                // Two-tier mode: the on-screen filter may only break ties between plausible readings.
                // It must never overturn a clear prediction: with a single zombie on screen, renormalising
                // over one candidate makes ANY stroke 100% (a straight dash used to fire at a wave zombie).
                var filter = CandidateFilter;
                if (filter != null)
                {
                    float total = 0f;
                    for (int i = 0; i < probsOut.count; i++) total += probsOut[i];
                    float rawTopProb = total > 1e-6f ? bestProb / total : bestProb;
                    string rawTopId = SymbolSlugMapper.FromModelClassIndex(bestIdx, _modelClassSlugs);
                    bool rawOnScreen = !string.IsNullOrEmpty(rawTopId) && filter(rawTopId);

                    int cIdx = -1; float cBest = -1f, cSum = 0f;
                    for (int i = 0; i < probsOut.count; i++)
                    {
                        string id = SymbolSlugMapper.FromModelClassIndex(i, _modelClassSlugs);
                        if (string.IsNullOrEmpty(id) || !filter(id)) continue;
                        cSum += probsOut[i];
                        if (probsOut[i] > cBest) { cBest = probsOut[i]; cIdx = i; }
                    }

                    if (rawOnScreen)
                    {
                        // model already agrees with the screen: renormalise to sharpen against off-screen noise
                        if (cSum > 1e-6f) bestProb = probsOut[bestIdx] / cSum;
                    }
                    else if (rawTopProb < filterOverrideMaxProb && cIdx >= 0
                             && (total > 1e-6f ? cBest / total : cBest) >= filterMinCandidateProb && cSum > 1e-6f)
                    {
                        // unsure between symbols, and an on-screen one is a real contender: pick it
                        bestIdx = cIdx; bestProb = cBest / cSum;
                    }
                    // else: the stroke is clearly an off-screen symbol -> keep it; it hits nothing (a miss).
                }

                float knnDist = distOut[0];
#if UNITY_EDITOR
                if (OnDiagnosticOutput != null)
                {
                    var probabilities = new float[probsOut.count];
                    for (int i = 0; i < probabilities.Length; i++) probabilities[i] = probsOut[i];
                    OnDiagnosticOutput.Invoke(probabilities, knnDist);
                }
#endif
                string canonicalId = SymbolSlugMapper.FromModelClassIndex(bestIdx, _modelClassSlugs);
                if (Debug.isDebugBuild) Debug.Log($"[Sentis] pred={canonicalId} prob={bestProb:F3} dist={knnDist:F3}");

                string reason = float.IsNaN(bestProb) || float.IsInfinity(bestProb) || float.IsNaN(knnDist) || float.IsInfinity(knnDist)
                    ? "Model returned non-finite values"
                    : knnDist > distThreshold ? $"Ngoài phân phối (dist={knnDist:F2})"
                    : bestProb < probThreshold ? $"Độ tin cậy thấp ({bestProb * 100f:F0}%)" : null;
                onResult?.Invoke(new RecognitionResult
                {
                    symbolId = canonicalId,
                    diagnosticTopThree = Debug.isDebugBuild
                        ? RecognitionDiagnostics.TopThree(probsOut.count, i => probsOut[i], i => _modelClassSlugs[i])
                        : null,
                    confidence = bestProb,
                    isValid = string.IsNullOrEmpty(reason),
                    rejectReason = reason,
                    oodDistance = knnDist,
                    inferenceMs = (Time.realtimeSinceStartup - t0) * 1000f
                });
            }
            }
            finally { inputTensor?.Dispose(); _busy = false; }
        }

        private static IEnumerator Guarded(IEnumerator routine, Action<string> onFailure)
        {
            try
            {
                while (true)
                {
                    bool more = false;
                    object current = null;
                    Exception error = null;
                    try { more = routine.MoveNext(); if (more) current = routine.Current; }
                    catch (Exception exception) { error = exception; }
                    if (error != null) { onFailure("Inference failed: " + error.Message); yield break; }
                    if (!more) yield break;
                    yield return current;
                }
            }
            finally { (routine as IDisposable)?.Dispose(); }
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
