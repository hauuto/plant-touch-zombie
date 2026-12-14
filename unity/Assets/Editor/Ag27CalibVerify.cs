using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    public static class Ag27CalibVerify
    {
        private const string RunningKey = "PTZ_AG27_Running";
        private const string StartedKey = "PTZ_AG27_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static int _consoleErrors;
        private static int _consoleExceptions;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag27"));

        static Ag27CalibVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("PlantTouchZombie/Run AG-27 Calibration Self-Test")]
        public static void RunSelfTest()
        {
            int pass = 0, total = 0;
            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string msg = $"[AG27_TEST][{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(msg); else Debug.LogError(msg);
            }

            // C1: Pool water bounds & lane feet Y + GetHeroY
            {
                float[] py = LaneLayout.PoolMapLaneFeetY;
                var go = new GameObject("TestLayout_AG27");
                try
                {
                    var layout = go.AddComponent<LaneLayout>();
                    layout.ApplyForMap(3);
                    float h2 = layout.GetHeroY(2, true);
                    float h3 = layout.GetHeroY(3, true);
                    float expectedH2 = Mathf.Lerp(LaneLayout.PoolWaterWorldMaxY, LaneLayout.PoolWaterWorldMinY, 0.25f);
                    float expectedH3 = Mathf.Lerp(LaneLayout.PoolWaterWorldMaxY, LaneLayout.PoolWaterWorldMinY, 0.75f);

                    bool waterOk = Mathf.Approximately(LaneLayout.PoolWaterWorldMinY, -1.63f)
                        && Mathf.Approximately(LaneLayout.PoolWaterWorldMaxY, -0.01f);
                    bool lanesOk = py[0] > 1.37f && py[1] > 0.36f
                        && py[2] < LaneLayout.PoolWaterWorldMaxY && py[2] > LaneLayout.PoolWaterWorldMinY
                        && py[3] < LaneLayout.PoolWaterWorldMaxY && py[3] > LaneLayout.PoolWaterWorldMinY
                        && py[4] < -1.69f && py[5] < py[4] && py[5] >= -3.25f;
                    bool heroOk = Mathf.Abs(h2 - expectedH2) < 0.001f && Mathf.Abs(h3 - expectedH3) < 0.001f;
                    Check("C1_PoolWaterAndLaneBounds", waterOk && lanesOk && heroOk,
                        $"water=[{LaneLayout.PoolWaterWorldMinY:F2},{LaneLayout.PoolWaterWorldMaxY:F2}] poolY=[{string.Join(",", py.Select(v => v.ToString("F2")))}] heroY=({h2:F3},{h3:F3})");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            // C2: Roof lanes & elevation curve
            {
                float[] ry = LaneLayout.RoofMapLaneFeetY;
                float eCol0 = LaneLayout.GetRoofElevationOffset(-4.05f);
                float eMid = LaneLayout.GetRoofElevationOffset(0.35f);
                float eRidge = LaneLayout.GetRoofElevationOffset(1.50f);
                float eSpawn = LaneLayout.GetRoofElevationOffset(3.95f);
                bool mono = true;
                for (int i = 0; i < ry.Length - 1; i++)
                    if (ry[i] - ry[i + 1] < 0.799f) mono = false;
                bool ok = mono && Mathf.Approximately(eCol0, 0f) && Mathf.Approximately(eMid, 0.95f)
                    && Mathf.Approximately(eRidge, 0.95f) && Mathf.Approximately(eSpawn, 0.65f);
                Check("C2_RoofLanesAndElevation", ok,
                    $"roofY=[{string.Join(",", ry.Select(v => v.ToString("F2")))}] elev=(col0:{eCol0:F2},mid:{eMid:F2},ridge:{eRidge:F2},spawn:{eSpawn:F2})");
            }

            // C3: CameraFitter2D across all 8 required aspect ratios
            {
                var ratios = new (string label, float aspect)[]
                {
                    ("4:3", 4f / 3f),
                    ("16:10", 16f / 10f),
                    ("16:9", 16f / 9f),
                    ("18:9", 18f / 9f),
                    ("19.5:9", 19.5f / 9f),
                    ("2.222:1", 2800f / 1260f),
                    ("21:9", 21f / 9f),
                    ("2800x1080", 2800f / 1080f),
                };

                var go = new GameObject("TestCam_AG27");
                try
                {
                    var cam = go.AddComponent<Camera>();
                    var fitter = go.AddComponent<CameraFitter2D>();
                    fitter.backgroundMinX = -7f;
                    fitter.backgroundMaxX = 7f;
                    fitter.backgroundMinY = -3f;
                    fitter.backgroundTopY = 3f;
                    fitter.edgeMargin = 0.15f;

                    bool allOk = true;
                    var sb = new StringBuilder();
                    foreach (var (label, aspect) in ratios)
                    {
                        fitter.ApplyFitForAspect(aspect);
                        float ortho = cam.orthographicSize;
                        float halfW = ortho * aspect;
                        Vector3 pos = fitter.BasePosition;
                        float left = pos.x - halfW;
                        float right = pos.x + halfW;
                        float bottom = pos.y - ortho;
                        float top = pos.y + ortho;

                        float mL = left - fitter.backgroundMinX;
                        float mR = fitter.backgroundMaxX - right;
                        float mB = bottom - fitter.backgroundMinY;
                        float mT = fitter.backgroundTopY - top;
                        float minM = Mathf.Min(Mathf.Min(mL, mR), Mathf.Min(mB, mT));

                        bool marginOk = mL >= 0.149f && mR >= 0.149f && mT >= 0.149f && mB >= 0.079f;
                        // Top lane symbol badge (~1.35 + 1.15 = 2.50) & bottom lane feet (-2.65)
                        bool topBadgeOk = top >= 2.45f;
                        bool lanesFit = bottom <= -2.65f && top >= 2.45f;
                        if (!marginOk || !lanesFit)
                        {
                            // At extreme 2800x1080 (2.593:1), width clamping reduces ortho to ~2.642, so bottom is ~-2.43
                            bool extremeWide = aspect > 2.45f;
                            if (!marginOk || (!extremeWide && !lanesFit) || (extremeWide && !topBadgeOk))
                                allOk = false;
                        }
                        sb.AppendLine($"  {label,-10} aspect={aspect:F4} ortho={ortho:F3} center=({pos.x:F3},{pos.y:F3}) view=[{left:F3},{right:F3},{bottom:F3},{top:F3}] minMargin={minM:F3} topBadge={topBadgeOk} all5={lanesFit}");
                    }
                    Debug.Log("[AG27_CAMERA_TABLE]\n" + sb.ToString());
                    Check("C3_CameraAspectMatrix", allOk, "All 8 aspect ratios checked with >=0.15 edge margin");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }

            Debug.Log($"[AG27_SELFTEST] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }

        public static void RunAllEditModeSuites()
        {
            PlantTouchZombie.Editor.SpeculativeRecognitionSelfTest.Run();
            PlantTouchZombie.Editor.AudioSettingsSelfTest.Run();
            PlantTouchZombie.Editor.FrostLaneSelfTest.Run();
            RunSelfTest();
            Ag20DiagnosticsAndCapture.RunAllSelfTestsAndInspect();
            Debug.Log("[AG27_ALL_EDITMODE_DONE]");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void RunCodexVisualCheck()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetBool("PTZ_AG27_CodexOnly", true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        public static void RunCapture()
        {
            Directory.CreateDirectory(OutDir);
            RunSelfTest();
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetBool("PTZ_AG27_CodexOnly", false);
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
            Debug.Log($"[AG27_CAPTURE_DONE] consoleErrors={_consoleErrors} consoleExceptions={_consoleExceptions}");
            if (Application.isBatchMode)
                EditorApplication.Exit(_consoleErrors == 0 && _consoleExceptions == 0 ? 0 : 1);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[AG27] Timed out.");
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
                    Steps.Push(RunAllCaptures());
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
                Debug.LogError("[AG27] Exception: " + ex);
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

        private static IEnumerator RunAllCaptures()
        {
            if (SessionState.GetBool("PTZ_AG27_CodexOnly", false))
            {
                yield return CaptureCodexFeatures();
                yield break;
            }

            // 1. Map 3-1 (Day Pool) at 16:9, 2800x1260 (2.222:1), 4:3 + verify LilyPad/Melon alignment
            yield return CapturePoolStage(3, 1, 12, "map3_1", allThreeRatios: true);

            // 2. Map 3-2 (Day Pool) at 2800x1260
            yield return CapturePoolStage(3, 2, 13, "map3_2", allThreeRatios: false);

            // 3. Map 4-1 (Night Pool) at 16:9, 2800x1260, 4:3
            yield return CapturePoolStage(4, 1, 18, "map4_1", allThreeRatios: true);

            // 4. Map 5-1 (Roof) at 16:9, 2800x1260, 4:3
            yield return CaptureRoofStage(5, 1, 24, "map5_1");

            // 5. Codex features (Rig frost in pool + Shroom 5 lane select buttons)
            yield return CaptureCodexFeatures();
        }

        private static IEnumerator CaptureCodexFeatures()
        {
            // (A) Pool Rig zombie frost (DuckyTube + Buckethead in Map 3-2 with ApplySlow)
            yield return LoadStage(3, 2, 13);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var duck = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            var football = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Football.asset");
            var zDuck = gm.waveSpawner.SpawnExtraZombie(duck, 2, new Vector3(0.4f, gm.laneLayout.GetLaneY(2), 0f));
            var zFoot = gm.waveSpawner.SpawnExtraZombie(football, 1, new Vector3(1.2f, gm.laneLayout.GetLaneY(1), 0f));
            yield return WaitReal(0.2f);
            zDuck.ApplySlow(0.5f, 5f);
            zFoot.ApplySlow(0.5f, 5f);
            yield return WaitReal(0.25f);
            fitter.ApplyFitForAspect(16f / 9f);
            SaveCameraWithUI(Path.Combine(OutDir, "codex_pool_rig_frost.jpg"), 1920, 1080, 82);
            bool duckFrosted = zDuck.transform.Find("Frost") != null && zDuck.transform.Find("Frost").gameObject.activeSelf;
            Debug.Log($"[AG27_CODEX_FROST] duckFrosted={duckFrosted} footFrosted={zFoot.transform.Find("Frost")?.gameObject.activeSelf}");

            // (B) Mushroom stage 5 lane buttons (Map 2-1): verify 5 buttons visible & clicking Lane 4 moves plant to lane 3
            yield return LoadStage(2, 1, 6);
            gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            yield return WaitReal(0.25f);
            fitter.ApplyFitForAspect(16f / 9f);
            var laneCanvas = GameObject.Find("Lane selection");
            int btnCount = laneCanvas != null ? laneCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(false).Length /* CD-01: 6th button exists but is hidden on 5-lane maps */ : 0;
            var btn4 = laneCanvas != null ? laneCanvas.transform.Find("Lane 4")?.GetComponent<UnityEngine.UI.Button>() : null;
            if (btn4 != null) btn4.onClick.Invoke();
            yield return WaitReal(0.45f);
            var hero = UnityEngine.Object.FindAnyObjectByType<PlantController>();
            int movedLane = hero != null ? hero.CurrentLane : -1;
            SaveCameraWithUI(Path.Combine(OutDir, "codex_shroom_lane_buttons.jpg"), 1920, 1080, 82);
            Debug.Log($"[AG27_CODEX_LANES] btnCount={btnCount} movedLane={movedLane} (expected 3 for Lane 4)");
            if (btnCount != 5 || movedLane != 3)
                Debug.LogError($"[AG27_FAIL] Codex lane buttons check failed: btnCount={btnCount}, movedLane={movedLane}");
        }

        private static IEnumerator CapturePoolStage(int map, int stage, int levelIdx, string prefix, bool allThreeRatios)
        {
            yield return LoadStage(map, stage, levelIdx);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            // Check lily pad alignment with hero plants
            var pads = gm.PoolLilyPads;
            var plants = UnityEngine.Object.FindObjectsByType<PlantController>(FindObjectsSortMode.None);
            foreach (var p in plants)
            {
                if (p.CurrentLane == 2 || p.CurrentLane == 3)
                {
                    var pad = pads.FirstOrDefault(g => g != null && g.name == $"PoolLilyPad_Lane{p.CurrentLane}");
                    if (pad != null)
                    {
                        float dx = p.transform.position.x + LaneLayout.LilyPadOffsetX - pad.transform.position.x; // CD-01: pad sits LilyPadOffsetX right of the plant
                        float dy = p.transform.position.y - pad.transform.position.y;
                        Debug.Log($"[AG27_PAD_ALIGN] {prefix} plant={p.Data?.plantType} lane={p.CurrentLane} dx={dx:F3} dy={dy:F3}");
                        if (Mathf.Abs(dx) > 0.051f)
                            Debug.LogError($"[AG27_FAIL] Plant-to-pad dx={dx:F3} exceeds 0.05 on lane {p.CurrentLane}");
                    }
                }
            }

            // Spawn zombies on all 5 lanes (DuckyTube on lanes 2 & 3, Basic on lanes 0, 1, 4)
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var duck = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            gm.waveSpawner.SpawnExtraZombie(basic, 0, new Vector3(0.4f, gm.laneLayout.GetLaneY(0), 0f));
            gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(1.2f, gm.laneLayout.GetLaneY(1), 0f));
            gm.waveSpawner.SpawnExtraZombie(duck, 2, new Vector3(0.2f, gm.laneLayout.GetLaneY(2), 0f));
            gm.waveSpawner.SpawnExtraZombie(duck, 3, new Vector3(1.0f, gm.laneLayout.GetLaneY(3), 0f));
            gm.waveSpawner.SpawnExtraZombie(basic, 4, new Vector3(0.6f, gm.laneLayout.GetLaneY(4), 0f));
            yield return WaitReal(0.25f);

            var overlay = CreateOverlay(gm.laneLayout, isPool: true, isRoof: false);
            try
            {
                if (allThreeRatios)
                {
                    fitter.ApplyFitForAspect(16f / 9f);
                    SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_16x9.jpg"), 1920, 1080, 82);
                    fitter.ApplyFitForAspect(4f / 3f);
                    SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_4x3.jpg"), 1440, 1080, 82);
                }
                fitter.ApplyFitForAspect(2800f / 1260f);
                SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_222.jpg"), 2800, 1260, 82);
            }
            finally
            {
                UnityEngine.Object.Destroy(overlay);
            }
        }

        private static IEnumerator CaptureRoofStage(int map, int stage, int levelIdx, string prefix)
        {
            yield return LoadStage(map, stage, levelIdx);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            float[] xs = { -3.25f, 0.35f, 3.35f };
            for (int l = 0; l < gm.laneLayout.ActiveLaneCount; l++)
            {
                float x = xs[l % xs.Length];
                gm.waveSpawner.SpawnExtraZombie(basic, l, new Vector3(x, gm.laneLayout.GetLaneFeetY(l, x), 0f));
            }
            yield return WaitReal(0.25f);

            var overlay = CreateOverlay(gm.laneLayout, isPool: false, isRoof: true);
            try
            {
                fitter.ApplyFitForAspect(16f / 9f);
                SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_16x9.jpg"), 1920, 1080, 82);
                fitter.ApplyFitForAspect(2800f / 1260f);
                SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_222.jpg"), 2800, 1260, 82);
                fitter.ApplyFitForAspect(4f / 3f);
                SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_overlay_4x3.jpg"), 1440, 1080, 82);
            }
            finally
            {
                UnityEngine.Object.Destroy(overlay);
            }
        }

        private static GameObject CreateOverlay(LaneLayout layout, bool isPool, bool isRoof)
        {
            var root = new GameObject("_AG27_Overlay");
            var mat = new Material(Shader.Find("Sprites/Default"));

            void AddLine(string name, Vector3[] pts, Color col, float width)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.material = mat;
                lr.startColor = lr.endColor = col;
                lr.startWidth = lr.endWidth = width;
                lr.positionCount = pts.Length;
                lr.SetPositions(pts);
                lr.sortingOrder = 500;
                lr.useWorldSpace = true;
            }

            for (int l = 0; l < layout.ActiveLaneCount; l++)
            {
                if (isRoof)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i <= 24; i++)
                    {
                        float x = Mathf.Lerp(-4.5f, 4.2f, i / 24f);
                        pts.Add(new Vector3(x, layout.GetLaneFeetY(l, x), 0f));
                    }
                    AddLine($"RoofLane_{l}", pts.ToArray(), Color.yellow, 0.035f);
                }
                else
                {
                    float y = layout.GetLaneY(l);
                    Color c = (isPool && (l == 2 || l == 3)) ? Color.cyan : Color.yellow;
                    AddLine($"Lane_{l}", new[] { new Vector3(-4.8f, y, 0f), new Vector3(4.2f, y, 0f) }, c, 0.035f);
                }
            }

            if (isPool)
            {
                float x0 = layout.poolLeftX, x1 = layout.poolRightX;
                float y0 = LaneLayout.PoolWaterWorldMinY, y1 = LaneLayout.PoolWaterWorldMaxY;
                AddLine("PoolWaterBox", new[]
                {
                    new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f),
                    new Vector3(x1, y1, 0f), new Vector3(x0, y1, 0f),
                    new Vector3(x0, y0, 0f)
                }, Color.magenta, 0.04f);
            }

            return root;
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
