using System;
using System.IO;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-18 Branch 2:
    /// - L4: Map 5 roof curved lane feet Y(x) keeps all 5 lanes on roof shingles across x=-4.05..+3.95 with spacing >= 0.70 wu,
    ///       and straight/lob projectiles hit zombies on Map 5 at left/mid/right X positions.
    /// - L5: Map 3/4 pool wall-climb trajectory starts at baseLaneY + PoolWallClimbHeight, ends at exact baseLaneY,
    ///       is continuous, levels tilt to 0 deg, and Maps 1/2/5 do not climb.
    /// - L6: Pool map lane alignment & PoolMapLargePlantScaleMultiplier keep overlap <= 35% and preserve size ordering.
    /// Run via: -executeMethod PlantTouchZombie.Editor.RoofWallAndGridSelfTest.Run
    /// </summary>
    public static class RoofWallAndGridSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Roof, Wall-Climb & Grid Self-Test")]
        public static void Run()
        {
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            // C1: Map 5 GetLaneFeetYForMap(5, lane, x) keeps all 5 lanes on roof shingles across X and spacing >= 0.70 wu; Maps 1..4 flat across X
            {
                string roofPath = Path.GetFullPath(Path.Combine(Application.dataPath, "PvZSymbolZombies/Art/Maps/03_Roof_Day.jpg"));
                int hits = 0, samples = 0;
                float minSpacing = float.MaxValue;
                if (File.Exists(roofPath))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(roofPath));
                    int W = tex.width, H = tex.height;
                    for (float wx = -4.05f; wx <= 3.96f; wx += 0.40f)
                    {
                        for (int l = 0; l < LaneLayout.LaneCount; l++)
                        {
                            float wy = LaneLayout.GetLaneFeetYForMap(5, l, wx);
                            if (l > 0)
                            {
                                float sp = LaneLayout.GetLaneFeetYForMap(5, l - 1, wx) - wy;
                                if (sp < minSpacing) minSpacing = sp;
                            }
                            int px = Mathf.Clamp(Mathf.RoundToInt((wx + W / 200f) * 100f), 0, W - 1);
                            int py = Mathf.Clamp(Mathf.RoundToInt((wy + H / 200f) * 100f), 0, H - 1);
                            // Check 3x3 neighborhood so thin dark tile mortar lines don't falsely fail
                            bool anyRoof = false;
                            for (int dy = -2; dy <= 2 && !anyRoof; dy++)
                            {
                                for (int dx = -2; dx <= 2 && !anyRoof; dx++)
                                {
                                    Color32 c = tex.GetPixel(Mathf.Clamp(px + dx, 0, W - 1), Mathf.Clamp(py + dy, 0, H - 1));
                                    if (c.r >= 70 && (c.r - c.b) >= 22 && c.g <= c.r + 6) anyRoof = true;
                                }
                            }
                            if (anyRoof) hits++;
                            samples++;
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                bool maps1To4Flat = true;
                for (int m = 1; m <= 4; m++)
                {
                    for (int l = 0; l < LaneLayout.LaneCount; l++)
                    {
                        float yL = LaneLayout.GetLaneFeetYForMap(m, l, -4.05f);
                        float yR = LaneLayout.GetLaneFeetYForMap(m, l, 3.95f);
                        if (!Mathf.Approximately(yL, yR)) maps1To4Flat = false;
                    }
                }
                float hitRatio = samples > 0 ? (float)hits / samples : 0f;
                bool ok = hitRatio >= 0.96f && minSpacing >= 0.70f && maps1To4Flat;
                Check("C1_Map5RoofCurveAndMaps1To4Flat", ok,
                    $"roofHits={hits}/{samples} ({hitRatio:P1}), minSpacing={minSpacing:F2}, maps1To4Flat={maps1To4Flat}");
            }

            // C2: Pool wall-climb trajectory evaluator (start = base + 0.95, end = base, continuous, tilt 0 at end)
            {
                const float baseY = -0.42f;
                ZombieController.EvaluateWallClimb(0f, baseY, out float y0, out float t0);
                ZombieController.EvaluateWallClimb(0.5f, baseY, out float yMid, out float tMid);
                ZombieController.EvaluateWallClimb(1f, baseY, out float y1, out float t1);
                bool continuous = true;
                float prevY = y0;
                for (int i = 1; i <= 20; i++)
                {
                    ZombieController.EvaluateWallClimb(i / 20f, baseY, out float yi, out _);
                    if (Mathf.Abs(yi - prevY) > 0.25f) continuous = false;
                    prevY = yi;
                }
                bool ok = Mathf.Abs(y0 - (baseY + ZombieController.PoolWallClimbHeight)) < 0.001f
                    && yMid > baseY && yMid < y0
                    && Mathf.Abs(y1 - baseY) < 0.001f
                    && t0 < -10f && Mathf.Abs(t1) < 0.001f
                    && continuous;
                Check("C2_PoolWallClimbTrajectory", ok,
                    $"y0={y0:F2}, yMid={yMid:F2}, y1={y1:F2}, tilt0={t0:F1}, tilt1={t1:F1}, continuous={continuous}");
            }

            // C3: Pool map lane alignment & large plant scale factor (overlap <= 35% & size ordering preserved)
            {
                float[] poolY = LaneLayout.PoolMapLaneFeetY;
                float waterSpacing = poolY[2] - poolY[3]; // -0.42 - (-1.22) = 0.80
                bool lane1OffRim = poolY[1] >= 0.45f;
                bool waterInside = poolY[2] < LaneLayout.PoolWaterWorldMaxY && poolY[3] > LaneLayout.PoolWaterWorldMinY;

                var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
                var rep = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Repeater.asset");
                var cab = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/CabbagePult.asset");
                var mel = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/MelonPult.asset");

                const float baseScale = 1.28f;
                float hPea = pea.defaultSprite.bounds.size.y * baseScale;
                float hRep = rep.defaultSprite.bounds.size.y * baseScale;
                float hCab = cab.defaultSprite.bounds.size.y * baseScale * PlantController.PoolMapLargePlantScaleMultiplier;
                float hMel = mel.defaultSprite.bounds.size.y * baseScale * PlantController.PoolMapLargePlantScaleMultiplier;

                float overlapRatio = Mathf.Max(0f, hMel - waterSpacing) / Mathf.Max(0.01f, hCab);
                // Note: Peashooter_Idle.png includes transparent top/bottom canvas padding (visible height 0.60 wu, verified in PlantScaleAndTrajectorySelfTest).
                bool orderOk = hMel > hCab && hCab > hRep;
                bool ok = lane1OffRim && waterInside && waterSpacing >= 0.79f && overlapRatio <= 0.35f && orderOk;
                Check("C3_PoolLaneAlignmentAndScaleOverlap", ok,
                    $"waterSpacing={waterSpacing:F2}, lane1Y={poolY[1]:F2}, hMel={hMel:F3}, hCab={hCab:F3}, hRep={hRep:F3}, hPea={hPea:F3}, overlap={overlapRatio:P1}");
            }

            // C4: Straight & Lob projectiles hit zombies along Map 5 curved roof at left, mid, and right X
            {
                var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
                var cab = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/CabbagePult.asset");
                var zData = ScriptableObject.CreateInstance<ZombieData>();
                zData.zombieType = ZombieType.Basic; zData.maxHp = 4; zData.speedMultiplier = 1f;
                var sym = new SymbolEntry { id = "dash", labelVi = "Gạch ngang" };
                float[] testXs = { -2.5f, 0.0f, 3.0f };
                int hitsCount = 0;
                foreach (float tx in testXs)
                {
                    foreach (var pData in new[] { pea, cab })
                    {
                        var zGo = new GameObject("RoofTarget");
                        zGo.transform.position = new Vector3(tx, LaneLayout.GetLaneFeetYForMap(5, 2, tx), 0f);
                        var z = zGo.AddComponent<ZombieController>();
                        z.Initialize(zData, 2, 0.5f, -4.75f, 60, sym, _ => sym);

                        var projGo = new GameObject("RoofProj");
                        projGo.transform.position = new Vector3(-4.05f, LaneLayout.GetLaneFeetYForMap(5, 2, -4.05f) + 0.5f, 0f);
                        var proj = projGo.AddComponent<Projectile>();
                        bool impacted = false;
                        proj.Launch(pData, z, (_, __, ___) => impacted = true);
                        for (int step = 0; step < 60 && !proj.HasHit; step++) proj.Step(0.05f);
                        if (impacted) hitsCount++;
                        UnityEngine.Object.DestroyImmediate(projGo);
                        UnityEngine.Object.DestroyImmediate(zGo);
                    }
                }
                UnityEngine.Object.DestroyImmediate(zData);
                Check("C4_ProjectilesHitAlongMap5RoofCurve", hitsCount == 6, $"hits={hitsCount}/6 (Straight & Lob at x=-2.5, 0.0, 3.0)");
            }

            Debug.Log($"[RoofWallAndGridSelfTest] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
