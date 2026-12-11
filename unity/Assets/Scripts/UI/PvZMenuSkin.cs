using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Code-only PvZ-style main menu: wooden title sign, a big tombstone holding carved stone-slab
    /// buttons, plants bobbing on the lawn and zombies shambling across. Level select uses wooden
    /// (day) / stone (night) signboards. No image assets required beyond existing sprites.
    /// </summary>
    public static class PvZMenuSkin
    {
        static readonly Color Cream = new Color32(255, 246, 214, 255);
        static readonly Color TitleGreen = new Color32(150, 236, 70, 255);
        static readonly Color CarvedGreen = new Color32(40, 92, 24, 255);
        static readonly Color Gold = new Color32(255, 222, 90, 255);

        public static void Apply(MainMenuController m)
        {
            var canvas = m.GetComponent<Canvas>();
            var root = canvas != null ? (RectTransform)canvas.transform : (RectTransform)m.transform;
            Font font = m.cloudStatusText != null ? m.cloudStatusText.font : null;

            BuildActors(m, root);
            if (m.homePanel != null) SkinHome(m, (RectTransform)m.homePanel.transform, font);
            if (m.levelSelectPanel != null) SkinLevelSelect(m, (RectTransform)m.levelSelectPanel.transform, font);
        }

        // ---------------- home ----------------

        static void SkinHome(MainMenuController m, RectTransform home, Font font)
        {
            // Title on a wooden sign, top-left
            var sign = New("TitleSign", home);
            Place(sign, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -40), new Vector2(880, 250));
            Img(sign, PvZHudSkin.Wood());
            AddPosts(sign);

            var title = home.Find("GameTitle") as RectTransform;
            if (title != null)
            {
                title.SetParent(sign, false);
                Fill(title, 24, 80, -24, -18);
                var t = title.GetComponent<Text>();
                t.text = "PLANT TOUCH\nZOMBIE";
                t.lineSpacing = 0.85f;
                PvZHudSkin.StyleText(t, 92, TitleGreen, TextAnchor.MiddleCenter);
                Thicken(t);
            }
            var sub = home.Find("Subtitle") as RectTransform;
            if (sub != null)
            {
                sub.SetParent(sign, false);
                Fill(sub, 24, 14, -24, -176);
                PvZHudSkin.StyleText(sub.GetComponent<Text>(), 32, Cream, TextAnchor.MiddleCenter);
            }

            // Real PvZ Tombstone with carved slab buttons, right side
            var ui = PvZUiAssets.Instance;
            bool hasRealTomb = ui != null && ui.tombstone != null;
            var tomb = New("Tombstone", home);
            if (hasRealTomb)
            {
                Place(tomb, new Vector2(1, 0), new Vector2(1, 0), new Vector2(10, -10), new Vector2(1040, 820), new Vector2(1, 0));
                var ti = tomb.gameObject.AddComponent<Image>();
                ti.sprite = ui.tombstone;
                ti.type = Image.Type.Simple;
                ti.preserveAspect = true;
                ti.raycastTarget = false;
            }
            else
            {
                Place(tomb, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-90, -30), new Vector2(640, 700), new Vector2(1, 0.5f));
                Img(tomb, Tombstone());
            }

            // Button anchor area centered over the flat face of the real PvZ gravestone
            var face = New("TombFace", tomb);
            if (hasRealTomb)
                Place(face, new Vector2(0.68f, 0.54f), new Vector2(0.68f, 0.54f), Vector2.zero, new Vector2(540, 560), new Vector2(0.5f, 0.5f));
            else
                Fill(face, 0, 0, 0, 0);

            var carve = New("Carving", face);
            Place(carve, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(500, 76), new Vector2(0.5f, 1));
            var ct = carve.gameObject.AddComponent<Text>();
            ct.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ct.text = "~ VƯỜN NHÀ ~";
            PvZHudSkin.StyleText(ct, 40, new Color32(226, 232, 240, 255), TextAnchor.MiddleCenter);

            if (m.playButton != null) Slab(m.playButton, face, new Vector2(0, 62), new Vector2(460, 136), "PHIÊU LƯU", 56);
            if (m.muteButton != null) Slab(m.muteButton, face, new Vector2(0, -96), new Vector2(410, 96), null, 34);
            if (m.muteLabel != null) m.muteLabel.text = "ÂM THANH: BẬT";

            if (m.cloudStatusText != null)
            {
                var rt = m.cloudStatusText.rectTransform;
                Place(rt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 24), new Vector2(900, 50), new Vector2(0, 0));
                PvZHudSkin.StyleText(m.cloudStatusText, 26, Cream, TextAnchor.MiddleLeft);
            }
        }

        static void Slab(Button b, RectTransform parent, Vector2 pos, Vector2 size, string label, int fontSize)
        {
            var rt = (RectTransform)b.transform;
            rt.SetParent(parent, false);
            Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var img = b.GetComponent<Image>();
            var ui = PvZUiAssets.Instance;
            if (ui != null && ui.stoneButton != null)
            {
                img.sprite = ui.stoneButton;
                img.type = Image.Type.Sliced;
            }
            else
            {
                img.sprite = PvZHudSkin.Rounded("slab", 96, 18, 5, new Color32(196, 202, 210, 255), new Color32(140, 146, 158, 255), new Color32(46, 48, 58, 255), 0.25f, false);
                img.type = Image.Type.Sliced;
            }
            img.color = Color.white;
            var cb = b.colors; cb.pressedColor = new Color(0.85f, 0.85f, 0.85f); cb.highlightedColor = new Color(1.06f, 1.1f, 1f); b.colors = cb;
            var t = b.GetComponentInChildren<Text>(true);
            if (t != null)
            {
                if (label != null) t.text = label;
                PvZHudSkin.StyleText(t, fontSize, TitleGreen, TextAnchor.MiddleCenter);
                var o = t.GetComponent<Outline>(); if (o != null) o.effectColor = CarvedGreen;
            }
            if (b.GetComponent<PressSquish>() == null) b.gameObject.AddComponent<PressSquish>();
        }

        // ---------------- level select ----------------

        static void SkinLevelSelect(MainMenuController m, RectTransform panel, Font font)
        {
            var dim = panel.GetComponent<Image>();
            if (dim != null) { dim.sprite = null; dim.color = new Color(0.02f, 0.05f, 0.02f, 0.55f); }

            var title = panel.Find("Title") as RectTransform;
            if (title != null)
            {
                var plank = New("TitlePlank", panel);
                Place(plank, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(780, 120), new Vector2(0.5f, 1));
                Img(plank, PvZHudSkin.Wood());
                title.SetParent(plank, false);
                Fill(title, 10, 8, -10, -8);
                PvZHudSkin.StyleText(title.GetComponent<Text>(), 60, Gold, TextAnchor.MiddleCenter);
            }

            var ui = PvZUiAssets.Instance;
            for (int i = 0; i < m.levelButtons.Count; i++)
            {
                var b = m.levelButtons[i];
                if (b == null) continue;
                bool night = i >= 3;
                var img = b.GetComponent<Image>();
                if (ui != null && ui.challengeWindow != null)
                {
                    img.sprite = ui.challengeWindow;
                    img.type = Image.Type.Sliced;
                }
                else
                {
                    img.sprite = night ? PvZHudSkin.Stone() : PvZHudSkin.Wood();
                    img.type = Image.Type.Sliced;
                }
                var cb = b.colors; cb.pressedColor = new Color(0.85f, 0.85f, 0.85f); cb.disabledColor = new Color(0.55f, 0.55f, 0.55f); b.colors = cb;
                if (b.GetComponent<PressSquish>() == null) b.gameObject.AddComponent<PressSquish>();

                // Level number badge: uses SelectorScreen_LevelNumbers.png glyph when available, Text fallback otherwise
                var badge = New("NumberBadge", (RectTransform)b.transform);
                Place(badge, new Vector2(0, 1), new Vector2(0, 1), new Vector2(-14, 18), new Vector2(92, 92), new Vector2(0, 1));
                Img(badge, PvZHudSkin.Green());
                Text ntx = null;
                int digit = i + 1;
                if (ui != null && ui.levelNumbersSheet != null && digit >= 0 && digit <= 9 && ui.levelNumbersSheet.width >= 120)
                {
                    float cellW = ui.levelNumbersSheet.width / 10f;
                    float cellH = ui.levelNumbersSheet.height;
                    var numSprite = Sprite.Create(
                        ui.levelNumbersSheet,
                        new Rect(digit * cellW, 0f, cellW, cellH),
                        new Vector2(0.5f, 0.5f),
                        100f);
                    var numImgGo = New("NumSprite", badge);
                    Fill(numImgGo, 18, 16, -18, -16);
                    var numImg = numImgGo.gameObject.AddComponent<Image>();
                    numImg.sprite = numSprite;
                    numImg.preserveAspect = true;
                    numImg.raycastTarget = false;
                }
                else
                {
                    var nt = New("Num", badge);
                    Fill(nt, 0, 0, 0, 0);
                    ntx = nt.gameObject.AddComponent<Text>();
                    ntx.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    ntx.text = digit.ToString();
                    PvZHudSkin.StyleText(ntx, 56, Cream, TextAnchor.MiddleCenter);
                }

                // Optional PvZ padlock icon (shown only when locked)
                if (ui != null && ui.lockIcon != null)
                {
                    var lk = New("LockIcon", (RectTransform)b.transform);
                    Place(lk, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(56, 56), new Vector2(1, 1));
                    var lki = lk.gameObject.AddComponent<Image>();
                    lki.sprite = ui.lockIcon; lki.preserveAspect = true; lki.raycastTarget = false;
                    lk.gameObject.SetActive(false);
                }

                foreach (var t in b.GetComponentsInChildren<Text>(true))
                {
                    if (t == ntx) continue;
                    if (t.name == "Label")
                    {
                        // "Màn N\nName" -> keep just the name (number lives on the badge)
                        int nl = t.text.IndexOf('\n');
                        if (nl >= 0) t.text = t.text.Substring(nl + 1);
                        PvZHudSkin.StyleText(t, 44, Cream, TextAnchor.MiddleCenter);
                    }
                    else PvZHudSkin.StyleText(t, 28, Gold, TextAnchor.MiddleCenter);
                }
            }
            if (m.backButton != null) PvZHudSkin.StyleAnyButton(m.backButton, 34);
        }

        // ---------------- lawn actors ----------------

        static void BuildActors(MainMenuController m, RectTransform root)
        {
            var layer = New("LawnActors", root);
            Fill(layer, 0, 0, 0, 0);
            var bg = root.Find("LawnBackground");
            layer.SetSiblingIndex(bg != null ? bg.GetSiblingIndex() + 1 : 0);
            var actors = layer.gameObject.AddComponent<MenuActors>();

            var ui = PvZUiAssets.Instance;
            if (ui != null)
            {
                if (PlantTouchZombie.Gameplay.LawnArt.sun == null && ui.sun != null) PlantTouchZombie.Gameplay.LawnArt.sun = ui.sun;
                if (PlantTouchZombie.Gameplay.LawnArt.sunflower == null && ui.sunflower != null) PlantTouchZombie.Gameplay.LawnArt.sunflower = ui.sunflower;
                if ((PlantTouchZombie.Gameplay.LawnArt.wallNut == null || PlantTouchZombie.Gameplay.LawnArt.wallNut.Length == 0) && ui.wallNut != null)
                    PlantTouchZombie.Gameplay.LawnArt.wallNut = new[] { ui.wallNut };
                if (PlantTouchZombie.Gameplay.LawnArt.cherryBomb == null && ui.cherryBomb != null) PlantTouchZombie.Gameplay.LawnArt.cherryBomb = ui.cherryBomb;
            }
            var plants = new List<Sprite>();
            if (m.decorPlants != null) plants.AddRange(m.decorPlants);
            plants.Add(PlantTouchZombie.Gameplay.LawnArt.Sunflower);
            plants.Add(PlantTouchZombie.Gameplay.LawnArt.WallNut(0));
            actors.Init(plants, m.decorZombies);
        }

        // ---------------- helpers ----------------

        static void AddPosts(RectTransform sign)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var post = New("Post", sign);
                Place(post, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(s * 300, 6), new Vector2(34, 70), new Vector2(0.5f, 1));
                Img(post, PvZHudSkin.Rounded("post", 32, 6, 3, new Color32(120, 70, 32, 255), new Color32(80, 44, 18, 255), new Color32(40, 20, 8, 255), 0.1f, true));
                post.SetAsFirstSibling();
            }
        }

        static void Thicken(Text t)
        {
            var o2 = t.gameObject.AddComponent<Outline>();
            o2.effectColor = new Color32(30, 60, 12, 255);
            o2.effectDistance = new Vector2(-3, 3);
        }

        static Sprite _tomb;
        /// <summary>Tombstone: big rounded top, square-ish bottom, speckled stone, moss at the base.</summary>
        static Sprite Tombstone()
        {
            if (_tomb != null) return _tomb;
            const int W = 128, H = 128, rTop = 58, rBot = 10, border = 6;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var rng = new System.Random(7);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float r = y > H / 2 ? rTop : rBot;
                    float qx = Mathf.Abs(x + 0.5f - W / 2f) - (W / 2f - r);
                    float qy = Mathf.Abs(y + 0.5f - H / 2f) - (H / 2f - r);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) { px[y * W + x] = Color.clear; continue; }
                    float v = y / (float)H;
                    Color c = Color.Lerp(new Color32(92, 98, 112, 255), new Color32(150, 156, 170, 255), v);
                    c *= 0.93f + (float)rng.NextDouble() * 0.1f;
                    if (v < 0.12f) c = Color.Lerp(c, new Color32(70, 120, 40, 255), (0.12f - v) / 0.12f * 0.8f);
                    if (d > -border) c = Color.Lerp(c, new Color32(34, 36, 44, 255), Mathf.Clamp01((d + border) / 1.5f));
                    c.a = a;
                    px[y * W + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            _tomb = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(rTop + border, rBot + border + 6, rTop + border, rTop + border));
            return _tomb;
        }

        static RectTransform New(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Img(RectTransform rt, Sprite s)
        {
            var i = rt.GetComponent<Image>();
            if (i == null) i = rt.gameObject.AddComponent<Image>();
            i.sprite = s; i.type = Image.Type.Sliced; i.color = Color.white; i.raycastTarget = false;
        }

        static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot ?? aMin;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Fill(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
        }
    }

    /// <summary>Plants bobbing on the menu lawn and zombies shambling right-to-left in a loop.</summary>
    public class MenuActors : MonoBehaviour
    {
        class Actor { public RectTransform rt; public float speed, phase, baseY; public bool zombie; }
        readonly List<Actor> _actors = new List<Actor>();
        Sprite[] _zombies;
        RectTransform _rt;

        public void Init(List<Sprite> plants, Sprite[] zombies)
        {
            _rt = (RectTransform)transform;
            _zombies = zombies;
            float[] px = { 0.06f, 0.15f, 0.24f, 0.33f };
            for (int i = 0; i < plants.Count && i < px.Length; i++)
                if (plants[i] != null) Add(plants[i], new Vector2(px[i], 0.12f + (i % 2) * 0.06f), 190f, false, 0f);
            if (zombies != null && zombies.Length > 0)
                for (int i = 0; i < 3; i++)
                    Add(zombies[i % zombies.Length], new Vector2(0.55f + i * 0.2f, 0.1f + (i % 2) * 0.07f), 230f, true, Random.Range(20f, 34f));
        }

        void Add(Sprite s, Vector2 anchor, float size, bool zombie, float speed)
        {
            var go = new GameObject(zombie ? "Zombie" : "Plant", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>();
            img.sprite = s; img.preserveAspect = true; img.raycastTarget = false;
            _actors.Add(new Actor { rt = rt, speed = speed, phase = Random.value * 6f, baseY = anchor.y, zombie = zombie });
            rt.anchoredPosition = new Vector2(anchor.x * Width, anchor.y * Height);
        }

        float Width => _rt.rect.width > 1 ? _rt.rect.width : 1920f;
        float Height => _rt.rect.height > 1 ? _rt.rect.height : 1080f;

        void Update()
        {
            float t = Time.unscaledTime;
            foreach (var a in _actors)
            {
                if (a.zombie)
                {
                    var p = a.rt.anchoredPosition;
                    p.x -= a.speed * Time.unscaledDeltaTime;
                    if (p.x < Width * 0.4f)
                    {
                        // zombies stop short of the plants and turn back to the street (loop)
                        p.x = Width + 140f;
                        if (_zombies != null && _zombies.Length > 0) a.rt.GetComponent<Image>().sprite = _zombies[Random.Range(0, _zombies.Length)];
                    }
                    p.y = a.baseY * Height + Mathf.Abs(Mathf.Sin(t * 3f + a.phase)) * 6f;
                    a.rt.anchoredPosition = p;
                    a.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 3f + a.phase) * 4f);
                }
                else
                {
                    float b = Mathf.Sin(t * 3.2f + a.phase) * 0.05f;
                    a.rt.localScale = new Vector3(1f + b, 1f - b, 1f);
                    a.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.6f + a.phase) * 3f);
                }
            }
        }
    }
}
