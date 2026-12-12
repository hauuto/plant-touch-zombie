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
        private const string StartedKey = "PTZ_AG16_EvidenceStarted";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _startedRoutine;

        private static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag16"));

        static EvidenceCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("PlantTouchZombie/Capture AG-16 Evidence Screenshots")]
        public static void Run()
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
                    Steps.Push(CaptureAllStages());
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
            // Wait 2 frames so GameManager.Start() finishes before we switch to stage 2-2
            yield return null;
            yield return null;
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            if (catalog != null && catalog.levels != null && catalog.levels.Count > 0)
            {
                gm.levels = new List<LevelData>(catalog.levels);
            }

            var extraObjects = new List<GameObject>();

            // 1. Stage 2-2 (Night mushroom stage)
            yield return StartAndWaitStage(gm, 2, 2, extraObjects, null);
            SaveCameraJpg("stage_2-2_night_shroom.jpg");

            // 2. Stage 3-2 (Pool day: fixed lily pads on lanes 2 & 3 + showcase Peashooter, Repeater, CabbagePult, MelonPult on grass & water)
            yield return StartAndWaitStage(gm, 3, 2, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 0, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Repeater, 1, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.CabbagePult, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.MelonPult, 3, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 4, extraObjects);
            });
            SaveCameraJpg("stage_3-2_pool_alignment_scale.jpg");

            // 2b. Stage 3-2 after moving water-lane plant to grass lane (verify lily pads stay fixed in pool)
            ClearExtras(extraObjects);
            var heroPlantsField = typeof(GameManager).GetField("_heroPlants", BindingFlags.Instance | BindingFlags.NonPublic);
            var heroList = heroPlantsField != null ? heroPlantsField.GetValue(gm) as List<PlantController> : null;
            if (heroList != null && heroList.Count > 0 && heroList[0] != null)
            {
                heroList[0].SetLane(0, onWaterLane: false);
                heroList[0].transform.position = new Vector3(gm.laneLayout.plantX, gm.laneLayout.GetLaneY(0), 0f);
            }
            yield return WaitSeconds(0.25f);
            SaveCameraJpg("stage_3-2_lilypad_stays_in_pool.jpg");

            // 3. Stage 4-2 (Pool night decorative mist: symbols must remain clearly readable above mist)
            yield return StartAndWaitStage(gm, 4, 2, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.StraightShroom, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.LobShroom, 3, extraObjects);
            });
            SaveCameraJpg("stage_4-2_decorative_mist.jpg");

            // 4. Stage 4-4 (Pool night gameplay fog: right 40% fog occludes right-side symbols, left 60% readable)
            yield return StartAndWaitStage(gm, 4, 4, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.StraightShroom, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.LobShroom, 3, extraObjects);
            });
            // Place two extra zombies across the fog boundary (left visible at x=-0.6, right hidden at x=+2.5)
            var basicZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            if (basicZ != null && gm.waveSpawner != null)
            {
                gm.waveSpawner.SpawnExtraZombie(basicZ, 1, new Vector3(-0.6f, gm.laneLayout.GetLaneY(1), 0f));
                gm.waveSpawner.SpawnExtraZombie(basicZ, 4, new Vector3(2.5f, gm.laneLayout.GetLaneY(4), 0f));
            }
            yield return WaitSeconds(0.4f);
            SaveCameraJpg("stage_4-4_gameplay_fog.jpg");

            // 5. Stage 5-5 (Roof + tiered plant scale comparison: Peashooter, Repeater, CabbagePult, MelonPult)
            yield return StartAndWaitStage(gm, 5, 5, extraObjects, () =>
            {
                SpawnShowcasePlant(gm, catalog, PlantType.Peashooter, 0, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.Repeater, 1, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.CabbagePult, 2, extraObjects);
                SpawnShowcasePlant(gm, catalog, PlantType.MelonPult, 3, extraObjects);
            });
            SaveCameraJpg("stage_5-5_roof_plant_scale.jpg");

            ClearExtras(extraObjects);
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
