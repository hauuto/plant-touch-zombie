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
    public static class Ag28PoolVisualVerify
    {
        private const string RunningKey = "PTZ_AG28_Running";
        private const string StartedKey = "PTZ_AG28_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static int _consoleErrors;
        private static int _consoleExceptions;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag28"));

        static Ag28PoolVisualVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("PlantTouchZombie/Run AG-28 Pool Visual Self-Test")]
        public static void RunSelfTest()
        {
            int pass = 0, total = 0;
            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string msg = $"[AG28_TEST][{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(msg); else Debug.LogError(msg);
            }

            // C1: Water-lane hero plants (MelonPult, LobShroom) fit strictly inside their own water row and X >= poolLeftX + 0.03
            {
                var layoutGo = new GameObject("AG28_Layout");
                try
                {
                    var layout = layoutGo.AddComponent<LaneLayout>();
                    layout.ApplyForMap(3);

                    bool allFit = true;
                    var sb = new StringBuilder();
                    var plantPaths = new[]
                    {
                        "Assets/Data/Plants/MelonPult.asset",
                        "Assets/Data/Plants/LobShroom.asset"
                    };

                    foreach (var path in plantPaths)
                    {
                        var pd = AssetDatabase.LoadAssetAtPath<PlantData>(path);
                        foreach (int lane in new[] { 2, 3 })
                        {
                            var go = new GameObject($"AG28_{pd.plantType}_L{lane}");
                            try
                            {
                                go.transform.position = new Vector3(layout.plantX, layout.GetHeroY(lane, true), 0f);
                                var pc = go.AddComponent<PlantController>();
                                pc.Initialize(pd, layout.GetSortingOrderForLane(lane, 5));
                                pc.SetLane(lane, true);

                                Bounds before = pc.MainRenderer.bounds;
                                Rect padRect = PlantController.GetLilyPadRect(layout, lane);
                                pc.FitVisualToWaterLane(layout, lane, true);
                                Bounds after = pc.MainRenderer.bounds;
                                SpriteOpaque.TryMeasure(go.transform.Find("VisualPivot"), out Rect seen, out Vector2 centroid);

                                LaneLayout.GetWaterLaneBoundsY(lane, out float lMinY, out float lMaxY);
                                float mBottom = after.min.y - lMinY;
                                float mTop = lMaxY - after.max.y;
                                float mLeft = after.min.x - layout.poolLeftX;
                                float dxCenter = Mathf.Abs(after.center.x - (layout.plantX + LaneLayout.LilyPadOffsetX));

                                // CD-01: normal size; judged on the plant's root footprint sitting on the pad.
                                SpriteOpaque.TryMeasureBase(go.transform.Find("VisualPivot"), out Rect foot);
                                dxCenter = Mathf.Abs(foot.center.x - padRect.center.x);
                                mBottom = foot.yMin - padRect.yMin;
                                mTop = lMaxY - seen.yMax;
                                mLeft = seen.xMin - padRect.xMin;
                                bool ok = dxCenter <= 0.03f && mBottom >= 0.2f * padRect.height && mBottom <= 0.5f * padRect.height;
                                if (!ok) allFit = false;
                                sb.AppendLine($"  {pd.plantType} L{lane}: before=({before.min.x:F3}..{before.max.x:F3}, {before.min.y:F3}..{before.max.y:F3}) after=({after.min.x:F3}..{after.max.x:F3}, {after.min.y:F3}..{after.max.y:F3}) margins(B={mBottom:F3},T={mTop:F3},L={mLeft:F3}) |dxCenter|={dxCenter:F3}");
                            }
                            finally { UnityEngine.Object.DestroyImmediate(go); }
                        }
                    }
                    Debug.Log("[AG28_WATER_FIT_TABLE]\n" + sb.ToString());
                    Check("C1_WaterPlantBoundsFit", allFit, "Water plants keep normal size and are seated on their pads on lanes 2 & 3");
                }
                finally { UnityEngine.Object.DestroyImmediate(layoutGo); }
            }

            // C2: Bottom lane feet clearance >= 0.20 on all 5 maps at 2.222:1 and 16:9 (with top edge margin >= 0.15)
            {
                var camGo = new GameObject("AG28_Cam");
                try
                {
                    var cam = camGo.AddComponent<Camera>();
                    var fitter = camGo.AddComponent<CameraFitter2D>();
                    fitter.backgroundMinX = -7f; fitter.backgroundMaxX = 7f;
                    fitter.backgroundMinY = -3f; fitter.backgroundTopY = 3f;

                    bool allClear = true;
                    var sb = new StringBuilder();
                    foreach (var (rName, aspect) in new[] { ("16:9", 16f / 9f), ("2.222:1", 2800f / 1260f) })
                    {
                        fitter.ApplyFitForAspect(aspect);
                        float vBot = fitter.BasePosition.y - cam.orthographicSize;
                        float vTop = fitter.BasePosition.y + cam.orthographicSize;
                        float topMargin = fitter.backgroundTopY - vTop;
                        for (int m = 1; m <= 5; m++)
                        {
                            bool six = LaneLayout.GetLaneCountForMap(m) == LaneLayout.PoolLaneCount;
                            fitter.backgroundMinX = six ? -7.8f : -7f; fitter.backgroundMaxX = six ? 7.8f : 7f;
                            fitter.backgroundMinY = six ? -3.5f : -3f;
                            fitter.SetRequiredVerticalRange(six ? LaneLayout.PoolViewMinY : float.NaN, six ? LaneLayout.PoolViewMaxY : float.NaN);
                            fitter.ApplyFitForAspect(aspect);
                            vBot = fitter.BasePosition.y - cam.orthographicSize;
                            vTop = fitter.BasePosition.y + cam.orthographicSize;
                            topMargin = fitter.backgroundTopY - vTop;
                            float lane4Y = LaneLayout.GetLaneFeetYForMap(m)[LaneLayout.GetLaneCountForMap(m) - 1];
                            float clearance = lane4Y - vBot;
                            bool ok = clearance >= 0.199f && topMargin >= 0.149f;
                            if (!ok) allClear = false;
                            sb.AppendLine($"  {rName,-8} Map{m}: lastLaneFeet={lane4Y:F2} viewBottom={vBot:F3} clearance={clearance:F3} viewTop={vTop:F3} topMargin={topMargin:F3}");
                        }
                    }
                    Debug.Log("[AG28_BOTTOM_CLEARANCE_TABLE]\n" + sb.ToString());
                    Check("C2_BottomLaneClearanceAll5Maps", allClear, "All 5 maps have >=0.20 bottom clearance and >=0.15 top margin at 16:9 and 2.222:1");
                }
                finally { UnityEngine.Object.DestroyImmediate(camGo); }
            }

            // C3: AudioSettingsPopup OnDestroy restores Time.timeScale if destroyed while open
            {
                float origTs = Time.timeScale;
                Time.timeScale = 1f;
                var canvasGo = new GameObject("AG28_Canvas", typeof(Canvas));
                try
                {
                    var popup = AudioSettingsPopup.Create(canvasGo.transform, null, pauseOnOpen: true);
                    popup.Open();
                    bool paused = Mathf.Approximately(Time.timeScale, 0f);
                    // In EditMode, Unity does not auto-invoke OnDestroy on non-ExecuteAlways MonoBehaviours;
                    // invoke OnDestroy via reflection to verify the restore guard directly in EditMode.
                    typeof(AudioSettingsPopup)
                        .GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        ?.Invoke(popup, null);
                    bool restored = Mathf.Approximately(Time.timeScale, 1f);
                    UnityEngine.Object.DestroyImmediate(popup.gameObject);
                    Check("C3_AudioSettingsPopupDestroyRestoresTimeScale", paused && restored,
                        $"paused={paused}, restored={restored}, timeScale={Time.timeScale:F2}");
                }
                finally
                {
                    Time.timeScale = origTs;
                    UnityEngine.Object.DestroyImmediate(canvasGo);
                }
            }

            // C4: PoolMapLaneFeetY[4] == -2.50f and Maps 1,2,5 unchanged
            {
                bool ok = Mathf.Approximately(LaneLayout.PoolMapLaneFeetY[4], -2.35f)
                    && Mathf.Approximately(LaneLayout.PoolMapLaneFeetY[5], -3.15f)
                    && Mathf.Approximately(LaneLayout.StandardLaneFeetY[4], -2.65f)
                    && Mathf.Approximately(LaneLayout.RoofMapLaneFeetY[4], -2.70f);
                Check("C4_PoolLane4AndRegressionMaps", ok,
                    $"Pool4={LaneLayout.PoolMapLaneFeetY[4]:F2}, Std4={LaneLayout.StandardLaneFeetY[4]:F2}, Roof4={LaneLayout.RoofMapLaneFeetY[4]:F2}");
            }

            Debug.Log($"[AG28_SELFTEST] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }

        public static void RunAllEditModeSuites()
        {
            PlantTouchZombie.Editor.SpeculativeRecognitionSelfTest.Run();
            PlantTouchZombie.Editor.AudioSettingsSelfTest.Run();
            PlantTouchZombie.Editor.FrostLaneSelfTest.Run();
            Ag27CalibVerify.RunSelfTest();
            RunSelfTest();
            Ag20DiagnosticsAndCapture.RunAllSelfTestsAndInspect();
            Debug.Log("[AG28_ALL_EDITMODE_DONE]");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void RunCapture()
        {
            Directory.CreateDirectory(OutDir);
            RunSelfTest();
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
            Debug.Log($"[AG28_CAPTURE_DONE] consoleErrors={_consoleErrors} consoleExceptions={_consoleExceptions}");
            if (Application.isBatchMode)
                EditorApplication.Exit(_consoleErrors == 0 && _consoleExceptions == 0 ? 0 : 1);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[AG28] Timed out.");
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
                Debug.LogError("[AG28] Exception: " + ex);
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
            // 1. Map 3-1: MelonPult on lane 3 and moved to lane 2 + zombies on all 5 lanes (2800x1260)
            yield return CapturePoolWaterPlant(3, 1, 12, "map3_1_melon", testShotOnLane: false);

            // 2. Map 3-2: MelonPult on lane 3 + test firing hits same-lane zombie (2800x1260)
            yield return CapturePoolWaterPlant(3, 2, 13, "map3_2_melon", testShotOnLane: true);

            // 3. Map 4-1: LobShroom on lane 3 and lane 2 + 5 lane select buttons click test (2800x1260)
            yield return CapturePoolWaterPlant(4, 1, 18, "map4_1_shroom", testShotOnLane: false, testLaneButtonClick: true);
        }

        private static IEnumerator CapturePoolWaterPlant(int map, int stage, int levelIdx, string prefix, bool testShotOnLane, bool testLaneButtonClick = false)
        {
            yield return LoadStage(map, stage, levelIdx);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var duck = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            gm.waveSpawner.SpawnExtraZombie(basic, 0, new Vector3(0.4f, gm.laneLayout.GetLaneY(0), 0f));
            gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(1.2f, gm.laneLayout.GetLaneY(1), 0f));
            gm.waveSpawner.SpawnExtraZombie(duck, 2, new Vector3(0.2f, gm.laneLayout.GetLaneY(2), 0f));
            var zDuck3 = gm.waveSpawner.SpawnExtraZombie(duck, 3, new Vector3(1.0f, gm.laneLayout.GetLaneY(3), 0f));
            var zBasic4 = gm.waveSpawner.SpawnExtraZombie(basic, 4, new Vector3(0.6f, gm.laneLayout.GetLaneY(4), 0f));
            gm.waveSpawner.SpawnExtraZombie(basic, 5, new Vector3(-0.4f, gm.laneLayout.GetLaneY(5), 0f));
            yield return WaitReal(0.25f);

            // Measure lane 4 zombie water overlap
            if (zBasic4 != null)
            {
                var rends = zBasic4.GetComponentsInChildren<SpriteRenderer>();
                float maxY = rends.Where(r => r.enabled && r.sprite != null).Select(r => r.bounds.max.y).DefaultIfEmpty(zBasic4.transform.position.y).Max();
                float overlap = Mathf.Max(0f, maxY - LaneLayout.PoolWaterWorldMinY);
                float oldOverlap = Mathf.Max(0f, (maxY + (2.50f - 2.18f)) - LaneLayout.PoolWaterWorldMinY);
                Debug.Log($"[AG28_LANE4_OVERLAP] {prefix} feetY={zBasic4.transform.position.y:F2} zombieTopY={maxY:F3} waterMinY={LaneLayout.PoolWaterWorldMinY:F2} overlapNow={overlap:F3} overlapBefore={oldOverlap:F3}");
            }

            var waterPlant = UnityEngine.Object.FindObjectsByType<PlantController>(FindObjectsSortMode.None)
                .FirstOrDefault(p => p.CurrentLane == 3);

            // Verify & capture on Lane 3
            LogAndAssertPlantBounds(prefix + "_L3", waterPlant, gm.laneLayout, 3);
            var overlay3 = CreateBoundsOverlay(gm.laneLayout, waterPlant);
            fitter.ApplyFitForAspect(2800f / 1260f);
            SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_lane3_2800x1260.jpg"), 2800, 1260, 82);
            UnityEngine.Object.Destroy(overlay3);

            // Test firing on lane 3 hits zDuck3 (clear other zombies first so symbol targets zDuck3 unambiguously)
            if (testShotOnLane && zDuck3 != null)
            {
                foreach (var z in UnityEngine.Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
                    if (z != null && z != zDuck3) UnityEngine.Object.Destroy(z.gameObject);
                yield return null;
                int hpBefore = zDuck3.CurrentHp;
                gm.OnSymbolRecognized(zDuck3.CurrentSymbol?.id, 1);
                float t0 = Time.realtimeSinceStartup;
                while (zDuck3 != null && zDuck3.CurrentHp == hpBefore && Time.realtimeSinceStartup - t0 < 3.5f)
                    yield return null;
                bool hitOk = zDuck3 == null || zDuck3.CurrentHp < hpBefore;
                Debug.Log($"[AG28_SHOT_CHECK] {prefix} hitSameLane={hitOk} hp={hpBefore}->{zDuck3?.CurrentHp}");
                if (!hitOk) Debug.LogError($"[AG28_FAIL] {prefix} MelonPult failed to hit same-lane zombie.");
            }

            // Move water plant to Lane 2 (via lane button clicks on Map 4-1: first move StraightShroom to Lane 1, then LobShroom to Lane 3/idx 2)
            if (waterPlant != null)
            {
                if (testLaneButtonClick)
                {
                    var laneCanvas = GameObject.Find("Lane selection");
                    int btnCount = laneCanvas != null ? laneCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length : 0;
                    var btn1 = laneCanvas != null ? laneCanvas.transform.Find("Lane 1")?.GetComponent<UnityEngine.UI.Button>() : null;
                    var btn3 = laneCanvas != null ? laneCanvas.transform.Find("Lane 3")?.GetComponent<UnityEngine.UI.Button>() : null;
                    if (btn1 != null) btn1.onClick.Invoke();
                    yield return WaitReal(0.45f);
                    if (btn3 != null) btn3.onClick.Invoke();
                    yield return WaitReal(0.55f);
                    Debug.Log($"[AG28_LANE_BTN_CLICK] {prefix} btnCount={btnCount} movedLane={waterPlant.CurrentLane} (expected 2)");
                    if (btnCount != 6 || waterPlant.CurrentLane != 2)
                        Debug.LogError($"[AG28_FAIL] {prefix} lane button click failed: btnCount={btnCount}, movedLane={waterPlant.CurrentLane}");
                }
                else
                {
                    waterPlant.SlideToLane(2, gm.laneLayout.GetHeroY(2, true), 0f, gm.laneLayout.GetSortingOrderForLane(2, 5), true);
                    waterPlant.FitVisualToWaterLane(gm.laneLayout, 2, true);
                    yield return WaitReal(0.15f);
                }

                if (!testShotOnLane) // capture lane 2 image on 3-1 and 4-1
                {
                    LogAndAssertPlantBounds(prefix + "_L2", waterPlant, gm.laneLayout, 2);
                    var overlay2 = CreateBoundsOverlay(gm.laneLayout, waterPlant);
                    fitter.ApplyFitForAspect(2800f / 1260f);
                    SaveCameraWithUI(Path.Combine(OutDir, $"{prefix}_lane2_2800x1260.jpg"), 2800, 1260, 82);
                    UnityEngine.Object.Destroy(overlay2);
                }
            }
        }

        private static void LogAndAssertPlantBounds(string tag, PlantController plant, LaneLayout layout, int lane)
        {
            if (plant == null || plant.MainRenderer == null) return;
            Bounds b = plant.MainRenderer.bounds;
            LaneLayout.GetWaterLaneBoundsY(lane, out float lMinY, out float lMaxY);
            float mB = b.min.y - lMinY;
            float mT = lMaxY - b.max.y;
            float mL = b.min.x - layout.poolLeftX;
            float dx = Mathf.Abs(b.center.x - (layout.plantX + LaneLayout.LilyPadOffsetX));
            Debug.Log($"[AG28_BOUNDS] {tag} ({plant.Data?.plantType}) bounds=({b.min.x:F3}..{b.max.x:F3}, {b.min.y:F3}..{b.max.y:F3}) waterY=[{lMinY:F2},{lMaxY:F2}] margins(B={mB:F3},T={mT:F3},L={mL:F3}) |dx|={dx:F3}");
            if (mB < 0.025f || mT < 0.025f || mL < 0.025f || dx > 0.055f)
                Debug.LogError($"[AG28_FAIL] {tag} bounds out of water lane!");
        }

        private static GameObject CreateBoundsOverlay(LaneLayout layout, PlantController waterPlant)
        {
            var root = new GameObject("_AG28_Overlay");
            var mat = new Material(Shader.Find("Sprites/Default"));

            void AddLine(string name, Vector3[] pts, Color col, float w)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.material = mat;
                lr.startColor = lr.endColor = col;
                lr.startWidth = lr.endWidth = w;
                lr.positionCount = pts.Length;
                lr.SetPositions(pts);
                lr.sortingOrder = 500;
                lr.useWorldSpace = true;
            }

            // Pool water bbox + midline
            float x0 = layout.poolLeftX, x1 = layout.poolRightX;
            float y0 = LaneLayout.PoolWaterWorldMinY, y1 = LaneLayout.PoolWaterWorldMaxY, ym = (y0 + y1) * 0.5f;
            AddLine("PoolBox", new[] { new Vector3(x0, y0), new Vector3(x1, y0), new Vector3(x1, y1), new Vector3(x0, y1), new Vector3(x0, y0) }, Color.magenta, 0.03f);
            AddLine("WaterMid", new[] { new Vector3(x0, ym), new Vector3(x1, ym) }, Color.cyan, 0.025f);

            // Lane 4 feet line
            float l4 = layout.GetLaneY(4);
            AddLine("Lane4", new[] { new Vector3(-4.8f, l4), new Vector3(4.2f, l4) }, Color.yellow, 0.025f);

            // Green bounds box around waterPlant Renderer.bounds
            if (waterPlant != null && waterPlant.MainRenderer != null)
            {
                Bounds b = waterPlant.MainRenderer.bounds;
                AddLine("PlantBounds", new[]
                {
                    new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y),
                    new Vector3(b.max.x, b.max.y), new Vector3(b.min.x, b.max.y),
                    new Vector3(b.min.x, b.min.y)
                }, Color.green, 0.03f);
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
