using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// PvZ sun economy: sun falls from the sky periodically and pops out of Sunflowers.
    /// Tap a sun to collect it; it flies to the HUD counter.
    /// </summary>
    public class SunManager : MonoBehaviour
    {
        public static SunManager Instance { get; private set; }

        public int Sun { get; private set; }
        public event Action<int> OnSunChanged;

        public int sunValue = 25;
        public float skyIntervalMin = 8f;
        public float skyIntervalMax = 11f;
        public float sunLifetime = 9f;

        /// <summary>Screen position of the HUD sun counter (set by the HUD) — collected suns fly there.</summary>
        public Vector2 counterScreenPos = new Vector2(80, 1000);

        LaneLayout _layout;
        bool _running;
        float _skyTimer;
        readonly List<SunPickup> _suns = new List<SunPickup>();

        void Awake() { Instance = this; }

        public void Begin(LaneLayout layout, int startSun)
        {
            _layout = layout;
            ClearAll();
            Sun = startSun;
            OnSunChanged?.Invoke(Sun);
            _skyTimer = 4f;
            _running = true;
        }

        public void Stop() { _running = false; }

        public void ClearAll()
        {
            foreach (var s in _suns) if (s != null) Destroy(s.gameObject);
            _suns.Clear();
        }

        public bool TrySpend(int amount)
        {
            if (Sun < amount) return false;
            Sun -= amount;
            OnSunChanged?.Invoke(Sun);
            return true;
        }

        void Update()
        {
            if (!_running || _layout == null) return;
            _skyTimer -= Time.deltaTime;
            if (_skyTimer <= 0f)
            {
                _skyTimer = UnityEngine.Random.Range(skyIntervalMin, skyIntervalMax);
                float x = UnityEngine.Random.Range(_layout.GetColumnX(0), _layout.GetColumnX(_layout.columnCount - 1));
                SpawnSun(new Vector3(x, 3.4f, 0f), false);
            }
        }

        public void SpawnSun(Vector3 from, bool fromPlant)
        {
            var go = new GameObject("Sun");
            go.transform.position = from;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = LawnArt.Sun;
            sr.sortingOrder = 450;
            var pick = go.AddComponent<SunPickup>();
            float landY = fromPlant
                ? from.y - 0.55f
                : _layout.GetTileCenterY(UnityEngine.Random.Range(0, _layout.ActiveLaneCount));
            pick.Init(this, landY, fromPlant, sunLifetime);
            _suns.Add(pick);
        }

        /// <summary>Collect the sun under a tap. Returns true if one was collected.</summary>
        public bool TryCollectAt(Vector3 world)
        {
            SunPickup best = null; float bestD = 0.62f;
            foreach (var s in _suns)
            {
                if (s == null || s.Collected) continue;
                float d = Vector2.Distance(s.transform.position, world);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null) return false;
            Vector3 target = Camera.main != null
                ? Camera.main.ScreenToWorldPoint(new Vector3(counterScreenPos.x, counterScreenPos.y, 10f))
                : best.transform.position + Vector3.up * 3f;
            target.z = 0f;
            best.Collect(target);
            return true;
        }

        internal void Deliver(SunPickup s)
        {
            _suns.Remove(s);
            Sun += sunValue;
            OnSunChanged?.Invoke(Sun);
        }

        internal void Forget(SunPickup s) => _suns.Remove(s);
    }

    public class SunPickup : MonoBehaviour
    {
        public bool Collected { get; private set; }
        SunManager _mgr;
        float _landY, _life, _t;
        bool _fromPlant;
        Vector3 _start;
        SpriteRenderer _sr;

        public void Init(SunManager mgr, float landY, bool fromPlant, float life)
        {
            _mgr = mgr; _landY = landY; _fromPlant = fromPlant; _life = life;
            _start = transform.position;
            _sr = GetComponent<SpriteRenderer>();
            transform.localScale = Vector3.one * 0.78f;
        }

        public void Collect(Vector3 target)
        {
            Collected = true;
            Vector3 from = transform.position;
            StartCoroutine(Ease.Tween(0.45f, u =>
            {
                transform.position = Vector3.Lerp(from, target, u);
                transform.localScale = Vector3.one * Mathf.Lerp(0.78f, 0.45f, u);
            }, Ease.OutCubic, unscaled: false));
            Invoke(nameof(Arrive), 0.46f);
        }

        void Arrive() { _mgr.Deliver(this); Destroy(gameObject); }

        void Update()
        {
            transform.Rotate(0f, 0f, 40f * Time.deltaTime);
            if (Collected) return;
            _t += Time.deltaTime;

            var p = transform.position;
            if (_fromPlant)
            {
                float u = Mathf.Clamp01(_t / 0.6f);
                p.x = _start.x + u * 0.35f;
                p.y = Mathf.Lerp(_start.y, _landY, u) + Mathf.Sin(u * Mathf.PI) * 0.5f;
            }
            else if (p.y > _landY)
            {
                p.y = Mathf.Max(_landY, p.y - 1.1f * Time.deltaTime);
            }
            transform.position = p;

            float pulse = 0.78f + Mathf.Sin(Time.time * 5f) * 0.03f;
            transform.localScale = Vector3.one * pulse;

            if (_t > _life)
            {
                float a = 1f - Mathf.Clamp01((_t - _life) / 0.5f);
                if (_sr != null) _sr.color = new Color(1f, 1f, 1f, a);
                if (a <= 0f) { _mgr.Forget(this); Destroy(gameObject); }
            }
        }
    }
}
