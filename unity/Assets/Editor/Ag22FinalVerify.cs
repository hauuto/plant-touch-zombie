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
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag22FinalVerify
    {
        private const string RunningKey = "PTZ_AG22_Running";
        private const string StartedKey = "PTZ_AG22_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static string _logTag = "";
        private static readonly List<string> _errs = new List<string>();
        private static readonly List<string> _warns = new List<string>();

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag22"));

        static Ag22FinalVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string cond, string stack, LogType type)
        {
            if (!SessionState.GetBool(RunningKey, false) || string.IsNullOrEmpty(_logTag)) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                _errs.Add($"[{_logTag}][{type}] {cond}");
            else if (type == LogType.Warning)
                _warns.Add($"[{_logTag}][Warn] {cond}");
        }

        public static void Run()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log("[AG22_DONE]");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(10))
            {
                Debug.LogError("[AG22] Timed out.");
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
                    Steps.Push(VerifyAll());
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
                Debug.LogError("[AG22] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator Wait(float sec)
        {
            float end = Time.time + sec;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator LoadGameplay(int map, int stage, float waitSec = 0.4f, PlantData[] picks = null)
        {
            Time.timeScale = 1f;
            if (picks != null && picks.Length > 0)
                GameSession.SetSelectedHeroPlants(picks.Select(p => p.plantType));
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
            if (waitSec > 0f) yield return Wait(waitSec);
        }

        private static void DismissAnyGuide()
        {
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            if (guide == null) return;
            var next = guide.transform.Find("Next")?.GetComponent<Button>();
            for (int i = 0; i < 4 && guide != null && guide.isActiveAndEnabled && next != null; i++)
                next.onClick.Invoke();
        }

        private static IEnumerator VerifyAll()
        {
            Debug.Log($"[AG22_START] ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget}");

            // === TASK 2B: PlantPickerLayout on MainMenu (16:9 & 2200x1000) + Stats + Start into stage ===
            yield return VerifyPlantPicker();

            // === TASK 2A: FirstLevelGuide on 1-1 (present, dismiss, draw works) & 1-2 (not shown) ===
            yield return VerifyFirstLevelGuide();

            // === TASK 2C: Shroom Boss (2-6) attacks, poison, Imp release, finish cleanly ===
            yield return VerifyShroomBoss();

            // === TASK 2D: Moving laneBound plant (2-1) & HouseEntry defeat + retry ===
            yield return VerifyMovingPlantAndHouseEntry();

            // === TASK 2E + TASK 1D: Android 18-zombie lineup + 18-zombie Console check ===
            yield return VerifyAndroid18LineupAndConsole();
        }

        private static IEnumerator VerifyPlantPicker()
        {
            Debug.Log("=== [AG22_T2B] PlantPickerLayout & PlantStatsFormatter ===");
            yield return Wait(0.3f);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            if (menu == null) { Debug.LogError("[AG22_T2B] MainMenuController not found."); yield break; }

            var openPicker = typeof(MainMenuController).GetMethod("OpenPlantPicker", BindingFlags.Instance | BindingFlags.NonPublic);
            var panelField = typeof(MainMenuController).GetField("_plantPickerPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var startBtnField = typeof(MainMenuController).GetField("_pickerStartButton", BindingFlags.Instance | BindingFlags.NonPublic);

            // 1-6 simplified picker
            openPicker?.Invoke(menu, new object[] { 1, 6 });
            yield return Wait(0.2f);
            SaveCameraWithUI(Path.Combine(OutDir, "picker_1_6_16x9.jpg"), 1920, 1080, 82);

            // 3-5 pair picker
            openPicker?.Invoke(menu, new object[] { 3, 5 });
            yield return Wait(0.2f);
            var panel = (GameObject)panelField?.GetValue(menu);
            var startBtn = (Button)startBtnField?.GetValue(menu);

            // Check for any "LET'S ROCK" text or image
            bool letsRockTextFound = false;
            var allTexts = panel != null ? panel.GetComponentsInChildren<Text>(true) : Array.Empty<Text>();
            foreach (var t in allTexts)
            {
                if (t.text != null && t.text.IndexOf("LET'S ROCK", StringComparison.OrdinalIgnoreCase) >= 0)
                    letsRockTextFound = true;
            }
            string statsSample = string.Join(" | ", allTexts.Where(t => t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && t.text.Contains("Sát thương")).Select(t => t.text.Replace("\n", " ")).Take(2));
            Debug.Log($"[AG22_T2B] panelActive={panel != null && panel.activeInHierarchy} startInteractable={startBtn != null && startBtn.interactable} letsRockText={letsRockTextFound} statsSample=\"{statsSample}\"");

            SaveCameraWithUI(Path.Combine(OutDir, "picker_3_5_16x9.jpg"), 1920, 1080, 82);
            SaveCameraWithUI(Path.Combine(OutDir, "picker_3_5_2200x1000.jpg"), 2200, 1000, 82);

            // Click StartPickedButton to verify entering Gameplay stage 3-5
            bool loadedGameplay = false;
            if (startBtn != null && startBtn.interactable)
            {
                startBtn.onClick.Invoke();
                float t0 = Time.time;
                while (SceneManager.GetActiveScene().name != "Gameplay" && Time.time - t0 < 5f) yield return null;
                loadedGameplay = SceneManager.GetActiveScene().name == "Gameplay";
            }
            Debug.Log($"[AG22_T2B_ENTER] clickedStart->GameplayLoaded={loadedGameplay} selectedMap={GameSession.SelectedMapIndex} selectedStage={GameSession.SelectedStageIndex}");
        }

        private static IEnumerator VerifyFirstLevelGuide()
        {
            Debug.Log("=== [AG22_T2A] FirstLevelGuide (1-1 & 1-2) ===");
            yield return LoadGameplay(1, 1, 0.35f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            bool openedOn1_1 = guide != null && guide.isActiveAndEnabled;
            bool pausedWhileOpen = !gm.IsPlaying;
            SaveCameraWithUI(Path.Combine(OutDir, "guide_1_1_page1.jpg"), 1920, 1080, 82);

            int clicks = 0;
            if (guide != null)
            {
                var nextBtn = guide.transform.Find("Next")?.GetComponent<Button>();
                while (guide != null && guide.isActiveAndEnabled && nextBtn != null && clicks < 5)
                {
                    nextBtn.onClick.Invoke();
                    clicks++;
                    yield return Wait(0.15f);
                }
            }
            bool closedAfterClicks = guide == null || !guide.isActiveAndEnabled;
            bool playingAfterClose = gm.IsPlaying;

            // Wait for ready banner / waveSpawner initialization before spawning test zombie
            yield return Wait(4.0f);
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var z = gm.waveSpawner.SpawnExtraZombie(basic, 2, new Vector3(1.2f, gm.laneLayout.GetLaneY(2), 0f));
            yield return Wait(0.15f);
            string sym = z != null ? z.CurrentSymbol?.id : null;
            if (!string.IsNullOrEmpty(sym)) gm.OnSymbolRecognized(sym);
            bool castWorked = z != null && z.PendingIncomingDamage > 0;
            Debug.Log($"[AG22_T2A_1_1] opened={openedOn1_1} pausedWhileOpen={pausedWhileOpen} clicks={clicks} closed={closedAfterClicks} playingAfter={playingAfterClose} castAfterClose={castWorked} (sym={sym}, pending={(z != null ? z.PendingIncomingDamage : -1)})");

            // Verify 1-2 does NOT show FirstLevelGuide
            yield return LoadGameplay(1, 2, 0.35f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var guide1_2 = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            Debug.Log($"[AG22_T2A_1_2] guideShown={guide1_2 != null && guide1_2.isActiveAndEnabled} isPlaying={gm.IsPlaying}");
        }

        private static IEnumerator VerifyShroomBoss()
        {
            Debug.Log("=== [AG22_T2C] BossShroomGargantuar (2-6) ===");
            yield return LoadGameplay(2, 6, 0.4f);
            DismissAnyGuide();
            yield return Wait(4.0f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            _errs.Clear();
            _warns.Clear();
            _logTag = "ShroomBoss";

            var bossData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossShroomGargantuar.asset");
            var boss = gm.waveSpawner.SpawnExtraZombie(bossData, 2, new Vector3(1.8f, gm.laneLayout.GetLaneY(2), 0f));
            yield return Wait(0.25f);

            int hpStart = boss.CurrentHp;
            // Damage boss to trigger smash phase & imp throw thresholds
            boss.TakeDamage(4, null);
            yield return Wait(0.4f);
            var smashMethod = typeof(ZombieController).GetMethod("Smash", BindingFlags.Instance | BindingFlags.NonPublic);
            smashMethod?.Invoke(boss, null);
            yield return Wait(0.4f);
            SaveCamera(Path.Combine(OutDir, "shroom_boss_2_6.jpg"), 1280, 720, 82);

            // Damage further to trigger Imp release and defeat
            boss.TakeDamage(Mathf.Max(1, boss.CurrentHp - 5), null);
            yield return Wait(0.4f);
            int zombiesAfterImp = gm.waveSpawner.ActiveZombies.Count;
            boss.TakeDamage(Mathf.Max(1, boss.CurrentHp), null);
            yield return Wait(0.3f);

            // Finish stage via HandleVictory
            bool victoryFired = false;
            gm.OnVictory += _ => victoryFired = true;
            typeof(GameManager).GetMethod("HandleVictory", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(gm, null);
            yield return Wait(0.15f);

            _logTag = "";
            Debug.Log($"[AG22_T2C] hpStart={hpStart} bossDead={!boss.IsAlive} activeDuringImp={zombiesAfterImp} victoryFired={victoryFired} errs={_errs.Count}");
            foreach (var e in _errs) Debug.LogError("[AG22_T2C_ERR] " + e);
        }

        private static IEnumerator VerifyMovingPlantAndHouseEntry()
        {
            Debug.Log("=== [AG22_T2D] Moving Plant (2-1) & HouseEntry Defeat/Retry ===");
            yield return LoadGameplay(2, 1, 0.35f);
            DismissAnyGuide();
            yield return Wait(4.0f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            // Spawn zombie near left to check moving plant does not jam on collision
            gm.waveSpawner.SpawnExtraZombie(basic, 3, new Vector3(-2.6f, gm.laneLayout.GetLaneY(3), 0f));
            var hero = UnityEngine.Object.FindAnyObjectByType<PlantController>();
            gm.OnSymbolRecognized("four"); // lane index 3
            yield return Wait(1.2f);
            int laneAfterFour = hero.CurrentLane;
            gm.OnSymbolRecognized("I"); // lane index 0
            yield return Wait(1.6f);
            int laneAfterI = hero.CurrentLane;
            Debug.Log($"[AG22_T2D_MOVE] laneAfterFour={laneAfterFour} (exp 3) laneAfterI={laneAfterI} (exp 0) isSliding={hero.IsSliding}");

            // HouseEntry defeat & retry on 1-1
            yield return LoadGameplay(1, 1, 0.35f);
            DismissAnyGuide();
            yield return Wait(4.0f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            bool gameOver = false;
            gm.OnGameOver += () => gameOver = true;
            gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(gm.laneLayout.loseLineX + 0.1f, gm.laneLayout.GetLaneY(1), 0f));
            float t0 = Time.time;
            while (!gameOver && Time.time - t0 < 12f) yield return null;
            float dur = Time.time - t0;
            bool enteringAfter = gm.EnteringHouse;
            gm.StartLevel(0);
            DismissAnyGuide();
            yield return Wait(0.15f);
            Debug.Log($"[AG22_T2D_DEFEAT] gameOver={gameOver} dur={dur:F2}s enteringAfter={enteringAfter} retryPlaying={gm.IsPlaying} retryEntering={gm.EnteringHouse}");
        }

        private static readonly string[] All18 =
        {
            "Basic", "Conehead", "Buckethead", "Pogo", "Football", "Imp", "Gargantuar",
            "Newspaper", "DuckyTube", "Snorkel", "Balloon", "ScreenDoor", "Bungee", "BombCart",
            "BossShroomGargantuar", "BossShark", "BossFogGargantuar", "BossZomboss"
        };

        private static IEnumerator VerifyAndroid18LineupAndConsole()
        {
            Debug.Log("=== [AG22_T2E_T1D] Android 18-Zombie Lineup & Console Check ===");
            yield return LoadGameplay(1, 1, 0.35f);
            DismissAnyGuide();
            yield return Wait(4.0f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            for (int i = 0; i < All18.Length; i++)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{All18[i]}.asset");
                int row = i < 9 ? 0 : 1;
                int col = i % 9;
                gm.waveSpawner.SpawnExtraZombie(zd, row == 0 ? 1 : 4, new Vector3(-3.8f + col * 0.92f, row == 0 ? 0.45f : -2.15f, 0f));
            }
            yield return Wait(0.3f);
            SaveCamera(Path.Combine(OutDir, "android_lineup18.jpg"), 1920, 1080, 85);

            // Individual Console check on 3-2
            yield return LoadGameplay(3, 2, 0.35f);
            DismissAnyGuide();
            yield return Wait(4.0f);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            int totalErrs = 0, totalWarns = 0;
            foreach (var name in All18)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{name}.asset");
                gm.waveSpawner.ClearAllZombies();
                _errs.Clear(); _warns.Clear();
                _logTag = name;
                int lane = zd.movementTerrain == ZombieMovementTerrain.Water ? 2 : 1;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(0.5f, gm.laneLayout.GetLaneY(lane), 0f));
                yield return Wait(0.2f);
                _logTag = "";
                totalErrs += _errs.Count;
                totalWarns += _warns.Count;
                bool hasAnim = z != null && (z.GetComponent<RigZombieView>() != null || z.GetComponent<AnimatedZombieView>() != null);
                if (_errs.Count > 0 || !hasAnim)
                    Debug.LogError($"[AG22_T1D_ISSUE] {name} spawned={z != null} hasAnim={hasAnim} errs={_errs.Count} warns={_warns.Count}");
            }
            Debug.Log($"[AG22_T1D_SUMMARY] zombies={All18.Length} totalErrors={totalErrs} totalWarnings={totalWarns}");
        }

        private static void SaveCamera(string path, int width, int height, int quality)
        {
            var cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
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

        private static void SaveCameraWithUI(string path, int width, int height, int quality)
        {
            var cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var prevModes = canvases.Select(c => (c, c.renderMode, c.worldCamera, c.planeDistance)).ToArray();
            foreach (var c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 5f;
            }
            Canvas.ForceUpdateCanvases();
            SaveCamera(path, width, height, quality);
            foreach (var (c, mode, wc, pd) in prevModes)
            {
                if (c == null) continue;
                c.renderMode = mode;
                c.worldCamera = wc;
                c.planeDistance = pd;
            }
            Canvas.ForceUpdateCanvases();
        }
    }
}
