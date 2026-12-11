using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Code-only cartoon skin for the gameplay HUD (PvZ-like): procedurally generated 9-sliced
    /// sprites (wood board, stone dialog, glossy green buttons, seed packet, meter frame),
    /// a new layout, chunky outlined text and press-squish buttons. No image assets required.
    /// </summary>
    public static class PvZHudSkin
    {
        // ---------- palette ----------
        static readonly Color WoodTop = new Color32(170, 104, 52, 255);
        static readonly Color WoodBottom = new Color32(112, 62, 28, 255);
        static readonly Color WoodEdge = new Color32(58, 30, 12, 255);
        static readonly Color StoneTop = new Color32(118, 124, 138, 255);
        static readonly Color StoneBottom = new Color32(74, 78, 92, 255);
        static readonly Color StoneEdge = new Color32(30, 32, 40, 255);
        static readonly Color GreenTop = new Color32(150, 222, 72, 255);
        static readonly Color GreenBottom = new Color32(52, 140, 28, 255);
        static readonly Color GreenEdge = new Color32(22, 64, 12, 255);
        static readonly Color PacketTop = new Color32(250, 240, 200, 255);
        static readonly Color PacketBottom = new Color32(222, 200, 140, 255);
        static readonly Color PacketEdge = new Color32(96, 70, 30, 255);
        static readonly Color MeterTop = new Color32(52, 40, 30, 255);
        static readonly Color MeterBottom = new Color32(28, 20, 14, 255);
        static readonly Color TextCream = new Color32(255, 246, 214, 255);
        static readonly Color TextDark = new Color32(40, 22, 8, 255);

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static void Apply(GameplayHUD hud)
        {
            if (hud == null) return;
            Font font = hud.levelTitleText != null ? hud.levelTitleText.font : null;

            // --- Seed bank (top-left): real PvZ wood board + seed packet + plant name ---
            RectTransform seedBank = hud.activePlantIcon != null ? hud.activePlantIcon.transform.parent as RectTransform : null;
            if (seedBank != null)
            {
                Place(seedBank, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(330, 116));
                Skin(seedBank.gameObject, Wood(), Color.white);

                var packet = NewChild("SeedPacket", seedBank);
                Place(packet, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(84, 96));
                Skin(packet.gameObject, Packet(), Color.white);
                packet.SetSiblingIndex(0);

                var icon = hud.activePlantIcon.rectTransform;
                icon.SetParent(packet, false);
                Place(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(70, 70));
                hud.activePlantIcon.preserveAspect = true;

                var nameText = NewText("PlantName", seedBank, font, 30, TextCream, TextAnchor.MiddleLeft);
                Place(nameText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                nameText.rectTransform.offsetMin = new Vector2(112, 14);
                nameText.rectTransform.offsetMax = new Vector2(-14, -14);
                hud.plantNameText = nameText;
            }

            // --- Level label: bottom-right, left of the flag meter (PvZ "MÀN 1-1") ---
            if (hud.levelTitleText != null)
            {
                var lt = hud.levelTitleText.rectTransform;
                var safe = hud.flagMeterFill != null ? hud.flagMeterFill.transform.parent.parent as RectTransform : lt.parent as RectTransform;
                lt.SetParent(safe, false);
                Place(lt, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-470, 20), new Vector2(260, 60));
                StyleText(hud.levelTitleText, 38, new Color32(255, 226, 90, 255), TextAnchor.MiddleRight);
            }

            // --- Flag meter: real PvZ FlagMeter empty + full green bar ---
            if (hud.flagMeterFill != null)
            {
                var assets = PvZUiAssets.Instance;
                var meter = hud.flagMeterFill.transform.parent as RectTransform;
                Place(meter, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 22), new Vector2(430, 68));
                var mImg = meter.GetComponent<Image>();
                if (mImg == null) mImg = meter.gameObject.AddComponent<Image>();
                if (assets != null && assets.flagMeterEmpty != null)
                {
                    mImg.sprite = assets.flagMeterEmpty;
                    mImg.type = Image.Type.Simple;
                    mImg.color = Color.white;
                }
                else
                {
                    Skin(meter.gameObject, Meter(), Color.white);
                }

                var fillRt = hud.flagMeterFill.rectTransform;
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
                hud.flagMeterFill.sprite = (assets != null && assets.flagMeterFull != null)
                    ? assets.flagMeterFull
                    : Rounded("meterfill", 64, 14, 0, GreenTop, GreenBottom, GreenEdge, 0.35f, false);
                hud.flagMeterFill.type = Image.Type.Filled;
                hud.flagMeterFill.fillMethod = Image.FillMethod.Horizontal;
                hud.flagMeterFill.fillOrigin = (int)Image.OriginHorizontal.Right;
                hud.flagMeterFill.color = Color.white;
            }

            // --- Top-right buttons ---
            if (hud.pauseButton != null) StyleButton(hud.pauseButton, new Vector2(-16, -12), new Vector2(170, 68), 30);
            if (hud.muteButton != null) StyleButton(hud.muteButton, new Vector2(-198, -12), new Vector2(170, 68), 26);

            // --- Dialogs ---
            var uiAssets = PvZUiAssets.Instance;
            StyleDialog(hud.pausePanel, uiAssets != null && uiAssets.stoneDialog != null ? uiAssets.stoneDialog : Stone(), new Color32(160, 255, 90, 255), useSimpleSprite: uiAssets != null && uiAssets.stoneDialog != null);
            StyleDialog(hud.victoryPanel, uiAssets != null && uiAssets.victoryBack != null ? uiAssets.victoryBack : Wood(), new Color32(255, 226, 90, 255), useSimpleSprite: uiAssets != null && uiAssets.victoryBack != null);
            StyleDialog(hud.gameOverPanel, null, Color.white, useSimpleSprite: false);
            if (hud.victoryScoreText != null) StyleText(hud.victoryScoreText, 40, TextCream, TextAnchor.MiddleCenter);
        }

        // ---------- element styling ----------

        static void StyleButton(Button b, Vector2 pos, Vector2 size, int fontSize)
        {
            var rt = (RectTransform)b.transform;
            Place(rt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), pos, size);
            StyleAnyButton(b, fontSize);
        }

        public static void StyleAnyButton(Button b, int fontSize)
        {
            var img = b.GetComponent<Image>();
            if (img != null) { img.sprite = Green(); img.type = Image.Type.Sliced; img.color = Color.white; }
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.05f, 1.05f, 1.05f);
            cb.pressedColor = new Color(0.82f, 0.9f, 0.78f);
            cb.fadeDuration = 0.05f;
            b.colors = cb;
            var t = b.GetComponentInChildren<Text>(true);
            if (t != null) StyleText(t, fontSize, TextCream, TextAnchor.MiddleCenter);
            if (b.GetComponent<PressSquish>() == null) b.gameObject.AddComponent<PressSquish>();
        }

        static void StyleDialog(GameObject panel, Sprite boxSprite, Color titleColor, bool useSimpleSprite = false)
        {
            if (panel == null) return;
            var dim = panel.GetComponent<Image>();
            if (dim != null) { dim.sprite = null; dim.color = new Color(0.03f, 0.05f, 0.02f, 0.62f); }

            var box = panel.transform.Find("Box");
            if (box != null && boxSprite != null)
            {
                var img = box.GetComponent<Image>();
                if (img == null) img = box.gameObject.AddComponent<Image>();
                img.sprite = boxSprite;
                img.type = useSimpleSprite ? Image.Type.Simple : Image.Type.Sliced;
                img.preserveAspect = false;
                img.color = Color.white;

                if (!useSimpleSprite)
                {
                    // Inner inset panel for depth when using 9-sliced procedural frame
                    var inset = NewChild("Inset", (RectTransform)box);
                    inset.anchorMin = Vector2.zero; inset.anchorMax = Vector2.one;
                    inset.offsetMin = new Vector2(26, 26); inset.offsetMax = new Vector2(-26, -120);
                    var ii = inset.gameObject.AddComponent<Image>();
                    ii.sprite = Rounded("inset", 64, 18, 0, new Color(0, 0, 0, 0.22f), new Color(0, 0, 0, 0.12f), new Color(0, 0, 0, 0f), 0f, false);
                    ii.type = Image.Type.Sliced; ii.raycastTarget = false;
                    inset.SetSiblingIndex(0);
                }
            }

            foreach (var b in panel.GetComponentsInChildren<Button>(true)) StyleAnyButton(b, 34);
            foreach (var t in panel.GetComponentsInChildren<Text>(true))
            {
                if (t.GetComponentInParent<Button>() != null) continue;
                if (t.name == "Title") StyleText(t, 56, titleColor, TextAnchor.MiddleCenter);
            }
        }

        public static void StyleText(Text t, int size, Color color, TextAnchor align)
        {
            t.fontStyle = FontStyle.Bold;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(12, size / 2);
            t.resizeTextMaxSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            var o = t.GetComponent<Outline>();
            if (o == null) o = t.gameObject.AddComponent<Outline>();
            o.effectColor = TextDark;
            o.effectDistance = new Vector2(3, -3);
            if (t.GetComponent<Shadow>() == null || t.GetComponents<Shadow>().Length < 2)
            {
                var s = t.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.55f);
                s.effectDistance = new Vector2(0, -5);
            }
        }

        static Text NewText(string name, RectTransform parent, Font font, int size, Color color, TextAnchor align)
        {
            var rt = NewChild(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            StyleText(t, size, color, align);
            return t;
        }

        static RectTransform NewChild(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Skin(GameObject go, Sprite sprite, Color tint)
        {
            var img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        // ---------- real PvZ sprites with procedural fallbacks ----------

        public static Sprite Wood()
        {
            var a = PvZUiAssets.Instance;
            return (a != null && a.woodBoard != null) ? a.woodBoard : Rounded("wood", 96, 22, 6, WoodTop, WoodBottom, WoodEdge, 0.25f, true);
        }
        public static Sprite Stone()
        {
            var a = PvZUiAssets.Instance;
            return (a != null && a.stoneDialog != null) ? a.stoneDialog : Rounded("stone", 96, 26, 7, StoneTop, StoneBottom, StoneEdge, 0.22f, false);
        }
        public static Sprite Green()
        {
            var a = PvZUiAssets.Instance;
            return (a != null && a.greenButton != null) ? a.greenButton : Rounded("green", 96, 30, 5, GreenTop, GreenBottom, GreenEdge, 0.45f, false);
        }
        public static Sprite Packet()
        {
            var a = PvZUiAssets.Instance;
            return (a != null && a.seedPacket != null) ? a.seedPacket : Rounded("packet", 64, 12, 4, PacketTop, PacketBottom, PacketEdge, 0.3f, false);
        }
        public static Sprite Meter()
        {
            var a = PvZUiAssets.Instance;
            return (a != null && a.flagMeterEmpty != null) ? a.flagMeterEmpty : Rounded("meter", 64, 26, 4, MeterTop, MeterBottom, new Color32(12, 8, 4, 255), 0.1f, false);
        }

        /// <summary>Rounded rect with vertical gradient, dark border, glossy top highlight and optional wood grain. 9-sliced.</summary>
        public static Sprite Rounded(string key, int size, int radius, int border, Color top, Color bottom, Color edge, float gloss, bool grain)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // signed distance to rounded rect (negative inside)
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0))
                              + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    if (alpha <= 0f) { px[y * size + x] = Color.clear; continue; }

                    float v = (float)y / (size - 1); // 0 bottom .. 1 top
                    Color c = Color.Lerp(bottom, top, v);
                    if (grain)
                    {
                        float g = Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.12f) * 2.2f) * 0.5f + 0.5f;
                        c = Color.Lerp(c, c * 0.82f, g * 0.35f);
                    }
                    // glossy highlight on the upper part
                    if (gloss > 0f && v > 0.55f)
                        c = Color.Lerp(c, Color.white, gloss * Mathf.SmoothStep(0f, 1f, (v - 0.55f) / 0.45f) * 0.6f);
                    // inner bottom shade
                    if (v < 0.2f) c = Color.Lerp(c, c * 0.75f, (0.2f - v) / 0.2f);
                    // border ring
                    if (border > 0 && d > -border) c = Color.Lerp(c, edge, Mathf.Clamp01((d + border) / 1.5f));
                    c.a = alpha * (border > 0 && d > -border ? 1f : Mathf.Lerp(bottom.a, top.a, v));
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            float b = radius + border + 1;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sprite.name = "PvZSkin_" + key;
            Cache[key] = sprite;
            return sprite;
        }
    }

    /// <summary>Cartoon press feedback: squish down on press, bounce back on release.</summary>
    public class PressSquish : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Vector3 _target = Vector3.one;
        public void OnPointerDown(PointerEventData e) => _target = new Vector3(0.9f, 0.86f, 1f);
        public void OnPointerUp(PointerEventData e) => _target = new Vector3(1.06f, 1.06f, 1f);
        public void OnPointerExit(PointerEventData e) => _target = Vector3.one;

        void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _target, Time.unscaledDeltaTime * 22f);
            if (_target.x > 1f && (transform.localScale - _target).sqrMagnitude < 0.0004f) _target = Vector3.one;
        }
    }
}
