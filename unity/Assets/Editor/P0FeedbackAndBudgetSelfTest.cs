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
    /// C3 neutral "Đã xử lý" feedback on lethal-pending casts, C5 zombie texture Android overrides).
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
            // (Uses an in-memory BakedZombieVisuals fixture since PR #44/#47 migrated BossZomboss to RigZombieView.)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieAnimation/Special/BakedZombie.mat");
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var sp = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                var bv = ScriptableObject.CreateInstance<BakedZombieVisuals>();
                bv.material = mat;
                bv.states = new[]
                {
                    new BakedZombieVisuals.State { name = "default", hiddenSprite = sp, symbols = new[] { sp } }
                };
                var zData = ScriptableObject.CreateInstance<ZombieData>();
                zData.zombieType = ZombieType.Basic;
                zData.maxHp = 2;
                zData.bakedVisuals = bv;
                zData.defaultSprite = sp;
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
                    UnityEngine.Object.DestroyImmediate(zData);
                    UnityEngine.Object.DestroyImmediate(bv);
                    UnityEngine.Object.DestroyImmediate(sp);
                    UnityEngine.Object.DestroyImmediate(tex);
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
                const string armorFolder = "Assets/Resources/ArmorDrops";
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ZombieAnimation", armorFolder });
                int textures = 0;
                int invalid = 0;
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                    textures++;
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                    {
                        invalid++;
                        Debug.LogError($"[P0FeedbackAndBudgetSelfTest] Missing texture importer: {path}");
                        continue;
                    }

                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    int longestEdge = Mathf.Max(width, height);
                    int minimumSize = path.StartsWith(armorFolder + "/", StringComparison.Ordinal) ? 1 : 128;
                    int expectedSize = path switch
                    {
                        "Assets/Resources/ArmorDrops/Unarmored_BasicBody.png" => 2048,
                        "Assets/ZombieAnimation/Rigs/Supplement/BossShark/rider_torso.png" => 2048,
                        // Runtime sprite rectangles use the default import's pixel coordinates.
                        "Assets/ZombieAnimation/Rigs/HeadArt/Balloon.png" or
                        "Assets/ZombieAnimation/Rigs/HeadArt/DuckyTube.png" or
                        "Assets/ZombieAnimation/Rigs/HeadArt/Classic/olive.png" => importer.GetDefaultPlatformTextureSettings().maxTextureSize,
                        "Assets/ZombieAnimation/Special/hidden_no_symbol.png" => 512,
                        // Cắt theo Rect trong ZombieHeadArt; phải giữ cùng kích thước import với nền tảng mặc định (xem docs/asset-conventions.md)
                        "Assets/ZombieAnimation/Rigs/HeadArt/Classic/olive.png" => 512,
                        "Assets/ZombieAnimation/Rigs/HeadArt/DuckyTube.png" => 512,
                        _ => Mathf.Clamp(Mathf.NextPowerOfTwo(longestEdge), minimumSize, 1024)
                    };
                    var android = importer.GetPlatformTextureSettings("Android");
                    if (!android.overridden || android.maxTextureSize != expectedSize ||
                        android.format != TextureImporterFormat.ETC2_RGBA8)
                    {
                        invalid++;
                        Debug.LogError($"[P0FeedbackAndBudgetSelfTest] Invalid Android override: {path} " +
                            $"({width}x{height}, expected {expectedSize}, actual {android.maxTextureSize}, " +
                            $"format={android.format}, overridden={android.overridden})");
                    }
                }

                Check("C5_ZombieTextureAndroidOverrides", textures > 0 && invalid == 0,
                    $"textures={textures}, invalid={invalid}");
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
