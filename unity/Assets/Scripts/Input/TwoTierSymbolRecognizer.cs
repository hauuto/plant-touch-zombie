using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_SENTIS
using Unity.InferenceEngine;
#endif

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Two-tier recognizer: a tiny distilled CNN (64x64 gray, ~120k params, a few ms on CPU) answers
    /// first, choosing only among symbols currently on screen. When it is not sure, the stroke falls
    /// back to the DINOv2 recognizer (also restricted to on-screen symbols, with its kNN
    /// out-of-distribution guard). Most strokes never wait for DINOv2.
    /// </summary>
    public class TwoTierSymbolRecognizer : MonoBehaviour, ISymbolRecognizer
    {
        [Header("Tier 1: tiny CNN")]
        [Tooltip("Resources path of the tiny ONNX model (Assets/Resources/<path>.onnx).")]
        public string tinyModelResource = "Models/tiny_kd";
        [Tooltip("Resources path of the tiny model's class list (JSON with a 'classes' array).")]
        public string tinyMetaResource = "Models/tiny_kd_classes";
        [Tooltip("Fire immediately when the tiny CNN's probability (renormalised over on-screen symbols) reaches this.")]
        [Range(0.5f, 0.999f)] public float tinyConfidence = 0.8f;
        [Tooltip("Scribble guard: the tiny CNN's raw (unmasked) top-1 must already be an on-screen symbol with at least this probability. Otherwise DINOv2 decides.")]
        [Range(0.05f, 0.99f)] public float tinyRawMinProb = 0.5f;
        public int minInkPixels = 40;

        [Header("Tier 2: DINOv2 fallback")]
        public SentisSymbolRecognizer fallback;

        /// <summary>Which canonical symbol ids are on screen right now (set by TouchDrawCanvas).</summary>
        public Func<string, bool> IsOnScreen { get; set; }

        public int TinyHits { get; private set; }
        public int Fallbacks { get; private set; }

        string[] _classes;
#if UNITY_SENTIS
        Worker _worker;
        Tensor<float> _input;
#endif

        [Serializable] class Meta { public string[] classes; }

        void Start()
        {
            if (fallback == null) fallback = GetComponent<SentisSymbolRecognizer>();
#if UNITY_SENTIS
            try
            {
                var meta = Resources.Load<TextAsset>(tinyMetaResource);
                var model = Resources.Load<ModelAsset>(tinyModelResource);
                if (meta == null || model == null) { Debug.LogWarning("[TwoTier] tiny model/meta missing in Resources; DINOv2 only."); return; }
                _classes = JsonUtility.FromJson<Meta>(meta.text).classes;
                _worker = new Worker(ModelLoader.Load(model), BackendType.CPU);
                _input = new Tensor<float>(new TensorShape(1, 1, 64, 64));
                _worker.Schedule(_input); // warm-up
                using (var o = (_worker.PeekOutput() as Tensor<float>).ReadbackAndClone()) { }
                Debug.Log($"[TwoTier] tiny CNN ready ({_classes.Length} classes)");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TwoTier] tiny CNN disabled: " + e.Message);
                _worker?.Dispose(); _worker = null;
            }
#endif
        }

        void OnDestroy()
        {
#if UNITY_SENTIS
            _worker?.Dispose();
            _input?.Dispose();
#endif
        }

        public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
        {
            if (raster == null) { onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Null raster" }); return; }
            StartCoroutine(RecognizeAsync(strokes, raster, onResult));
        }

        /// <summary>
        /// Never blocks the frame: pixels are copied once (one memcpy), downsampled on a thread-pool thread,
        /// the tiny CNN runs as Burst jobs on worker threads, and the result is polled on later frames.
        /// </summary>
        IEnumerator RecognizeAsync(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
        {
            float t0 = Time.realtimeSinceStartup;
            RecognitionResult? tiny = null;
#if UNITY_SENTIS
            if (_worker != null && _classes != null)
            {
                // 1) main thread: raw pixel copy only (Texture2D must not be touched off the main thread)
                Color32[] src = raster.GetPixels32();
                int w = raster.width, h = raster.height;
                // 2) thread pool: downsample 224 -> 64 (same maths as before, parity-checked vs training)
                var job = Task.Run(() => Downsample(src, w, h));
                while (!job.IsCompleted) yield return null;
                if (job.IsFaulted) { Debug.LogWarning("[TwoTier] downsample failed: " + job.Exception?.GetBaseException().Message); }
                else if (job.Result.ink < minInkPixels)
                {
                    onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Ảnh trống hoặc quá ít nét" });
                    yield break;
                }
                else
                {
                    // 3) worker threads: schedule CNN jobs, poll the async readback (main thread never waits)
                    while (_busy) yield return null;
                    _busy = true;
                    float[] logits = null;
                    try
                    {
                        _input.Upload(job.Result.pixels);
                        _worker.Schedule(_input);
                        var outT = _worker.PeekOutput() as Tensor<float>;
                        outT.ReadbackRequest();
                        while (!outT.IsReadbackRequestDone()) yield return null;
                        using (var o = outT.ReadbackAndClone()) logits = o.DownloadToArray();
                    }
                    finally { _busy = false; }
                    tiny = Decide(logits);
                }
            }
#endif
            if (tiny.HasValue)
            {
                var r = tiny.Value;
                r.inferenceMs = (Time.realtimeSinceStartup - t0) * 1000f;
                TinyHits++;
                if (Debug.isDebugBuild) Debug.Log($"[TwoTier] tiny {r.symbolId} p={r.confidence:F3} {r.inferenceMs:F1}ms (async)");
                onResult?.Invoke(r);
                yield break;
            }

            Fallbacks++;
            if (fallback == null) { onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "No fallback recognizer" }); yield break; }
            fallback.CandidateFilter = IsOnScreen;
            fallback.Recognize(strokes, raster, onResult);
        }

        bool _busy;

        /// <summary>Confident tier-1 result from logits, or null to defer to DINOv2.</summary>
        RecognitionResult? Decide(float[] logits)
        {
            if (logits == null || logits.Length != _classes.Length) return null;
            float max = float.MinValue;
            for (int i = 0; i < logits.Length; i++) max = Mathf.Max(max, logits[i]);
            float sum = 0f; var e = new float[logits.Length];
            for (int i = 0; i < logits.Length; i++) { e[i] = Mathf.Exp(logits[i] - max); sum += e[i]; }
            int rawTop = 0;
            for (int i = 1; i < e.Length; i++) if (e[i] > e[rawTop]) rawTop = i;
            float rawP = e[rawTop] / sum;

            string rawId = SymbolSlugMapper.ToCanonicalId(_classes[rawTop]);
            var onScreen = IsOnScreen;
            if (string.IsNullOrEmpty(rawId) || rawP < tinyRawMinProb) return null;
            if (onScreen != null && !onScreen(rawId)) return null; // tiny thinks it's something not on screen: let DINOv2 judge

            float cSum = 0f;
            for (int i = 0; i < e.Length; i++)
            {
                string id = SymbolSlugMapper.ToCanonicalId(_classes[i]);
                if (!string.IsNullOrEmpty(id) && (onScreen == null || onScreen(id))) cSum += e[i];
            }
            float p = cSum > 0f ? e[rawTop] / cSum : rawP;
            if (p < tinyConfidence) return null;
            return new RecognitionResult { symbolId = rawId, confidence = p, isValid = true, oodDistance = -1f };
        }

        /// <summary>
        /// Thread-safe 224 -> 64 downsample from a raw pixel copy: 4x4 supersampled bilinear, identical to the
        /// previous Texture2D.GetPixelBilinear version (and to the training pipeline). Output row 0 = top.
        /// </summary>
        static (float[] pixels, int ink) Downsample(Color32[] src, int w, int h)
        {
            const int N = 64, S = 4;
            var outPx = new float[N * N];
            int ink = 0;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float acc = 0f;
                    for (int sy = 0; sy < S; sy++)
                        for (int sx = 0; sx < S; sx++)
                        {
                            float u = (x + (sx + 0.5f) / S) / N, v = (y + (sy + 0.5f) / S) / N;
                            acc += Bilinear(src, w, h, u, 1f - v);
                        }
                    float val = 1f - acc / (S * S);
                    outPx[y * N + x] = val;
                    if (val > 0.5f) ink++;
                }
            }
            return (outPx, ink * (224 * 224) / (N * N));
        }

        /// <summary>Texture-space bilinear sample of the red channel (v = 0 is the bottom row, like Unity).</summary>
        static float Bilinear(Color32[] src, int w, int h, float u, float v)
        {
            float fx = u * w - 0.5f, fy = v * h - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            float c00 = Px(src, w, h, x0, y0), c10 = Px(src, w, h, x0 + 1, y0);
            float c01 = Px(src, w, h, x0, y0 + 1), c11 = Px(src, w, h, x0 + 1, y0 + 1);
            return (c00 * (1 - tx) + c10 * tx) * (1 - ty) + (c01 * (1 - tx) + c11 * tx) * ty;
        }

        static float Px(Color32[] src, int w, int h, int x, int y)
        {
            x = x < 0 ? 0 : (x >= w ? w - 1 : x);
            y = y < 0 ? 0 : (y >= h ? h - 1 : y);
            return src[y * w + x].r / 255f;
        }
    }
}
