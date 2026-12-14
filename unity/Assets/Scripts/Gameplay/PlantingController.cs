using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Seed packet selection + placing support plants on the lawn grid. Also routes taps to sun pickup.
    /// TouchDrawCanvas asks <see cref="HandlePointerDown"/> first; if it returns true the tap is consumed
    /// and no drawing stroke starts.
    /// </summary>
    public class PlantingController : MonoBehaviour
    {
        public static PlantingController Instance { get; private set; }

        public SupportPlantKind? Selected { get; private set; }
        public List<SupportPlantKind> Packets { get; private set; } = new List<SupportPlantKind>();
        public event Action OnChanged;

        LaneLayout _layout;
        PlantContext _ctx;
        Camera _cam;
        readonly Dictionary<SupportPlantKind, float> _readyAt = new Dictionary<SupportPlantKind, float>();
        readonly List<SpriteRenderer> _highlights = new List<SpriteRenderer>();
        bool _active;

        void Awake() { Instance = this; }

        public void Begin(LaneLayout layout, PlantContext ctx, List<SupportPlantKind> packets)
        {
            _layout = layout; _ctx = ctx; _cam = Camera.main;
            Packets = packets;
            _readyAt.Clear();
            // PvZ: cheap plants start ready, expensive ones start on cooldown.
            foreach (var k in packets)
            {
                var spec = SupportPlantCatalog.Get(k);
                _readyAt[k] = Time.time + (spec.cost >= 150 ? spec.cooldown * 0.5f : 0f);
            }
            Selected = null;
            _active = true;
            ShowHighlights(false);
            OnChanged?.Invoke();
        }

        public void Stop() { _active = false; Selected = null; ShowHighlights(false); OnChanged?.Invoke(); }

        public float CooldownRemaining01(SupportPlantKind k)
        {
            if (!_readyAt.TryGetValue(k, out var t)) return 0f;
            float cd = Mathf.Max(0.01f, SupportPlantCatalog.Get(k).cooldown);
            return Mathf.Clamp01((t - Time.time) / cd);
        }

        public bool IsReady(SupportPlantKind k) => CooldownRemaining01(k) <= 0f;
        public bool CanAfford(SupportPlantKind k) => SunManager.Instance != null && SunManager.Instance.Sun >= SupportPlantCatalog.Get(k).cost;

        public void Select(SupportPlantKind k)
        {
            if (!_active) return;
            if (Selected == k) { Selected = null; }
            else if (IsReady(k) && CanAfford(k)) { Selected = k; }
            ShowHighlights(Selected != null);
            OnChanged?.Invoke();
        }

        public void CancelSelection()
        {
            if (Selected == null) return;
            Selected = null;
            ShowHighlights(false);
            OnChanged?.Invoke();
        }

        public bool HandlePointerDown(Vector2 screenPos)
        {
            if (!_active) return false;
            if (_cam == null) _cam = Camera.main;
            Vector3 world = _cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 10f));
            world.z = 0f;

            if (SunManager.Instance != null && SunManager.Instance.TryCollectAt(world)) return true;
            if (Selected == null) return false;

            var kind = Selected.Value;
            if (_layout.TryGetCell(world, out int lane, out int col) && SupportPlant.IsCellFree(lane, col)
                && SunManager.Instance.TrySpend(SupportPlantCatalog.Get(kind).cost))
            {
                Spawn(kind, lane, col);
                _readyAt[kind] = Time.time + SupportPlantCatalog.Get(kind).cooldown;
            }
            CancelSelection();
            return true;
        }

        void Spawn(SupportPlantKind kind, int lane, int col)
        {
            var go = new GameObject("Plant_" + kind);
            go.transform.position = _layout.GetCellPosition(lane, col);
            var p = go.AddComponent<SupportPlant>();
            p.Init(kind, lane, col, _layout.GetSortingOrderForLane(lane, 4), _ctx);
            if (JuiceManager.Instance != null) JuiceManager.Instance.SpawnHitBurst(go.transform.position, new Color(0.55f, 0.4f, 0.2f), 5);
            if (_ctx != null && _ctx.plantSfx != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(_ctx.plantSfx);
        }

        void ShowHighlights(bool show)
        {
            foreach (var h in _highlights) if (h != null) h.gameObject.SetActive(false);
            if (!show || _layout == null) return;
            int i = 0;
            for (int lane = 0; lane < _layout.ActiveLaneCount; lane++)
            {
                for (int col = 0; col < _layout.columnCount; col++)
                {
                    if (!SupportPlant.IsCellFree(lane, col)) continue;
                    if (i >= _highlights.Count)
                    {
                        var go = new GameObject("CellHighlight");
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = ProceduralArt.CellHighlight();
                        sr.sortingOrder = 3;
                        _highlights.Add(sr);
                    }
                    var h = _highlights[i++];
                    h.gameObject.SetActive(true);
                    h.transform.position = new Vector3(_layout.GetColumnX(col), _layout.GetTileCenterY(lane), 0f);
                    h.transform.localScale = new Vector3(_layout.columnWidth * 0.94f, _layout.rowHeight * 0.94f, 1f);
                }
            }
        }

        void Update()
        {
            if (Selected == null) return;
            float a = 0.35f + Mathf.PingPong(Time.time * 1.6f, 0.35f);
            foreach (var h in _highlights) if (h != null && h.gameObject.activeSelf) h.color = new Color(1f, 1f, 0.75f, a);
        }
    }
}
