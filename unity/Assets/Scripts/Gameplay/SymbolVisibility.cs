using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Shared symbol visibility controller for:
    /// - Global temporary hiding (Guarantula Nấm spores 2.5s, Guarantula Sương full-yard fog 3s)
    /// - Persistent right-40% fog on Map 4-4 and 4-6 (symbols visible only in left 60% of yard).
    /// Procedural translucent overlays are created in code without external textures.
    /// </summary>
    public sealed class SymbolVisibility
    {
        public const float FogVisibleLeftFraction = 0.60f;
        public const float ShroomBossSporeSeconds = 2.5f;
        public const float FogBossFullFogSeconds = 3.0f;

        public bool FogEnabled { get; set; }
        public float GlobalHideRemaining { get; private set; }
        public string ActiveHideMode { get; private set; }
        public bool IsAllHidden => GlobalHideRemaining > 0f;

        private GameObject _globalOverlay;
        private SpriteRenderer _globalSr;
        private GameObject _fogOverlay;
        private static Sprite _whiteSprite;

        public void Reset(bool fogEnabled)
        {
            FogEnabled = fogEnabled;
            GlobalHideRemaining = 0f;
            ActiveHideMode = string.Empty;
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
            if (GlobalHideRemaining > 0f)
            {
                GlobalHideRemaining = Mathf.Max(0f, GlobalHideRemaining - Mathf.Max(0f, dt));
                if (GlobalHideRemaining <= 0f)
                {
                    ActiveHideMode = string.Empty;
                }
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
                    : new Color(0.75f, 0.80f, 0.86f, 0.55f);
            }
            else if (_globalOverlay != null)
            {
                _globalOverlay.SetActive(false);
            }

            if (FogEnabled && spawnX > loseLineX)
            {
                EnsureFogOverlay();
                float visibleMaxX = Mathf.Lerp(loseLineX, spawnX, FogVisibleLeftFraction);
                float fogWidth = (spawnX + 1.5f) - visibleMaxX;
                _fogOverlay.transform.position = new Vector3(visibleMaxX + fogWidth * 0.5f, -0.5f, 0f);
                _fogOverlay.transform.localScale = new Vector3(fogWidth, 8f, 1f);
                _fogOverlay.SetActive(true);
            }
            else if (_fogOverlay != null)
            {
                _fogOverlay.SetActive(false);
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
            _globalSr.sortingOrder = 450;
        }

        private void EnsureFogOverlay()
        {
            if (_fogOverlay != null) return;
            _fogOverlay = new GameObject("MapFogOverlay");
            var sr = _fogOverlay.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.color = new Color(0.70f, 0.76f, 0.82f, 0.48f);
            sr.sortingOrder = 440;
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

        public void Cleanup()
        {
            if (_globalOverlay != null) Object.Destroy(_globalOverlay);
            if (_fogOverlay != null) Object.Destroy(_fogOverlay);
            _globalOverlay = null;
            _fogOverlay = null;
        }
    }
}
