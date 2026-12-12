using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Shared symbol visibility & fog visual controller for:
    /// - Global temporary hiding (Guarantula Nấm spores 2.5s, Guarantula Sương full-yard fog 3s)
    /// - Persistent right-40% gameplay fog on Map 4-4 and 4-6 (symbols visible only in left 60% of yard)
    /// - Light decorative ambient mist on all Map 4 stages (4-1..4-6) that drifts slowly on the right yard
    ///   without hiding symbols on 4-1, 4-2, 4-3, 4-5.
    /// Procedural soft-edged cloud overlays are created in code without modifying scenes.
    /// </summary>
    public sealed class SymbolVisibility
    {
        public const float FogVisibleLeftFraction = 0.60f;
        public const float ShroomBossSporeSeconds = 2.5f;
        public const float FogBossFullFogSeconds = 3.0f;

        public const float DecorativeFogAlpha = 0.115f;
        public const float DecorativeFogLayer2Alpha = 0.065f;
        public const float GameplayFogAlpha = 0.48f;
        public const float GameplayFogLayer2Alpha = 0.24f;
        public const float FogDriftSpeed = 0.35f;

        // Sorting order layering:
        // - Decorative mist (4-1, 4-2, 4-3, 4-5) sits ABOVE background (0) and BELOW all zombie bodies (20..100) & symbols (25..106).
        // - Gameplay occluder fog (4-4, 4-6 right 40%) sits ABOVE zombie symbols so obscured right-side symbols stay hidden.
        // - Boss full-yard fog/spores overlay sits ABOVE gameplay fog.
        public const int DecorativeMistSortingOrder = 15;
        public const int GameplayFogSortingOrder = 440;
        public const int BossGlobalOverlaySortingOrder = 450;

        public bool FogEnabled { get; set; }
        public bool DecorativeFogEnabled { get; set; }
        public float GlobalHideRemaining { get; private set; }
        public string ActiveHideMode { get; private set; }
        public bool IsAllHidden => GlobalHideRemaining > 0f;
        public bool ShouldShowFogOverlay => FogEnabled || DecorativeFogEnabled;
        public float ActiveFogAlpha => FogEnabled ? GameplayFogAlpha : (DecorativeFogEnabled ? DecorativeFogAlpha : 0f);
        public int ActiveFogSortingOrder => FogEnabled ? GameplayFogSortingOrder : (DecorativeFogEnabled ? DecorativeMistSortingOrder : 0);
        public float DriftPhase { get; private set; }

        private GameObject _globalOverlay;
        private SpriteRenderer _globalSr;
        private GameObject _fogOverlay;
        private SpriteRenderer _fogSr;
        private GameObject _fogOverlayLayer2;
        private SpriteRenderer _fogSr2;
        private static Sprite _whiteSprite;
        private static Sprite _softFogSprite;
        private static Material _fogMaterial;

        public void Reset(bool fogEnabled, bool decorativeFog = false)
        {
            FogEnabled = fogEnabled;
            DecorativeFogEnabled = decorativeFog;
            GlobalHideRemaining = 0f;
            ActiveHideMode = string.Empty;
            DriftPhase = 0f;
            UpdateOverlays(0f, 0f);
        }

        public void HideAllFor(float seconds, string mode)
        {
            if (seconds <= 0f) return;
            GlobalHideRemaining = Mathf.Max(GlobalHideRemaining, seconds);
            ActiveHideMode = string.IsNullOrEmpty(mode) ? "fog" : mode;
        }

        public void Step(float dt, float loseLineX = -4.75f, float spawnX = 3.95f)
        {
            float clampedDt = Mathf.Max(0f, dt);
            if (GlobalHideRemaining > 0f)
            {
                GlobalHideRemaining = Mathf.Max(0f, GlobalHideRemaining - clampedDt);
                if (GlobalHideRemaining <= 0f)
                {
                    ActiveHideMode = string.Empty;
                }
            }

            if (ShouldShowFogOverlay || IsAllHidden)
            {
                DriftPhase = (DriftPhase + clampedDt * FogDriftSpeed) % (Mathf.PI * 2f);
            }

            if (Application.isPlaying)
            {
                UpdateOverlays(loseLineX, spawnX);
            }
        }

        public bool ShouldHideSymbolAtX(float zombieX, float loseLineX, float spawnX)
        {
            if (IsAllHidden) return true;
            return IsHiddenByZoneFogAtX(zombieX, loseLineX, spawnX);
        }

        /// <summary>
        /// True ONLY when persistent right-40% gameplay fog (4-4 / 4-6) hides the zombie's symbol.
        /// Distinct from IsAllHidden (boss/spore global blind) so zone fog blocks targeting while
        /// global temporary hide still permits memory-based casting.
        /// </summary>
        public bool IsHiddenByZoneFogAtX(float zombieX, float loseLineX, float spawnX)
        {
            if (!FogEnabled) return false;
            float visibleMaxX = Mathf.Lerp(loseLineX, spawnX, FogVisibleLeftFraction);
            return zombieX > visibleMaxX;
        }

        private void UpdateOverlays(float loseLineX, float spawnX)
        {
            if (!Application.isPlaying) return;
            ApplyOverlayLayout(loseLineX, spawnX, float.NaN, float.NaN);
        }

        /// <summary>
        /// Updates fog overlay transforms/colors/sorting even in EditMode batchmode tests so
        /// renderer bounds, material, and sortingOrder invariants can be verified without Play Mode
        /// across arbitrary simulated camera aspect ratios.
        /// </summary>
        public bool TryBuildAndInspectFogOverlay(
            float loseLineX,
            float spawnX,
            out Bounds rendererBounds,
            out Material material,
            out int sortOrder1,
            out int sortOrder2,
            float cameraRightX = float.NaN,
            float cameraHalfHeight = float.NaN)
        {
            ApplyOverlayLayout(loseLineX, spawnX, cameraRightX, cameraHalfHeight);
            if (_fogSr != null)
            {
                rendererBounds = _fogSr.bounds;
                material = _fogSr.sharedMaterial;
                sortOrder1 = _fogSr.sortingOrder;
                sortOrder2 = _fogSr2 != null ? _fogSr2.sortingOrder : -1;
                return true;
            }
            rendererBounds = default;
            material = null;
            sortOrder1 = -1;
            sortOrder2 = -1;
            return false;
        }

        private void ApplyOverlayLayout(float loseLineX, float spawnX, float overrideCameraRightX, float overrideCameraHalfH)
        {
            float camRightX = overrideCameraRightX;
            float camHalfH = overrideCameraHalfH;
            if (float.IsNaN(camRightX) || float.IsNaN(camHalfH))
            {
                var cam = Camera.main;
                if (cam != null && cam.orthographic)
                {
                    if (float.IsNaN(camHalfH)) camHalfH = cam.orthographicSize;
                    if (float.IsNaN(camRightX)) camRightX = cam.transform.position.x + cam.orthographicSize * cam.aspect;
                }
            }

            if (IsAllHidden)
            {
                EnsureGlobalOverlay();
                _globalOverlay.SetActive(true);
                _globalSr.color = ActiveHideMode == "spores"
                    ? new Color(0.55f, 0.25f, 0.70f, 0.35f)
                    : new Color(0.78f, 0.84f, 0.90f, 0.64f);
            }
            else if (_globalOverlay != null)
            {
                _globalOverlay.SetActive(false);
            }

            if (ShouldShowFogOverlay && spawnX > loseLineX)
            {
                EnsureFogOverlay();
                float visibleMaxX = Mathf.Lerp(loseLineX, spawnX, FogVisibleLeftFraction);
                // Soft wavy feather begins 0.50 wu left of visibleMaxX and reaches full opacity just past visibleMaxX.
                float featherMargin = 0.50f;
                float leftEdge = visibleMaxX - featherMargin;
                // Extend right edge past BOTH spawnX+1.8 and the visible camera right edge (+0.6 margin for drift)
                // so ultra-wide viewports (20:9, 2.2:1 Free Aspect) never expose an unfogged right strip.
                float minRight = spawnX + 1.8f;
                float rightEdge = float.IsNaN(camRightX) ? minRight : Mathf.Max(minRight, camRightX + 0.6f);
                float fogWidth = rightEdge - leftEdge;
                float fogHeight = float.IsNaN(camHalfH) ? 6.4f : Mathf.Max(6.4f, camHalfH * 2.25f);
                float driftX = Mathf.Sin(DriftPhase) * 0.16f;
                float driftY = Mathf.Cos(DriftPhase * 0.7f) * 0.08f;

                // _softFogSprite is 1.0 x 1.0 world units (128x128 @ 128 PPU)
                _fogOverlay.transform.position = new Vector3(leftEdge + fogWidth * 0.5f + driftX, driftY, 0f);
                _fogOverlay.transform.localScale = new Vector3(fogWidth, fogHeight, 1f);
                _fogSr.color = new Color(0.78f, 0.84f, 0.90f, ActiveFogAlpha);
                int fogSort = ActiveFogSortingOrder;
                _fogSr.sortingOrder = fogSort;
                _fogOverlay.SetActive(true);

                // Secondary counter-drifting mist layer for billowing depth
                if (_fogOverlayLayer2 != null)
                {
                    float driftX2 = Mathf.Cos(DriftPhase * 0.85f) * 0.22f;
                    float driftY2 = Mathf.Sin(DriftPhase * 0.6f) * 0.10f;
                    _fogOverlayLayer2.transform.position = new Vector3(leftEdge + fogWidth * 0.52f + driftX2, 0.05f + driftY2, 0f);
                    _fogOverlayLayer2.transform.localScale = new Vector3(fogWidth * 0.98f, fogHeight * 0.96f, 1f);
                    float layer2Alpha = FogEnabled ? GameplayFogLayer2Alpha : DecorativeFogLayer2Alpha;
                    _fogSr2.color = new Color(0.86f, 0.91f, 0.96f, layer2Alpha);
                    _fogSr2.sortingOrder = fogSort + 1;
                    _fogOverlayLayer2.SetActive(true);
                }
            }
            else
            {
                if (_fogOverlay != null) _fogOverlay.SetActive(false);
                if (_fogOverlayLayer2 != null) _fogOverlayLayer2.SetActive(false);
            }
        }

        private void EnsureGlobalOverlay()
        {
            if (_globalOverlay != null) return;
            _globalOverlay = new GameObject("SymbolVisibilityOverlay");
            _globalOverlay.transform.position = new Vector3(0f, 0f, 0f);
            _globalOverlay.transform.localScale = new Vector3(16f, 9f, 1f);
            _globalSr = _globalOverlay.AddComponent<SpriteRenderer>();
            _globalSr.sprite = GetWhiteSprite();
            _globalSr.sharedMaterial = GetFogMaterial();
            _globalSr.sortingOrder = BossGlobalOverlaySortingOrder;
        }

        private void EnsureFogOverlay()
        {
            if (_fogOverlay != null) return;
            Sprite cloudSprite = GetSoftFogSprite();
            Material fogMat = GetFogMaterial();

            _fogOverlay = new GameObject("MapFogOverlay");
            _fogSr = _fogOverlay.AddComponent<SpriteRenderer>();
            _fogSr.sprite = cloudSprite;
            _fogSr.sharedMaterial = fogMat;
            _fogSr.color = new Color(0.78f, 0.84f, 0.90f, ActiveFogAlpha);
            _fogSr.sortingOrder = ActiveFogSortingOrder;

            _fogOverlayLayer2 = new GameObject("MapFogOverlayDrift");
            _fogSr2 = _fogOverlayLayer2.AddComponent<SpriteRenderer>();
            _fogSr2.sprite = cloudSprite;
            _fogSr2.sharedMaterial = fogMat;
            _fogSr2.color = new Color(0.86f, 0.91f, 0.96f, GameplayFogLayer2Alpha);
            _fogSr2.sortingOrder = ActiveFogSortingOrder + 1;
        }

        private static Material GetFogMaterial()
        {
            if (_fogMaterial != null) return _fogMaterial;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                _fogMaterial = new Material(sh) { name = "MapFogUnlitSpriteMat" };
            }
            return _fogMaterial;
        }

        private static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _whiteSprite;
        }

        /// <summary>
        /// Generates a 1.0x1.0 world-unit (128x128 @ 128 PPU) soft-feathered horizontal fog bank sprite:
        /// transparent on the left edge, gently billowed misty clouds across the right with full [0..1] alpha.
        /// Note: Unity's Mathf.SmoothStep(from, to, t) interpolates values from->to (unlike GLSL smoothstep(edge0, edge1, x)),
        /// so we always use Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x)).
        /// </summary>
        private static Sprite GetSoftFogSprite()
        {
            if (_softFogSprite != null) return _softFogSprite;
            const int W = 128;
            const int H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                // Soft vertical fade only at the outermost 5% top/bottom so all 5 lanes stay covered
                float vMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.05f, Mathf.Min(v, 1f - v)));
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    // Wavy feathered left edge across u in [0..0.22] -> smoothly ramps 0..1 (NOT clamped to 0.22!)
                    float wave = 0.04f * Mathf.Sin(v * Mathf.PI * 5f) + 0.025f * Mathf.Cos(v * Mathf.PI * 9f);
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0f, 0.22f, u + wave));
                    // Layered cloud billows (0.76..1.00)
                    float cloud = 0.86f
                        + 0.08f * Mathf.Sin(u * Mathf.PI * 4f + v * Mathf.PI * 3f)
                        + 0.06f * Mathf.Cos(u * Mathf.PI * 7f - v * Mathf.PI * 5f);
                    float alpha = Mathf.Clamp01(edge * vMask * cloud);
                    px[y * W + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            _softFogSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);
            return _softFogSprite;
        }

        public void Cleanup()
        {
            if (_globalOverlay != null)
            {
                if (Application.isPlaying) Object.Destroy(_globalOverlay); else Object.DestroyImmediate(_globalOverlay);
            }
            if (_fogOverlay != null)
            {
                if (Application.isPlaying) Object.Destroy(_fogOverlay); else Object.DestroyImmediate(_fogOverlay);
            }
            if (_fogOverlayLayer2 != null)
            {
                if (Application.isPlaying) Object.Destroy(_fogOverlayLayer2); else Object.DestroyImmediate(_fogOverlayLayer2);
            }
            _globalOverlay = null;
            _fogOverlay = null;
            _fogOverlayLayer2 = null;
        }
    }
}
