using System;
using System.IO;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-14 Map 4 fog (decorative fog on all Map 4 stages 4-1..4-6,
    /// gameplay symbol-hiding fog only on 4-4 and 4-6, boss 3s full-yard fog, and zero fog on Maps 1/2/3/5).
    /// Run via: -executeMethod PlantTouchZombie.Editor.Map4FogSelfTest.Run -map4FogOut path
    /// </summary>
    public static class Map4FogSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Map 4 Fog Self-Test")]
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

            // C1: LevelData assets have fogEnabled=true ONLY on 4-4 and 4-6 (false on 4-1/4-2/4-3/4-5 and Maps 1/2/3/5)
            {
                bool map4Ok = true;
                bool otherMapsOk = true;
                for (int m = 1; m <= 5; m++)
                {
                    for (int s = 1; s <= 6; s++)
                    {
                        var lv = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{m}/M{m}S{s}.asset");
                        if (lv == null) { map4Ok = false; continue; }
                        bool expected = (m == 4 && (s == 4 || s == 6));
                        if (m == 4 && lv.fogEnabled != expected) map4Ok = false;
                        if (m != 4 && lv.fogEnabled) otherMapsOk = false;
                    }
                }
                Check("C1_AssetFogEnabledFlags", map4Ok && otherMapsOk, $"map4Ok={map4Ok}, otherMapsZeroFog={otherMapsOk}");
            }

            const float loseX = -4.75f;
            const float spawnX = 3.95f;
            float visibleMaxX = Mathf.Lerp(loseX, spawnX, SymbolVisibility.FogVisibleLeftFraction); // +0.47

            // C2: Decorative Map 4 stage (4-2: fogEnabled=false, decorativeFog=true) shows light mist, NEVER hides symbols
            {
                var sv = new SymbolVisibility();
                sv.Reset(fogEnabled: false, decorativeFog: true);
                bool showsMist = sv.ShouldShowFogOverlay && Mathf.Approximately(sv.ActiveFogAlpha, SymbolVisibility.DecorativeFogAlpha);
                bool hidesLeft = sv.ShouldHideSymbolAtX(-2.0f, loseX, spawnX);
                bool hidesRight = sv.ShouldHideSymbolAtX(3.5f, loseX, spawnX);
                Check("C2_DecorativeMap4MistDoesNotHideSymbols", showsMist && !hidesLeft && !hidesRight,
                    $"shows={showsMist}, alpha={sv.ActiveFogAlpha:F2}, hidesLeft={hidesLeft}, hidesRight={hidesRight}");
            }

            // C3: Gameplay fog stage (4-4: fogEnabled=true, decorativeFog=true) shows stronger fog and hides right 40%
            {
                var sv = new SymbolVisibility();
                sv.Reset(fogEnabled: true, decorativeFog: true);
                bool stronger = sv.ShouldShowFogOverlay && sv.ActiveFogAlpha > SymbolVisibility.DecorativeFogAlpha
                    && Mathf.Approximately(sv.ActiveFogAlpha, SymbolVisibility.GameplayFogAlpha);
                bool hidesLeft = sv.ShouldHideSymbolAtX(visibleMaxX - 0.1f, loseX, spawnX);
                bool hidesRight = sv.ShouldHideSymbolAtX(visibleMaxX + 0.1f, loseX, spawnX);
                Check("C3_GameplayFog4_4HidesRight40Percent", stronger && !hidesLeft && hidesRight,
                    $"alpha={sv.ActiveFogAlpha:F2}, visibleMaxX={visibleMaxX:F2}, hidesLeft={hidesLeft}, hidesRight={hidesRight}");
            }

            // C4: Boss 3.0s full-yard fog on 4-6 hides even far-left symbols then clears back to right-40% fog
            {
                var sv = new SymbolVisibility();
                sv.Reset(fogEnabled: true, decorativeFog: true);
                sv.HideAllFor(SymbolVisibility.FogBossFullFogSeconds, "fog");
                bool hidesFarLeftDuringBoss = sv.IsAllHidden && sv.ShouldHideSymbolAtX(-4.0f, loseX, spawnX);
                sv.Step(1.5f, loseX, spawnX);
                bool stillHiddenMid = sv.IsAllHidden;
                sv.Step(1.6f, loseX, spawnX); // total 3.1s > 3.0s
                bool clearedLeftAfter = !sv.IsAllHidden && !sv.ShouldHideSymbolAtX(-4.0f, loseX, spawnX);
                bool stillHidesRightAfter = sv.ShouldHideSymbolAtX(3.0f, loseX, spawnX);
                Check("C4_BossFullYardFog3Seconds", hidesFarLeftDuringBoss && stillHiddenMid && clearedLeftAfter && stillHidesRightAfter,
                    $"during={hidesFarLeftDuringBoss}, mid={stillHiddenMid}, clearedLeft={clearedLeftAfter}, rightStillHidden={stillHidesRightAfter}");
            }

            // C5: Non-Map-4 stages (Maps 1, 2, 3, 5) have ZERO fog overlay and never hide symbols
            {
                var sv = new SymbolVisibility();
                sv.Reset(fogEnabled: false, decorativeFog: false);
                bool ok = !sv.ShouldShowFogOverlay
                    && Mathf.Approximately(sv.ActiveFogAlpha, 0f)
                    && !sv.ShouldHideSymbolAtX(3.5f, loseX, spawnX);
                Check("C5_NoFogOnOtherMaps", ok, $"shows={sv.ShouldShowFogOverlay}, alpha={sv.ActiveFogAlpha:F2}");
            }

            // C6: Drift phase advances smoothly without NaN or overflow
            {
                var sv = new SymbolVisibility();
                sv.Reset(fogEnabled: false, decorativeFog: true);
                sv.Step(2.0f, loseX, spawnX);
                bool ok = sv.DriftPhase > 0f && !float.IsNaN(sv.DriftPhase) && sv.DriftPhase < Mathf.PI * 2f;
                Check("C6_FogDriftAdvancesCleanly", ok, $"driftPhase={sv.DriftPhase:F3}");
            }

            // C7: Sorting order layering — decorative mist sits BELOW zombie bodies/symbols (20..106),
            // gameplay occluder fog and boss overlay sit ABOVE zombie symbols
            {
                const int minZombieBodySort = 20;
                const int maxZombieSymbolSort = 106;
                var svMist = new SymbolVisibility();
                svMist.Reset(fogEnabled: false, decorativeFog: true);
                var svOcc = new SymbolVisibility();
                svOcc.Reset(fogEnabled: true, decorativeFog: true);

                bool mistBelow = svMist.ActiveFogSortingOrder > 0 && (svMist.ActiveFogSortingOrder + 1) < minZombieBodySort;
                bool occAbove = svOcc.ActiveFogSortingOrder > maxZombieSymbolSort;
                bool bossAbove = SymbolVisibility.BossGlobalOverlaySortingOrder > svOcc.ActiveFogSortingOrder;
                Check("C7_FogSortingOrderLayering", mistBelow && occAbove && bossAbove,
                    $"mist={svMist.ActiveFogSortingOrder}..{svMist.ActiveFogSortingOrder + 1} (<{minZombieBodySort}), occ={svOcc.ActiveFogSortingOrder} (>{maxZombieSymbolSort}), boss={SymbolVisibility.BossGlobalOverlaySortingOrder}");
            }

            // C8: Non-GPU renderer invariant — fog bounds cover >= 95% width [visibleMaxX..spawnX] and >= 90% height of 5 lanes,
            // material is non-null with supported shader, and sortingOrder matches gameplay/decorative rules.
            {
                var sv = new SymbolVisibility();
                try
                {
                    sv.Reset(fogEnabled: true, decorativeFog: true);
                    bool built = sv.TryBuildAndInspectFogOverlay(loseX, spawnX, out Bounds b, out Material mat, out int s1, out int s2);
                    float reqWidth = spawnX - visibleMaxX;
                    float covX = Mathf.Max(0f, Mathf.Min(b.max.x, spawnX) - Mathf.Max(b.min.x, visibleMaxX));
                    float widthRatio = reqWidth > 0f ? covX / reqWidth : 0f;

                    float laneMinY = LaneLayout.PoolMapLaneFeetY[5]; // lane 6
                    float laneMaxY = LaneLayout.PoolMapLaneFeetY[0]; // lane 1
                    float reqHeight = laneMaxY - laneMinY;
                    float covY = Mathf.Max(0f, Mathf.Min(b.max.y, laneMaxY) - Mathf.Max(b.min.y, laneMinY));
                    float heightRatio = reqHeight > 0f ? covY / reqHeight : 0f;

                    bool matOk = mat != null && mat.shader != null && mat.shader.isSupported;
                    bool sortOk = s1 == SymbolVisibility.GameplayFogSortingOrder && s2 == SymbolVisibility.GameplayFogSortingOrder + 1;
                    bool ok = built && widthRatio >= 0.95f && heightRatio >= 0.90f && matOk && sortOk;
                    Check("C8_FogBoundsAndMaterialInvariant", ok,
                        $"widthCov={widthRatio:P0}, heightCov={heightRatio:P0}, bounds={b}, mat={(mat != null ? mat.shader.name : "null")}, sort={s1}/{s2}");

                    // C9: Across 4 camera aspect ratios (16:9, 20:9, 2200x1000, 4:3), fog covers >= 95% of [visibleMaxX..camRightX]
                    // and >= 90% of visible camera height
                    float[] aspects = { 16f / 9f, 20f / 9f, 2.2f, 4f / 3f };
                    bool allAspectsOk = true;
                    string detail = "";
                    for (int a = 0; a < aspects.Length; a++)
                    {
                        float ortho = 2.95f;
                        float camRight = -0.55f + ortho * aspects[a];
                        bool builtA = sv.TryBuildAndInspectFogOverlay(loseX, spawnX, out Bounds ba, out _, out _, out _, camRight, ortho);
                        float wNeed = Mathf.Max(0.1f, camRight - visibleMaxX);
                        float wCov = Mathf.Max(0f, Mathf.Min(ba.max.x, camRight) - Mathf.Max(ba.min.x, visibleMaxX)) / wNeed;
                        float hCov = Mathf.Max(0f, Mathf.Min(ba.max.y, ortho) - Mathf.Max(ba.min.y, -ortho)) / (ortho * 2f);
                        if (!builtA || wCov < 0.95f || hCov < 0.90f) allAspectsOk = false;
                        detail += $"a{aspects[a]:F2}(w={wCov:P0},h={hCov:P0}) ";
                    }
                    Check("C9_FogCoversAll4CameraAspects", allAspectsOk, detail.Trim());
                }
                finally
                {
                    sv.Cleanup();
                }
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[Map4FogSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-map4FogOut");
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
