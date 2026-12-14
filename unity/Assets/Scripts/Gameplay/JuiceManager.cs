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
    /// Ultra-lightweight, zero-GC game-feel manager:
    /// - Single native Unity ParticleSystem (max 32 particles, 0 GameObject allocations per hit)
    /// - Subtle camera micro-shake (no Time.timeScale hit-stop lag!)
    /// - Lightweight floating score popups
    /// </summary>
    public class JuiceManager : MonoBehaviour
    {
        public static JuiceManager Instance { get; private set; }

        [Header("Particle Sprites (kept for compatibility)")]
        public Sprite peaParticleSprite;
        public Sprite snowParticleSprite;
        public Sprite fireParticleSprite;

        [Header("Tunables")]
        public float shakeDecay = 20f;
        public int maxTotalParticles = 32;

        private Camera _cam;
        private Vector3 _camBasePos;
        private float _shakeIntensity;
        private ParticleSystem _burstPs;
        private static Material _particleMat;

        private void Awake()
        {
            Instance = this;
            _cam = Camera.main;
            if (_cam != null) _camBasePos = _cam.transform.position;
            InitParticleSystem();
        }

        private void InitParticleSystem()
        {
            var psGo = new GameObject("PooledBurstPS");
            psGo.transform.SetParent(transform, false);
            _burstPs = psGo.AddComponent<ParticleSystem>();

            var main = _burstPs.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, maxTotalParticles);
            main.gravityModifier = 1.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);

            var emission = _burstPs.emission;
            emission.enabled = false;

            var shape = _burstPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;

            var sizeOverLife = _burstPs.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = psGo.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 320;
            if (_particleMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                _particleMat = new Material(sh);
                _particleMat.mainTexture = CreateSoftCircleTexture();
            }
            renderer.sharedMaterial = _particleMat;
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
            _shakeIntensity = Mathf.Max(_shakeIntensity, Mathf.Min(intensity, 0.14f));
        }

        public void HitStop(float unscaledDuration = 0.03f)
        {
            // Intentionally no-op: freezing Time.timeScale during rapid touch-casting feels like lag.
        }

        private ParticleSystem _firePs;

        // Fire has a separate budget so hit sparks cannot evict the trail halfway through.
        public void SpawnFireBlast(Vector3 center, Vector3? secondary)
        {
            if (!_burstPs) return;
            if (!_firePs)
            {
                _firePs = Instantiate(_burstPs, transform);
                _firePs.name = "Fire blast";
                _firePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _firePs.main;
                main.maxParticles = 192;
                main.gravityModifier = .18f;
                var shape = _firePs.shape;
                shape.enabled = false;
                var renderer = _firePs.GetComponent<ParticleSystemRenderer>();
                renderer.sortingOrder = 321;
                renderer.sortMode = ParticleSystemSortMode.OldestInFront;
            }
            Ignite(center, 1f);
            if (secondary.HasValue) StartCoroutine(SpreadFlame(center, secondary.Value));
        }

        private void Ember(Vector3 point, Vector3 velocity, float size, float life, Color color)
        {
            _firePs.Emit(new ParticleSystem.EmitParams {
                position = point, velocity = velocity, startSize = size,
                startColor = color, startLifetime = life
            }, 1);
        }

        private static readonly Color FireEdge = new Color(1f, .18f, .015f);
        private static readonly Color FireCore = new Color(1f, .91f, .36f);

        private void Ignite(Vector3 center, float scale)
        {
            Ember(center, Vector3.up * .35f, .66f * scale, .25f, Color.white);
            Ember(center, Vector3.up * .53f, 1.05f * scale, .38f, FireCore);
            Ember(center, Vector3.up * .55f, 1.46f * scale, .48f, FireEdge);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f + .14f * Mathf.Sin(i * 2.3f);
                var dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                float variation = .5f + .5f * Mathf.Sin(i * 4.7f + .4f);
                float speed = (.72f + .54f * variation) * scale;
                var velocity = dir * speed + Vector3.up * (.34f + .48f * variation);
                Ember(center, velocity * .75f, .38f * scale, .32f + .14f * variation, FireCore);
                Ember(center, velocity, .62f * scale, .39f + .18f * variation, FireEdge);
                Ember(center, dir * (1.55f * speed) + Vector3.up * .78f, .135f * scale, .61f, FireCore);
            }
        }

        private IEnumerator SpreadFlame(Vector3 from, Vector3 to)
        {
            // Damage resolves on impact. Only the visual pulse travels to the splash victim.
            const float travel = .16f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) / .065f), 1, 28);
            float start = Time.time;
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                while (Time.time - start < travel * t) yield return null;
                float bend = Mathf.Abs(to.y - from.y) > .3f ? -.2f : .1f;
                var point = Vector3.Lerp(from, to, t) + Vector3.up * (bend * Mathf.Sin(t * Mathf.PI));
                Ember(point, Vector3.up * .24f, .2f, .21f, FireCore);
                Ember(point, Vector3.up * .31f, .31f, .29f, FireEdge);
            }
            Ignite(to, .67f);
        }

        public void SpawnHitBurst(Vector3 worldPos, Color color, int count = 4, Sprite customSprite = null)
        {
            if (_burstPs == null) return;
            int emitCount = Mathf.Clamp(count, 2, 5);
            var emitParams = new ParticleSystem.EmitParams
            {
                position = worldPos,
                startColor = color,
                applyShapeToPosition = true
            };
            _burstPs.Emit(emitParams, emitCount);
        }

        public void SpawnMuzzleFlash(Vector3 worldPos, Color color)
        {
            if (_burstPs == null) return;
            var emitParams = new ParticleSystem.EmitParams
            {
                position = worldPos,
                startColor = color,
                startSize = 0.24f,
                startLifetime = 0.12f,
                velocity = Vector3.right * 1.4f
            };
            _burstPs.Emit(emitParams, 2);
        }

        public void SpawnFloatingPopup(Vector3 worldPos, string text, Color color, int fontSize = 40)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = worldPos + new Vector3(0f, 0.55f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 400;

            StartCoroutine(AnimateFloatingText(go, tm, 0.65f));
        }

        private IEnumerator AnimateFloatingText(GameObject go, TextMesh tm, float life)
        {
            Vector3 startPos = go.transform.position;
            Color c = tm.color;
            yield return Ease.Tween(life, u =>
            {
                if (go == null) return;
                go.transform.position = startPos + new Vector3(0f, u * 0.9f, 0f);
                tm.color = new Color(c.r, c.g, c.b, 1f - u * u);
            }, Ease.OutCubic, unscaled: false);
            if (go != null) Destroy(go);
        }

        internal static Texture2D CreateSoftCircleTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float r = size * 0.46f;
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
            return tex;
        }
    }
}
