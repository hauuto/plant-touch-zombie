using System;
using System.Collections;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Frames ~60% of the 1400x600 PvZ lawn (matching original PvZ's 800x600 playable yard),
    /// hiding the house porch on the left and the street on the right, and plays the iconic
    /// PvZ right-to-left intro camera pan before the wave starts.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFitter2D : MonoBehaviour
    {
        [Header("Playable 60% Yard Bounds (1400x600 @ 100 PPU)")]
        public float targetWorldHeight = 5.65f;
        public float playableWorldWidth = 8.4f; // 8.4 / 14.0 = 60% of full PvZ map
        public Vector2 playableCenter = new Vector2(-0.55f, -0.05f);

        [Header("Vertical Framing")]
        [Tooltip("Minimum ortho size so all 5 lanes (top lane zombie + symbol badge down to bottom lane feet) fit.")]
        public float minFrameSize = 2.95f;

        [Header("Background World Bounds (fallback when no SpriteRenderer is bound)")]
        public float backgroundMinX = -7.0f;
        public float backgroundMaxX = 7.0f;
        public float backgroundMinY = -3.0f;
        [Tooltip("World Y of the background's top edge. Camera is pushed up until its top touches this, revealing the top lane.")]
        public float backgroundTopY = 3.0f;

        [Header("Edge Safety Margin & Defensive Fill")]
        [Tooltip("Minimum inset from left/right/top background edges (world units) so phone rounding/cutouts never expose void.")]
        public float edgeMargin = 0.15f;
        [Tooltip("Bottom edge inset (world units), slightly smaller than edgeMargin so bottom-lane feet keep >=0.20 clearance on all 5 maps.")]
        public float bottomEdgeMargin = 0.08f;
        [Tooltip("Optional explicit background SpriteRenderer; auto-bound from GameManager at runtime.")]
        public SpriteRenderer backgroundRenderer;

        [Header("PvZ Intro Camera Pan")]
        public float introStartX = 2.45f;
        public float introHoldSeconds = 0.45f;
        public float introPanSeconds = 1.05f;

        public Vector3 BasePosition => new Vector3(_currentCenterX, _centerY, -10f);
        public float EffectiveMinX => backgroundMinX + Mathf.Max(0f, edgeMargin);
        public float EffectiveMaxX => backgroundMaxX - Mathf.Max(0f, edgeMargin);
        public float EffectiveMinY => backgroundMinY + Mathf.Max(0f, bottomEdgeMargin);
        public float EffectiveMaxY => backgroundTopY - Mathf.Max(0f, edgeMargin);

        private float _requiredMinY = float.NaN;
        private float _requiredMaxY = float.NaN;
        private Camera _cam;
        private int _lastW;
        private int _lastH;
        private float _currentCenterX;
        private float _centerY;
        private Coroutine _panRoutine;
        private Sprite _lastFillSprite;
        private GameObject _edgeFillGroup;
        private bool _loggedDiagnostic;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _currentCenterX = playableCenter.x;
            TryAutoBindBackground();
            ApplyFit();
        }

        private void Start()
        {
            TryAutoBindBackground();
            LogDiagnosticOnce();
        }

        private void Update()
        {
            if (Screen.width != _lastW || Screen.height != _lastH)
            {
                ApplyFit();
            }
        }

        private void TryAutoBindBackground()
        {
            if (backgroundRenderer == null)
            {
                var gm = FindAnyObjectByType<GameManager>();
                if (gm != null && gm.backgroundRenderer != null)
                    backgroundRenderer = gm.backgroundRenderer;
            }
            if (backgroundRenderer != null && backgroundRenderer.sprite != null)
            {
                BindBackground(backgroundRenderer);
            }
        }

        /// <summary>
        /// Syncs camera clamping bounds to the active background SpriteRenderer's real world bounds,
        /// rebuilds defensive edge-fill sprites behind the background, and sets Camera.backgroundColor
        /// to the average border color.
        /// </summary>
        public void BindBackground(SpriteRenderer bg)
        {
            backgroundRenderer = bg;
            if (bg != null && bg.sprite != null)
            {
                Bounds b = bg.bounds;
                if (b.size.x > 0.1f && b.size.y > 0.1f)
                {
                    backgroundMinX = b.min.x;
                    backgroundMaxX = b.max.x;
                    backgroundMinY = b.min.y;
                    backgroundTopY = b.max.y;
                }
                if (Application.isPlaying && bg.sprite != _lastFillSprite)
                {
                    _lastFillSprite = bg.sprite;
                    BuildDefensiveEdgeFill(bg);
                }
            }
            ApplyFit();
            LogDiagnosticOnce();
        }

        /// <summary>World Y range that must stay visible (6-lane maps). Pass NaN to restore the default framing.</summary>
        public void SetRequiredVerticalRange(float minY, float maxY)
        {
            _requiredMinY = minY;
            _requiredMaxY = maxY;
        }

        public void ApplyFit()
        {
            _lastW = Screen.width;
            _lastH = Screen.height;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            ApplyFitForAspect(aspect);
        }

        public void ApplyFitForAspect(float aspect)
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            float safeAspect = Mathf.Max(0.5f, aspect);

            float margin = Mathf.Max(0f, edgeMargin);
            float botMargin = Mathf.Max(0f, bottomEdgeMargin);
            float effMinX = backgroundMinX + margin;
            float effMaxX = backgroundMaxX - margin;
            float effMinY = backgroundMinY + botMargin;
            float effMaxY = backgroundTopY - margin;

            // Fall back cleanly if someone sets an oversized margin on a tiny synthetic test bound.
            if (effMaxX <= effMinX + 0.5f) { effMinX = backgroundMinX; effMaxX = backgroundMaxX; }
            if (effMaxY <= effMinY + 0.5f) { effMinY = backgroundMinY; effMaxY = backgroundTopY; }

            float bgHalfW = Mathf.Max(0.5f, (effMaxX - effMinX) * 0.5f);
            float bgHalfH = Mathf.Max(0.5f, (effMaxY - effMinY) * 0.5f);
            float maxVerticalOrtho = Mathf.Min(bgHalfH, (backgroundTopY - backgroundMinY) * 0.5f - margin);
            if (maxVerticalOrtho < 1.5f) maxVerticalOrtho = bgHalfH;
            float maxSafeWidthSize = bgHalfW / safeAspect;
            float maxSafeSize = Mathf.Min(maxVerticalOrtho, maxSafeWidthSize);

            // Frame ~60% of map width cleanly on mobile Landscape, zooming in gently if needed to keep >= edgeMargin on left/right/top.
            float halfW = playableWorldWidth * 0.5f;
            float sizeByWidth = halfW / safeAspect;
            float desiredSize = Mathf.Max(Mathf.Min(targetWorldHeight * 0.5f, sizeByWidth), minFrameSize);
            bool hasRange = !float.IsNaN(_requiredMinY) && !float.IsNaN(_requiredMaxY);
            if (hasRange) desiredSize = Mathf.Max(desiredSize, (_requiredMaxY - _requiredMinY) * 0.5f);
            _cam.orthographicSize = Mathf.Min(Mathf.Clamp(desiredSize, 1.5f, maxVerticalOrtho), maxSafeSize);

            float camHalfW = _cam.orthographicSize * safeAspect;
            _currentCenterX = ClampCenterX(playableCenter.x, camHalfW);

            // Center vertically near playableCenter.y (-0.05) so bottom-lane feet keep >=0.20 clearance on all 5 maps
            // while top edge still clears the top-lane zombie + symbol badge and stays >= edgeMargin inside backgroundTopY.
            float desiredY = hasRange ? (_requiredMinY + _requiredMaxY) * 0.5f : playableCenter.y;
            float minY = effMinY + _cam.orthographicSize;
            float maxY = effMaxY - _cam.orthographicSize;
            _centerY = (minY <= maxY) ? Mathf.Clamp(desiredY, minY, maxY) : (effMinY + effMaxY) * 0.5f;

            transform.position = BasePosition;
        }

        private float ClampCenterX(float desiredX, float camHalfW)
        {
            float effMinX = EffectiveMinX;
            float effMaxX = EffectiveMaxX;
            if (effMaxX <= effMinX + 0.5f) { effMinX = backgroundMinX; effMaxX = backgroundMaxX; }
            float minX = effMinX + camHalfW;
            float maxX = effMaxX - camHalfW;
            if (minX <= maxX) return Mathf.Clamp(desiredX, minX, maxX);
            return (effMinX + effMaxX) * 0.5f;
        }

        public void PlayIntroPan(Action onComplete)
        {
            if (_panRoutine != null) StopCoroutine(_panRoutine);
            _panRoutine = StartCoroutine(IntroPanCoroutine(onComplete));
        }

        private IEnumerator IntroPanCoroutine(Action onComplete)
        {
            // Clamp both startX and endX with edgeMargin so neither edge ever exposes void during or after intro pan.
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            float camHalfW = _cam.orthographicSize * aspect;
            float endX = ClampCenterX(playableCenter.x, camHalfW);
            float startX = ClampCenterX(introStartX, camHalfW);

            _currentCenterX = startX;
            transform.position = BasePosition;

            if (introHoldSeconds > 0f)
            {
                yield return new WaitForSeconds(introHoldSeconds);
            }

            yield return Ease.Tween(introPanSeconds, u =>
            {
                _currentCenterX = Mathf.Lerp(startX, endX, u);
                transform.position = BasePosition;
            }, Ease.OutCubic, unscaled: false);

            _currentCenterX = endX;
            transform.position = BasePosition;
            _panRoutine = null;
            onComplete?.Invoke();
        }

        private void LogDiagnosticOnce()
        {
            if (_loggedDiagnostic || !Application.isPlaying || _cam == null) return;
            _loggedDiagnostic = true;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            float halfH = _cam.orthographicSize;
            float halfW = halfH * aspect;
            Rect sa = Screen.safeArea;
            int cutouts = Screen.cutouts != null ? Screen.cutouts.Length : 0;
            Debug.Log(
                $"[Camera] screen={Screen.width}x{Screen.height} safeArea=({sa.x:F0},{sa.y:F0},{sa.width:F0},{sa.height:F0}) " +
                $"cutouts={cutouts} aspect={aspect:F4} ortho={halfH:F3} center=({_currentCenterX:F3},{_centerY:F3}) " +
                $"view=[{_currentCenterX - halfW:F3},{_currentCenterX + halfW:F3},{_centerY - halfH:F3},{_centerY + halfH:F3}] " +
                $"bg=[{backgroundMinX:F3},{backgroundMaxX:F3},{backgroundMinY:F3},{backgroundTopY:F3}] " +
                $"margin={edgeMargin:F2} bgRenderer={(backgroundRenderer != null && backgroundRenderer.sprite != null ? backgroundRenderer.sprite.name : "fallback")}");
        }

        private void BuildDefensiveEdgeFill(SpriteRenderer bg)
        {
            if (bg == null || bg.sprite == null || bg.sprite.texture == null) return;
            if (_edgeFillGroup != null) Destroy(_edgeFillGroup);

            _edgeFillGroup = new GameObject("_DefensiveEdgeFill");
            _edgeFillGroup.hideFlags = HideFlags.DontSave;
            _edgeFillGroup.transform.SetParent(bg.transform, false);

            Texture2D src = bg.sprite.texture;
            Texture2D readable = CopyReadableDownsampled(src, 64, 64);
            if (readable == null) return;

            try
            {
                int w = readable.width;
                int h = readable.height;
                Color[] leftCol = new Color[h];
                Color[] rightCol = new Color[h];
                Color[] bottomRow = new Color[w];
                Color[] topRow = new Color[w];
                Color avgSum = Color.black;
                int avgCount = 0;

                for (int y = 0; y < h; y++)
                {
                    leftCol[y] = readable.GetPixel(0, y);
                    rightCol[y] = readable.GetPixel(w - 1, y);
                    avgSum += leftCol[y] + rightCol[y];
                    avgCount += 2;
                }
                for (int x = 0; x < w; x++)
                {
                    bottomRow[x] = readable.GetPixel(x, 0);
                    topRow[x] = readable.GetPixel(x, h - 1);
                    avgSum += bottomRow[x] + topRow[x];
                    avgCount += 2;
                }
                if (_cam != null && avgCount > 0)
                {
                    Color avg = avgSum / avgCount;
                    avg.a = 1f;
                    _cam.backgroundColor = avg;
                }

                Bounds b = bg.bounds;
                int order = bg.sortingOrder - 1;
                const float pad = 3.5f;
                Vector3 invScale = new Vector3(
                    Mathf.Abs(bg.transform.lossyScale.x) > 1e-4f ? 1f / bg.transform.lossyScale.x : 1f,
                    Mathf.Abs(bg.transform.lossyScale.y) > 1e-4f ? 1f / bg.transform.lossyScale.y : 1f,
                    1f);

                SpawnEdgeStrip("FillLeft", MakeStripSprite(1, h, leftCol),
                    new Vector3(b.min.x - pad * 0.5f, b.center.y, 0f),
                    new Vector3(pad * invScale.x, (b.size.y + pad * 2f) * invScale.y, 1f), order);
                SpawnEdgeStrip("FillRight", MakeStripSprite(1, h, rightCol),
                    new Vector3(b.max.x + pad * 0.5f, b.center.y, 0f),
                    new Vector3(pad * invScale.x, (b.size.y + pad * 2f) * invScale.y, 1f), order);
                SpawnEdgeStrip("FillBottom", MakeStripSprite(w, 1, bottomRow),
                    new Vector3(b.center.x, b.min.y - pad * 0.5f, 0f),
                    new Vector3((b.size.x + pad * 2f) * invScale.x, pad * invScale.y, 1f), order);
                SpawnEdgeStrip("FillTop", MakeStripSprite(w, 1, topRow),
                    new Vector3(b.center.x, b.max.y + pad * 0.5f, 0f),
                    new Vector3((b.size.x + pad * 2f) * invScale.x, pad * invScale.y, 1f), order);
            }
            finally
            {
                Destroy(readable);
            }
        }

        private void SpawnEdgeStrip(string name, Sprite sprite, Vector3 worldPos, Vector3 targetLocalScale, int sortingOrder)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(_edgeFillGroup.transform, false);
            go.transform.position = worldPos;
            Vector3 spSize = sprite != null ? sprite.bounds.size : Vector3.one;
            go.transform.localScale = new Vector3(
                targetLocalScale.x / Mathf.Max(1e-4f, spSize.x),
                targetLocalScale.y / Mathf.Max(1e-4f, spSize.y),
                1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }

        private static Sprite MakeStripSprite(int w, int h, Color[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f, 1f, 0, SpriteMeshType.FullRect);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Texture2D CopyReadableDownsampled(Texture2D src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                return tex;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
