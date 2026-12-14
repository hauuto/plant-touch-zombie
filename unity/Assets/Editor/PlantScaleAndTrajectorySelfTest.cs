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
    /// Batchmode self-test for AG-13 Branch A (A1 plant scale, A2 water assets, A3 StraightShroom trajectory).
    /// Run via: -executeMethod PlantTouchZombie.Editor.PlantScaleAndTrajectorySelfTest.Run -branchATestOut path
    /// </summary>
    public static class PlantScaleAndTrajectorySelfTest
    {
        [MenuItem("PlantTouchZombie/Run Plant Scale & Trajectory Self-Test")]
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

            // C1: Plant sprites match tiered world height (Peashooter = 0.60 wu):
            //     StraightShroom/LobShroom ~1.00x (0.60), Repeater ~1.10x (0.66), CabbagePult ~1.45x (0.87), MelonPult ~1.60x (0.96).
            {
                const float peaVisH = 0.60f;
                var rep = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Repeater.asset").defaultSprite;
                var cab = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Plants/CabbagePult/PvZPlaceholder/CabbagePult_placeholder.png");
                var mel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Plants/MelonPult/PvZPlaceholder/MelonPult_placeholder.png");
                var str = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Plants/StraightShroom/PvZPlaceholder/StraightShroom_placeholder.png");
                var lob = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Plants/LobShroom/PvZPlaceholder/LobShroom_placeholder.png");

                // Measure the tight mesh, excluding transparent room for recoil.
                var visible = new Bounds();
                if (rep)
                {
                    var vertices = rep.vertices;
                    visible = new Bounds(vertices[0],Vector3.zero);
                    foreach (var v in vertices) visible.Encapsulate(v);
                }
                float repH = visible.size.y;
                float cabH = cab != null ? cab.bounds.size.y : 0f;
                float melH = mel != null ? mel.bounds.size.y : 0f;
                float strH = str != null ? str.bounds.size.y : 0f;
                float lobH = lob != null ? lob.bounds.size.y : 0f;

                bool ok = Mathf.Abs(strH - peaVisH) < 0.02f
                    && Mathf.Abs(lobH - peaVisH) < 0.02f
                    && Mathf.Abs(repH - peaVisH * 1.10f) < 0.02f
                    && Mathf.Abs(cabH - peaVisH * 1.45f) < 0.03f
                    && Mathf.Abs(melH - peaVisH * 1.60f) < 0.03f
                    && (melH * 1.28f) <= 1.25f;
                Check("C1_CalibratedPlantWorldHeights", ok,
                    $"str={strH:F3}, lob={lobH:F3} (1.0x), rep={repH:F3} (1.1x), cab={cabH:F3} (1.45x), mel={melH:F3} (1.6x, scaled={melH * 1.28f:F3})");
            }

            // C2: PvZWaterAssets loaded with LilyPad, PlantShadow, 6 splash frames, and 3 water SFX
            {
                var water = Resources.Load<PvZWaterAssets>(PvZWaterAssets.ResourcePath);
                bool ok = water != null
                    && water.lilyPad != null
                    && water.plantShadow != null
                    && water.splashFrames != null && water.splashFrames.Length == 6
                    && water.plantWaterSfx != null
                    && water.zombieEnteringWaterSfx != null
                    && water.zombieSplashSfx != null;
                Check("C2_PvZWaterAssetsWired", ok,
                    $"lilyPad={water?.lilyPad != null}, shadow={water?.plantShadow != null}, splashes={water?.splashFrames?.Length ?? 0}");
            }

            // C3: StraightShroom shoots strictly straight (IsLob=false, maxYDev=0) vs LobShroom shoots parabolic arc (IsLob=true, midYDev>1.5)
            {
                var cleanup = new List<GameObject>();
                var zData = ScriptableObject.CreateInstance<ZombieData>();
                zData.zombieType = ZombieType.Buckethead;
                zData.maxHp = 5;
                zData.speedMultiplier = 0.7f;
                zData.symbolChainLength = 1;
                try
                {
                    var straightData = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/StraightShroom.asset");
                    var lobData = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/LobShroom.asset");

                    var zGo = new GameObject("A3TestZombie");
                    zGo.transform.position = new Vector3(4f, 0f, 0f);
                    cleanup.Add(zGo);
                    var zc = zGo.AddComponent<ZombieController>();
                    zc.Initialize(zData, 0, 0.5f, -4.75f, 10, new SymbolEntry { id = "circle" }, null);

                    Vector3 start = new Vector3(-4f, zc.HitPoint.y, 0f);

                    var sGo = new GameObject("A3StraightProj");
                    sGo.transform.position = start;
                    cleanup.Add(sGo);
                    var sProj = sGo.AddComponent<Projectile>();
                    sProj.Launch(straightData, zc, null, 0);
                    float maxStraightYDev = 0f;
                    for (int i = 0; i < 20 && !sProj.HasHit; i++)
                    {
                        sProj.Step(0.02f);
                        maxStraightYDev = Mathf.Max(maxStraightYDev, Mathf.Abs(sProj.transform.position.y - start.y));
                    }

                    var lGo = new GameObject("A3LobProj");
                    lGo.transform.position = start;
                    cleanup.Add(lGo);
                    var lProj = lGo.AddComponent<Projectile>();
                    lProj.Launch(lobData, zc, null, 0);
                    lProj.Step(lobData.projectileFlightTime * 0.5f);
                    float lobMidYDev = lProj.transform.position.y - start.y;

                    bool ok = straightData != null && lobData != null
                        && straightData.projectileStyle == ProjectileStyle.Straight && !sProj.IsLob && maxStraightYDev < 0.001f
                        && lobData.projectileStyle == ProjectileStyle.Lob && lProj.IsLob && lobMidYDev > 1.5f;
                    Check("C3_StraightShroomLinearVsLobShroomArc", ok,
                        $"StraightShroom(style={straightData?.projectileStyle}, IsLob={sProj.IsLob}, maxYDev={maxStraightYDev:F4}); LobShroom(style={lobData?.projectileStyle}, IsLob={lProj.IsLob}, midYDev={lobMidYDev:F2})");
                }
                finally
                {
                    foreach (var go in cleanup) if (go != null) UnityEngine.Object.DestroyImmediate(go);
                    UnityEngine.Object.DestroyImmediate(zData);
                }
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[PlantScaleAndTrajectorySelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-branchATestOut");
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
