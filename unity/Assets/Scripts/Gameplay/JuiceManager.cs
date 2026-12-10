using System;
using System.Collections;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public static class Ease
    {
        public static float OutCubic(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
        {
            if (duration <= 0f)
            {
                apply(1f);
                yield break;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }
    }

    /// <summary>
    /// Centralized game-feel & juice system: camera micro-shake, brief hit-stop,
    /// 2D sprite particle bursts (pea/snow/fire), and floating score/combo popups.
    /// </summary>
    public class JuiceManager : MonoBehaviour
    {
        public static JuiceManager Instance { get; private set; }

        [Header("Particle Sprites")]
        public Sprite peaParticleSprite;
        public Sprite snowParticleSprite;
        public Sprite fireParticleSprite;

        [Header("Tunables")]
        public float shakeDecay = 18f;
        public float hitStopTimeScale = 0.08f;

        private Camera _cam;
        private Vector3 _camBasePos;
        private float _shakeIntensity;
        private Coroutine _hitStopRoutine;
        private static Sprite _softDotSprite;

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            if (_cam != null) _camBasePos = _cam.transform.position;
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            if (_shakeIntensity > 0.001f)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * _shakeIntensity;
                _cam.transform.position = _camBasePos + new Vector3(offset.x, offset.y, 0f);
                _shakeIntensity = Mathf.Lerp(_shakeIntensity, 0f, Time.unscaledDeltaTime * shakeDecay);
            }
            else if (_shakeIntensity > 0f)
            {
                _shakeIntensity = 0f;
                _cam.transform.position = _camBasePos;
            }
            else
            {
                _camBasePos = _cam.transform.position;
            }
        }

        public void Shake(float intensity)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
        }

        public void HitStop(float unscaledDuration = 0.045f)
        {
            if (Time.timeScale <= 0.01f) return; // Don't fight Pause
            if (_hitStopRoutine != null) StopCoroutine(_hitStopRoutine);
            _hitStopRoutine = StartCoroutine(HitStopCoroutine(unscaledDuration));
        }

        private IEnumerator HitStopCoroutine(float duration)
        {
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(duration);
            // Only restore if not paused
            if (Mathf.Approximately(Time.timeScale, hitStopTimeScale))
            {
                Time.timeScale = 1f;
            }
            _hitStopRoutine = null;
        }

        public void SpawnHitBurst(Vector3 worldPos, Color color, int count = 10, Sprite customSprite = null)
        {
            Sprite sp = customSprite != null ? customSprite : GetOrCreateSoftDotSprite();
            // Auto-normalize particle scale based on sprite pixel height so 11px pea drops and 74px fire puffs both look crisp
            float refHeight = sp != null ? Mathf.Max(8f, sp.rect.height) : 32f;
            float baseScale = Mathf.Clamp(22f / refHeight, 0.35f, 1.5f);

            for (int i = 0; i < count; i++)
            {
                var p = new GameObject("FxParticle");
                p.transform.position = worldPos;
                var sr = p.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.color = color;
                sr.sortingOrder = 320;
                float size = baseScale * UnityEngine.Random.Range(0.75f, 1.35f);
                p.transform.localScale = Vector3.one * size;

                Vector2 vel = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(2.0f, 5.2f);
                vel.y += 1.4f;
                StartCoroutine(AnimateParticle(p, sr, vel, UnityEngine.Random.Range(0.28f, 0.48f)));
            }
        }

        public void SpawnMuzzleFlash(Vector3 worldPos, Color color)
        {
            var go = new GameObject("MuzzleFlash");
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetOrCreateSoftDotSprite();
            sr.color = color;
            sr.sortingOrder = 310;
            StartCoroutine(AnimateFlash(go, sr, 0.14f));
        }

        public void SpawnFloatingPopup(Vector3 worldPos, string text, Color color, int fontSize = 42)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = worldPos + new Vector3(0f, 0.6f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = 0.085f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 400;

            StartCoroutine(AnimateFloatingText(go, tm, 0.75f));
        }

        private IEnumerator AnimateParticle(GameObject go, SpriteRenderer sr, Vector2 velocity, float life)
        {
            float t = 0f;
            Color baseCol = sr.color;
            Vector3 startScale = go.transform.localScale;
            while (t < life && go != null)
            {
                float dt = Time.deltaTime;
                t += dt;
                velocity.y -= 9.5f * dt;
                go.transform.position += (Vector3)(velocity * dt);
                float u = t / life;
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - u);
                go.transform.localScale = startScale * (1f - u * 0.5f);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private IEnumerator AnimateFlash(GameObject go, SpriteRenderer sr, float life)
        {
            Color c = sr.color;
            yield return Ease.Tween(life, u =>
            {
                if (go == null) return;
                float s = Mathf.Lerp(0.35f, 1.15f, u);
                go.transform.localScale = Vector3.one * s;
                sr.color = new Color(c.r, c.g, c.b, 1f - u);
            }, Ease.OutCubic, unscaled: false);
            if (go != null) Destroy(go);
        }

        private IEnumerator AnimateFloatingText(GameObject go, TextMesh tm, float life)
        {
            Vector3 startPos = go.transform.position;
            Color c = tm.color;
            yield return Ease.Tween(life, u =>
            {
                if (go == null) return;
                go.transform.position = startPos + new Vector3(0f, u * 1.1f, 0f);
                float scale = u < 0.2f ? Mathf.Lerp(0.5f, 1.15f, u / 0.2f) : Mathf.Lerp(1.15f, 0.9f, (u - 0.2f) / 0.8f);
                go.transform.localScale = Vector3.one * scale;
                tm.color = new Color(c.r, c.g, c.b, 1f - Mathf.Pow(u, 2f));
            }, Ease.OutCubic, unscaled: false);
            if (go != null) Destroy(go);
        }

        private static Sprite GetOrCreateSoftDotSprite()
        {
            if (_softDotSprite != null) return _softDotSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float r = size * 0.48f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / r;
                    float a = Mathf.Clamp01(1f - d * d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _softDotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _softDotSprite;
        }
    }
}
