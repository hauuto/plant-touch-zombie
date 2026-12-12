using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag21VerifyAfterVyx
    {
        private const string RunningKey = "PTZ_AG21_Running";
        private const string PhaseKey = "PTZ_AG21_Phase";
        private const string StartedKey = "PTZ_AG21_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static string _activeLogTag = "";
        private static readonly List<string> _capturedErrors = new List<string>();
        private static readonly List<string> _capturedWarnings = new List<string>();

        private static string Ag21Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag21"));

        static Ag21VerifyAfterVyx()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Application.logMessageReceived += OnConsoleLog;
        }

        private static void OnConsoleLog(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(RunningKey, false) || string.IsNullOrEmpty(_activeLogTag)) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _capturedErrors.Add($"[{_activeLogTag}][{type}] {condition}");
            else if (type == LogType.Warning)
                _capturedWarnings.Add($"[{_activeLogTag}][Warn] {condition}");
        }

        public static void CaptureStandaloneHeads()
        {
            SwitchTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, "StandaloneWindows64");
            Launch("standalone");
        }

        public static void RunAndroidVerifyAll()
        {
            SwitchTarget(BuildTargetGroup.Android, BuildTarget.Android, "Android");
            Launch("android_all");
        }

        private static void SwitchTarget(BuildTargetGroup group, BuildTarget target, string label)
        {
            var prev = EditorUserBuildSettings.activeBuildTarget;
            if (prev == target)
            {
                Debug.Log($"[AG21_SWITCH] Already on {label} ({target}), switchTime=0.00s");
                return;
            }
            var sw = Stopwatch.StartNew();
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            sw.Stop();
            Debug.Log($"[AG21_SWITCH] {prev} -> {target} ({label}) ok={ok} switchTime={sw.Elapsed.TotalSeconds:F2}s");
        }

        private static void Launch(string phase)
        {
            Directory.CreateDirectory(Ag21Dir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetString(PhaseKey, phase);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log("[AG21_DONE] phase=" + SessionState.GetString(PhaseKey, ""));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(12))
            {
                Debug.LogError("[AG21] Timed out.");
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
                    string phase = SessionState.GetString(PhaseKey, "standalone");
                    Steps.Push(phase == "standalone" ? StandaloneRoutine() : AndroidAllRoutine());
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
                Debug.LogError("[AG21] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator EnterStage(int map, int stage, float waitSec = 4.2f, PlantData[] pickedPlants = null)
        {
            Time.timeScale = 1f;
            if (pickedPlants != null && pickedPlants.Length > 0)
                GameSession.SetSelectedHeroPlants(pickedPlants.Select(p => p.plantType));
            else
                GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(map, stage) - 1;
            GameSession.HasExplicitSelection = true;

            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return null;
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None))
                UnityEngine.Object.Destroy(api.gameObject);
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;

            float end = Time.time + waitSec;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator Wait(float sec)
        {
            float end = Time.time + sec;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator StandaloneRoutine()
        {
            Debug.Log($"[AG21_START] Standalone ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget}");
            yield return CaptureHeadsAndLineup("standalone", logShadowAndQueue: false);
        }

        private static IEnumerator AndroidAllRoutine()
        {
            Debug.Log($"[AG21_START] AndroidAll ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget}");

            // Task 2f + 3d + 3e: Android heads (6 types + 18 lineup + ground shadows + QueueOffset)
            yield return CaptureHeadsAndLineup("android", logShadowAndQueue: true);

            // Task 1d: Spawn all 18 zombies individually and check Console errors/warnings
            yield return Verify18ZombiesConsole();

            // Task 2a: Map 4-4 fog targeting block + 16:9 & 2200x1000, Map 4-2 decorative fog
            yield return VerifyFog4_4And4_2();

            // Task 2b: Armor drop on rig (Conehead, Buckethead, ScreenDoor)
            yield return VerifyArmorDropRig();

            // Task 2c: Map 5-5 Roof slope
            yield return VerifyRoof5_5();

            // Task 2d: Map 3-2 Pool wall climb (real play natural wave)
            yield return VerifyPoolWallClimb3_2();

            // Task 3a: FlagMeterView & WaveProgressTracker + OnVictory
            yield return VerifyFlagMeterAndVictory();

            // Task 3b & 3f: HouseEntry defeat -> GameOver -> StartLevel retry + HandleGameOver(LastBiter / null)
            yield return VerifyHouseEntryAndBiteDefeat();

            // Task 3c: GargantuarThrow
            yield return VerifyGargantuarThrow();

            // Task 4: Texture memory & max simultaneous zombies on 3-3 & 3-5
            yield return MeasureStage3_3And3_5();
        }

        private static readonly string[] All18Names =
        {
            "Basic", "Conehead", "Buckethead", "Pogo", "Football", "Imp", "Gargantuar",
            "Newspaper", "DuckyTube", "Snorkel", "Balloon", "ScreenDoor", "Bungee", "BombCart",
            "BossShroomGargantuar", "BossShark", "BossFogGargantuar", "BossZomboss"
        };

        private static IEnumerator CaptureHeadsAndLineup(string tag, bool logShadowAndQueue)
        {
            yield return EnterStage(1, 1, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            string[] focus = { "Basic", "Conehead", "Buckethead", "DuckyTube", "Balloon", "Pogo" };
            var spawned = new List<ZombieController>();
            for (int i = 0; i < focus.Length; i++)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{focus[i]}.asset");
                if (zd == null) continue;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, 2, new Vector3(-3.1f + i * 1.25f, gm.laneLayout.GetLaneY(2), 0f));
                if (z != null) spawned.Add(z);
            }
            yield return Wait(0.3f);
            foreach (var z in spawned)
            {
                var srs = z.GetComponentsInChildren<SpriteRenderer>(true);
                var parts = new List<string>();
                foreach (var sr in srs)
                {
                    if (sr == null || sr.sprite == null) continue;
                    string n = sr.gameObject.name;
                    if (n.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
                        parts.Add($"{n}({sr.sprite.texture?.name}:{sr.sprite.texture?.width}x{sr.sprite.texture?.height},r={sr.sprite.rect.x:F0},{sr.sprite.rect.y:F0},{sr.sprite.rect.width:F0}x{sr.sprite.rect.height:F0})");
                }
                Debug.Log($"[AG21_FACE_{tag.ToUpperInvariant()}] {z.Data.name} | {string.Join(" | ", parts)}");
            }
            SaveCamera(Path.Combine(Ag21Dir, $"heads_{tag}_6types.jpg"), 1920, 1080, 85);

            gm.waveSpawner.ClearAllZombies();
            for (int i = 0; i < All18Names.Length; i++)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{All18Names[i]}.asset");
                if (zd == null) continue;
                int row = i < 9 ? 0 : 1;
                int col = i % 9;
                float x = -3.8f + col * 0.92f;
                float y = row == 0 ? 0.45f : -2.15f;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, row == 0 ? 1 : 4, new Vector3(x, y, 0f));
                if (logShadowAndQueue && z != null)
                {
                    var view = z.GetComponent<ZombieVisualView>();
                    var shadow = z.GetComponentInChildren<ZombieGroundShadow>(true);
                    Debug.Log($"[AG21_QUEUE_SHADOW] {zd.name} | view={view?.GetType().Name} | QueueOffset={view?.QueueOffset} | hasShadow={shadow != null}");
                }
            }
            yield return Wait(0.3f);
            SaveCamera(Path.Combine(Ag21Dir, $"heads_{tag}_lineup18.jpg"), 1920, 1080, 85);
        }

        private static IEnumerator Verify18ZombiesConsole()
        {
            Debug.Log("=== [AG21_T1D] 18 Zombies Console Check ===");
            yield return EnterStage(3, 2, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            int totalErrors = 0;
            int totalWarnings = 0;
            foreach (var name in All18Names)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{name}.asset");
                gm.waveSpawner.ClearAllZombies();
                _capturedErrors.Clear();
                _capturedWarnings.Clear();
                _activeLogTag = name;
                int lane = zd.movementTerrain == ZombieMovementTerrain.Water ? 2 : 1;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(0.5f, gm.laneLayout.GetLaneY(lane), 0f));
                yield return Wait(0.25f);
                bool hasAnim = z != null && (z.GetComponent<RigZombieView>() != null || z.GetComponent<AnimatedZombieView>() != null);
                _activeLogTag = "";
                totalErrors += _capturedErrors.Count;
                totalWarnings += _capturedWarnings.Count;
                Debug.Log($"[AG21_T1D] {name} | spawned={z != null} | hasAnim={hasAnim} | errs={_capturedErrors.Count} | warns={_capturedWarnings.Count}");
                foreach (var e in _capturedErrors) Debug.LogError($"[AG21_T1D_ERR] {e}");
            }
            Debug.Log($"[AG21_T1D_SUMMARY] totalZombies={All18Names.Length} totalErrors={totalErrors} totalWarnings={totalWarnings}");
        }

        private static IEnumerator VerifyFog4_4And4_2()
        {
            Debug.Log("=== [AG21_T2A] Map 4-4 Zone Fog & Map 4-2 Decorative Fog ===");
            yield return EnterStage(4, 4, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var zFog = gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(2.5f, gm.laneLayout.GetLaneY(1), 0f));
            var zVis = gm.waveSpawner.SpawnExtraZombie(basic, 4, new Vector3(-1.2f, gm.laneLayout.GetLaneY(4), 0f));
            yield return Wait(0.2f);
            int hpBefore = zFog.CurrentHp;
            int mistakesBefore = gm.Mistakes;
            string fogSym = zFog.CurrentSymbol?.id;
            // Ensure zVis doesn't share fogSym so we test pure fog rejection
            if (zVis.CurrentSymbol?.id == fogSym) gm.waveSpawner.ClearAllZombies();
            if (zFog == null || !zFog.IsAlive) zFog = gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(2.5f, gm.laneLayout.GetLaneY(1), 0f));
            yield return Wait(0.15f);
            hpBefore = zFog.CurrentHp;
            mistakesBefore = gm.Mistakes;
            fogSym = zFog.CurrentSymbol?.id;
            gm.OnSymbolRecognized(fogSym);
            Debug.Log($"[AG21_T2A_FOG44] sym={fogSym} isVisible={zFog.IsSymbolVisible} hp={hpBefore}->{zFog.CurrentHp} pending={zFog.PendingIncomingDamage} mistakes={mistakesBefore}->{gm.Mistakes}");
            SaveCamera(Path.Combine(Ag21Dir, "fog_4_4_16x9.jpg"), 1920, 1080, 82);
            SaveCamera(Path.Combine(Ag21Dir, "fog_4_4_2200x1000.jpg"), 2200, 1000, 82);

            yield return EnterStage(4, 2, 4.2f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            Debug.Log($"[AG21_T2A_FOG42] DecorativeFogAlpha={SymbolVisibility.DecorativeFogAlpha:F2}/{SymbolVisibility.DecorativeFogLayer2Alpha:F2}");
            SaveCamera(Path.Combine(Ag21Dir, "fog_4_2_decorative.jpg"), 1920, 1080, 82);
        }

        private static IEnumerator VerifyArmorDropRig()
        {
            Debug.Log("=== [AG21_T2B] Rig Armor Drop (Conehead, Buckethead, ScreenDoor) ===");
            yield return EnterStage(1, 1, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var cone = gm.waveSpawner.SpawnExtraZombie(AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset"), 1, new Vector3(-0.5f, gm.laneLayout.GetLaneY(1), 0f));
            var bucket = gm.waveSpawner.SpawnExtraZombie(AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Buckethead.asset"), 2, new Vector3(0.8f, gm.laneLayout.GetLaneY(2), 0f));
            var door = gm.waveSpawner.SpawnExtraZombie(AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/ScreenDoor.asset"), 3, new Vector3(2.1f, gm.laneLayout.GetLaneY(3), 0f));
            yield return Wait(0.2f);
            cone.TakeDamage(1, null); // 3 -> 2 (cone drops)
            bucket.TakeDamage(3, null); // 5 -> 2 (bucket drops)
            door.TakeDamage(1, null); // partial hit, shield still intact
            yield return Wait(0.35f);
            Debug.Log($"[AG21_T2B] Conehead hp={cone.CurrentHp} alive={cone.IsAlive} | Buckethead hp={bucket.CurrentHp} alive={bucket.IsAlive} | ScreenDoor hp={door.CurrentHp} alive={door.IsAlive}");
            SaveCamera(Path.Combine(Ag21Dir, "armor_drop_rig.jpg"), 1920, 1080, 82);
        }

        private static IEnumerator VerifyRoof5_5()
        {
            Debug.Log("=== [AG21_T2C] Map 5-5 Roof Slope ===");
            var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
            yield return EnterStage(5, 5, 4.2f, new[] { pea });
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            float[] xs = { -2.0f, 0.0f, 2.5f };
            var zs = new List<ZombieController>();
            for (int lane = 0; lane < 5; lane++)
            {
                float x = xs[lane % xs.Length];
                float y = gm.laneLayout.GetLaneFeetY(lane, x);
                var z = gm.waveSpawner.SpawnExtraZombie(basic, lane, new Vector3(x, y, 0f));
                if (z != null) zs.Add(z);
            }
            yield return Wait(0.5f);
            foreach (var z in zs)
            {
                float expY = gm.laneLayout.GetLaneFeetY(z.LaneIndex, z.transform.position.x);
                Debug.Log($"[AG21_T2C] lane={z.LaneIndex} x={z.transform.position.x:F2} y={z.transform.position.y:F3} expRoofY={expY:F3} diff={Mathf.Abs(z.transform.position.y - expY):F4}");
            }
            SaveCamera(Path.Combine(Ag21Dir, "roof_5_5_16x9.jpg"), 1920, 1080, 82);
            SaveCamera(Path.Combine(Ag21Dir, "roof_5_5_2200x1000.jpg"), 2200, 1000, 82);
        }

        private static IEnumerator VerifyPoolWallClimb3_2()
        {
            Debug.Log("=== [AG21_T2D] Map 3-2 Pool Wall Climb ===");
            yield return EnterStage(3, 2, 0.5f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            ZombieController tracked = null;
            float waitStart = Time.time;
            while (Time.time - waitStart < 15f)
            {
                var all = UnityEngine.Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None);
                foreach (var z in all) { if (z != null && z.IsAlive) { tracked = z; break; } }
                if (tracked != null) break;
                yield return null;
            }
            if (tracked == null) { Debug.LogError("[AG21_T2D] No natural wave zombie spawned."); yield break; }
            float laneY = gm.laneLayout.GetLaneY(tracked.LaneIndex);
            float t0 = Time.time;
            float nextLog = 0f;
            bool savedStart = false, savedEnd = false;
            while (tracked != null && (Time.time - t0) <= 1.65f)
            {
                float elapsed = Time.time - t0;
                if (!savedStart)
                {
                    SaveCamera(Path.Combine(Ag21Dir, "pool_3_2_climb_start.jpg"), 1280, 720, 82);
                    savedStart = true;
                }
                if (elapsed >= nextLog - 0.005f)
                {
                    var p = tracked.transform.position;
                    string st = tracked.IsClimbingWall ? "climb" : (tracked.IsInPool ? "swim" : "walk");
                    Debug.Log($"[AG21_T2D_TELEM] t={elapsed:F2}s lane={tracked.LaneIndex} x={p.x:F3} y={p.y:F3} laneY={laneY:F3} dy={p.y - laneY:+0.000;-0.000;0.000} state={st}");
                    nextLog += 0.1f;
                }
                if (!savedEnd && elapsed >= 1.4f)
                {
                    SaveCamera(Path.Combine(Ag21Dir, "pool_3_2_climb_end.jpg"), 1280, 720, 82);
                    savedEnd = true;
                }
                yield return null;
            }
        }

        private static IEnumerator VerifyFlagMeterAndVictory()
        {
            Debug.Log("=== [AG21_T3A] FlagMeterView & WaveProgressTracker & Victory ===");
            yield return EnterStage(1, 1, 0.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            // Wait until IsPlaying becomes true
            float waitStart = Time.time;
            while (!gm.IsPlaying && Time.time - waitStart < 6f) yield return null;

            bool victoryFired = false;
            int victoryScore = -1;
            bool hugeWaveFired = false;
            gm.OnVictory += s => { victoryFired = true; victoryScore = s; };
            gm.OnHugeWave += _ => { hugeWaveFired = true; };

            // Capture 1: Start (0%)
            Debug.Log($"[AG21_T3A] start progress={gm.WaveProgress:F3}");
            SaveCamera(Path.Combine(Ag21Dir, "flag_1_start.jpg"), 1280, 720, 82);

            // Let real time run for 3s to confirm time-based progress increases
            yield return Wait(3.0f);
            float progAfter3s = gm.WaveProgress;
            Debug.Log($"[AG21_T3A] after 3s progress={progAfter3s:F3}");
            SaveCamera(Path.Combine(Ag21Dir, "flag_2_mid.jpg"), 1280, 720, 82);

            // Trigger HugeWave warning via HandleHugeWave reflection or wait for wave; check real HUD + tracker
            var handleHuge = typeof(GameManager).GetMethod("HandleHugeWave", BindingFlags.Instance | BindingFlags.NonPublic);
            int lastWaveIdx = Mathf.Max(0, gm.CurrentLevel.waves.Count - 1);
            handleHuge?.Invoke(gm, new object[] { lastWaveIdx, true });
            yield return Wait(0.25f);
            Debug.Log($"[AG21_T3A] after HugeWave progress={gm.WaveProgress:F3} hugeWaveFired={hugeWaveFired}");
            SaveCamera(Path.Combine(Ag21Dir, "flag_3_hugewave.jpg"), 1280, 720, 82);

            // Trigger Victory via clearing all zombies after stopping waves
            gm.waveSpawner.StopSpawning();
            var handleVictory = typeof(GameManager).GetMethod("HandleVictory", BindingFlags.Instance | BindingFlags.NonPublic);
            handleVictory?.Invoke(gm, null);
            yield return Wait(0.3f);
            Debug.Log($"[AG21_T3A] after Victory progress={gm.WaveProgress:F3} victoryFired={victoryFired} score={victoryScore}");
            SaveCamera(Path.Combine(Ag21Dir, "flag_4_end.jpg"), 1280, 720, 82);

            // Verify StartLevel resets progress to 0
            gm.StartLevel(0);
            yield return Wait(0.1f);
            Debug.Log($"[AG21_T3A] after StartLevel reset progress={gm.WaveProgress:F3} isPlaying={gm.IsPlaying}");
        }

        private static IEnumerator VerifyHouseEntryAndBiteDefeat()
        {
            Debug.Log("=== [AG21_T3B_T3F] HouseEntry Defeat, Retry & Bite Defeat ===");
            yield return EnterStage(1, 1, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            bool gameOverFired = false;
            float gameOverTime = -1f;
            gm.OnGameOver += () => { gameOverFired = true; gameOverTime = Time.time; };

            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            // Spawn zombie right before loseLineX on lane 1 so it crosses naturally in real play
            var z = gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(gm.laneLayout.loseLineX + 0.12f, gm.laneLayout.GetLaneY(1), 0f));
            float tCross = -1f;
            bool savedMid = false;
            float tStart = Time.time;
            while (!gameOverFired && Time.time - tStart < 15f)
            {
                if (tCross < 0f && gm.EnteringHouse)
                {
                    tCross = Time.time;
                    Debug.Log($"[AG21_T3B] EnteringHouse started at t={tCross - tStart:F2}s");
                }
                if (gm.EnteringHouse && !savedMid && (Time.time - tCross) >= 0.8f)
                {
                    SaveCamera(Path.Combine(Ag21Dir, "house_entry_mid.jpg"), 1280, 720, 82);
                    savedMid = true;
                }
                yield return null;
            }
            float entryDur = (tCross >= 0f && gameOverTime >= 0f) ? (gameOverTime - tCross) : -1f;
            Debug.Log($"[AG21_T3B] gameOverFired={gameOverFired} entryDuration={entryDur:F2}s EnteringHouseAfter={gm.EnteringHouse}");
            yield return Wait(0.25f);
            SaveCamera(Path.Combine(Ag21Dir, "house_entry_gameover.jpg"), 1280, 720, 82);

            // Retry via StartLevel
            gm.StartLevel(0);
            yield return Wait(0.2f);
            Debug.Log($"[AG21_T3B_RETRY] IsPlaying={gm.IsPlaying} EnteringHouse={gm.EnteringHouse} WaveProgress={gm.WaveProgress:F3} activeZombies={gm.waveSpawner.ActiveZombies.Count}");

            // Task 3f: HandleGameOver(null) & HandleGameOver(LastBiter)
            var handleGameOver = typeof(GameManager).GetMethod("HandleGameOver", BindingFlags.Instance | BindingFlags.NonPublic);
            bool nullGameOverOk = false;
            bool nullFired = false;
            gm.OnGameOver += () => nullFired = true;
            try
            {
                handleGameOver?.Invoke(gm, new object[] { null });
                nullGameOverOk = nullFired && !gm.EnteringHouse;
            }
            catch (Exception ex)
            {
                Debug.LogError("[AG21_T3F] HandleGameOver(null) threw: " + ex);
            }
            Debug.Log($"[AG21_T3F] HandleGameOver(null) ok={nullGameOverOk} fired={nullFired}");

            // Hero bite defeat with non-null LastBiter
            gm.StartLevel(0);
            yield return Wait(0.2f);
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var heroSlot = SupportPlant.All.FirstOrDefault(p => p != null && p.gameObject.scene == gm.gameObject.scene);
            var biter = gm.waveSpawner.SpawnExtraZombie(basic, heroSlot != null ? heroSlot.Lane : 0, new Vector3(-2.5f, gm.laneLayout.GetLaneY(0), 0f));
            bool biteNoEx = false;
            try
            {
                if (heroSlot != null) heroSlot.TakeBite(9999f, biter);
                biteNoEx = true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[AG21_T3F] Hero TakeBite defeat threw: " + ex);
            }
            yield return Wait(0.2f);
            Debug.Log($"[AG21_T3F] HeroBiteDefeat(LastBiter!=null) noEx={biteNoEx} EnteringHouse={gm.EnteringHouse} IsPlaying={gm.IsPlaying}");
        }

        private static IEnumerator VerifyGargantuarThrow()
        {
            Debug.Log("=== [AG21_T3C] GargantuarThrow ===");
            yield return EnterStage(1, 6, 4.2f, new[] { AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset") });
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var gargData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Gargantuar.asset");
            var garg = gm.waveSpawner.SpawnExtraZombie(gargData, 2, new Vector3(2.2f, gm.laneLayout.GetLaneY(2), 0f));
            yield return Wait(0.2f);
            // Trigger Smash() on Gargantuar when no plant within 2.4f -> starts GargantuarThrow
            var smashMethod = typeof(ZombieController).GetMethod("Smash", BindingFlags.Instance | BindingFlags.NonPublic);
            smashMethod?.Invoke(garg, null);
            var activeThrowProp = typeof(ZombieController).GetProperty("ActiveThrow", BindingFlags.Instance | BindingFlags.NonPublic);
            var activeThrow = activeThrowProp?.GetValue(garg);
            Debug.Log($"[AG21_T3C] After Smash: ActiveThrow!=null -> {activeThrow != null}");
            yield return Wait(0.45f);
            SaveCamera(Path.Combine(Ag21Dir, "gargantuar_throw.jpg"), 1280, 720, 82);
            yield return Wait(1.0f);
            var afterThrow = activeThrowProp?.GetValue(garg);
            Debug.Log($"[AG21_T3C] After 1.45s: ActiveThrow!=null -> {afterThrow != null} gargAlive={garg.IsAlive}");
        }

        private static IEnumerator MeasureStage3_3And3_5()
        {
            Debug.Log("=== [AG21_T4] Texture Memory & Frame Time Surrogate (3-3 & 3-5) ===");
            yield return MeasureOneStage(3, 3, "3-3", null);
            var snow = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/SnowPea.asset");
            var cab = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/CabbagePult.asset");
            yield return MeasureOneStage(3, 5, "3-5", new[] { snow, cab });
        }

        private static IEnumerator MeasureOneStage(int map, int stage, string label, PlantData[] picks)
        {
            yield return EnterStage(map, stage, 4.2f, picks);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            // Spawn 26 zombies across all 5 lanes to reproduce peak load
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var duck = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            for (int i = 0; i < 26; i++)
            {
                int lane = i % 5;
                var zd = (lane == 2 || lane == 3) ? duck : basic;
                float x = -1.5f + (i % 9) * 0.62f;
                gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(x, gm.laneLayout.GetLaneY(lane), 0f));
            }
            yield return Wait(0.3f);
            var dts = new List<float>();
            int maxZombies = 0;
            for (int f = 0; f < 90; f++)
            {
                dts.Add(Time.unscaledDeltaTime * 1000f);
                if (gm.waveSpawner.ActiveZombies.Count > maxZombies) maxZombies = gm.waveSpawner.ActiveZombies.Count;
                yield return null;
            }
            dts.Sort();
            float avgMs = dts.Average();
            float p99Ms = dts[Mathf.Clamp((int)(dts.Count * 0.99f), 0, dts.Count - 1)];
            double texMB = Texture.currentTextureMemory / (1024.0 * 1024.0);
            Debug.Log($"[AG21_T4_{label}] maxSimultaneousZombies={maxZombies} texMemMB={texMB:F1} editorVsyncAvgMs={avgMs:F2} editorVsyncP99Ms={p99Ms:F2} (NOTE: Editor 60Hz vsync ceiling, NOT Android FPS)");
        }

        private static void SaveCamera(string path, int width, int height, int quality)
        {
            var cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) return;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture;
            var prevA = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = prevT;
            RenderTexture.active = prevA;
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToJPG(quality));
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
