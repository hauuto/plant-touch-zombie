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
        SimpleFallback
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

        [Header("Drawing Style")]
        public float lineWidth = 0.12f;
        public float minPointDistancePx = 8f;
        public float multiStrokeGraceSeconds = 0.03f;
        public Color drawingColor = new Color(1f, 0.96f, 0.55f, 0.95f);
        public Color successColor = new Color(0.35f, 1f, 0.45f, 0.95f);
        public Color failColor = new Color(1f, 0.32f, 0.32f, 0.9f);

        private readonly SimpleGestureRecognizer _fallbackRecognizer = new SimpleGestureRecognizer();
        private LineRenderer _line;
        private readonly List<List<Vector2>> _strokes = new List<List<Vector2>>();
        private List<Vector2> _currentStroke;
        private bool _isDrawing;
        private bool _isRecognizing;
        private float _submitTimer = -1f;
        private float _fadeTimer = 0f;
        private Color _fadeColor;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (httpRecognizer == null) httpRecognizer = GetComponent<HttpSymbolRecognizer>();
            if (sentisRecognizer == null) sentisRecognizer = GetComponent<SentisSymbolRecognizer>();

            _line = gameObject.GetComponent<LineRenderer>();
            if (_line == null) _line = gameObject.AddComponent<LineRenderer>();
            _line.positionCount = 0;
            _line.startWidth = lineWidth;
            _line.endWidth = lineWidth * 0.7f;
            _line.numCapVertices = 4;
            _line.numCornerVertices = 4;
            _line.sortingOrder = 500;
            _line.useWorldSpace = true;

            var mat = new Material(Shader.Find("Sprites/Default"));
            _line.material = mat;
            _line.startColor = drawingColor;
            _line.endColor = drawingColor;
        }

        private void OnEnable()
        {
            if (gameManager != null)
            {
                gameManager.OnSymbolCastFeedback += HandleCastFeedback;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnSymbolCastFeedback -= HandleCastFeedback;
            }
        }

        private void Update()
        {
            if (gameManager == null || !gameManager.IsPlaying) return;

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

            if (_fadeTimer > 0f)
            {
                _fadeTimer -= Time.deltaTime;
                float a = Mathf.Clamp01(_fadeTimer / 0.28f);
                var c = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, a);
                _line.startColor = c;
                _line.endColor = c;
                if (_fadeTimer <= 0f) _line.positionCount = 0;
            }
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

                _isDrawing = true;
                _submitTimer = -1f;
                _fadeTimer = 0f;
                _currentStroke = new List<Vector2> { screenPos };
                _strokes.Add(_currentStroke);

                _line.startColor = drawingColor;
                _line.endColor = drawingColor;
                _line.positionCount = 1;
                _line.SetPosition(0, ScreenToWorld(screenPos));
            }
            else if (held && _isDrawing && _currentStroke != null)
            {
                if (Vector2.Distance(_currentStroke[_currentStroke.Count - 1], screenPos) >= minPointDistancePx)
                {
                    _currentStroke.Add(screenPos);
                    int idx = _line.positionCount;
                    _line.positionCount = idx + 1;
                    _line.SetPosition(idx, ScreenToWorld(screenPos));
                }
            }
            else if (up && _isDrawing)
            {
                _isDrawing = false;
                _submitTimer = multiStrokeGraceSeconds;
            }
        }

        private ISymbolRecognizer GetActiveRecognizer()
        {
            switch (recognizerMode)
            {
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
            if (_isRecognizing) { _submitTimer = 0.02f; return; } // queue instead of silently dropping the stroke

            var snapshotStrokes = new List<List<Vector2>>(_strokes);
            _strokes.Clear();
            _currentStroke = null;

            Texture2D raster = StrokeRasterizer.Rasterize(snapshotStrokes, 224, 0.12f, 3);
            _isRecognizing = true;

            GetActiveRecognizer().Recognize(snapshotStrokes, raster, res =>
            {
                _isRecognizing = false;
                if (raster != null) Destroy(raster);

                if (res.isValid && !string.IsNullOrEmpty(res.symbolId))
                {
                    gameManager.OnSymbolRecognized(res.symbolId);
                }
                else
                {
                    TriggerFade(failColor);
                }
            });
        }

        private void HandleCastFeedback(string symbolId, bool matched)
        {
            TriggerFade(matched ? successColor : failColor);
        }

        private void TriggerFade(Color color)
        {
            _fadeColor = color;
            _fadeTimer = 0.28f;
            _line.startColor = color;
            _line.endColor = color;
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
