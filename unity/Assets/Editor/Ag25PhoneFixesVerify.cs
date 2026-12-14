using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag25PhoneFixesVerify
    {
        private const string RunningKey = "PTZ_AG25_Running";
        private const string PhaseKey = "PTZ_AG25_Phase";
        private const string StartedKey = "PTZ_AG25_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag25"));

        static Ag25PhoneFixesVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void RunTaskBAndBorderBefore() => Launch("b_and_border_before");
        public static void RunBorderAfter() => Launch("border_after");

        private static void Launch(string phase)
        {
            Directory.CreateDirectory(OutDir);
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
            Debug.Log("[AG25_DONE] phase=" + SessionState.GetString(PhaseKey, ""));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[AG25] Timed out.");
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
                    string phase = SessionState.GetString(PhaseKey, "b_and_border_before");
                    Steps.Push(phase == "border_after" ? BorderAfterRoutine() : TaskBAndBorderBeforeRoutine());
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
                Debug.LogError("[AG25] Exception: " + ex);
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

        private static IEnumerator TaskBAndBorderBeforeRoutine()
        {
            yield return VerifyTaskBCloudScenarios();
            yield return MeasureViewportCoverage("before");
        }

        private static IEnumerator BorderAfterRoutine()
        {
            yield return MeasureViewportCoverage("after");
            yield return VerifyHouseEntryAndGuideMultiAspect();
        }

        private static IEnumerator VerifyTaskBCloudScenarios()
        {
            Debug.Log("=== [AG25_TASKB] Cloud Status 3 Live Scenarios ===");
            // Capture immediately on frame 1 while /health is still in-flight (with saved PlayerId!)
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            var api = ApiClient.Instance;
            string statusFrame1 = menu != null && menu.cloudStatusText != null ? menu.cloudStatusText.text : "";
            bool sawFalseOffline = false;
            if (statusFrame1.Contains("Offline")) sawFalseOffline = true;
            Debug.Log($"[AG25_B_S1_START] savedPlayerId={!string.IsNullOrEmpty(api?.PlayerId)} healthChecked={api?.HealthChecked} status=\"{statusFrame1}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "cloud_connecting.jpg"), 1920, 1080, 82);

            // Scenario 1: Saved PlayerId + real Azure online -> must reach "Kết nối" WITHOUT passing through Offline
            float t0 = Time.realtimeSinceStartup;
            while (api != null && !api.HealthChecked && Time.realtimeSinceStartup - t0 < 8f)
            {
                if (menu.cloudStatusText != null && menu.cloudStatusText.text.Contains("Offline"))
                    sawFalseOffline = true;
                yield return null;
            }
            yield return WaitReal(0.2f);
            string statusOnline = menu?.cloudStatusText?.text ?? "";
            Debug.Log($"[AG25_B_S1_DONE] online={api?.IsOnline} sawFalseOffline={sawFalseOffline} status=\"{statusOnline}\" elapsed={Time.realtimeSinceStartup - t0:F2}s");
            SaveCameraWithUI(Path.Combine(OutDir, "cloud_online.jpg"), 1920, 1080, 82);

            // Scenario 2: Saved PlayerId + unreachable backend (127.0.0.1:1) -> transitions to Offline within timeoutSeconds
            string origUrl = api != null ? api.baseUrl : "";
            if (api != null)
            {
                api.baseUrl = "http://127.0.0.1:1";
                api.CheckHealthIfStale(0f);
            }
            float tOff = Time.realtimeSinceStartup;
            while (api != null && api.IsOnline && Time.realtimeSinceStartup - tOff < 8f) yield return null;
            yield return WaitReal(0.2f);
            string statusOffline = menu?.cloudStatusText?.text ?? "";
            Debug.Log($"[AG25_B_S2_OFFLINE] online={api?.IsOnline} status=\"{statusOffline}\" elapsed={Time.realtimeSinceStartup - tOff:F2}s");
            SaveCameraWithUI(Path.Combine(OutDir, "cloud_offline.jpg"), 1920, 1080, 82);

            // Scenario 3: Offline -> backend restored -> auto-retries within 15s without leaving MainMenu
            if (api != null) api.baseUrl = origUrl;
            float tRec = Time.realtimeSinceStartup;
            while (api != null && !api.IsOnline && Time.realtimeSinceStartup - tRec < 17f) yield return null;
            yield return WaitReal(0.2f);
            string statusRecovered = menu?.cloudStatusText?.text ?? "";
            Debug.Log($"[AG25_B_S3_RECOVER] online={api?.IsOnline} status=\"{statusRecovered}\" recoverSeconds={Time.realtimeSinceStartup - tRec:F2}s");
        }

        private static readonly (string label, int w, int h)[] Aspects =
        {
            ("4x3", 1600, 1200),
            ("16x10", 1920, 1200),
            ("16x9", 1920, 1080),
            ("2x1", 2160, 1080),
            ("20x9", 2400, 1080),
            ("21x9", 2520, 1080),
            ("22x9", 2640, 1080),
            ("2800x1080", 2800, 1080),
        };

        private static IEnumerator MeasureViewportCoverage(string tag)
        {
            Debug.Log($"=== [AG25_TASKA_{tag.ToUpperInvariant()}] Viewport Coverage Matrix ===");
            // Check MainMenu background first
            if (SceneManager.GetActiveScene().name != "MainMenu")
            {
                var opM = SceneManager.LoadSceneAsync("MainMenu");
                while (opM != null && !opM.isDone) yield return null;
                yield return WaitReal(0.3f);
            }
            var menuCam = Camera.main;
            var menuBgs = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                .Where(s => s != null && s.sprite != null && s.bounds.size.x > 8f).OrderByDescending(s => s.bounds.size.x).FirstOrDefault();
            if (menuCam != null && menuBgs != null)
            {
                Debug.Log($"[AG25_MENU_BG_{tag}] bg={menuBgs.name} bounds=({menuBgs.bounds.min.x:F2}..{menuBgs.bounds.max.x:F2}, {menuBgs.bounds.min.y:F2}..{menuBgs.bounds.max.y:F2}) camOrtho={menuCam.orthographicSize:F3} camPos=({menuCam.transform.position.x:F2},{menuCam.transform.position.y:F2})");
                SaveCameraWithUI(Path.Combine(OutDir, $"border_{tag}_menu_22x9.jpg"), 2640, 1080, 80);
            }

            // Check Gameplay maps: 1-1, 2-1, 3-1, 4-1, 5-1
            int[] maps = { 1, 2, 3, 4, 5 };
            foreach (int map in maps)
            {
                GameSession.ClearSelectedHeroPlants();
                GameSession.SelectedMapIndex = map;
                GameSession.SelectedStageIndex = 1;
                GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(map, 1) - 1;
                GameSession.HasExplicitSelection = true;
                var op = SceneManager.LoadSceneAsync("Gameplay");
                while (op != null && !op.isDone) yield return null;
                yield return WaitReal(0.35f);
                var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
                if (guide != null)
                {
                    var next = guide.transform.Find("Next")?.GetComponent<UnityEngine.UI.Button>();
                    for (int g = 0; g < 4 && guide != null && guide.isActiveAndEnabled && next != null; g++) next.onClick.Invoke();
                }
                yield return WaitReal(4.0f);

                var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
                var cam = Camera.main;
                var bg = gm != null ? gm.backgroundRenderer : null;
                if (gm != null && gm.waveSpawner != null) { gm.waveSpawner.StopSpawning(); gm.waveSpawner.ClearAllZombies(); }
                if (cam == null || bg == null) continue;

                Bounds b = bg.bounds;
                foreach (var (lbl, w, h) in Aspects)
                {
                    float aspect = (float)w / h;
                    if (fitter != null) fitter.ApplyFitForAspect(aspect);
                    float ortho = cam.orthographicSize;
                    float halfW = ortho * aspect;
                    Vector3 cp = cam.transform.position;
                    float expL = Mathf.Max(0f, b.min.x - (cp.x - halfW));
                    float expR = Mathf.Max(0f, (cp.x + halfW) - b.max.x);
                    float expB = Mathf.Max(0f, b.min.y - (cp.y - ortho));
                    float expT = Mathf.Max(0f, (cp.y + ortho) - b.max.y);
                    float maxExp = Mathf.Max(Mathf.Max(expL, expR), Mathf.Max(expB, expT));
                    if (map == 1 || maxExp > 0.001f)
                    {
                        Debug.Log($"[AG25_COV_{tag}] map={map}-1 aspect={lbl}({aspect:F2}) ortho={ortho:F3} camX={cp.x:F2} camY={cp.y:F2} expL={expL:F3} expR={expR:F3} expB={expB:F3} expT={expT:F3}");
                    }
                    if (map == 1 && (lbl == "20x9" || lbl == "22x9" || lbl == "2800x1080"))
                    {
                        SaveCameraWithUI(Path.Combine(OutDir, $"border_{tag}_m1_{lbl}.jpg"), w, h, 80);
                    }
                    if (map == 5 && lbl == "22x9")
                    {
                        SaveCameraWithUI(Path.Combine(OutDir, $"border_{tag}_m5_{lbl}.jpg"), w, h, 80);
                    }
                }
            }
        }

        private static IEnumerator VerifyHouseEntryAndGuideMultiAspect()
        {
            Debug.Log("=== [AG25_TASKA_EXTRA] FirstLevelGuide & HouseEntry across 16:9, 20:9, 22:9 ===");
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = 1;
            GameSession.SelectedStageIndex = 1;
            GameSession.SelectedLevelIndex = 0;
            GameSession.HasExplicitSelection = true;
            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return WaitReal(0.35f);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            Debug.Log($"[AG25_GUIDE_CHECK] guideOpen={guide != null && guide.isActiveAndEnabled}");
            foreach (var (lbl, w, h) in new[] { ("16x9", 1920, 1080), ("20x9", 2400, 1080), ("22x9", 2640, 1080) })
            {
                if (fitter != null) fitter.ApplyFitForAspect((float)w / h);
                SaveCameraWithUI(Path.Combine(OutDir, $"guide_1_1_{lbl}.jpg"), w, h, 80);
            }
            if (guide != null)
            {
                var next = guide.transform.Find("Next")?.GetComponent<UnityEngine.UI.Button>();
                for (int g = 0; g < 4 && guide != null && guide.isActiveAndEnabled && next != null; g++) next.onClick.Invoke();
            }
            yield return WaitReal(4.0f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            bool gameOver = false;
            gm.OnGameOver += () => gameOver = true;
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            gm.waveSpawner.SpawnExtraZombie(basic, 1, new Vector3(gm.laneLayout.loseLineX + 0.1f, gm.laneLayout.GetLaneY(1), 0f));
            float t0 = Time.realtimeSinceStartup;
            while (!gameOver && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            Debug.Log($"[AG25_HOUSE_CHECK] gameOver={gameOver} enteringAfter={gm.EnteringHouse} dur={Time.realtimeSinceStartup - t0:F2}s");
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
