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

        public const float DecorativeFogAlpha = 0.24f;
        public const float GameplayFogAlpha = 0.62f;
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
            if (!FogEnabled) return false;
            float visibleMaxX = Mathf.Lerp(loseLineX, spawnX, FogVisibleLeftFraction);
            return zombieX > visibleMaxX;
        }

        private void UpdateOverlays(float loseLineX, float spawnX)
        {
            if (!Application.isPlaying) return;

            if (IsAllHidden)
            {
                EnsureGlobalOverlay();
                _globalOverlay.SetActive(true);
                _globalSr.color = ActiveHideMode == "spores"
                    ? new Color(0.55f, 0.25f, 0.70f, 0.35f)
                    : new Color(0.75f, 0.80f, 0.86f, 0.58f);
            }
            else if (_globalOverlay != null)
            {
                _globalOverlay.SetActive(false);
            }

            if (ShouldShowFogOverlay && spawnX > loseLineX)
            {
                EnsureFogOverlay();
                float visibleMaxX = Mathf.Lerp(loseLineX, spawnX, FogVisibleLeftFraction);
                // Extend slightly left of visibleMaxX for the soft feathered gradient so dense fog begins right at visibleMaxX.
                float featherMargin = 0.85f;
                float leftEdge = visibleMaxX - featherMargin;
                float fogWidth = (spawnX + 1.8f) - leftEdge;
                float driftX = Mathf.Sin(DriftPhase) * 0.22f;
                float driftY = Mathf.Cos(DriftPhase * 0.7f) * 0.12f;

                _fogOverlay.transform.position = new Vector3(leftEdge + fogWidth * 0.5f + driftX, -0.5f + driftY, 0f);
                _fogOverlay.transform.localScale = new Vector3(fogWidth, 8.2f, 1f);
                _fogSr.color = new Color(0.74f, 0.80f, 0.86f, ActiveFogAlpha);
                int fogSort = ActiveFogSortingOrder;
                _fogSr.sortingOrder = fogSort;
                _fogOverlay.SetActive(true);

                // Secondary counter-drifting mist layer (subtle on decorative stages, richer on gameplay fog stages 4-4/4-6)
                if (_fogOverlayLayer2 != null)
                {
                    float driftX2 = Mathf.Cos(DriftPhase * 0.85f) * 0.28f;
                    float driftY2 = Mathf.Sin(DriftPhase * 0.6f) * 0.16f;
                    _fogOverlayLayer2.transform.position = new Vector3(leftEdge + fogWidth * 0.52f + driftX2, -0.4f + driftY2, 0f);
                    _fogOverlayLayer2.transform.localScale = new Vector3(fogWidth * 0.96f, 7.6f, 1f);
                    float layer2Alpha = FogEnabled ? 0.34f : 0.12f;
                    _fogSr2.color = new Color(0.82f, 0.87f, 0.92f, layer2Alpha);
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
            _globalOverlay.transform.position = new Vector3(0f, -0.5f, 0f);
            _globalOverlay.transform.localScale = new Vector3(16f, 9f, 1f);
            _globalSr = _globalOverlay.AddComponent<SpriteRenderer>();
            _globalSr.sprite = GetWhiteSprite();
            _globalSr.sortingOrder = BossGlobalOverlaySortingOrder;
        }

        private void EnsureFogOverlay()
        {
            if (_fogOverlay != null) return;
            Sprite cloudSprite = GetSoftFogSprite();

            _fogOverlay = new GameObject("MapFogOverlay");
            _fogSr = _fogOverlay.AddComponent<SpriteRenderer>();
            _fogSr.sprite = cloudSprite;
            _fogSr.color = new Color(0.74f, 0.80f, 0.86f, ActiveFogAlpha);
            _fogSr.sortingOrder = ActiveFogSortingOrder;

            _fogOverlayLayer2 = new GameObject("MapFogOverlayDrift");
            _fogSr2 = _fogOverlayLayer2.AddComponent<SpriteRenderer>();
            _fogSr2.sprite = cloudSprite;
            _fogSr2.color = new Color(0.82f, 0.87f, 0.92f, 0.25f);
            _fogSr2.sortingOrder = ActiveFogSortingOrder + 1;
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
        /// Generates a soft-feathered horizontal fog bank sprite (transparent on the left edge,
        /// gently billowed misty clouds across the right) so fog never looks like a sharp solid box.
        /// </summary>
        private static Sprite GetSoftFogSprite()
        {
            if (_softFogSprite != null) return _softFogSprite;
            const int W = 128;
            const int H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                // Soft vertical fade at very top/bottom edges
                float vMask = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) * 8f);
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    // Wavy feathered left edge (~0..0.28 of width)
                    float wave = 0.05f * Mathf.Sin(v * Mathf.PI * 5f) + 0.03f * Mathf.Cos(v * Mathf.PI * 9f);
                    float edge = Mathf.SmoothStep(0.0f, 0.28f, u + wave);
                    // Subtle layered cloud billows
                    float cloud = 0.82f
                        + 0.10f * Mathf.Sin(u * Mathf.PI * 4f + v * Mathf.PI * 3f)
                        + 0.08f * Mathf.Cos(u * Mathf.PI * 7f - v * Mathf.PI * 5f);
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
            if (_globalOverlay != null) Object.Destroy(_globalOverlay);
            if (_fogOverlay != null) Object.Destroy(_fogOverlay);
            if (_fogOverlayLayer2 != null) Object.Destroy(_fogOverlayLayer2);
            _globalOverlay = null;
            _fogOverlay = null;
            _fogOverlayLayer2 = null;
        }
    }
}
