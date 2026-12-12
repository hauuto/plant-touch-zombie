using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>
    /// Captures real 1920x1080 Play Mode Game-view screenshots (JPG quality 85, <= 400 KB)
    /// into docs/evidence/ag16/ for stages 2-2, 3-2, 4-2, 4-4, and 5-5 so lane alignment,
    /// fixed pool lily pads, tiered plant sizes, and Map 4 fog layering can be visually verified.
    /// Run via: Unity.exe -batchmode -projectPath unity -executeMethod PlantTouchZombie.EditorTools.EvidenceCapture.Run
    /// (Do NOT pass -nographics or -quit.)
    /// </summary>
    [InitializeOnLoad]
    public static class EvidenceCapture
    {
        private const string RunningKey = "PTZ_AG16_EvidenceRunning";
        private const string ModeKey = "PTZ_AG17_EvidenceMode";
        private const string StartedKey = "PTZ_AG16_EvidenceStarted";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _startedRoutine;

        private static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag17"));

        static EvidenceCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("PlantTouchZombie/Capture AG-17 Evidence Screenshots")]
        public static void Run()
        {
            StartCaptureMode("full");
        }

        public static void RunFogDiagnose()
        {
            StartCaptureMode("diagnose_fog");
        }

        private static void StartCaptureMode(string mode)
        {
            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity", OpenSceneMode.Single);
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.DestroyImmediate(api.gameObject);
            }
            var manager = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (manager != null)
            {
                manager.enabled = false;
            }
            var fitter = Camera.main != null ? Camera.main.GetComponent<CameraFitter2D>() : null;
            if (fitter != null)
            {
                fitter.introHoldSeconds = 0f;
                fitter.introPanSeconds = 0f;
            }

            SessionState.SetString(ModeKey, mode);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _startedRoutine = false;
            Debug.Log("[EvidenceCapture] Finished capturing AG-16 screenshots to: " + OutputDir);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[EvidenceCapture] Timed out waiting for screenshot capture.");
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || _lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;

            try
            {
                if (!_startedRoutine)
                {
                    _startedRoutine = true;
                    Steps.Clear();
                    string mode = SessionState.GetString(ModeKey, "full");
                    Steps.Push(mode == "diagnose_fog" ? DiagnoseFogRoutine() : CaptureAllStages());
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
                Debug.LogError("[EvidenceCapture] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator DiagnoseFogRoutine()
        {
            yield return WaitSeconds(0.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null) yield break;
            var recognizer = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (recognizer != null) recognizer.enabled = false;

            gm.enabled = true;
            yield return null;
            yield return null;
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            if (catalog != null && catalog.levels != null && catalog.levels.Count > 0)
            {
                gm.levels = new List<LevelData>(catalog.levels);
            }

            var extraObjects = new List<GameObject>();
            yield return StartAndWaitStage(gm, 4, 4, extraObjects, null);
            var basicZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            if (basicZ != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.SpawnExtraZombie(basicZ, 1, new Vector3(-0.6f, gm.laneLayout.GetLaneY(1), 0f));
                gm.waveSpawner.SpawnExtraZombie(basicZ, 4, new Vector3(2.5f, gm.laneLayout.GetLaneY(4), 0f));
            }
            yield return WaitSeconds(0.3f);

            // Freeze time so Fog ON and Fog OFF capture the EXACT same frame/entities
            Time.timeScale = 0f;
            LogFogRuntimeDiagnostics("4-4_BEFORE_ON", gm);
            Texture2D texOn = RenderCameraToTexture();

            var fogObj1 = GameObject.Find("MapFogOverlay");
            var fogObj2 = GameObject.Find("MapFogOverlayDrift");
            if (fogObj1 != null) fogObj1.SetActive(false);
            if (fogObj2 != null) fogObj2.SetActive(false);
            Texture2D texOff = RenderCameraToTexture();

            MeasureFogDelta("4-4_BEFORE", gm, texOn, texOff);
            UnityEngine.Object.DestroyImmediate(texOn);
            UnityEngine.Object.DestroyImmediate(texOff);

            if (fogObj1 != null) fogObj1.SetActive(true);
            if (fogObj2 != null) fogObj2.SetActive(true);
            Time.timeScale = 1f;

            // Also measure 4-2 decorative mist ON vs OFF
            yield return StartAndWaitStage(gm, 4, 2, extraObjects, null);
            if (basicZ != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.SpawnExtraZombie(basicZ, 2, new Vector3(2.2f, gm.laneLayout.GetLaneY(2), 0f));
            }
            yield return WaitSeconds(0.3f);
            Time.timeScale = 0f;
            LogFogRuntimeDiagnostics("4-2_BEFORE_ON", gm);
            Texture2D texOn42 = RenderCameraToTexture();
            fogObj1 = GameObject.Find("MapFogOverlay");
            fogObj2 = GameObject.Find("MapFogOverlayDrift");
            if (fogObj1 != null) fogObj1.SetActive(false);
            if (fogObj2 != null) fogObj2.SetActive(false);
            Texture2D texOff42 = RenderCameraToTexture();
            MeasureFogDelta("4-2_BEFORE", gm, texOn42, texOff42);
            UnityEngine.Object.DestroyImmediate(texOn42);
            UnityEngine.Object.DestroyImmediate(texOff42);
            Time.timeScale = 1f;
            ClearExtras(extraObjects);
        }

        private static void LogFogRuntimeDiagnostics(string tag, GameManager gm)
        {
            var cam = Camera.main;
            Debug.Log($"[FOG_DIAG:{tag}] Camera pos={cam.transform.position}, ortho={cam.orthographicSize}, cullingMask=0x{cam.cullingMask:X}, bg={cam.backgroundColor}");
            var bgSr = gm.backgroundRenderer;
            if (bgSr != null)
            {
                Debug.Log($"[FOG_DIAG:{tag}] Background pos={bgSr.transform.position}, bounds={bgSr.bounds}, sortLayer={bgSr.sortingLayerName}, sortOrder={bgSr.sortingOrder}, mat={(bgSr.sharedMaterial != null ? bgSr.sharedMaterial.shader.name : "null")}");
            }
            foreach (string name in new[] { "MapFogOverlay", "MapFogOverlayDrift", "MapFogOverlayExtra" })
            {
                var go = GameObject.Find(name);
                if (go == null)
                {
                    Debug.Log($"[FOG_DIAG:{tag}] {name}: NOT FOUND");
                    continue;
                }
                var sr = go.GetComponent<SpriteRenderer>();
                Debug.Log($"[FOG_DIAG:{tag}] {name}: active={go.activeInHierarchy}, layer={go.layer}, pos={go.transform.position}, lossyScale={go.transform.lossyScale}, rendererBounds={(sr != null ? sr.bounds.ToString() : "null")}, spriteBounds={(sr != null && sr.sprite != null ? sr.sprite.bounds.ToString() : "null")}, color={(sr != null ? sr.color.ToString() : "null")}, sortLayer={(sr != null ? sr.sortingLayerName : "null")}, sortOrder={(sr != null ? sr.sortingOrder : -999)}, shader={(sr != null && sr.sharedMaterial != null ? sr.sharedMaterial.shader.name : "null")}, drawMode={(sr != null ? sr.drawMode.ToString() : "null")}");
            }
        }

        private static void MeasureFogDelta(string tag, GameManager gm, Texture2D texOn, Texture2D texOff)
        {
            var cam = Camera.main;
            float loseX = gm.laneLayout.loseLineX;
            float spawnX = gm.laneLayout.spawnX;
            float visMaxX = Mathf.Lerp(loseX, spawnX, SymbolVisibility.FogVisibleLeftFraction);

            Vector3 vpLeftMin = cam.WorldToViewportPoint(new Vector3(loseX, -2.8f, 0f));
            Vector3 vpSplit = cam.WorldToViewportPoint(new Vector3(visMaxX, 0f, 0f));
            Vector3 vpRightMax = cam.WorldToViewportPoint(new Vector3(spawnX, 1.8f, 0f));

            int W = texOn.width;
            int H = texOn.height;
            int xMin = Mathf.Clamp(Mathf.RoundToInt(vpLeftMin.x * W), 0, W - 1);
            int xSplit = Mathf.Clamp(Mathf.RoundToInt(vpSplit.x * W), 0, W - 1);
            int xMax = Mathf.Clamp(Mathf.RoundToInt(vpRightMax.x * W), 0, W - 1);
            int yMin = Mathf.Clamp(Mathf.RoundToInt(vpLeftMin.y * H), 0, H - 1);
            int yMax = Mathf.Clamp(Mathf.RoundToInt(vpRightMax.y * H), 0, H - 1);

            Color32[] onPx = texOn.GetPixels32();
            Color32[] offPx = texOff.GetPixels32();

            double leftSum = 0; long leftCnt = 0;
            double rightSum = 0; long rightCnt = 0;
            double rightAbsSum = 0;
            for (int y = yMin; y <= yMax; y += 2)
            {
                int row = y * W;
                for (int x = xMin; x <= xMax; x += 2)
                {
                    Color32 a = onPx[row + x];
                    Color32 b = offPx[row + x];
                    double lumA = 0.299 * a.r + 0.587 * a.g + 0.114 * a.b;
                    double lumB = 0.299 * b.r + 0.587 * b.g + 0.114 * b.b;
                    double diff = lumA - lumB;
                    if (x < xSplit) { leftSum += diff; leftCnt++; }
                    else { rightSum += diff; rightAbsSum += Math.Abs(diff); rightCnt++; }
                }
            }
            double leftMean = leftCnt > 0 ? leftSum / leftCnt : 0;
            double rightMean = rightCnt > 0 ? rightSum / rightCnt : 0;
            double rightAbs = rightCnt > 0 ? rightAbsSum / rightCnt : 0;
            Debug.Log($"[FOG_MEASURE:{tag}] x=[{xMin}..{xSplit}..{xMax}], y=[{yMin}..{yMax}] | left60_delta={leftMean:F2} | right40_delta={rightMean:F2} (abs={rightAbs:F2})");
        }

        private static Texture2D RenderCameraToTexture(int W = 1920, int H = 1080)
        {
            Camera cam = Camera.main;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                return tex;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static IEnumerator CaptureAllStages()
        {
            yield return WaitSeconds(0.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null)
            {
                Debug.LogError("[EvidenceCapture] GameManager not found in Gameplay scene.");
                yield break;
            }

            // Disable Sentis recognizer during visual capture so countdown/waves start cleanly without GPU stall.
            var recognizer = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (recognizer != null) recognizer.enabled = false;

            gm.enabled = true;
            // Wait 2 frames so GameManager.Start() finishes before we switch stages
            yield return null;
            yield return null;
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            if (catalog != null && catalog.levels != null && catalog.levels.Count > 0)
            {
                gm.levels = new List<LevelData>(catalog.levels);
            }

            var extraObjects = new List<GameObject>();
            var basicZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");

            // 1 & 2. Stage 4-4: Gameplay Fog ON vs Fog OFF on EXACT SAME frozen frame + luminance measurement
            yield return StartAndWaitStage(gm, 4, 4, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.StraightShroom, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.LobShroom, 3, extraObjects);
            });
            if (basicZ != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.SpawnExtraZombie(basicZ, 1, new Vector3(-0.6f, gm.laneLayout.GetLaneY(1), 0f));
                gm.waveSpawner.SpawnExtraZombie(basicZ, 4, new Vector3(2.5f, gm.laneLayout.GetLaneY(4), 0f));
            }
            yield return WaitSeconds(0.4f);

            Time.timeScale = 0f;
            LogFogRuntimeDiagnostics("4-4_AFTER_ON", gm);
            Texture2D tex44On = RenderCameraToTexture(1920, 1080);
            SaveTextureJpg(tex44On, "stage_4-4_fog_on.jpg");

            var f1 = GameObject.Find("MapFogOverlay");
            var f2 = GameObject.Find("MapFogOverlayDrift");
            if (f1 != null) f1.SetActive(false);
            if (f2 != null) f2.SetActive(false);
            Texture2D tex44Off = RenderCameraToTexture(1920, 1080);
            SaveTextureJpg(tex44Off, "stage_4-4_fog_off.jpg");
            MeasureFogDelta("4-4_AFTER", gm, tex44On, tex44Off);
            UnityEngine.Object.DestroyImmediate(tex44On);
            UnityEngine.Object.DestroyImmediate(tex44Off);
            if (f1 != null) f1.SetActive(true);
            if (f2 != null) f2.SetActive(true);
            Time.timeScale = 1f;

            // 3. Stage 4-2: Decorative mist ON (zombie with visible symbol INSIDE right mist region) + luminance measurement
            yield return StartAndWaitStage(gm, 4, 2, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.StraightShroom, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.LobShroom, 3, extraObjects);
            });
            if (basicZ != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.SpawnExtraZombie(basicZ, 1, new Vector3(2.2f, gm.laneLayout.GetLaneY(1), 0f));
                gm.waveSpawner.SpawnExtraZombie(basicZ, 4, new Vector3(2.6f, gm.laneLayout.GetLaneY(4), 0f));
            }
            yield return WaitSeconds(0.4f);

            Time.timeScale = 0f;
            LogFogRuntimeDiagnostics("4-2_AFTER_ON", gm);
            Texture2D tex42On = RenderCameraToTexture(1920, 1080);
            SaveTextureJpg(tex42On, "stage_4-2_decorative_mist.jpg");
            f1 = GameObject.Find("MapFogOverlay");
            f2 = GameObject.Find("MapFogOverlayDrift");
            if (f1 != null) f1.SetActive(false);
            if (f2 != null) f2.SetActive(false);
            Texture2D tex42Off = RenderCameraToTexture(1920, 1080);
            MeasureFogDelta("4-2_AFTER", gm, tex42On, tex42Off);
            UnityEngine.Object.DestroyImmediate(tex42On);
            UnityEngine.Object.DestroyImmediate(tex42Off);
            if (f1 != null) f1.SetActive(true);
            if (f2 != null) f2.SetActive(true);
            Time.timeScale = 1f;

            // 4. Stage 5-5: Roof with 5 plants on all 5 lanes (verify lane 0 & lane 4 sit on roof shingles)
            yield return StartAndWaitStage(gm, 5, 5, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 0, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Repeater, 1, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.CabbagePult, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.MelonPult, 3, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 4, extraObjects);
            });
            SaveCameraJpg("stage_5-5_roof_5lanes.jpg");

            // 5. Stage 1-3: Map 1 day lawn with 5 plants on all 5 lanes (regression check: Map 1 unchanged)
            yield return StartAndWaitStage(gm, 1, 3, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 0, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.SnowPea, 1, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Threepeater, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Repeater, 3, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 4, extraObjects);
            });
            SaveCameraJpg("stage_1-3_map1_5lanes.jpg");

            // 6. Stage 3-2: Map 3 pool day with 5 plants on all 5 lanes (regression check: Map 3 unchanged)
            yield return StartAndWaitStage(gm, 3, 2, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 0, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Repeater, 1, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.CabbagePult, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.MelonPult, 3, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 4, extraObjects);
            });
            SaveCameraJpg("stage_3-2_map3_5lanes.jpg");

            ClearExtras(extraObjects);

            // 7. MainMenu Plant Picker for stage 5-5 (includes laneBound StraightShroom) with PlantStatsPanel at 16:9 and 20:9
            var loadOp = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("MainMenu");
            while (loadOp != null && !loadOp.isDone) yield return null;
            yield return null;
            yield return null;

            var menu = UnityEngine.Object.FindAnyObjectByType<PlantTouchZombie.UI.MainMenuController>();
            if (menu != null)
            {
                var openPicker = typeof(PlantTouchZombie.UI.MainMenuController).GetMethod("OpenPlantPicker", BindingFlags.Instance | BindingFlags.NonPublic);
                var togglePlant = typeof(PlantTouchZombie.UI.MainMenuController).GetMethod("TogglePickedPlant", BindingFlags.Instance | BindingFlags.NonPublic);
                openPicker?.Invoke(menu, new object[] { 5, 5 });
                // Select StraightShroom so the stats panel shows laneBound + Vietnamese stats clearly
                togglePlant?.Invoke(menu, new object[] { PlantType.StraightShroom });
                yield return null;
                Canvas.ForceUpdateCanvases();

                CaptureMainMenuCanvas(1920, 1080, "menu_picker_5-5_16x9.jpg");
                CaptureMainMenuCanvas(2400, 1080, "menu_picker_5-5_20x9.jpg");
            }
            else
            {
                Debug.LogError("[EvidenceCapture] MainMenuController not found after loading MainMenu scene.");
            }
        }

        private static void CaptureMainMenuCanvas(int width, int height, string fileName)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var savedModes = new RenderMode[canvases.Length];
            var savedCams = new Camera[canvases.Length];
            var savedDist = new float[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                savedModes[i] = canvases[i].renderMode;
                savedCams[i] = canvases[i].worldCamera;
                savedDist[i] = canvases[i].planeDistance;
                if (canvases[i].isRootCanvas)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = cam;
                    canvases[i].planeDistance = 5f;
                }
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                Texture2D tex = RenderCameraToTexture(width, height);
                SaveTextureJpg(tex, fileName);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = savedModes[i];
                    canvases[i].worldCamera = savedCams[i];
                    canvases[i].planeDistance = savedDist[i];
                }
            }
        }

        private static void SaveTextureJpg(Texture2D tex, string fileName)
        {
            if (tex == null) return;
            byte[] jpg = tex.EncodeToJPG(85);
            string path = Path.Combine(OutputDir, fileName);
            File.WriteAllBytes(path, jpg);
            Debug.Log($"[EvidenceCapture] Saved {fileName} ({tex.width}x{tex.height}, {jpg.Length} bytes)");
        }

        private static IEnumerator StartAndWaitStage(GameManager gm, int map, int stage, List<GameObject> extraObjects, Action afterStart)
        {
            ClearExtras(extraObjects);
            int idx = -1;
            for (int i = 0; i < gm.levels.Count; i++)
            {
                if (gm.levels[i] != null && gm.levels[i].mapIndex == map && gm.levels[i].stageIndex == stage)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                Debug.LogError($"[EvidenceCapture] Stage {map}-{stage} not found in GameManager.levels.");
                yield break;
            }

            // Instantiate copy so we can zero delayBeforeWave without mutating asset
            gm.levels[idx] = UnityEngine.Object.Instantiate(gm.levels[idx]);
            if (gm.levels[idx].waves != null && gm.levels[idx].waves.Count > 0)
            {
                gm.levels[idx].waves[0].delayBeforeWave = 0f;
            }

            GameSession.SelectedHeroPlantTypes.Clear();
            gm.StartLevel(idx);
            afterStart?.Invoke();

            // Wait ~3.5s game-time so Ready/Set/Plant (1.5s) finishes and first wave zombies walk into the yard
            yield return WaitSeconds(3.5f);
        }

        private static void SpawnShowcasePlant(GameManager gm, LevelCatalog catalog, PlantType type, int lane, List<GameObject> extraObjects)
        {
            if (catalog == null || gm == null || gm.laneLayout == null) return;
            PlantData pd = catalog.FindPlant(type);
            if (pd == null) return;

            var go = new GameObject($"Showcase_{type}_Lane{lane}");
            go.transform.position = new Vector3(gm.laneLayout.plantX, gm.laneLayout.GetLaneY(lane), 0f);
            var pc = go.AddComponent<PlantController>();
            pc.Initialize(pd, gm.laneLayout.GetSortingOrderForLane(lane, 6));
            LevelData curLv = (gm.levels != null && gm.CurrentLevelIndex >= 0 && gm.CurrentLevelIndex < gm.levels.Count)
                ? gm.levels[gm.CurrentLevelIndex] : null;
            bool onWater = curLv != null && curLv.laneTerrain != null
                && lane >= 0 && lane < curLv.laneTerrain.Length
                && curLv.laneTerrain[lane] == LaneTerrain.Water;
            pc.SetLane(lane, onWater);
            extraObjects.Add(go);
        }

        private static void ClearExtras(List<GameObject> extraObjects)
        {
            for (int i = 0; i < extraObjects.Count; i++)
            {
                if (extraObjects[i] != null) UnityEngine.Object.Destroy(extraObjects[i]);
            }
            extraObjects.Clear();
        }

        private static void SaveCameraJpg(string fileName)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError("[EvidenceCapture] Camera.main is null.");
                return;
            }

            const int W = 1920;
            const int H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                byte[] jpg = tex.EncodeToJPG(85);
                UnityEngine.Object.DestroyImmediate(tex);
                string path = Path.Combine(OutputDir, fileName);
                File.WriteAllBytes(path, jpg);
                Debug.Log($"[EvidenceCapture] Saved {fileName} ({jpg.Length} bytes)");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }
    }
}
