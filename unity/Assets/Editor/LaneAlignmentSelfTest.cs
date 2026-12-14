using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-15 Branch A (A1 lane Y alignment, A2 fixed pool LilyPads, A4 LobShroom spore sprite).
    /// Run via: -executeMethod PlantTouchZombie.Editor.LaneAlignmentSelfTest.Run -laneAlignOut path
    /// </summary>
    public static class LaneAlignmentSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Lane Alignment & LilyPad Self-Test")]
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

            // C1: All 5 maps have strictly monotonic lane Y (top lane 0 highest Y -> bottom lane 4 lowest Y)
            {
                bool allMono = true;
                for (int m = 1; m <= 5; m++)
                {
                    float[] ys = LaneLayout.GetLaneFeetYForMap(m);
                    if (ys == null || ys.Length != LaneLayout.GetLaneCountForMap(m)) { allMono = false; break; }
                    for (int i = 0; i < ys.Length - 1; i++)
                    {
                        if (ys[i] <= ys[i + 1]) allMono = false;
                    }
                }
                Check("C1_AllMapsMonotonicLaneY", allMono, "Maps 1..5 strictly decreasing Y; 6 lanes on maps 3/4, 5 elsewhere");
            }

            // C2: Map 3 and Map 4 water lanes (indices 2 and 3) sit strictly inside water rectangle [-1.44, +0.15]; land lanes (0,1,4) sit outside
            {
                bool ok = true;
                for (int m = 3; m <= 4; m++)
                {
                    float[] ys = LaneLayout.GetLaneFeetYForMap(m);
                    bool water2In = ys[2] > LaneLayout.PoolWaterWorldMinY && ys[2] < LaneLayout.PoolWaterWorldMaxY;
                    bool water3In = ys[3] > LaneLayout.PoolWaterWorldMinY && ys[3] < LaneLayout.PoolWaterWorldMaxY;
                    bool land0Out = ys[0] > LaneLayout.PoolWaterWorldMaxY;
                    bool land1Out = ys[1] > LaneLayout.PoolWaterWorldMaxY;
                    bool land4Out = ys[4] < LaneLayout.PoolWaterWorldMinY && ys[5] < LaneLayout.PoolWaterWorldMinY;
                    if (!(water2In && water3In && land0Out && land1Out && land4Out)) ok = false;
                }
                float[] p = LaneLayout.PoolMapLaneFeetY;
                Check("C2_Map3And4WaterLanesInsidePool", ok,
                    $"PoolY=[{p[0]:F2},{p[1]:F2},{p[2]:F2},{p[3]:F2},{p[4]:F2}] vs water=[{LaneLayout.PoolWaterWorldMinY:F2}..{LaneLayout.PoolWaterWorldMaxY:F2}]");
            }

            // C3: Plant position and zombie spawn position share the exact same LaneLayout.GetLaneY(lane)
            {
                var go = new GameObject("TestLaneLayout");
                try
                {
                    var layout = go.AddComponent<LaneLayout>();
                    layout.ApplyForMap(3);
                    bool same = true;
                    for (int l = 0; l < layout.ActiveLaneCount; l++)
                    {
                        float plantY = layout.GetLaneY(l);
                        float spawnY = layout.GetSpawnPosition(l).y;
                        float cellY = layout.GetCellPosition(l, 0).y;
                        if (!Mathf.Approximately(plantY, spawnY) || !Mathf.Approximately(plantY, cellY)) same = false;
                    }
                    Check("C3_PlantAndZombieShareLaneY", same, "GetLaneY == GetSpawnPosition.y == GetCellPosition.y for all 6 pool lanes");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // C4: PlantController sliding from water lane to land lane carries NO moving raft child
            {
                var go = new GameObject("TestPlantNoMovingRaft");
                var pd = ScriptableObject.CreateInstance<PlantData>();
                pd.plantType = PlantType.StraightShroom;
                pd.laneBound = true;
                try
                {
                    var pc = go.AddComponent<PlantController>();
                    pc.Initialize(pd, 65);
                    pc.SetLane(2, onWaterLane: true);
                    bool noRaftOnWater = go.transform.Find("WaterRaft") == null;
                    pc.SlideToLane(0, 1.35f, 0f, 25, targetOnWaterLane: false);
                    bool noRaftOnLand = go.transform.Find("WaterRaft") == null;
                    Check("C4_PlantDoesNotCarryMovingRaft", noRaftOnWater && noRaftOnLand,
                        $"noRaftOnWater={noRaftOnWater}, noRaftOnLand={noRaftOnLand}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    UnityEngine.Object.DestroyImmediate(pd);
                }
            }

            // C5: Map 3 & 4 have exactly 2 Water lanes (fixed LilyPads); Maps 1, 2, 5 have 0 Water lanes
            {
                bool countsOk = true;
                for (int m = 1; m <= 5; m++)
                {
                    var lv = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{m}/M{m}S1.asset");
                    int waterCount = 0;
                    if (lv != null && lv.laneTerrain != null)
                    {
                        for (int i = 0; i < lv.laneTerrain.Length; i++)
                            if (lv.laneTerrain[i] == LaneTerrain.Water) waterCount++;
                    }
                    int expected = (m == 3 || m == 4) ? 2 : 0;
                    if (waterCount != expected) countsOk = false;
                }
                Check("C5_FixedLilyPadLaneCounts", countsOk, "Maps 3 & 4 = 2 water lanes (2 fixed LilyPads), Maps 1/2/5 = 0");
            }

            // C6: LobShroom uses spore projectile sprite (not FirePea) and keeps Lob + adjacentLaneSplash=1
            {
                var lob = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/LobShroom.asset");
                bool ok = lob != null
                    && lob.projectileSprite != null
                    && lob.projectileSprite.name == "Projectile_Spore"
                    && lob.projectileAnimator == null
                    && lob.projectileStyle == ProjectileStyle.Lob
                    && lob.adjacentLaneSplash == 1;
                Check("C6_LobShroomSporeProjectileAndSplash", ok,
                    $"proj={lob?.projectileSprite?.name}, animNull={lob?.projectileAnimator == null}, style={lob?.projectileStyle}, adjSplash={lob?.adjacentLaneSplash}");
            }

            // C7: Map 5 RoofMapLaneFeetY puts all 45 (lane 0..4, col 0..8) feet on roof shingle pixels,
            // keeps uniform spacing >= 0.80 wu, and leaves Maps 1..4 unchanged.
            {
                float[] roofY = LaneLayout.GetLaneFeetYForMap(5);
                float minSpacing = float.MaxValue;
                for (int i = 0; i < roofY.Length - 1; i++)
                {
                    float sp = roofY[i] - roofY[i + 1];
                    if (sp < minSpacing) minSpacing = sp;
                }

                bool maps1To4Unchanged =
                    LaneLayout.GetLaneFeetYForMap(1) == LaneLayout.StandardLaneFeetY &&
                    LaneLayout.GetLaneFeetYForMap(2) == LaneLayout.StandardLaneFeetY &&
                    LaneLayout.GetLaneFeetYForMap(3) == LaneLayout.PoolMapLaneFeetY &&
                    LaneLayout.GetLaneFeetYForMap(4) == LaneLayout.PoolMapLaneFeetY;

                int onRoof = 0;
                int totalCells = 45;
                string roofPath = Path.GetFullPath(Path.Combine(Application.dataPath, "PvZSymbolZombies/Art/Maps/03_Roof_Day.jpg"));
                if (File.Exists(roofPath))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(roofPath));
                    int W = tex.width;
                    int H = tex.height;
                    const float ppu = 100f;
                    for (int l = 0; l < LaneLayout.StandardLaneCount; l++)
                    {
                        for (int col = 0; col < 9; col++)
                        {
                            float wx = -4.05f + col * 0.80f;
                            float wy = LaneLayout.GetLaneFeetYForMap(5, l, wx);
                            int px = Mathf.Clamp(Mathf.RoundToInt((wx + W / (2f * ppu)) * ppu), 0, W - 1);
                            // Unity Texture2D.GetPixel uses bottom-left Y=0
                            int py = Mathf.Clamp(Mathf.RoundToInt((wy + H / (2f * ppu)) * ppu), 0, H - 1);
                            Color32 c = tex.GetPixel(px, py);
                            bool isRoof = c.r >= 75 && (c.r - c.b) >= 25 && c.g <= c.r + 5;
                            if (isRoof) onRoof++;
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                bool ok = onRoof == totalCells && minSpacing >= 0.799f && maps1To4Unchanged;
                Check("C7_Map5RoofLanesOnRoofPixelsAndMaps1To4Unchanged", ok,
                    $"onRoof={onRoof}/{totalCells}, minSpacing={minSpacing:F2}, maps1To4Unchanged={maps1To4Unchanged}, roofY=[{roofY[0]:F2},{roofY[1]:F2},{roofY[2]:F2},{roofY[3]:F2},{roofY[4]:F2}]");
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[LaneAlignmentSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-laneAlignOut");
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
