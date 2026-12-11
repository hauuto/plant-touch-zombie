using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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

            // C6: Every mapped output ID matches backend ^[A-Za-z]{1,16}$
            bool regexOk = true;
            string badId = "";
            for (int i = 0; i < SymbolSlugMapper.ModelClassSlugs.Length; i++)
            {
                string id = SymbolSlugMapper.FromModelClassIndex(i);
                if (string.IsNullOrEmpty(id) || !BackendIdRegex.IsMatch(id))
                {
                    regexOk = false;
                    badId = $"{i}:{id}";
                    break;
                }
            }
            Check("C6_AllIdsMatchBackendRegex", regexOk, regexOk ? "19/19 match ^[A-Za-z]{1,16}$" : $"failed={badId}");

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
