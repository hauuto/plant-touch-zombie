using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Input
{
    public enum RecognizerMode
    {
        SentisOnDevice,
        HttpPredict,
        SimpleFallback,
        /// <summary>Tiny distilled CNN first (instant), DINOv2 only when unsure. Both limited to on-screen symbols.</summary>
        TwoTier
    }

    /// <summary>
    /// Captures single-finger touch (and mouse in Editor) strokes across the screen,
    /// renders a glowing trail, rasterizes to 224x224 black-on-white image (pad=0.12),
    /// and dispatches recognized symbol IDs to GameManager.
    /// </summary>
    public class TouchDrawCanvas : MonoBehaviour
    {
        [Header("References")]
        public GameManager gameManager;
        public Camera mainCamera;

        [Header("Recognizer Mode")]
        public RecognizerMode recognizerMode = RecognizerMode.HttpPredict;
        public HttpSymbolRecognizer httpRecognizer;
        public SentisSymbolRecognizer sentisRecognizer;
        public TwoTierSymbolRecognizer twoTierRecognizer;

        [Header("Drawing Style")]
        public float lineWidth = 0.12f;
        public float minPointDistancePx = 8f;
        [Tooltip("Wait after lifting the finger so another stroke can complete the same symbol. Recognition already runs during this wait (speculative), so it only delays low-confidence results.")]
        public float multiStrokeGraceSeconds = 0.35f;
        [Tooltip("A speculative result this confident that hits a visible zombie fires immediately, skipping the multi-stroke wait. Set to 1.0 to disable instant fire.")]
        [Range(0.5f, 1f)] public float instantFireConfidence = 0.85f;
        public Color drawingColor = new Color(1f, 0.96f, 0.55f, 0.95f);
        public Color successColor = new Color(0.35f, 1f, 0.45f, 0.95f);
        public Color failColor = new Color(1f, 0.32f, 0.32f, 0.9f);

        private readonly SimpleGestureRecognizer _fallbackRecognizer = new SimpleGestureRecognizer();
        private LineRenderer _line;
        private Material _trailMaterial;
        private readonly Stack<LineRenderer> _linePool = new Stack<LineRenderer>();
        private readonly HashSet<LineRenderer> _pooled = new HashSet<LineRenderer>();
        private readonly List<LineRenderer> _strokeLines = new List<LineRenderer>();
        private readonly Queue<Gesture> _queued = new Queue<Gesture>();
        private readonly List<TrailFade> _fades = new List<TrailFade>();
        private Gesture _activeGesture;
        private Gesture _feedbackGesture;
        private bool _feedbackHandled;
        private int _generation;
        private readonly List<List<Vector2>> _strokes = new List<List<Vector2>>();
        private List<Vector2> _currentStroke;
        private bool _isDrawing;
        private bool _isRecognizing;
        private float _submitTimer = -1f;
        private sealed class Gesture
        {
            public int traceId;
            public List<List<Vector2>> strokes;
            public List<LineRenderer> lines;
            public bool speculative;
            public int epoch;
            public bool hasResult;
            public RecognitionResult result;
        }
        // Speculative recognition: inference starts the moment the finger lifts instead of after the
        // multi-stroke grace period. A new stroke invalidates it (epoch bump).
        private int _strokeEpoch;
        private Gesture _spec;
        private bool _specCommitted;
        public ISymbolRecognizer RecognizerOverride { get; set; }
        private sealed class TrailFade
        {
            public List<LineRenderer> lines;
            public Color color;
            public float remaining = 0.28f;
        }

        public bool IsRecognizing => _isRecognizing;
        public event Action<RecognitionResult> OnRecognitionCompleted;
        /// <summary>Inspect the normalized raster before inference; it is disposed after the callback.</summary>
        public event Action<Texture2D> OnRasterPrepared;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (httpRecognizer == null) httpRecognizer = GetComponent<HttpSymbolRecognizer>();
            if (sentisRecognizer == null) sentisRecognizer = GetComponent<SentisSymbolRecognizer>();
            if (recognizerMode == RecognizerMode.TwoTier)
            {
                twoTierRecognizer = GetComponent<TwoTierSymbolRecognizer>();
                if (twoTierRecognizer == null) twoTierRecognizer = gameObject.AddComponent<TwoTierSymbolRecognizer>();
                twoTierRecognizer.fallback = sentisRecognizer;
                twoTierRecognizer.IsOnScreen = id => gameManager != null && gameManager.HasTargetFor(id);
            }

            _trailMaterial = new Material(Shader.Find("Sprites/Default"));
            var first = GetComponent<LineRenderer>();
            if (first == null) first = gameObject.AddComponent<LineRenderer>();
            ReturnLine(first);
        }

        private void OnEnable()
        {
            if (gameManager != null)
            {
                gameManager.OnSymbolCastFeedback += HandleCastFeedback;
                gameManager.OnScoreChanged += HandleScoreChanged;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnSymbolCastFeedback -= HandleCastFeedback;
                gameManager.OnScoreChanged -= HandleScoreChanged;
            }
            ResetInput();
        }

        private void HandleScoreChanged(int score)
        {
            if (score == 0) ResetInput(); // Retry/new level must not inherit old recognition jobs.
        }

        private void ResetInput()
        {
            _generation++;
            foreach (var gesture in _queued) ReturnLines(gesture.lines);
            _queued.Clear();
            ReturnLines(_strokeLines);
            _strokeLines.Clear();
            foreach (var fade in _fades) ReturnLines(fade.lines);
            _fades.Clear();
            if (_activeGesture != null) ReturnLines(_activeGesture.lines);
            _activeGesture = _feedbackGesture = null;
            _strokes.Clear();
            _currentStroke = null;
            _line = null;
            _isDrawing = _isRecognizing = false;
            _submitTimer = -1f;
            _spec = null;
            _specCommitted = false;
        }

        private void OnDestroy()
        {
            if (_trailMaterial != null) Destroy(_trailMaterial);
        }

        private void Update()
        {
            UpdateFades();
            if (gameManager == null || !gameManager.IsPlaying)
            {
                if (_strokes.Count > 0 || _queued.Count > 0 || _activeGesture != null) ResetInput();
                return;
            }

            HandlePointerInput();
            HandleDebugKeyboard();

            if (_submitTimer > 0f)
            {
                _submitTimer -= Time.deltaTime;
                if (_submitTimer <= 0f)
                {
                    SubmitStrokes();
                }
            }

            ProcessQueue();
        }

        private void HandlePointerInput()
        {
            bool down = false;
            bool held = false;
            bool up = false;
            Vector2 screenPos = Vector2.zero;

            int pointerId = -1;

            if (UnityEngine.Input.touchCount > 0)
            {
                Touch t = UnityEngine.Input.GetTouch(0);
                screenPos = t.position;
                pointerId = t.fingerId;
                down = t.phase == TouchPhase.Began;
                held = t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary;
                up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            }
            else
            {
                screenPos = UnityEngine.Input.mousePosition;
                down = UnityEngine.Input.GetMouseButtonDown(0);
                held = UnityEngine.Input.GetMouseButton(0);
                up = UnityEngine.Input.GetMouseButtonUp(0);
            }

            if (down)
            {
                if (EventSystem.current != null &&
                    (pointerId >= 0 ? EventSystem.current.IsPointerOverGameObject(pointerId) : EventSystem.current.IsPointerOverGameObject()))
                {
                    return;
                }
                // Taps on suns / placing a selected seed packet take priority over drawing.
                if (PlantingController.Instance != null && PlantingController.Instance.HandlePointerDown(screenPos))
                {
                    return;
                }

                BeginStroke(screenPos);
            }
            else if (held && _isDrawing && _currentStroke != null)
            {
                AppendStroke(screenPos);
            }
            else if (up && _isDrawing)
            {
                EndStroke(screenPos);
            }
        }

        // Pointer adapters and the Editor replay check use the same stroke collection path.
        public void BeginStroke(Vector2 screenPos)
        {
            if (gameManager == null || !gameManager.IsPlaying || _isDrawing) return;
            _isDrawing = true;
            _submitTimer = -1f;
            if (_spec != null && !_specCommitted) _spec.epoch = -1; // another stroke: speculation is stale
            _currentStroke = new List<Vector2> { screenPos };
            _strokes.Add(_currentStroke);
            _line = AcquireLine();
            _strokeLines.Add(_line);
            _line.positionCount = 1;
            _line.SetPosition(0, ScreenToWorld(screenPos));
        }

        public void AppendStroke(Vector2 screenPos)
        {
            if (!_isDrawing || _currentStroke == null || _line == null) return;
            if (Vector2.Distance(_currentStroke[_currentStroke.Count - 1], screenPos) < minPointDistancePx) return;
            _currentStroke.Add(screenPos);
            int index = _line.positionCount;
            _line.positionCount = index + 1;
            _line.SetPosition(index, ScreenToWorld(screenPos));
        }

        public void EndStroke(Vector2 screenPos)
        {
            if (!_isDrawing || _currentStroke == null) return;
            // Preserve the final point even when it is closer than the normal sample interval.
            if ((_currentStroke[_currentStroke.Count - 1] - screenPos).sqrMagnitude > 0.01f)
            {
                _currentStroke.Add(screenPos);
                int index = _line.positionCount;
                _line.positionCount = index + 1;
                _line.SetPosition(index, ScreenToWorld(screenPos));
            }
            _isDrawing = false;
            _currentStroke = null;
            _line = null;
            _submitTimer = Mathf.Max(0.01f, multiStrokeGraceSeconds);
            _strokeEpoch++;
            TrySpeculate();
        }

        private void TrySpeculate()
        {
            if (_isRecognizing || _queued.Count > 0 || _strokes.Count == 0) return;
            _spec = new Gesture
            {
                traceId = GameplayTrace.NextId(),
                strokes = new List<List<Vector2>>(_strokes),
                lines = new List<LineRenderer>(_strokeLines),
                speculative = true,
                epoch = _strokeEpoch
            };
            _specCommitted = false;
            _queued.Enqueue(_spec);
        }

        /// <summary>The speculative gesture owns the buffered strokes from now on.</summary>
        private void CommitSpeculation()
        {
            _strokes.Clear();
            _strokeLines.Clear();
            _currentStroke = null;
            _submitTimer = -1f;
            _specCommitted = true;
        }

        private ISymbolRecognizer GetActiveRecognizer()
        {
            if (RecognizerOverride != null) return RecognizerOverride;
            switch (recognizerMode)
            {
                case RecognizerMode.TwoTier:
                    if (twoTierRecognizer != null) return twoTierRecognizer;
                    if (sentisRecognizer != null) return sentisRecognizer;
                    break;
                case RecognizerMode.SentisOnDevice:
                    if (sentisRecognizer != null) return sentisRecognizer;
                    break;
                case RecognizerMode.HttpPredict:
                    if (httpRecognizer != null) return httpRecognizer;
                    break;
            }
            return _fallbackRecognizer;
        }

        private void SubmitStrokes()
        {
            if (_strokes.Count == 0) return;
            if (_spec != null && !_specCommitted && _spec.epoch == _strokeEpoch)
            {
                // Grace elapsed with no new stroke: the in-flight/finished speculation is the answer.
                var spec = _spec;
                CommitSpeculation();
                if (spec.hasResult) ApplyResult(spec, spec.result);
                return;
            }
            var gesture = new Gesture
            {
                traceId = GameplayTrace.NextId(),
                strokes = new List<List<Vector2>>(_strokes),
                lines = new List<LineRenderer>(_strokeLines)
            };
            _strokes.Clear();
            _strokeLines.Clear();
            _currentStroke = null;
            _submitTimer = -1f;
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "gesture_submitted", gestureId = gesture.traceId, strokeCount = gesture.strokes.Count,
                pointCount = GameplayTrace.CountPoints(gesture.strokes),
                source = recognizerMode.ToString()
            });
            if (_queued.Count >= 4)
            {
                GameplayTrace.Record(new GameplayTrace.Entry { kind = "gesture_dropped", gestureId = gesture.traceId, detail = "recognition_queue_full" });
                Fade(gesture.lines, failColor);
                OnRecognitionCompleted?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Recognition queue is full" });
                return;
            }
            _queued.Enqueue(gesture);
        }

        private void ProcessQueue()
        {
            if (_isRecognizing || _queued.Count == 0) return;
            var gesture = _queued.Dequeue();
            _activeGesture = gesture;
            Texture2D raster = StrokeRasterizer.Rasterize(gesture.strokes, 224, 0.12f, 3);
            GameplayTrace.Raster(gesture.traceId, raster);
            OnRasterPrepared?.Invoke(raster);
            _isRecognizing = true;
            int generation = _generation;
            bool completed = false;
            float diagnosticStart = Debug.isDebugBuild ? Time.realtimeSinceStartup : 0f;
            Action<RecognitionResult> complete = res =>
            {
                if (completed) return;
                completed = true;
                if (Debug.isDebugBuild)
                {
                    string top = res.diagnosticTopThree;
                    if (string.IsNullOrEmpty(top))
                        top = string.IsNullOrEmpty(res.symbolId) ? "-" : RecognitionDiagnostics.Candidate(res.symbolId, res.confidence);
                    string accepted = res.isValid && !string.IsNullOrEmpty(res.symbolId)
                        ? RecognitionDiagnostics.SafeSlug(res.symbolId) : "reject";
                    float ms = res.inferenceMs > 0f ? res.inferenceMs : (Time.realtimeSinceStartup - diagnosticStart) * 1000f;
                    Debug.Log(System.FormattableString.Invariant($"[AI] top3={top} accepted={accepted} strokes={gesture.strokes.Count} ms={ms:F1}"));
                }
                if (raster != null) Destroy(raster);
                if (this == null || generation != _generation)
                {
                    GameplayTrace.Record(new GameplayTrace.Entry { kind = "recognition_discarded", gestureId = gesture.traceId, detail = "input_reset_or_scene_unloaded" });
                    return;
                }
                _isRecognizing = false;
                _activeGesture = null;
                if (gesture.speculative)
                {
                    if (gesture != _spec || gesture.epoch != _strokeEpoch)
                    {
                        // User kept drawing: strokes/lines stay in the buffer and get submitted whole.
                        GameplayTrace.Record(new GameplayTrace.Entry { kind = "recognition_discarded", gestureId = gesture.traceId, detail = "speculation_stale" });
                        if (gesture == _spec) _spec = null;
                        return;
                    }
                    if (!_specCommitted)
                    {
                        if (IsConfidentHit(res)) CommitSpeculation(); // fire now, skip the wait
                        else { gesture.result = res; gesture.hasResult = true; return; }
                    }
                }
                ApplyResult(gesture, res);
            };
            try { GetActiveRecognizer().Recognize(gesture.strokes, raster, complete); }
            catch (Exception exception)
            {
                complete(new RecognitionResult { isValid = false, rejectReason = "Recognizer error: " + exception.Message });
                Debug.LogWarning("[TouchDrawCanvas] " + exception.Message);
            }
        }

        private bool IsConfidentHit(RecognitionResult res)
        {
            return instantFireConfidence < 1f
                && res.isValid
                && res.confidence >= instantFireConfidence
                && gameManager != null
                && gameManager.HasTargetFor(res.symbolId);
        }

        private void ApplyResult(Gesture gesture, RecognitionResult res)
        {
            if (gesture == _spec) _spec = null;
            _feedbackGesture = gesture;
            _feedbackHandled = false;
            if (gameManager != null && gameManager.HasLaneBoundHero
                && LaneRule.TryFlaggedOne(res.isValid ? res.symbolId : null, gesture.strokes, Screen.height))
            {
                Debug.Log($"[LaneRule] flagged-one -> I (AI={(res.isValid ? res.symbolId : "<rejected>")})");
                res.isValid = true;
                res.symbolId = LaneRule.LaneOneSymbol;
                res.rejectReason = null;
            }
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "recognition_result", gestureId = gesture.traceId, symbol = res.symbolId,
                accepted = res.isValid, confidence = res.confidence, oodDistance = res.oodDistance,
                inferenceMs = res.inferenceMs, detail = res.rejectReason, source = recognizerMode.ToString()
            });
            if (res.isValid && !string.IsNullOrEmpty(res.symbolId))
            {
                gameManager.OnSymbolRecognized(res.symbolId, gesture.traceId);
            }
            if (!_feedbackHandled) Fade(gesture.lines, res.isValid ? drawingColor : failColor);
            _feedbackGesture = null;
            OnRecognitionCompleted?.Invoke(res);
        }

        private void HandleCastFeedback(string symbolId, bool matched)
        {
            if (_feedbackGesture == null) return;
            _feedbackHandled = true;
            Fade(_feedbackGesture.lines, matched ? successColor : failColor);
        }

        private void Fade(List<LineRenderer> lines, Color color)
        {
            _fades.Add(new TrailFade { lines = lines, color = color });
        }

        private LineRenderer AcquireLine()
        {
            LineRenderer line;
            if (_linePool.Count > 0) { line = _linePool.Pop(); _pooled.Remove(line); }
            else
            {
                var child = new GameObject("StrokeTrail");
                child.transform.SetParent(transform, false);
                line = child.AddComponent<LineRenderer>();
            }
            line.sharedMaterial = _trailMaterial;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth * 0.7f;
            line.numCapVertices = line.numCornerVertices = 4;
            line.sortingOrder = 500;
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.startColor = line.endColor = drawingColor;
            return line;
        }

        private void ReturnLine(LineRenderer line)
        {
            if (line == null || !_pooled.Add(line)) return;
            line.positionCount = 0;
            _linePool.Push(line);
        }

        private void ReturnLines(List<LineRenderer> lines)
        {
            foreach (var line in lines) ReturnLine(line);
        }

        private void UpdateFades()
        {
            for (int i = _fades.Count - 1; i >= 0; i--)
            {
                var fade = _fades[i];
                fade.remaining -= Time.unscaledDeltaTime;
                var color = fade.color;
                color.a *= Mathf.Clamp01(fade.remaining / 0.28f);
                foreach (var line in fade.lines) if (line != null) line.startColor = line.endColor = color;
                if (fade.remaining > 0f) continue;
                ReturnLines(fade.lines);
                _fades.RemoveAt(i);
            }
        }

        private Vector3 ScreenToWorld(Vector2 screenPos)
        {
            if (mainCamera == null) mainCamera = Camera.main;
            Vector3 w = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 10f));
            w.z = 0f;
            return w;
        }

        private void HandleDebugKeyboard()
        {
#if UNITY_EDITOR
            if (gameManager != null && gameManager.HasLaneBoundHero)
            {
                // Editor shortcut for the same lane commands emitted by the 19-class model on device.
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1)) gameManager.OnSymbolRecognized("I");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2)) gameManager.OnSymbolRecognized("two");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3)) gameManager.OnSymbolRecognized("three");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha4)) gameManager.OnSymbolRecognized("four");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha5)) gameManager.OnSymbolRecognized("five");
                // Key 6 is lane 6 on 6-lane maps; on 5-lane maps it keeps drawing "L".
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha6)) gameManager.OnSymbolRecognized(
                    gameManager.laneLayout != null && gameManager.laneLayout.ActiveLaneCount >= 6 ? "six" : "L");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha7)) gameManager.OnSymbolRecognized("heart");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha8)) gameManager.OnSymbolRecognized("triangle");
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha9)) gameManager.OnSymbolRecognized("N");
                return;
            }
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1)) gameManager.OnSymbolRecognized("dash");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2)) gameManager.OnSymbolRecognized("I");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3)) gameManager.OnSymbolRecognized("circle");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha4)) gameManager.OnSymbolRecognized("wave");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha5)) gameManager.OnSymbolRecognized("V");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha6)) gameManager.OnSymbolRecognized("L");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha7)) gameManager.OnSymbolRecognized("heart");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha8)) gameManager.OnSymbolRecognized("triangle");
            if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha9)) gameManager.OnSymbolRecognized("N");
#endif
        }
    }
}
