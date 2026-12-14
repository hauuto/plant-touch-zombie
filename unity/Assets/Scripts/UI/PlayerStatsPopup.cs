using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Structured, phone-readable Player Stats modal opened from MainMenu.
    /// Built purely in code using GuidePaper / PvZHudSkin with no scene edits.
    /// </summary>
    public sealed class PlayerStatsPopup : MonoBehaviour
    {
        public const int MaxBestRows = 4;
        public const int MaxSymbolRows = 5;

        private static readonly Color Ink = new Color32(72, 39, 19, 255);
        private static readonly Color SubInk = new Color32(110, 74, 44, 255);
        private static readonly Color Forest = new Color32(34, 96, 36, 255);
        private static readonly Color Cream = new Color32(255, 249, 218, 255);
        private static readonly Color CardBg = new Color32(244, 230, 191, 255);
        private static readonly Color RowAltBg = new Color32(236, 219, 174, 255);
        private static readonly Color BarTrack = new Color32(209, 188, 142, 255);
        private static readonly Color StarGold = new Color32(182, 114, 14, 255);
        private static readonly Color StatusGray = new Color32(102, 92, 80, 255);
        private static readonly Color StatusOrange = new Color32(194, 86, 20, 255);
        private static readonly Color BarRedOrange = new Color32(214, 76, 38, 255);
        private static readonly Color BarYellow = new Color32(214, 152, 22, 255);
        private static readonly Color BarGreen = new Color32(58, 154, 54, 255);

        private GameObject _root;
        private Text _statusText;
        private KpiTile _runsTile;
        private KpiTile _winsTile;
        private KpiTile _accTile;
        private KpiTile _zombiesTile;
        private Text _localClearedText;
        private Text _localStarsText;
        private Image _localProgressFill;
        private readonly List<BestRowView> _bestRows = new List<BestRowView>();
        private Text _bestEmptyText;
        private readonly List<SymbolRowView> _symbolRows = new List<SymbolRowView>();
        private Text _symbolEmptyText;

        private bool _isOpen;
        private int _requestVersion;

        public bool IsOpen => _isOpen && _root != null && _root.activeSelf;
        public string StatusMessage => _statusText != null ? _statusText.text : string.Empty;

        private sealed class KpiTile
        {
            public Text value;
            public Text sub;
        }

        private sealed class BestRowView
        {
            public GameObject row;
            public Text stage;
            public Text score;
            public Text stars;
        }

        private sealed class SymbolRowView
        {
            public GameObject row;
            public Text name;
            public Image barFill;
            public Text pct;
        }

        public static PlayerStatsPopup Create(Transform canvasRoot, Font font)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var dimGo = new GameObject("PlayerStatsOverlay", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(canvasRoot, false);
            var dimRt = (RectTransform)dimGo.transform;
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            var dimImg = dimGo.GetComponent<Image>();
            dimImg.color = new Color32(8, 23, 13, 180);
            dimImg.raycastTarget = true;

            var popup = dimGo.AddComponent<PlayerStatsPopup>();
            popup._root = dimGo;
            popup.BuildLayout(dimRt, font);
            dimGo.SetActive(false);
            return popup;
        }

        private void BuildLayout(RectTransform parent, Font font)
        {
            // Card 1360x900 fits cleanly inside 1920x1080, 2200x1000, and 1600x720 (scaled by CanvasScaler)
            var cardGo = new GameObject("StatsCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(GuidePaper));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1360f, 900f);
            cardRt.anchoredPosition = Vector2.zero;

            // A. Header banner
            var headerGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(cardRt, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchorMin = headerRt.anchorMax = new Vector2(0.5f, 0.5f);
            headerRt.sizeDelta = new Vector2(440f, 82f);
            headerRt.anchoredPosition = new Vector2(0f, 430f);
            var headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = PvZHudSkin.Wood();
            headerImg.type = Image.Type.Sliced;
            headerImg.raycastTarget = false;
            CreateLabel(headerRt, "Title", "THỐNG KÊ", font, 40, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400f, 70f), true, true);

            // B. Status strip
            _statusText = CreateLabel(cardRt, "StatusText", "Đang tải...", font, 26, StatusGray, TextAnchor.MiddleCenter, new Vector2(0f, 358f), new Vector2(1220f, 40f), true, false);

            // C. Four large KPI tiles
            _runsTile = CreateKpiTile(cardRt, "KpiRuns", "LƯỢT CHƠI", -468f, 250f, font);
            _winsTile = CreateKpiTile(cardRt, "KpiWins", "THẮNG", -156f, 250f, font);
            _accTile = CreateKpiTile(cardRt, "KpiAccuracy", "CHÍNH XÁC NÉT", 156f, 250f, font);
            _zombiesTile = CreateKpiTile(cardRt, "KpiZombies", "ZOMBIE ĐÃ HẠ", 468f, 250f, font);

            // D. Local progress strip (always visible, online or offline)
            var localBox = CreatePanelBox(cardRt, "LocalProgressStrip", new Vector2(0f, 114f), new Vector2(1232f, 80f), CardBg);
            CreateLabel(localBox, "LocalTitle", "TIẾN ĐỘ TRÊN MÁY", font, 26, Ink, TextAnchor.MiddleLeft, new Vector2(-435f, 0f), new Vector2(310f, 54f), true, false);
            _localClearedText = CreateLabel(localBox, "LocalCleared", "MÀN ĐÃ VƯỢT 0/30", font, 27, Forest, TextAnchor.MiddleLeft, new Vector2(-120f, 0f), new Vector2(290f, 54f), true, false);

            var barBg = CreatePanelBox(localBox, "LocalBarBg", new Vector2(155f, 0f), new Vector2(220f, 22f), BarTrack);
            _localProgressFill = CreateBarFill(barBg, BarGreen);

            _localStarsText = CreateLabel(localBox, "LocalStars", "SAO 0/90", font, 28, StarGold, TextAnchor.MiddleRight, new Vector2(445f, 0f), new Vector2(270f, 54f), true, false);

            // E1. Left block: ĐIỂM CAO NHẤT (max 4 rows)
            var bestBox = CreatePanelBox(cardRt, "BestScoresBox", new Vector2(-334f, -132f), new Vector2(564f, 376f), CardBg);
            CreateLabel(bestBox, "BestHeader", "ĐIỂM CAO NHẤT", font, 30, Ink, TextAnchor.MiddleLeft, new Vector2(0f, 152f), new Vector2(516f, 44f), true, false);
            _bestEmptyText = CreateLabel(bestBox, "BestEmpty", "Chưa có màn nào hoàn thành", font, 26, SubInk, TextAnchor.MiddleCenter, new Vector2(0f, -15f), new Vector2(516f, 60f), false, false);

            for (int i = 0; i < MaxBestRows; i++)
            {
                float rowY = 82f - i * 70f;
                var rowRt = CreatePanelBox(bestBox, $"BestRow_{i}", new Vector2(0f, rowY), new Vector2(524f, 58f), i % 2 == 0 ? RowAltBg : CardBg);
                var st = CreateLabel(rowRt, "Stage", "", font, 28, Ink, TextAnchor.MiddleLeft, new Vector2(-165f, 0f), new Vector2(170f, 48f), true, false);
                var sc = CreateLabel(rowRt, "Score", "", font, 30, Forest, TextAnchor.MiddleRight, new Vector2(28f, 0f), new Vector2(170f, 48f), true, false);
                var sr = CreateLabel(rowRt, "Stars", "", font, 28, StarGold, TextAnchor.MiddleRight, new Vector2(195f, 0f), new Vector2(110f, 48f), true, false);
                rowRt.gameObject.SetActive(false);
                _bestRows.Add(new BestRowView { row = rowRt.gameObject, stage = st, score = sc, stars = sr });
            }

            // E2. Right block: KÝ HIỆU CẦN LUYỆN (max 5 rows)
            var symBox = CreatePanelBox(cardRt, "SymbolsBox", new Vector2(290f, -132f), new Vector2(652f, 376f), CardBg);
            CreateLabel(symBox, "SymHeader", "KÝ HIỆU CẦN LUYỆN", font, 30, Ink, TextAnchor.MiddleLeft, new Vector2(0f, 152f), new Vector2(604f, 44f), true, false);
            _symbolEmptyText = CreateLabel(symBox, "SymEmpty", "Chưa có dữ liệu ký hiệu", font, 26, SubInk, TextAnchor.MiddleCenter, new Vector2(0f, -15f), new Vector2(604f, 60f), false, false);

            for (int i = 0; i < MaxSymbolRows; i++)
            {
                float rowY = 92f - i * 58f;
                var rowRt = CreatePanelBox(symBox, $"SymRow_{i}", new Vector2(0f, rowY), new Vector2(612f, 50f), i % 2 == 0 ? RowAltBg : CardBg);
                var nm = CreateLabel(rowRt, "Name", "", font, 26, Ink, TextAnchor.MiddleLeft, new Vector2(-202f, 0f), new Vector2(188f, 44f), true, false);
                var trackRt = CreatePanelBox(rowRt, "BarTrack", new Vector2(-14f, 0f), new Vector2(170f, 22f), BarTrack);
                var fill = CreateBarFill(trackRt, BarGreen);
                var pct = CreateLabel(rowRt, "Pct", "", font, 26, Ink, TextAnchor.MiddleRight, new Vector2(186f, 0f), new Vector2(215f, 44f), true, false);
                rowRt.gameObject.SetActive(false);
                _symbolRows.Add(new SymbolRowView { row = rowRt.gameObject, name = nm, barFill = fill, pct = pct });
            }

            // F. Close button
            var btnGo = new GameObject("StatsCloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(cardRt, false);
            var btnRt = (RectTransform)btnGo.transform;
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, -384f);
            btnRt.sizeDelta = new Vector2(300f, 74f);
            var btnImg = btnGo.GetComponent<Image>();
            btnImg.sprite = PvZHudSkin.Green();
            btnImg.type = Image.Type.Sliced;
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(Close);
            CreateLabel(btnRt, "Label", "ĐÓNG", font, 32, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(280f, 64f), true, true);
        }

        private KpiTile CreateKpiTile(RectTransform parent, string name, string titleText, float x, float y, Font font)
        {
            var box = CreatePanelBox(parent, name, new Vector2(x, y), new Vector2(296f, 152f), CardBg);
            CreateLabel(box, "Label", titleText, font, 26, SubInk, TextAnchor.MiddleCenter, new Vector2(0f, 48f), new Vector2(280f, 38f), true, false);
            var val = CreateLabel(box, "Value", "--", font, 46, Forest, TextAnchor.MiddleCenter, new Vector2(0f, -2f), new Vector2(280f, 74f), true, false);
            var sub = CreateLabel(box, "Sub", "", font, 26, Ink, TextAnchor.MiddleCenter, new Vector2(0f, -50f), new Vector2(280f, 36f), false, false);
            return new KpiTile { value = val, sub = sub };
        }

        private static RectTransform CreatePanelBox(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static Image CreateBarFill(RectTransform track, Color color)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(track, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void SetBarFillAmount(Image fill, float fraction, Color color)
        {
            if (fill == null) return;
            float clamped = Mathf.Clamp01(float.IsNaN(fraction) || float.IsInfinity(fraction) ? 0f : fraction);
            fill.color = color;
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(clamped, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Text CreateLabel(
            RectTransform parent, string name, string content, Font font, int fontSize,
            Color color, TextAnchor align, Vector2 pos, Vector2 size, bool bold, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.text = content;
            txt.raycastTarget = false;
            if (outline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = new Color32(32, 40, 11, 225);
                ol.effectDistance = new Vector2(2f, -2f);
            }
            return txt;
        }

        public void Open()
        {
            if (_root == null) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _isOpen = true;
            _requestVersion++;
            int version = _requestVersion;
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);

            RenderLoading();

            if (ApiClient.Instance == null)
            {
                RenderOffline();
                return;
            }

            ApiClient.Instance.FetchPlayerStats(stats =>
            {
                if (!_isOpen || version != _requestVersion || this == null) return;
                if (stats == null) RenderOffline();
                else RenderOnline(stats);
            });
        }

        public void Close()
        {
            if (_root == null || !_isOpen) return;
            _isOpen = false;
            _root.SetActive(false);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
        }

        /// <summary>Renders a synthetic state directly for automated visual edge-case capture.</summary>
        public void RenderStateForTest(PlayerStatsResponse stats, bool offline)
        {
            if (_root == null) return;
            _isOpen = true;
            _requestVersion++;
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            if (offline || stats == null) RenderOffline();
            else RenderOnline(stats);
        }

        private void RenderLoading()
        {
            SetStatus("Đang tải...", StatusGray);
            SetKpiOffline();
            RenderLocalProgressAndBest(null);
            RenderSymbols(null);
        }

        private void RenderOffline()
        {
            SetStatus("Offline: hiển thị dữ liệu trên máy", StatusOrange);
            SetKpiOffline();
            RenderLocalProgressAndBest(null);
            RenderSymbols(null);
        }

        private void RenderOnline(PlayerStatsResponse stats)
        {
            SetStatus("Đã đồng bộ từ máy chủ", Forest);

            _runsTile.value.text = stats.total_runs.ToString(CultureInfo.InvariantCulture);
            _runsTile.sub.text = string.Empty;

            _winsTile.value.text = stats.wins.ToString(CultureInfo.InvariantCulture);
            _winsTile.sub.text = stats.total_runs > 0 ? FormatPercent(stats.wins, stats.total_runs) : "--";

            _accTile.value.text = stats.has_accuracy ? FormatPercent(stats.strokes_correct, stats.strokes_total) : "--";
            _accTile.sub.text = stats.strokes_total > 0 ? $"{stats.strokes_correct}/{stats.strokes_total}" : string.Empty;

            _zombiesTile.value.text = stats.zombies_killed.ToString(CultureInfo.InvariantCulture);
            _zombiesTile.sub.text = string.Empty;

            RenderLocalProgressAndBest(stats.best);
            RenderSymbols(stats.symbols);
        }

        private void SetStatus(string text, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = text;
            _statusText.color = color;
        }

        private void SetKpiOffline()
        {
            _runsTile.value.text = "--"; _runsTile.sub.text = string.Empty;
            _winsTile.value.text = "--"; _winsTile.sub.text = string.Empty;
            _accTile.value.text = "--"; _accTile.sub.text = string.Empty;
            _zombiesTile.value.text = "--"; _zombiesTile.sub.text = string.Empty;
        }

        private void RenderLocalProgressAndBest(List<LevelProgressEntry> serverBest)
        {
            GetLocalTotals(out int localStars, out int localCleared, out var localEntries);
            if (_localClearedText != null) _localClearedText.text = $"MÀN ĐÃ VƯỢT {localCleared}/30";
            if (_localStarsText != null) _localStarsText.text = $"SAO {localStars}/90";
            SetBarFillAmount(_localProgressFill, localCleared / 30f, BarGreen);

            var source = (serverBest != null && serverBest.Count > 0) ? serverBest : localEntries;
            var top = SelectTopBest(source, MaxBestRows);

            if (_bestEmptyText != null) _bestEmptyText.gameObject.SetActive(top.Count == 0);
            for (int i = 0; i < _bestRows.Count; i++)
            {
                bool show = i < top.Count;
                _bestRows[i].row.SetActive(show);
                if (!show) continue;
                var e = top[i];
                _bestRows[i].stage.text = $"Màn {e.map}-{e.stage}";
                _bestRows[i].score.text = e.score.ToString(CultureInfo.InvariantCulture);
                _bestRows[i].stars.text = $"{Mathf.Clamp(e.stars, 0, 3)}*";
            }
        }

        private void RenderSymbols(List<SymbolStatEntry> symbols)
        {
            var lowest = SelectLowestSymbols(symbols, MaxSymbolRows);
            if (_symbolEmptyText != null) _symbolEmptyText.gameObject.SetActive(lowest.Count == 0);
            for (int i = 0; i < _symbolRows.Count; i++)
            {
                bool show = i < lowest.Count;
                _symbolRows[i].row.SetActive(show);
                if (!show) continue;
                var s = lowest[i];
                int tot = s.correct + s.wrong;
                float acc = tot > 0 ? Mathf.Clamp01((float)s.correct / tot) : 0f;
                _symbolRows[i].name.text = FormatDisplaySymbolName(s.symbol_id);
                SetBarFillAmount(_symbolRows[i].barFill, acc, GetAccuracyBarColor(acc));
                _symbolRows[i].pct.text = $"{Mathf.RoundToInt(acc * 100f)}% ({s.correct}/{tot})";
            }
        }

        // ---------- Pure formatting helpers (covered by AudioSettingsSelfTest) ----------

        public static string FormatPercent(int numerator, int denominator)
        {
            if (denominator <= 0) return "--";
            float pct = Mathf.Clamp(100f * numerator / denominator, 0f, 100f);
            return pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        public static string FormatDisplaySymbolName(string symbolId)
        {
            if (string.IsNullOrWhiteSpace(symbolId)) return "?";
            string trimmed = symbolId.Trim();
            string titled = char.ToUpperInvariant(trimmed[0]) + (trimmed.Length > 1 ? trimmed.Substring(1) : string.Empty);
            return titled.Length > 12 ? titled.Substring(0, 11) + "." : titled;
        }

        public static Color GetAccuracyBarColor(float accuracy)
        {
            if (accuracy < 0.5f) return BarRedOrange;
            if (accuracy <= 0.8f) return BarYellow;
            return BarGreen;
        }

        public static List<LevelProgressEntry> SelectTopBest(IList<LevelProgressEntry> entries, int maxCount = MaxBestRows)
        {
            if (entries == null || entries.Count == 0 || maxCount <= 0) return new List<LevelProgressEntry>();
            return entries
                .Where(e => e != null && e.score > 0)
                .OrderByDescending(e => e.score)
                .ThenBy(e => e.map)
                .ThenBy(e => e.stage)
                .Take(maxCount)
                .ToList();
        }

        public static List<SymbolStatEntry> SelectLowestSymbols(IList<SymbolStatEntry> symbols, int maxCount = MaxSymbolRows)
        {
            if (symbols == null || symbols.Count == 0 || maxCount <= 0) return new List<SymbolStatEntry>();
            return symbols
                .Where(s => s != null && (s.correct + s.wrong) > 0)
                .OrderBy(s => (float)s.correct / (s.correct + s.wrong))
                .ThenBy(s => s.symbol_id, StringComparer.Ordinal)
                .Take(maxCount)
                .ToList();
        }

        private static void GetLocalTotals(out int totalStars, out int clearedStages, out List<LevelProgressEntry> entries)
        {
            totalStars = 0;
            clearedStages = 0;
            entries = new List<LevelProgressEntry>();
            for (int m = 1; m <= MapProgress.MapCount; m++)
            {
                for (int s = 1; s <= MapProgress.StagesPerMap; s++)
                {
                    int stars = MapProgress.GetBestStars(m, s);
                    int score = MapProgress.GetBestScore(m, s);
                    if (stars > 0)
                    {
                        totalStars += stars;
                        clearedStages++;
                    }
                    if (score > 0)
                    {
                        entries.Add(new LevelProgressEntry
                        {
                            map = m,
                            stage = s,
                            level = MapProgress.ToFlatStage(m, s),
                            score = score,
                            stars = stars
                        });
                    }
                }
            }
        }
    }
}
