using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-15 Branch C (C2 BakedZombieView red cues + guard,
    /// C3 neutral "Đã xử lý" feedback on lethal-pending casts, C5 baked texture Android overrides).
    /// Run via: -executeMethod PlantTouchZombie.Editor.P0FeedbackAndBudgetSelfTest.Run
    /// </summary>
    public static class P0FeedbackAndBudgetSelfTest
    {
        [MenuItem("PlantTouchZombie/Run P0 Feedback & Budget Self-Test")]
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

            // C1 & C2: BakedZombieView red cue for windingUp & inDanger + 0.001f SetPropertyBlock guard
            {
                var zData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossZomboss.asset");
                if (zData == null || zData.bakedVisuals == null)
                {
                    Check("C1_BakedRedCueWindingUpAndDanger", false, "BossZomboss.asset or bakedVisuals missing");
                    Check("C2_BakedSetFeedbackGuard", false, "BossZomboss.asset missing");
                }
                else
                {
                    var go = new GameObject("TestBakedCueZombie");
                    var zc = go.AddComponent<ZombieController>();
                    var view = go.AddComponent<BakedZombieView>();
                    var dataField = typeof(ZombieController).GetField("<Data>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                    dataField?.SetValue(zc, zData);
                    view.Initialize(zData, 40);

                    view.SetFeedback(windingUp: false, inDanger: false, pop: 0f);
                    int countBase = view.FeedbackBlockApplyCount;
                    bool neutralOk = Mathf.Approximately(view.LastFeedbackTintStrength, 0f) && view.LastFeedbackInkColor == Color.black;

                    // Identical call should be skipped by guard
                    view.SetFeedback(windingUp: false, inDanger: false, pop: 0.0005f);
                    int countAfterNoOp = view.FeedbackBlockApplyCount;

                    // windingUp -> bright red
                    view.SetFeedback(windingUp: true, inDanger: false, pop: 0f);
                    bool windupOk = view.LastWindingUp && Mathf.Approximately(view.LastFeedbackTintStrength, 1f) && view.LastFeedbackInkColor.r > 0.80f;

                    // inDanger -> dark red
                    view.SetFeedback(windingUp: false, inDanger: true, pop: 0f);
                    bool dangerOk = !view.LastWindingUp && view.LastInDanger && Mathf.Approximately(view.LastFeedbackTintStrength, 1f)
                        && view.LastFeedbackInkColor.r > 0.50f && view.LastFeedbackInkColor.r < 0.65f;

                    // back to normal -> cleared
                    view.SetFeedback(windingUp: false, inDanger: false, pop: 0f);
                    bool clearedOk = Mathf.Approximately(view.LastFeedbackTintStrength, 0f);

                    Check("C1_BakedRedCueWindingUpAndDanger", neutralOk && windupOk && dangerOk && clearedOk,
                        $"neutral={neutralOk}, windup={windupOk}, danger={dangerOk}, cleared={clearedOk}");
                    Check("C2_BakedSetFeedbackGuard", countAfterNoOp == countBase && view.FeedbackBlockApplyCount == countBase + 3,
                        $"base={countBase}, afterNoOp={countAfterNoOp}, final={view.FeedbackBlockApplyCount}");

                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // C3: FaceInk shader exposes _FaceTintStrength and _InkColor
            {
                Shader sh = Shader.Find("PvZ Symbols/Unlit Sprite Ink");
                bool hasTint = sh != null && sh.FindPropertyIndex("_FaceTintStrength") >= 0;
                bool hasInk = sh != null && sh.FindPropertyIndex("_InkColor") >= 0;
                Check("C3_FaceInkShaderHasTintProperty", hasTint && hasInk, $"shaderFound={sh != null}, hasTint={hasTint}, hasInk={hasInk}");
            }

            // C4: Redundant lethal-pending cast fires OnRedundantLethalCastFeedback + neutral pulse,
            // with zero stun, zero mistakes, zero strokesTotal skew
            {
                var gmGo = new GameObject("TestRedundantCastGM");
                var gm = gmGo.AddComponent<GameManager>();
                var ws = gmGo.AddComponent<WaveSpawner>();
                var ll = gmGo.AddComponent<LaneLayout>();
                gm.waveSpawner = ws;
                gm.laneLayout = ll;

                var plantGo = new GameObject("TestHeroPlant");
                var pc = plantGo.AddComponent<PlantController>();
                var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
                pc.Initialize(pea, 25);
                var m1s1 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map1/M1S1.asset");

                var heroListField = typeof(GameManager).GetField("_heroPlants", BindingFlags.Instance | BindingFlags.NonPublic);
                ((List<PlantController>)heroListField.GetValue(gm)).Add(pc);
                typeof(GameManager).GetField("_currentLevel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm, m1s1);
                typeof(GameManager).GetProperty("IsPlaying").SetValue(gm, true);

                var zGo = new GameObject("TestLethalPendingZombie");
                var zc = zGo.AddComponent<ZombieController>();
                var zData = ScriptableObject.CreateInstance<ZombieData>();
                zData.zombieType = ZombieType.Basic;
                zData.maxHp = 2;
                zData.speedMultiplier = 1f;
                var sym = new SymbolEntry { id = "dash", labelVi = "Gạch ngang" };
                zc.Initialize(zData, 2, 0.5f, -4.75f, 40, sym, _ => sym);
                zc.AddPendingDamage(zc.CurrentHp); // lethal pending already in flight

                var activeField = typeof(WaveSpawner).GetField("_activeZombies", BindingFlags.Instance | BindingFlags.NonPublic);
                ((List<ZombieController>)activeField.GetValue(ws)).Add(zc);

                string receivedSymbol = null;
                gm.OnRedundantLethalCastFeedback += s => receivedSymbol = s;

                gm.OnSymbolRecognized("dash");

                var report = gm.BuildRunReport(false, 0, 0);
                bool ok = receivedSymbol == "dash"
                    && gm.RedundantLethalCasts == 1
                    && !gm.IsStunned
                    && gm.Mistakes == 0
                    && report.strokesTotal == 0
                    && zc.SymbolPopTimer > 0f;

                Check("C4_RedundantLethalCastNeutralFeedback", ok,
                    $"eventSym={receivedSymbol}, count={gm.RedundantLethalCasts}, stunned={gm.IsStunned}, mistakes={gm.Mistakes}, strokes={report.strokesTotal}, popTimer={zc.SymbolPopTimer:F2}");

                UnityEngine.Object.DestroyImmediate(zGo);
                UnityEngine.Object.DestroyImmediate(plantGo);
                UnityEngine.Object.DestroyImmediate(gmGo);
            }

            // Verify the Android settings stored in the asset metadata.
            {
                const string folder = "Assets/PvZBakedSymbols";
                string[] paths = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
                int invalid = 0;
                foreach (string guid in paths)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    var android = importer.GetPlatformTextureSettings("Android");
                    if (!android.overridden || android.maxTextureSize != 512 ||
                        android.format != TextureImporterFormat.ETC2_RGBA8 ||
                        importer.mipmapEnabled || importer.isReadable)
                    {
                        invalid++;
                        Debug.LogError($"[P0FeedbackAndBudgetSelfTest] Invalid Android override: {path}");
                    }
                }

                Check("C5_BakedTextureAndroidOverrides", paths.Length > 0 && invalid == 0,
                    $"textures={paths.Length}, invalid={invalid}");
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[P0FeedbackAndBudgetSelfTest] SUMMARY: {pass}/{total} PASS");

            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
