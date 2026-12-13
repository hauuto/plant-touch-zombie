using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode geometry verification for PlantPickerLayout (AG-7):
    /// Verifies zero rect overlaps and full board/canvas containment for 3-5 (pair) and 5-5 (8-card grid),
    /// in both normal and selected states, at 16:9 (1920x1080) and 20:9 (2400x1080) with matchWidthOrHeight = 1.
    /// Run via: -executeMethod PlantTouchZombie.Editor.PlantPickerLayoutSelfTest.Run -pickerLayoutOut path
    /// </summary>
    public static class PlantPickerLayoutSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Plant Picker Layout Self-Test")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                sb.AppendLine(line);
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            (string label, float w, float h)[] canvases =
            {
                ("16:9 (1920x1080)", 1920f, 1080f),
                ("20:9 (2400x1080)", 2400f, 1080f)
            };

            foreach (var c in canvases)
            {
                Rect canvasRect = new Rect(0f, 0f, c.w, c.h);
                Rect board = PlantPickerLayout.GetBoardRect(c.w, c.h);
                Rect content = PlantPickerLayout.GetContentRect(board);

                bool boardFits = Contains(canvasRect, board);
                Check($"BoardFits_{c.label}", boardFits, $"board={Fmt(board)} inside canvas={Fmt(canvasRect)}");

                Rect statsRect = PlantPickerLayout.GetStatsPanelRect(board);
                Rect buttonsRect = PlantPickerLayout.GetBottomButtonsBandRect(board);
                bool statsClean = Contains(board, statsRect)
                    && !statsRect.Overlaps(content)
                    && !statsRect.Overlaps(buttonsRect);
                Check($"StatsPanelClean_{c.label}", statsClean,
                    $"stats={Fmt(statsRect)}, overlapsContent={statsRect.Overlaps(content)}, overlapsButtons={statsRect.Overlaps(buttonsRect)}");

                bool showStats = PlantPickerLayout.ShowStats(1, 6);
                var trioContent = PlantPickerLayout.GetContentRect(board, showStats);
                var trio = PlantPickerLayout.ComputeGridLayout(c.w, c.h, 3, selectedIndex: 2, showStats: showStats);
                int trioOverlaps = CountOverlaps(trio, out string trioOverlapDetail);
                bool trioInside = AllInside(trioContent, trio, out string trioOutDetail);
                Check($"Grid_1_6_{c.label}", !showStats && !trioContent.Overlaps(buttonsRect)
                    && trio.Count == 3 && trioOverlaps == 0 && trioInside,
                    $"rects={trio.Count}, overlaps={trioOverlaps} {trioOverlapDetail}, inside={trioInside} {trioOutDetail}");

                // 3-5 Pair (4 Straight + 2 Lob), selected Straight[1] & Lob[0]
                var pairRects = PlantPickerLayout.ComputePairLayout(c.w, c.h, 4, 2, selectedStraightIndex: 1, selectedLobIndex: 0);
                int pairOverlaps = CountOverlaps(pairRects, out string pairOverlapDetail);
                bool pairInside = AllInside(content, pairRects, out string pairOutDetail);
                Check($"Pair_3_5_{c.label}", pairOverlaps == 0 && pairInside,
                    $"rects={pairRects.Count}, overlaps={pairOverlaps} ({pairOverlapDetail}), allInsideContent={pairInside} ({pairOutDetail})");

                // 5-5 Grid (8 cards in 4x2), selected index 2
                var gridRects = PlantPickerLayout.ComputeGridLayout(c.w, c.h, 8, selectedIndex: 2);
                int gridOverlaps = CountOverlaps(gridRects, out string gridOverlapDetail);
                bool gridInside = AllInside(content, gridRects, out string gridOutDetail);
                Check($"Grid_5_5_{c.label}", gridOverlaps == 0 && gridInside,
                    $"rects={gridRects.Count}, overlaps={gridOverlaps} ({gridOverlapDetail}), allInsideContent={gridInside} ({gridOutDetail})");

                // Dump full rect coordinates for 16:9 for verbatim reporting
                if (Math.Abs(c.w - 1920f) < 1f)
                {
                    sb.AppendLine("--- 16:9 (1920x1080) Board & Content ---");
                    sb.AppendLine($"  Board  : {Fmt(board)}");
                    sb.AppendLine($"  Content: {Fmt(content)}");
                    sb.AppendLine("--- 3-5 Pair Rects (selected Straight_1 & Lob_0, scale=1.0) ---");
                    foreach (var r in pairRects) sb.AppendLine($"  {r.Name,-18}: {Fmt(r.Rect)}");
                    sb.AppendLine("--- 5-5 Grid Rects (selected GridCard_2, scale=1.0) ---");
                    foreach (var r in gridRects) sb.AppendLine($"  {r.Name,-18}: {Fmt(r.Rect)}");
                }
            }

            // Selected card scale must be 1.0 (no enlargement)
            Check("SelectedScaleNoEnlarge", Math.Abs(PlantPickerLayout.SelectedCardScale - 1.0f) < 0.0001f,
                $"SelectedCardScale={PlantPickerLayout.SelectedCardScale:F2}");

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[PlantPickerLayoutSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-pickerLayoutOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        private static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.01f
                && inner.xMax <= outer.xMax + 0.01f
                && inner.yMin >= outer.yMin - 0.01f
                && inner.yMax <= outer.yMax + 0.01f;
        }

        private static bool AllInside(Rect outer, List<PlantPickerLayout.NamedRect> rects, out string detail)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                if (!Contains(outer, rects[i].Rect))
                {
                    detail = $"{rects[i].Name} {Fmt(rects[i].Rect)} outside {Fmt(outer)}";
                    return false;
                }
            }
            detail = "OK";
            return true;
        }

        private static int CountOverlaps(List<PlantPickerLayout.NamedRect> rects, out string detail)
        {
            int count = 0;
            detail = "none";
            for (int i = 0; i < rects.Count; i++)
            {
                for (int j = i + 1; j < rects.Count; j++)
                {
                    if (rects[i].Rect.Overlaps(rects[j].Rect))
                    {
                        count++;
                        if (detail == "none") detail = $"{rects[i].Name} vs {rects[j].Name}";
                    }
                }
            }
            return count;
        }

        private static string Fmt(Rect r) => $"[x:{r.xMin:F1}..{r.xMax:F1}, y:{r.yMin:F1}..{r.yMax:F1}, w:{r.width:F1}, h:{r.height:F1}]";

        private static string GetArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == flag) return args[i + 1];
            }
            return null;
        }
    }
}
