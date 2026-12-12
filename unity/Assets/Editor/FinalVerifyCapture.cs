using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>
    /// Comprehensive AG-19 real-play verification & evidence capture harness:
    /// - Task 2: 18-zombie lineup, Snorkel surface/submerged (1080x2340), 8-zombie floating symbol check (docs/evidence/unity-verify/)
    /// - Task 3: Spawn all 18 ZombieData via WaveSpawner, capture Console errors/warnings + 1 JPG per zombie + state transitions
    /// - Task 4: Real-play Map 4 fog (16:9 & 2200x1000), fog targeting block on rig, rig armor drop before/during/after, Map 5 roof rigs, Map 3/4 wall climb 3 frames
    /// - Task 5: Real-play UI captures (MainMenu, LevelSelect, Picker 5-5 & 3-5 at 16:9 & 20:9, HUD, Victory, GameOver)
    /// - Task 6: Editor surrogate profiling on 3-3 & 3-5 (~25-26 zombies): frame time avg/p99, batches, SetPass, texture memory
    /// </summary>
    [InitializeOnLoad]
    public static class FinalVerifyCapture
    {
        private const string RunningKey = "PTZ_AG19_VerifyRunning";
        private const string StartedKey = "PTZ_AG19_VerifyStarted";
        private const string PhaseKey = "PTZ_AG19_VerifyPhase";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static readonly List<string> _capturedConsoleErrors = new List<string>();
        private static string _activeZombieTag = "";

        private static string VerifyDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "unity-verify"));
        private static string Ag19Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag19"));

        static FinalVerifyCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnState;
            Application.logMessageReceived += OnConsoleLog;
        }

        private static void OnConsoleLog(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert || type == LogType.Warning)
            {
                if (!string.IsNullOrEmpty(_activeZombieTag))
                {
                    _capturedConsoleErrors.Add($"[{_activeZombieTag}][{type}] {condition}");
                }
            }
        }

        [MenuItem("PlantTouchZombie/AG-19 Run Phase 1 (Tasks 2, 3, 4)")]
        public static void RunPhase1() => Launch("phase1");

        [MenuItem("PlantTouchZombie/AG-19 Run Phase 2 (Tasks 5, 6)")]
        public static void RunPhase2() => Launch("phase2");

        private static void Launch(string phase)
        {
            Directory.CreateDirectory(VerifyDir);
            Directory.CreateDirectory(Path.Combine(VerifyDir, "zombies_18"));
            Directory.CreateDirectory(Ag19Dir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetString(PhaseKey, phase);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log("[FinalVerifyCapture] Completed phase=" + SessionState.GetString(PhaseKey, ""));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(12))
            {
                Debug.LogError("[FinalVerifyCapture] Timed out.");
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || _lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            try
            {
                if (!_started)
                {
                    _started = true;
                    Steps.Clear();
                    string phase = SessionState.GetString(PhaseKey, "phase1");
                    Steps.Push(phase == "phase2" ? Phase2Routine() : Phase1Routine());
                }
                while (Steps.Count > 0)
                {
                    var cur = Steps.Peek();
                    if (!cur.MoveNext()) { Steps.Pop(); continue; }
                    if (cur.Current is IEnumerator nested) { Steps.Push(nested); continue; }
                    return;
                }
                EditorApplication.isPlaying = false;
            }
            catch (Exception ex)
            {
                Debug.LogError("[FinalVerifyCapture] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator EnterStage(int map, int stage, float extraWait = 3.8f)
        {
            Time.timeScale = 1f;
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(map, stage) - 1;
            GameSession.HasExplicitSelection = true;

            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return null;
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(api.gameObject);
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;

            float end = Time.time + extraWait;
            while (Time.time < end) yield return null;
        }

        private static List<ZombieData> LoadAll18Zombies()
        {
            string[] names =
            {
                "Basic", "Conehead", "Buckethead", "Pogo", "Football", "Imp", "Gargantuar",
                "Newspaper", "DuckyTube", "Snorkel", "Balloon", "ScreenDoor", "Bungee", "BombCart",
                "BossShroomGargantuar", "BossShark", "BossFogGargantuar", "BossZomboss"
            };
            var list = new List<ZombieData>();
            foreach (var n in names)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{n}.asset");
                if (zd != null) list.Add(zd);
            }
            return list;
        }

        private static IEnumerator Phase1Routine()
        {
            var all18 = LoadAll18Zombies();

            // === TASK 2: Visual inspection of 18 zombies, Snorkel surface/submerged, 8 floating-symbol zombies ===
            yield return EnterStage(1, 1, 3.8f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.StopSpawning();
                gm.waveSpawner.ClearAllZombies();
                var spawned = new List<ZombieController>();
                for (int i = 0; i < all18.Count; i++)
                {
                    int row = i < 9 ? 0 : 1;
                    int col = i % 9;
                    float x = -3.8f + col * 0.92f;
                    float y = row == 0 ? 0.45f : -2.15f;
                    var z = gm.waveSpawner.SpawnExtraZombie(all18[i], row == 0 ? 1 : 4, new Vector3(x, y, 0f));
                    if (z != null) spawned.Add(z);
                }
                yield return Wait(0.25f);
                SaveCamera(Path.Combine(VerifyDir, "all_18_zombies_lineup.jpg"), 1920, 1080, 82);

                // Task 2c: 8 specific zombies with floating symbols
                gm.waveSpawner.ClearAllZombies();
                string[] eightNames = { "Balloon", "Bungee", "Conehead", "Newspaper", "Snorkel", "Imp", "BossZomboss", "Gargantuar" };
                for (int i = 0; i < eightNames.Length; i++)
                {
                    var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{eightNames[i]}.asset");
                    if (zd == null) continue;
                    float x = -3.6f + i * 1.02f;
                    var z = gm.waveSpawner.SpawnExtraZombie(zd, 2, new Vector3(x, -0.75f, 0f));
                    if (z != null)
                    {
                        var view = z.GetComponent<ZombieVisualView>();
                        Debug.Log($"[T2_QUEUE] {eightNames[i]}: view={view?.GetType().Name}, QueueOffset={view?.QueueOffset}, QueueScale={view?.QueueScale:F2}, sym={z.CurrentSymbol?.id}");
                    }
                }
                yield return Wait(0.25f);
                SaveCamera(Path.Combine(VerifyDir, "floating_symbols_8types.jpg"), 1920, 1080, 82);

                // Task 2b: Snorkel surface vs submerged in 1080x2340 (or 1920x1080) on Map 3-2 water lane
                yield return EnterStage(3, 2, 3.8f);
                gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                gm.waveSpawner.StopSpawning();
                gm.waveSpawner.ClearAllZombies();
                var snorkelData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Snorkel.asset");
                if (snorkelData != null)
                {
                    var zSurf = gm.waveSpawner.SpawnExtraZombie(snorkelData, 2, new Vector3(-1.2f, gm.laneLayout.GetLaneY(2), 0f));
                    var zSub = gm.waveSpawner.SpawnExtraZombie(snorkelData, 3, new Vector3(0.8f, gm.laneLayout.GetLaneY(3), 0f));
                    if (zSub != null) zSub.StepSpecialTimersForTest(3.1f); // transition to submerged
                    yield return Wait(0.2f);
                    SaveCamera(Path.Combine(VerifyDir, "snorkel_surface_vs_submerged.jpg"), 1920, 1080, 82);
                    Debug.Log($"[T2_SNORKEL] surfSub={zSurf?.IsSubmerged}, subSub={zSub?.IsSubmerged}");
                }
            }

            // === TASK 3: Spawn each of 18 zombies individually through WaveSpawner, test states & capture errors ===
            yield return EnterStage(3, 2, 3.8f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            for (int i = 0; i < all18.Count; i++)
            {
                var zd = all18[i];
                _activeZombieTag = zd.name;
                _capturedConsoleErrors.Clear();
                gm.waveSpawner.ClearAllZombies();
                int lane = zd.movementTerrain == ZombieMovementTerrain.Water ? 2 : 1;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(0.4f, gm.laneLayout.GetLaneY(lane), 0f));
                yield return Wait(0.35f);
                SaveCamera(Path.Combine(VerifyDir, "zombies_18", $"z{i + 1:00}_{zd.name}.jpg"), 1280, 720, 78);

                // Exercise hit & state transitions
                string stateNotes = "";
                if (z != null)
                {
                    if (zd.zombieType == ZombieType.Bungee) { z.StartBungeeDrop(); yield return Wait(0.6f); stateNotes += "bungeeDropped; "; }
                    if (zd.zombieType == ZombieType.Snorkel) { z.StepSpecialTimersForTest(3.1f); bool sub = z.IsSubmerged; z.StepSpecialTimersForTest(2.6f); stateNotes += $"sub={sub},resurf={!z.IsSubmerged}; "; }
                    z.TakeDamage(1, null);
                    yield return Wait(0.15f);
                    z.TakeDamage(Mathf.Max(1, z.CurrentHp), null);
                    yield return Wait(0.15f);
                    stateNotes += $"killed={!z.IsAlive}";
                }
                else stateNotes = "SPAWN_RETURNED_NULL";

                Debug.Log($"[T3_ZOMBIE] {zd.name} ({zd.zombieType}): errors={_capturedConsoleErrors.Count} | {stateNotes}"
                    + (_capturedConsoleErrors.Count > 0 ? " | " + string.Join(" // ", _capturedConsoleErrors.Take(3)) : ""));
                _activeZombieTag = "";
            }

            // === TASK 4a & 4b: Real-play Map 4 fog (4-4 & 4-2 at 16:9 and 2200x1000) + Rig fog targeting block ===
            foreach (var (s, label) in new[] { (4, "4-4"), (2, "4-2") })
            {
                yield return EnterStage(4, s, 6.5f);
                gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                foreach (var (ptag, pw, ph) in new[] { ("16x9", 1920, 1080), ("22x10", 2200, 1000) })
                {
                    var cam = Camera.main;
                    float prevA = cam.aspect, prevO = cam.orthographicSize; Vector3 prevP = cam.transform.position;
                    ApplyCamAspect(cam, pw, ph);
                    var texOn = RenderAt(cam, pw, ph);
                    var f1 = GameObject.Find("MapFogOverlay"); var f2 = GameObject.Find("MapFogOverlayDrift");
                    bool a1 = f1 != null && f1.activeSelf, a2 = f2 != null && f2.activeSelf;
                    if (f1 != null) f1.SetActive(false); if (f2 != null) f2.SetActive(false);
                    var texOff = RenderAt(cam, pw, ph);
                    if (f1 != null) f1.SetActive(a1); if (f2 != null) f2.SetActive(a2);
                    MeasureDelta($"T4A_{label}_{ptag}", gm, cam, texOn, texOff);
                    SaveTex(texOn, Path.Combine(Ag19Dir, $"fog_{label}_{ptag}_on.jpg"), 82);
                    if (ptag == "22x10") SaveTex(texOff, Path.Combine(Ag19Dir, $"fog_{label}_{ptag}_off.jpg"), 82);
                    UnityEngine.Object.DestroyImmediate(texOn); UnityEngine.Object.DestroyImmediate(texOff);
                    cam.aspect = prevA; cam.orthographicSize = prevO; cam.transform.position = prevP;
                }

                if (s == 4)
                {
                    // 4b: Verify rig symbol actually hidden in fog & targeting blocked
                    var basicZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
                    var zFog = gm.waveSpawner.SpawnExtraZombie(basicZ, 1, new Vector3(2.8f, gm.laneLayout.GetLaneY(1), 0f));
                    yield return Wait(0.15f);
                    if (zFog != null && zFog.CurrentSymbol != null)
                    {
                        string sid = zFog.CurrentSymbol.id;
                        int hp0 = zFog.CurrentHp, m0 = gm.Mistakes;
                        gm.OnSymbolRecognized(sid);
                        Debug.Log($"[T4B_RIG_FOG_TARGET] InFog x={zFog.transform.position.x:F2} sym={sid} visible={zFog.IsSymbolVisible} hp={hp0}->{zFog.CurrentHp} pending={zFog.PendingIncomingDamage} mistakes={m0}->{gm.Mistakes}");
                    }
                }
            }

            // === TASK 4c: Rig armor drop BEFORE / DROPPING / AFTER (Conehead, Buckethead, ScreenDoor) ===
            yield return EnterStage(1, 2, 3.8f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            foreach (var (aName, dmgToBreak) in new[] { ("Conehead", 1), ("Buckethead", 3), ("ScreenDoor", 2) })
            {
                gm.waveSpawner.ClearAllZombies();
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{aName}.asset");
                if (zd == null) continue;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, 2, new Vector3(0.4f, gm.laneLayout.GetLaneY(2), 0f));
                yield return Wait(0.2f);
                SaveCamera(Path.Combine(Ag19Dir, $"armor_{aName.ToLower()}_before.jpg"), 1920, 1080, 82);
                string symBefore = z?.CurrentSymbol?.id;
                if (z != null)
                {
                    for (int h = 0; h < dmgToBreak; h++) z.TakeDamage(1, null);
                    yield return Wait(0.22f);
                    SaveCamera(Path.Combine(Ag19Dir, $"armor_{aName.ToLower()}_dropping.jpg"), 1920, 1080, 82);
                    yield return Wait(1.05f);
                    SaveCamera(Path.Combine(Ag19Dir, $"armor_{aName.ToLower()}_after.jpg"), 1920, 1080, 82);
                    Debug.Log($"[T4C_ARMOR] {aName}: hp={z.CurrentHp}, armorDropped={z.ArmorDropped}, symBefore={symBefore}, symAfter={z.CurrentSymbol?.id}, alive={z.IsAlive}");
                }
            }

            // === TASK 4d: Map 5 roof rig zombies at 3 X positions ===
            yield return EnterStage(5, 5, 3.8f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var coneZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset");
            if (coneZ != null)
            {
                gm.waveSpawner.SpawnExtraZombie(coneZ, 0, new Vector3(3.3f, gm.laneLayout.GetLaneFeetY(0, 3.3f), 0f));
                gm.waveSpawner.SpawnExtraZombie(coneZ, 2, new Vector3(0.3f, gm.laneLayout.GetLaneFeetY(2, 0.3f), 0f));
                gm.waveSpawner.SpawnExtraZombie(coneZ, 4, new Vector3(-2.3f, gm.laneLayout.GetLaneFeetY(4, -2.3f), 0f));
                yield return Wait(0.5f);
                SaveCamera(Path.Combine(Ag19Dir, "roof_5-5_rigs_3x.jpg"), 1920, 1080, 82);
            }

            // === TASK 4e: Pool wall climb 3 frames (start, mid, landed) on 3-2 ===
            yield return EnterStage(3, 2, 3.8f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            if (coneZ != null)
            {
                gm.waveSpawner.SpawnExtraZombie(coneZ, 0, gm.laneLayout.GetSpawnPosition(0));
                gm.waveSpawner.SpawnExtraZombie(coneZ, 4, gm.laneLayout.GetSpawnPosition(4));
                yield return Wait(0.08f);
                SaveCamera(Path.Combine(Ag19Dir, "wall_3-2_f1_start.jpg"), 1920, 1080, 80);
                yield return Wait(0.50f);
                SaveCamera(Path.Combine(Ag19Dir, "wall_3-2_f2_mid.jpg"), 1920, 1080, 80);
                yield return Wait(0.95f);
                SaveCamera(Path.Combine(Ag19Dir, "wall_3-2_f3_landed.jpg"), 1920, 1080, 80);
            }
        }

        private static IEnumerator Phase2Routine()
        {
            // === TASK 5: UI captures (MainMenu, LevelSelect, Plant Picker 5-5 & 3-5 at 16:9 & 20:9, HUD, Victory, GameOver) ===
            var op = SceneManager.LoadSceneAsync("MainMenu");
            while (op != null && !op.isDone) yield return null;
            yield return Wait(0.3f);

            SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_main_menu.jpg"));

            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            if (menu != null)
            {
                var openLv = typeof(MainMenuController).GetMethod("OpenLevelSelect", BindingFlags.Instance | BindingFlags.NonPublic);
                var openPicker = typeof(MainMenuController).GetMethod("OpenPlantPicker", BindingFlags.Instance | BindingFlags.NonPublic);
                var togglePlant = typeof(MainMenuController).GetMethod("TogglePickedPlant", BindingFlags.Instance | BindingFlags.NonPublic);

                openLv?.Invoke(menu, null);
                yield return Wait(0.15f);
                SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_level_select.jpg"));

                openPicker?.Invoke(menu, new object[] { 5, 5 });
                togglePlant?.Invoke(menu, new object[] { PlantType.StraightShroom });
                yield return Wait(0.15f);
                SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_picker_5-5_16x9.jpg"));
                SaveMenuCanvas(2400, 1080, Path.Combine(Ag19Dir, "ui_picker_5-5_20x9.jpg"));

                openPicker?.Invoke(menu, new object[] { 3, 5 });
                yield return Wait(0.15f);
                SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_picker_3-5_16x9.jpg"));
                SaveMenuCanvas(2400, 1080, Path.Combine(Ag19Dir, "ui_picker_3-5_20x9.jpg"));
            }

            // Gameplay HUD + Victory + GameOver
            yield return EnterStage(3, 2, 4.0f);
            SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_hud_gameplay.jpg"));
            var hud = UnityEngine.Object.FindAnyObjectByType<GameplayHUD>();
            if (hud != null)
            {
                var showVic = typeof(GameplayHUD).GetMethod("ShowVictory", BindingFlags.Instance | BindingFlags.NonPublic);
                var showGo = typeof(GameplayHUD).GetMethod("ShowGameOver", BindingFlags.Instance | BindingFlags.NonPublic);
                showVic?.Invoke(hud, new object[] { 1500 });
                yield return Wait(0.1f);
                SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_victory.jpg"));
                showGo?.Invoke(hud, null);
                yield return Wait(0.1f);
                SaveMenuCanvas(1920, 1080, Path.Combine(Ag19Dir, "ui_gameover.jpg"));
            }

            // === TASK 6: Editor surrogate profiling on 3-3 and 3-5 (~25-26 active rig zombies, 15s real Play Mode) ===
            foreach (var (map, stg, label) in new[] { (3, 3, "3-3"), (3, 5, "3-5") })
            {
                yield return EnterStage(map, stg, 3.8f);
                var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                if (gm != null && gm.waveSpawner != null)
                {
                    // Ensure ~25 active zombies on screen simultaneously so surrogate profiling measures peak load
                    var poolTypes = new[] { "Basic", "Conehead", "Buckethead", "DuckyTube", "Snorkel", "Balloon" };
                    int targetCount = label == "3-5" ? 26 : 25;
                    for (int i = gm.waveSpawner.ActiveZombies.Count; i < targetCount; i++)
                    {
                        var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{poolTypes[i % poolTypes.Length]}.asset");
                        if (zd == null) continue;
                        int lane = zd.movementTerrain == ZombieMovementTerrain.Water ? (2 + (i % 2)) : (i % 2 == 0 ? (i % 2) : 4);
                        float x = 0.5f + (i % 7) * 0.45f;
                        gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(x, gm.laneLayout.GetLaneY(lane), 0f));
                    }

                    using var batchesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                    using var setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                    using var texMemRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
                    var frameTimesMs = new List<float>();
                    long batchSum = 0, setPassSum = 0, texMemMax = 0;

                    float endT = Time.realtimeSinceStartup + 15.0f;
                    while (Time.realtimeSinceStartup < endT)
                    {
                        float dtMs = Time.unscaledDeltaTime * 1000f;
                        if (dtMs > 0f && dtMs < 500f) frameTimesMs.Add(dtMs);
                        if (batchesRec.Valid) batchSum += batchesRec.LastValue;
                        if (setPassRec.Valid) setPassSum += setPassRec.LastValue;
                        if (texMemRec.Valid && texMemRec.LastValue > texMemMax) texMemMax = texMemRec.LastValue;
                        yield return null;
                    }
                    frameTimesMs.Sort();
                    float avgMs = frameTimesMs.Count > 0 ? frameTimesMs.Average() : 0f;
                    float p99Ms = frameTimesMs.Count > 0 ? frameTimesMs[Mathf.Clamp((int)(frameTimesMs.Count * 0.99f), 0, frameTimesMs.Count - 1)] : 0f;
                    double avgBatches = frameTimesMs.Count > 0 ? (double)batchSum / frameTimesMs.Count : 0;
                    double avgSetPass = frameTimesMs.Count > 0 ? (double)setPassSum / frameTimesMs.Count : 0;
                    double texMemMb = texMemMax / (1024.0 * 1024.0);
                    Debug.Log($"[T6_SURROGATE:{label}] activeZombies={gm.waveSpawner.ActiveZombies.Count}, samples={frameTimesMs.Count}, avgFrameMs={avgMs:F2}, p99FrameMs={p99Ms:F2}, avgBatches={avgBatches:F1}, avgSetPass={avgSetPass:F1}, texMemMB={texMemMb:F1}");
                }
            }
        }

        private static void ApplyCamAspect(Camera cam, int w, int h)
        {
            float aspect = (float)w / h;
            cam.aspect = aspect;
            var fitter = cam.GetComponent<CameraFitter2D>();
            if (fitter != null)
            {
                float size = Mathf.Max(Mathf.Min(fitter.targetWorldHeight * 0.5f, (fitter.playableWorldWidth * 0.5f) / aspect), fitter.minFrameSize);
                cam.orthographicSize = Mathf.Clamp(size, 2.35f, 3.0f);
                cam.transform.position = new Vector3(fitter.playableCenter.x, Mathf.Max(fitter.playableCenter.y, fitter.backgroundTopY - cam.orthographicSize), -10f);
            }
        }

        private static void MeasureDelta(string tag, GameManager gm, Camera cam, Texture2D on, Texture2D off)
        {
            float loseX = gm.laneLayout.loseLineX, spawnX = gm.laneLayout.spawnX;
            float visMaxX = Mathf.Lerp(loseX, spawnX, SymbolVisibility.FogVisibleLeftFraction);
            Vector3 vL = cam.WorldToViewportPoint(new Vector3(loseX, -2.8f, 0f));
            Vector3 vS = cam.WorldToViewportPoint(new Vector3(visMaxX, 0f, 0f));
            Vector3 vR = cam.WorldToViewportPoint(new Vector3(spawnX, 1.8f, 0f));
            int W = on.width, H = on.height;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(vL.x * W), 0, W - 1), xS = Mathf.Clamp(Mathf.RoundToInt(vS.x * W), 0, W - 1), x1 = Mathf.Clamp(Mathf.RoundToInt(vR.x * W), 0, W - 1);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(vL.y * H), 0, H - 1), y1 = Mathf.Clamp(Mathf.RoundToInt(vR.y * H), 0, H - 1);
            Color32[] a = on.GetPixels32(), b = off.GetPixels32();
            double lSum = 0, rSum = 0; long lCnt = 0, rCnt = 0;
            for (int y = y0; y <= y1; y += 2)
                for (int x = x0; x <= x1; x += 2)
                {
                    int idx = y * W + x;
                    double d = (0.299 * a[idx].r + 0.587 * a[idx].g + 0.114 * a[idx].b) - (0.299 * b[idx].r + 0.587 * b[idx].g + 0.114 * b[idx].b);
                    if (x < xS) { lSum += d; lCnt++; } else { rSum += d; rCnt++; }
                }
            Debug.Log($"[T4A_MEASURE:{tag}] ({W}x{H}) left60={(lCnt > 0 ? lSum / lCnt : 0):F2} | right40={(rCnt > 0 ? rSum / rCnt : 0):F2}");
        }

        private static void SaveCamera(string path, int w, int h, int q)
        {
            var cam = Camera.main; if (cam == null) return;
            float prevA = cam.aspect; cam.aspect = (float)w / h;
            var tex = RenderAt(cam, w, h);
            cam.aspect = prevA;
            SaveTex(tex, path, q);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void SaveMenuCanvas(int w, int h, string path)
        {
            var cam = Camera.main; if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length]; var cams = new Camera[canvases.Length]; var dists = new float[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode; cams[i] = canvases[i].worldCamera; dists[i] = canvases[i].planeDistance;
                if (canvases[i].isRootCanvas) { canvases[i].renderMode = RenderMode.ScreenSpaceCamera; canvases[i].worldCamera = cam; canvases[i].planeDistance = 5f; }
            }
            Canvas.ForceUpdateCanvases();
            try { SaveCamera(path, w, h, 82); }
            finally
            {
                for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cams[i]; canvases[i].planeDistance = dists[i]; }
            }
        }

        private static Texture2D RenderAt(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var pt = cam.targetTexture; var pa = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                return tex;
            }
            finally { cam.targetTexture = pt; RenderTexture.active = pa; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }

        private static void SaveTex(Texture2D tex, string path, int q)
        {
            byte[] jpg = tex.EncodeToJPG(q);
            File.WriteAllBytes(path, jpg);
            Debug.Log($"[FinalVerifyCapture] Saved {Path.GetFileName(path)} ({tex.width}x{tex.height}, {jpg.Length} bytes)");
        }

        private static IEnumerator Wait(float s)
        {
            float e = Time.time + s;
            while (Time.time < e) yield return null;
        }
    }
}
