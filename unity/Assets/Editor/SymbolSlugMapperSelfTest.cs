using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for 19-class SymbolSlugMapper (AG-8).
    /// Run via: -executeMethod PlantTouchZombie.Editor.SymbolSlugMapperSelfTest.Run -slugTestOut path
    /// </summary>
    public static class SymbolSlugMapperSelfTest
    {
        private static readonly Regex BackendIdRegex = new Regex("^[A-Za-z]{1,16}$", RegexOptions.Compiled);

        [MenuItem("PlantTouchZombie/Run SymbolSlugMapper Self-Test")]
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

            // C1: Exact 19 classes in ASCII order
            string[] expectedOrder =
            {
                "2", "3", "4", "5",
                "E", "I", "L", "M", "N", "V",
                "gach", "gon_song", "hexagon", "sam", "sao",
                "tam_giac", "tim", "tron", "vuong"
            };
            bool orderOk = SymbolSlugMapper.ModelClassSlugs.Length == 19;
            for (int i = 0; orderOk && i < expectedOrder.Length; i++)
            {
                if (SymbolSlugMapper.ModelClassSlugs[i] != expectedOrder[i]) orderOk = false;
            }
            Check("C1_Exact19ClassOrder", orderOk, $"count={SymbolSlugMapper.ModelClassSlugs.Length}");

            // C2: Digit slugs map to two/three/four/five
            bool digitsOk =
                SymbolSlugMapper.ToCanonicalId("2") == "two" &&
                SymbolSlugMapper.ToCanonicalId("3") == "three" &&
                SymbolSlugMapper.ToCanonicalId("4") == "four" &&
                SymbolSlugMapper.ToCanonicalId("5") == "five" &&
                SymbolSlugMapper.FromModelClassIndex(0) == "two" &&
                SymbolSlugMapper.FromModelClassIndex(1) == "three" &&
                SymbolSlugMapper.FromModelClassIndex(2) == "four" &&
                SymbolSlugMapper.FromModelClassIndex(3) == "five";
            Check("C2_DigitSlugsMapped", digitsOk, "2->two, 3->three, 4->four, 5->five");

            // C3: All 15 legacy symbol slugs preserved
            bool legacyOk =
                SymbolSlugMapper.ToCanonicalId("gach") == "dash" &&
                SymbolSlugMapper.ToCanonicalId("I") == "I" &&
                SymbolSlugMapper.ToCanonicalId("tron") == "circle" &&
                SymbolSlugMapper.ToCanonicalId("gon_song") == "wave" &&
                SymbolSlugMapper.ToCanonicalId("V") == "V" &&
                SymbolSlugMapper.ToCanonicalId("L") == "L" &&
                SymbolSlugMapper.ToCanonicalId("tim") == "heart" &&
                SymbolSlugMapper.ToCanonicalId("tam_giac") == "triangle" &&
                SymbolSlugMapper.ToCanonicalId("N") == "N" &&
                SymbolSlugMapper.ToCanonicalId("sam") == "lightning" &&
                SymbolSlugMapper.ToCanonicalId("M") == "M" &&
                SymbolSlugMapper.ToCanonicalId("vuong") == "square" &&
                SymbolSlugMapper.ToCanonicalId("E") == "E" &&
                SymbolSlugMapper.ToCanonicalId("sao") == "star" &&
                SymbolSlugMapper.ToCanonicalId("hexagon") == "hexagon";
            Check("C3_Legacy15SlugsPreserved", legacyOk, "all 15 legacy slugs match");

            // C4: Unknown slug returns itself; null/empty returns null
            bool unknownOk =
                SymbolSlugMapper.ToCanonicalId("custom_slug") == "custom_slug" &&
                SymbolSlugMapper.ToCanonicalId(null) == null &&
                SymbolSlugMapper.ToCanonicalId("") == null;
            Check("C4_UnknownAndEmptySlug", unknownOk, "unknown->self, null/empty->null");

            // C5: Out-of-range index returns null
            bool oobOk =
                SymbolSlugMapper.FromModelClassIndex(-1) == null &&
                SymbolSlugMapper.FromModelClassIndex(19) == null &&
                SymbolSlugMapper.FromModelClassIndex(100) == null;
            Check("C5_OutOfRangeIndexNull", oobOk, "-1, 19, 100 -> null");

            // C6: Every mapped output ID matches backend ^[A-Za-z]{1,16}$ (all 20 classes)
            bool regexOk = true;
            string badId = "";
            for (int i = 0; i < SymbolSlugMapper.ModelClassSlugs20.Length; i++)
            {
                string id = SymbolSlugMapper.FromModelClassIndex(i, SymbolSlugMapper.ModelClassSlugs20);
                if (string.IsNullOrEmpty(id) || !BackendIdRegex.IsMatch(id))
                {
                    regexOk = false;
                    badId = $"{i}:{id}";
                    break;
                }
            }
            Check("C6_AllIdsMatchBackendRegex", regexOk, regexOk ? "20/20 match ^[A-Za-z]{1,16}$" : $"failed={badId}");

            // C7: Supported 15-, 19- and 20-class orders accepted; wrong/shuffled orders rejected; "6" -> "six"
            string[] expected20 =
            {
                "2", "3", "4", "5", "6",
                "E", "I", "L", "M", "N", "V",
                "gach", "gon_song", "hexagon", "sam", "sao",
                "tam_giac", "tim", "tron", "vuong"
            };
            string[] badOrder = (string[])expected20.Clone();
            badOrder[0] = "6"; badOrder[4] = "2";
            bool orders20Ok =
                SymbolSlugMapper.IsSupportedClassOrder(SymbolSlugMapper.LegacyModelClassSlugs) &&
                SymbolSlugMapper.IsSupportedClassOrder(SymbolSlugMapper.ModelClassSlugs19) &&
                SymbolSlugMapper.IsSupportedClassOrder(SymbolSlugMapper.ModelClassSlugs20) &&
                SymbolSlugMapper.IsSupportedClassOrder(expected20) &&
                !SymbolSlugMapper.IsSupportedClassOrder(badOrder) &&
                !SymbolSlugMapper.IsSupportedClassOrder(new[] { "2", "3" }) &&
                SymbolSlugMapper.ToCanonicalId("6") == "six" &&
                SymbolSlugMapper.FromModelClassIndex(4, SymbolSlugMapper.ModelClassSlugs20) == "six";
            Check("C7_Supported15_19_20OrdersAndSix", orders20Ok, "15/19/20 accepted, shuffled rejected, 6->six");

            // C8: "six" excluded from zombie symbol pools and ignored on 5-lane maps, active on 6-lane mushroom maps
            bool digitFilterOk = SymbolDatabase.IsLaneCommandDigit("six");
            var pool = new List<SymbolEntry> { new SymbolEntry { id = "six" }, new SymbolEntry { id = "circle" } };
            SymbolDatabase.FilterPoolForStage(pool, excludeLaneCommandI: true);
            bool sixFiltered = pool.Count == 1 && pool[0].id == "circle";
            bool ignoredOn5Lane = !LaneCommandInput.TryParseLaneCommand("six", true, out _, 5);
            bool activeOn6Lane = LaneCommandInput.TryParseLaneCommand("six", true, out int lane6, 6) && lane6 == 5;
            var move6 = LaneCommandInput.PlanLaneMove(new[] { 1, 3 }, 5, 6);
            var swap6 = LaneCommandInput.PlanLaneMove(new[] { 1, 5 }, 5, 6);
            bool plan6Ok = !move6.isNoOp && move6.movedPlantIndex == 1 && move6.targetLane == 5
                && !swap6.isNoOp && swap6.swappedPlantIndex == 1 && swap6.movedPlantIndex == 0;
            Check("C8_SixLaneCommand5vs6Lanes", digitFilterOk && sixFiltered && ignoredOn5Lane && activeOn6Lane && plan6Ok,
                $"digitFilter={digitFilterOk}, filtered={sixFiltered}, ignored5={ignoredOn5Lane}, active6={activeOn6Lane}, plan6={plan6Ok}");

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[SymbolSlugMapperSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-slugTestOut");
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
