using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// PvZ seed bank: sun counter + hero packet + buyable seed packets with cost, cooldown shade,
    /// unaffordable dimming and a lifted "selected" state. Built at runtime inside the wood board.
    /// </summary>
    public class SeedBankUI : MonoBehaviour
    {
        const float PacketW = 88f, PacketH = 100f, SunW = 104f, Gap = 6f;

        class Packet
        {
            public SupportPlantKind kind;
            public RectTransform rt;
            public Image bg, icon, shade;
            public Text cost;
        }

        GameplayHUD _hud;
        RectTransform _board;
        Text _sunText;
        RectTransform _sunIcon;
        readonly List<Packet> _packets = new List<Packet>();
        int _builtForLevel = -1;
        float _sunPunch;

        public static SeedBankUI Attach(GameplayHUD hud)
        {
            if (hud.activePlantIcon == null) return null;
            var heroPacket = hud.activePlantIcon.transform.parent as RectTransform;
            var board = heroPacket != null ? heroPacket.parent as RectTransform : null;
            if (board == null) return null;
            var ui = board.gameObject.AddComponent<SeedBankUI>();
            ui._hud = hud;
            ui._board = board;
            ui.BuildSun();
            if (hud.plantNameText != null) hud.plantNameText.gameObject.SetActive(false);
            heroPacket.anchoredPosition = new Vector2(SunW + 10f, 0f);
            return ui;
        }

        void BuildSun()
        {
            var slot = New("SunSlot", _board);
            slot.anchorMin = slot.anchorMax = new Vector2(0, 0.5f);
            slot.pivot = new Vector2(0, 0.5f);
            slot.anchoredPosition = new Vector2(10, 0);
            slot.sizeDelta = new Vector2(SunW - 6, PacketH);

            _sunIcon = New("SunIcon", slot);
            _sunIcon.anchorMin = _sunIcon.anchorMax = new Vector2(0.5f, 1f);
            _sunIcon.pivot = new Vector2(0.5f, 1f);
            _sunIcon.anchoredPosition = new Vector2(0, 4);
            _sunIcon.sizeDelta = new Vector2(70, 70);
            var si = _sunIcon.gameObject.AddComponent<Image>();
            si.sprite = LawnArt.Sun; si.raycastTarget = false;

            var pill = New("SunPill", slot);
            pill.anchorMin = new Vector2(0.06f, 0f); pill.anchorMax = new Vector2(0.94f, 0f);
            pill.pivot = new Vector2(0.5f, 0f);
            pill.anchoredPosition = new Vector2(0, 4); pill.sizeDelta = new Vector2(0, 34);
            var pi = pill.gameObject.AddComponent<Image>();
            pi.sprite = PvZHudSkin.Packet(); pi.type = Image.Type.Sliced; pi.raycastTarget = false;

            var txt = New("SunText", pill);
            txt.anchorMin = Vector2.zero; txt.anchorMax = Vector2.one; txt.offsetMin = txt.offsetMax = Vector2.zero;
            _sunText = txt.gameObject.AddComponent<Text>();
            _sunText.font = _hud.levelTitleText != null ? _hud.levelTitleText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _sunText.fontStyle = FontStyle.Bold; _sunText.fontSize = 28; _sunText.alignment = TextAnchor.MiddleCenter;
            _sunText.color = new Color32(50, 30, 10, 255); _sunText.raycastTarget = false;
            _sunText.text = "50";
        }

        void BuildPackets(List<SupportPlantKind> kinds)
        {
            foreach (var p in _packets) if (p.rt != null) Destroy(p.rt.gameObject);
            _packets.Clear();
            float x0 = SunW + 10f + PacketW + Gap + 8f;
            for (int i = 0; i < kinds.Count; i++)
            {
                var p = new Packet { kind = kinds[i] };
                p.rt = New("Seed_" + kinds[i], _board);
                p.rt.anchorMin = p.rt.anchorMax = new Vector2(0, 0.5f);
                p.rt.pivot = new Vector2(0, 0.5f);
                p.rt.anchoredPosition = new Vector2(x0 + i * (PacketW + Gap), 0);
                p.rt.sizeDelta = new Vector2(PacketW, PacketH);
                p.bg = p.rt.gameObject.AddComponent<Image>();
                p.bg.sprite = PvZHudSkin.Packet(); p.bg.type = Image.Type.Sliced;
                var btn = p.rt.gameObject.AddComponent<Button>();
                var kind = kinds[i];
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
                    if (PlantingController.Instance != null) PlantingController.Instance.Select(kind);
                });
                p.rt.gameObject.AddComponent<PressSquish>();

                var ic = New("Icon", p.rt);
                ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 1f); ic.pivot = new Vector2(0.5f, 1f);
                ic.anchoredPosition = new Vector2(0, -6); ic.sizeDelta = new Vector2(64, 64);
                p.icon = ic.gameObject.AddComponent<Image>();
                p.icon.sprite = IconFor(kind); p.icon.preserveAspect = true; p.icon.raycastTarget = false;

                var ct = New("Cost", p.rt);
                ct.anchorMin = new Vector2(0, 0); ct.anchorMax = new Vector2(1, 0); ct.pivot = new Vector2(0.5f, 0);
                ct.anchoredPosition = new Vector2(0, 4); ct.sizeDelta = new Vector2(0, 28);
                p.cost = ct.gameObject.AddComponent<Text>();
                p.cost.font = _sunText.font; p.cost.fontStyle = FontStyle.Bold; p.cost.fontSize = 24;
                p.cost.alignment = TextAnchor.MiddleCenter; p.cost.color = new Color32(50, 30, 10, 255); p.cost.raycastTarget = false;
                p.cost.text = SupportPlantCatalog.Get(kind).cost.ToString();

                var sh = New("Cooldown", p.rt);
                sh.anchorMin = Vector2.zero; sh.anchorMax = Vector2.one; sh.offsetMin = new Vector2(3, 3); sh.offsetMax = new Vector2(-3, -3);
                p.shade = sh.gameObject.AddComponent<Image>();
                p.shade.color = new Color(0f, 0f, 0f, 0.5f);
                p.shade.type = Image.Type.Filled; p.shade.fillMethod = Image.FillMethod.Vertical; p.shade.fillOrigin = (int)Image.OriginVertical.Top;
                p.shade.raycastTarget = false;

                _packets.Add(p);
            }
            _board.sizeDelta = new Vector2(x0 + kinds.Count * (PacketW + Gap) + 8f, _board.sizeDelta.y);
        }

        Sprite IconFor(SupportPlantKind k)
        {
            switch (k)
            {
                case SupportPlantKind.Sunflower: return LawnArt.Sunflower;
                case SupportPlantKind.WallNut: return LawnArt.WallNut(0);
                case SupportPlantKind.CherryBomb: return LawnArt.CherryBomb;
                case SupportPlantKind.Peashooter:
                    if (_hud.gameManager != null)
                        foreach (var lv in _hud.gameManager.levels)
                            if (lv != null && lv.plant != null && lv.plant.plantType == PlantType.Peashooter) return lv.plant.defaultSprite;
                    break;
            }
            return null;
        }

        void OnEnable()
        {
            if (SunManager.Instance != null) SunManager.Instance.OnSunChanged += OnSun;
        }

        void OnDisable()
        {
            if (SunManager.Instance != null) SunManager.Instance.OnSunChanged -= OnSun;
        }

        void OnSun(int v)
        {
            if (_sunText != null) _sunText.text = v.ToString();
            _sunPunch = 0.25f;
        }

        void Update()
        {
            var pc = PlantingController.Instance;
            var gm = _hud != null ? _hud.gameManager : null;
            if (pc == null || gm == null) return;

            // (re)build packets when a level starts
            if (gm.CurrentLevelIndex != _builtForLevel && pc.Packets != null && pc.Packets.Count > 0)
            {
                _builtForLevel = gm.CurrentLevelIndex;
                BuildPackets(pc.Packets);
                if (SunManager.Instance != null) { SunManager.Instance.OnSunChanged -= OnSun; SunManager.Instance.OnSunChanged += OnSun; OnSun(SunManager.Instance.Sun); }
            }

            if (SunManager.Instance != null && _sunIcon != null)
            {
                SunManager.Instance.counterScreenPos = RectTransformUtility.WorldToScreenPoint(null, _sunIcon.position);
                _sunPunch = Mathf.Max(0f, _sunPunch - Time.unscaledDeltaTime);
                _sunIcon.localScale = Vector3.one * (1f + _sunPunch * 0.8f);
                _sunIcon.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 30f);
            }

            foreach (var p in _packets)
            {
                float cd = pc.CooldownRemaining01(p.kind);
                bool afford = pc.CanAfford(p.kind);
                bool sel = pc.Selected == p.kind;
                p.shade.fillAmount = cd;
                Color tint = (afford && cd <= 0f) ? Color.white : new Color(0.62f, 0.62f, 0.62f);
                p.bg.color = sel ? new Color(1f, 1f, 0.6f) : tint;
                p.icon.color = tint;
                p.cost.color = afford ? new Color32(50, 30, 10, 255) : new Color32(170, 20, 20, 255);
                var pos = p.rt.anchoredPosition;
                pos.y = Mathf.Lerp(pos.y, sel ? 10f : 0f, Time.unscaledDeltaTime * 14f);
                p.rt.anchoredPosition = pos;
            }
        }

        static RectTransform New(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
