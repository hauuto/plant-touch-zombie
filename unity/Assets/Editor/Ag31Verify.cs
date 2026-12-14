using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag31Verify
    {
        private const string RunningKey = "PTZ_AG31_Running";
        private const string StartedKey = "PTZ_AG31_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static int _consoleErrors;
        private static int _consoleExceptions;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag31"));

        static Ag31Verify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("PlantTouchZombie/Run AG-31 Next Button Self-Test")]
        public static void RunNextButtonSelfTest()
        {
            int pass = 0, total = 0;
            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string msg = $"[AG31_NEXT][{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(msg); else Debug.LogError(msg);
            }

            var pickerStages = new HashSet<(int map, int stage)>
            {
                (1, 6), (3, 5), (3, 6), (5, 5), (5, 6)
            };

            bool allStagesOk = true;
            bool consumeOnceOk = true;
            string bad = "";

            for (int m = 1; m <= MapProgress.MapCount; m++)
            {
                for (int s = 1; s <= MapProgress.StagesPerMap; s++)
                {
                    int flatIdx = (m - 1) * MapProgress.StagesPerMap + (s - 1);
                    var lv = AssetDatabase.LoadAssetAtPath<LevelData>($"Assets/Data/Levels/Map{m}/M{m}S{s}.asset");
                    bool expected = pickerStages.Contains((m, s));
                    bool got = GameSession.PrepareNextStage(flatIdx, lv);
                    bool firstConsume = GameSession.ConsumePickerRequest();
                    bool secondConsume = GameSession.ConsumePickerRequest();

                    if (got != expected)
                    {
                        allStagesOk = false;
                        bad += $" {m}-{s}(got={got},exp={expected})";
                    }
                    if (firstConsume != expected || secondConsume)
                    {
                        consumeOnceOk = false;
                        bad += $" {m}-{s}(c1={firstConsume},c2={secondConsume})";
                    }
                }
            }

            Check("C1_PrepareNextStageAll30", allStagesOk, allStagesOk ? "30/30 stages match picker rules (1-6, 3-5, 3-6, 5-5, 5-6)" : bad);
            Check("C2_ConsumePickerRequestOnce", consumeOnceOk, consumeOnceOk ? "ConsumePickerRequest returns true once then false" : bad);
            Debug.Log($"[AG31_NEXT] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }

        public static void RunPhaseCCapture()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert) _consoleErrors++;
            else if (type == LogType.Exception) _consoleExceptions++;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            Application.logMessageReceived -= OnLog;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log($"[AG31_PHASEC_DONE] consoleErrors={_consoleErrors} consoleExceptions={_consoleExceptions}");
            if (Application.isBatchMode)
                EditorApplication.Exit(_consoleErrors == 0 && _consoleExceptions == 0 ? 0 : 1);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[AG31] Timed out.");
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
                    _consoleErrors = 0;
                    _consoleExceptions = 0;
                    Application.logMessageReceived += OnLog;
                    Steps.Clear();
                    Steps.Push(CaptureAll());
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
                Debug.LogError("[AG31] Exception: " + ex);
                Application.logMessageReceived -= OnLog;
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator WaitReal(float sec)
        {
            float end = Time.realtimeSinceStartup + sec;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator LoadStage(int map, int stage, int levelIdx)
        {
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = levelIdx;
            GameSession.HasExplicitSelection = true;
            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return WaitReal(0.35f);

            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            if (guide != null && guide.isActiveAndEnabled)
            {
                var next = guide.transform.Find("Next")?.GetComponent<UnityEngine.UI.Button>();
                for (int i = 0; i < 6 && guide != null && guide.isActiveAndEnabled && next != null; i++)
                {
                    next.onClick.Invoke();
                    yield return WaitReal(0.06f);
                }
            }
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            float t0 = Time.realtimeSinceStartup;
            while (gm != null && !gm.IsPlaying && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            yield return WaitReal(3.8f);
        }

        private static (float minY, float maxY, float centerY) MeasureVisibleY(ZombieController z)
        {
            if (z == null) return (0, 0, 0);
            var rends = z.GetComponentsInChildren<SpriteRenderer>()
                .Where(r => r.enabled && r.sprite != null && r.name != "Ground shadow" && r.name != "Symbol" && !r.name.StartsWith("Snow") && !r.name.StartsWith("Mist"))
                .ToArray();
            if (rends.Length == 0) return (z.transform.position.y, z.transform.position.y, z.transform.position.y);
            float minY = rends.Min(r => r.bounds.min.y);
            float maxY = rends.Max(r => r.bounds.max.y);
            return (minY, maxY, (minY + maxY) * 0.5f);
        }

        private static IEnumerator CaptureAll()
        {
            var duck = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            var snorkel = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Snorkel.asset");
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var shark = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossShark.asset");

            // 1. Map 3-1: DuckyTube + Snorkel in water (L3/L4) AND on lily pad (OnLilyPad), plus grass L1/L6
            yield return CapturePoolCheck(3, 1, 12, "map3_1", duck, snorkel, basic);

            // 2. Map 4-1: DuckyTube + Snorkel in water & on pad + grass L1/L6 + 6 lane buttons
            yield return CapturePoolCheck(4, 1, 18, "map4_1", duck, snorkel, basic);

            // 3. Map 3-6: BossShark in water lane
            yield return LoadStage(3, 6, 17);
            {
                var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
                gm.waveSpawner.StopSpawning();
                gm.waveSpawner.ClearAllZombies();
                var zShark = gm.waveSpawner.SpawnExtraZombie(shark, 3, new Vector3(0.5f, gm.laneLayout.GetLaneY(3), 0f));
                yield return WaitReal(0.45f);
                var sy = MeasureVisibleY(zShark);
                Debug.Log($"[AG31_MEASURE] 3-6_BossShark_L4 pos=({zShark.transform.position.x:F2},{zShark.transform.position.y:F2}) visibleY=[{sy.minY:F3},{sy.maxY:F3}] centerY={sy.centerY:F3} padCenterY={gm.laneLayout.GetHeroY(3, true):F3}");
                fitter.ApplyFitForAspect(2800f / 1260f);
                SaveCameraWithUI(Path.Combine(OutDir, "map3_6_boss_shark_2800x1260.jpg"), 2800, 1260, 82);
            }

            // 4. Map 3-1 HouseEntry (3 frames: start, mid, end)
            yield return LoadStage(3, 1, 12);
            {
                var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
                gm.waveSpawner.StopSpawning();
                gm.waveSpawner.ClearAllZombies();
                var zEntry = gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(gm.laneLayout.loseLineX + 0.08f, gm.laneLayout.GetLaneY(1), 0f));
                yield return WaitReal(0.35f);
                fitter.ApplyFitForAspect(2800f / 1260f);
                SaveCameraWithUI(Path.Combine(OutDir, "map3_1_house_entry_1_start.jpg"), 2800, 1260, 82);
                yield return WaitReal(1.6f);
                SaveCameraWithUI(Path.Combine(OutDir, "map3_1_house_entry_2_mid.jpg"), 2800, 1260, 82);
                yield return WaitReal(2.0f);
                SaveCameraWithUI(Path.Combine(OutDir, "map3_1_house_entry_3_end.jpg"), 2800, 1260, 82);
                Debug.Log($"[AG31_HOUSE_ENTRY] enteringHouse={gm.EnteringHouse} isPlaying={gm.IsPlaying}");
            }
        }

        private static IEnumerator CapturePoolCheck(int map, int stage, int idx, string prefix, ZombieData duck, ZombieData snorkel, ZombieData basic)
        {
            yield return LoadStage(map, stage, idx);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            float padX = gm.laneLayout.plantX + 0.05f;
            var zL1 = gm.waveSpawner.SpawnExtraZombie(basic, 0, new Vector3(0.5f, gm.laneLayout.GetLaneY(0), 0f));
            var zL6 = gm.waveSpawner.SpawnExtraZombie(basic, 5, new Vector3(0.5f, gm.laneLayout.GetLaneY(5), 0f));
            var zDuckWater = gm.waveSpawner.SpawnExtraZombie(duck, 2, new Vector3(0.4f, gm.laneLayout.GetLaneY(2), 0f));
            var zSnorkWater = gm.waveSpawner.SpawnExtraZombie(snorkel, 3, new Vector3(0.8f, gm.laneLayout.GetLaneY(3), 0f));
            var zDuckPad = gm.waveSpawner.SpawnExtraZombie(duck, 2, new Vector3(padX, gm.laneLayout.GetLaneY(2), 0f));
            var zSnorkPad = gm.waveSpawner.SpawnExtraZombie(snorkel, 3, new Vector3(padX, gm.laneLayout.GetLaneY(3), 0f));

            // Pause movement so we get crisp measurement & frame
            yield return WaitReal(0.35f);
            float yL1_a = zL1.transform.position.y, yL6_a = zL6.transform.position.y;
            yield return WaitReal(0.25f);
            float yL1_b = zL1.transform.position.y, yL6_b = zL6.transform.position.y;

            float pad2Y = gm.laneLayout.GetHeroY(2, true);
            float pad3Y = gm.laneLayout.GetHeroY(3, true);
            var mDW = MeasureVisibleY(zDuckWater);
            var mSW = MeasureVisibleY(zSnorkWater);
            var mDP = MeasureVisibleY(zDuckPad);
            var mSP = MeasureVisibleY(zSnorkPad);

            var onPadProp = typeof(ZombieController).GetProperty("OnLilyPad", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            bool IsOnPad(ZombieController z) => z != null && onPadProp != null && (bool)onPadProp.GetValue(z);

            Debug.Log($"[AG31_MEASURE] {prefix}_DuckWater_L3 inPool={zDuckWater.IsInPool} onPad={IsOnPad(zDuckWater)} visY=[{mDW.minY:F3},{mDW.maxY:F3}] ctrY={mDW.centerY:F3} padCtrY={pad2Y:F3}");
            Debug.Log($"[AG31_MEASURE] {prefix}_SnorkWater_L4 inPool={zSnorkWater.IsInPool} onPad={IsOnPad(zSnorkWater)} sub={zSnorkWater.IsSubmerged} visY=[{mSW.minY:F3},{mSW.maxY:F3}] ctrY={mSW.centerY:F3} padCtrY={pad3Y:F3}");
            Debug.Log($"[AG31_MEASURE] {prefix}_DuckPad_L3 inPool={zDuckPad.IsInPool} onPad={IsOnPad(zDuckPad)} visY=[{mDP.minY:F3},{mDP.maxY:F3}] ctrY={mDP.centerY:F3} padCtrY={pad2Y:F3}");
            Debug.Log($"[AG31_MEASURE] {prefix}_SnorkPad_L4 inPool={zSnorkPad.IsInPool} onPad={IsOnPad(zSnorkPad)} visY=[{mSP.minY:F3},{mSP.maxY:F3}] ctrY={mSP.centerY:F3} padCtrY={pad3Y:F3}");
            Debug.Log($"[AG31_MEASURE] {prefix}_GrassL1_L6 dY1={Mathf.Abs(yL1_b - yL1_a):F4} dY6={Mathf.Abs(yL6_b - yL6_a):F4}");

            if (map == 4)
            {
                var laneCanvas = GameObject.Find("Lane selection");
                int btns = laneCanvas != null ? laneCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length : 0;
                Debug.Log($"[AG31_MEASURE] {prefix}_LaneButtons count={btns}");
            }

            fitter.ApplyFitForAspect(2800f / 1260f);
            SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_water_and_pad_2800x1260.jpg"), 2800, 1260, 82);
        }

        private static void SaveCameraWithUI(string path, int width, int height, int quality)
        {
            var cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var prev = canvases.Select(c => (c, c.renderMode, c.worldCamera, c.planeDistance)).ToArray();
            foreach (var c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 5f;
            }
            Canvas.ForceUpdateCanvases();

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

            foreach (var (c, mode, wc, pd) in prev)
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
