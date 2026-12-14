using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Simple code-built Player Stats modal opened from MainMenu.
    /// Shows local MapProgress immediately and fetches GET /players/{id}/stats online with graceful offline fallback.
    /// </summary>
    public sealed class PlayerStatsPopup : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(72, 39, 19, 255);
        private static readonly Color Forest = new Color32(39, 91, 39, 255);
        private static readonly Color Cream = new Color32(255, 249, 218, 255);
        private static readonly Color WarnBrown = new Color32(148, 56, 22, 255);

        private GameObject _root;
        private Text _statusText;
        private Text _summaryText;
        private Text _detailsText;
        private bool _isOpen;
        private int _requestVersion;

        public bool IsOpen => _isOpen && _root != null && _root.activeSelf;
        public string StatusMessage => _statusText != null ? _statusText.text : string.Empty;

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
            dimImg.color = new Color32(8, 23, 13, 175);
            dimImg.raycastTarget = true;

            var popup = dimGo.AddComponent<PlayerStatsPopup>();
            popup._root = dimGo;
            popup.BuildLayout(dimRt, font);
            dimGo.SetActive(false);
            return popup;
        }

        private void BuildLayout(RectTransform parent, Font font)
        {
            var cardGo = new GameObject("StatsCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(GuidePaper));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1020f, 660f);
            cardRt.anchoredPosition = Vector2.zero;

            var headerGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(cardRt, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchorMin = headerRt.anchorMax = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(440f, 84f);
            headerRt.anchoredPosition = new Vector2(0f, -6f);
            var headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = PvZHudSkin.Wood();
            headerImg.type = Image.Type.Sliced;
            headerImg.raycastTarget = false;
            CreateLabel(headerRt, "Title", "THỐNG KÊ", font, 40, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400f, 70f), true);

            _statusText = CreateLabel(cardRt, "StatusText", "Đang tải...", font, 26, WarnBrown, TextAnchor.MiddleCenter, new Vector2(0f, 230f), new Vector2(900f, 44f), false);
            _summaryText = CreateLabel(cardRt, "SummaryText", "", font, 28, Ink, TextAnchor.UpperLeft, new Vector2(0f, 95f), new Vector2(900f, 200f), false);
            _detailsText = CreateLabel(cardRt, "DetailsText", "", font, 25, Forest, TextAnchor.UpperLeft, new Vector2(0f, -105f), new Vector2(900f, 200f), false);

            // Close button
            var btnGo = new GameObject("StatsCloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(cardRt, false);
            var btnRt = (RectTransform)btnGo.transform;
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, -262f);
            btnRt.sizeDelta = new Vector2(300f, 74f);
            var btnImg = btnGo.GetComponent<Image>();
            btnImg.sprite = PvZHudSkin.Green();
            btnImg.type = Image.Type.Sliced;
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(Close);
            CreateLabel(btnRt, "Label", "ĐÓNG", font, 32, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(280f, 64f), true);
        }

        private static Text CreateLabel(
            RectTransform parent, string name, string content, Font font, int fontSize,
            Color color, TextAnchor align, Vector2 pos, Vector2 size, bool outline)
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
            txt.fontStyle = outline ? FontStyle.Bold : FontStyle.Normal;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.lineSpacing = 1.15f;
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

            RenderLocalLoading();

            if (ApiClient.Instance == null)
            {
                RenderOffline();
                return;
            }

            ApiClient.Instance.FetchPlayerStats(stats =>
            {
                if (!_isOpen || version != _requestVersion || this == null) return;
                if (stats == null)
                {
                    RenderOffline();
                }
                else
                {
                    RenderOnline(stats);
                }
            });
        }

        public void Close()
        {
            if (_root == null || !_isOpen) return;
            _isOpen = false;
            _root.SetActive(false);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
        }

        private void RenderLocalLoading()
        {
            if (_statusText != null)
            {
                _statusText.color = Ink;
                _statusText.text = "Đang tải...";
            }
            BuildLocalBlocks(out string summary, out string details);
            if (_summaryText != null) _summaryText.text = summary;
            if (_detailsText != null) _detailsText.text = details;
        }

        private void RenderOffline()
        {
            if (_statusText != null)
            {
                _statusText.color = WarnBrown;
                _statusText.text = "Không kết nối được máy chủ. Hiển thị dữ liệu trên máy.";
            }
            BuildLocalBlocks(out string summary, out string details);
            if (_summaryText != null) _summaryText.text = summary;
            if (_detailsText != null) _detailsText.text = details;
        }

        private void RenderOnline(PlayerStatsResponse stats)
        {
            if (_statusText != null)
            {
                _statusText.color = Forest;
                _statusText.text = "Đã đồng bộ dữ liệu từ máy chủ.";
            }

            GetLocalTotals(out int localStars, out int localCleared, out var localBest);
            float winRate = stats.total_runs > 0 ? (100f * stats.wins / stats.total_runs) : 0f;
            string accStr = stats.has_accuracy ? $"{stats.accuracy * 100f:0.0}%" : "Chưa có";

            var sbSum = new StringBuilder(256);
            sbSum.AppendLine($"Tổng lượt chơi: {stats.total_runs}   |   Thắng: {stats.wins} ({winRate:0.0}%)");
            sbSum.AppendLine($"Độ chính xác nét vẽ: {accStr} ({stats.strokes_correct}/{stats.strokes_total})");
            sbSum.AppendLine($"Zombie đã hạ: {stats.zombies_killed}");
            sbSum.AppendLine($"Trên máy: {localCleared}/30 màn đã vượt   |   Tổng sao: {localStars}/90");
            if (_summaryText != null) _summaryText.text = sbSum.ToString().TrimEnd();

            var sbDet = new StringBuilder(320);
            // Best scores (server or local)
            var bestList = (stats.best != null && stats.best.Count > 0)
                ? stats.best.Take(6).Select(b => $"{b.map}-{b.stage}: {b.score} ({b.stars}*)").ToList()
                : localBest;
            sbDet.AppendLine(bestList.Count > 0
                ? "Điểm cao nhất: " + string.Join("  |  ", bestList)
                : "Điểm cao nhất: Chưa có màn nào hoàn thành.");

            // 5 lowest accuracy symbols
            if (stats.symbols != null && stats.symbols.Count > 0)
            {
                var lowest = stats.symbols
                    .Where(s => s != null && (s.correct + s.wrong) > 0)
                    .OrderBy(s => s.accuracy)
                    .ThenBy(s => s.symbol_id, StringComparer.Ordinal)
                    .Take(5)
                    .Select(s => $"{s.symbol_id}: {s.accuracy * 100f:0}% ({s.correct}/{s.correct + s.wrong})")
                    .ToList();
                sbDet.AppendLine(lowest.Count > 0
                    ? "5 ký hiệu độ chính xác thấp nhất:\n" + string.Join("  |  ", lowest)
                    : "Ký hiệu: Chưa có dữ liệu nét vẽ.");
            }
            else
            {
                sbDet.AppendLine("Ký hiệu: Chưa có dữ liệu nét vẽ.");
            }

            if (_detailsText != null) _detailsText.text = sbDet.ToString().TrimEnd();
        }

        private static void BuildLocalBlocks(out string summary, out string details)
        {
            GetLocalTotals(out int localStars, out int localCleared, out var localBest);
            summary =
                $"Màn đã vượt (trên máy): {localCleared}/30\n" +
                $"Tổng số sao (trên máy): {localStars}/90\n" +
                "Lượt chơi / Độ chính xác / Zombie đã hạ: cần kết nối máy chủ.";
            details = localBest.Count > 0
                ? "Điểm cao nhất trên máy:\n" + string.Join("  |  ", localBest)
                : "Điểm cao nhất trên máy: Chưa có màn nào hoàn thành.";
        }

        private static void GetLocalTotals(out int totalStars, out int clearedStages, out List<string> topBest)
        {
            totalStars = 0;
            clearedStages = 0;
            topBest = new List<string>();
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
                    if (score > 0 && topBest.Count < 6)
                    {
                        topBest.Add($"{m}-{s}: {score} ({stars}*)");
                    }
                }
            }
        }
    }
}
