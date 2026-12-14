using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag24StatsUiVerify
    {
        private const string RunningKey = "PTZ_AG24_Running";
        private const string StartedKey = "PTZ_AG24_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag24"));

        static Ag24StatsUiVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void Run()
        {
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
            Debug.Log("[AG24_DONE]");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(5))
            {
                Debug.LogError("[AG24] Timed out.");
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
                    Steps.Push(CaptureAllCases());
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
                Debug.LogError("[AG24] Exception: " + ex);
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

        private static IEnumerator CaptureAllCases()
        {
            yield return WaitReal(0.6f);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            var api = ApiClient.Instance;
            var popup = UnityEngine.Object.FindAnyObjectByType<PlayerStatsPopup>(FindObjectsInactive.Include);

            // 1. Real online data from Azure (16:9 & 2200x1000)
            float waitP = Time.realtimeSinceStartup;
            while (api != null && string.IsNullOrEmpty(api.PlayerId) && Time.realtimeSinceStartup - waitP < 3f)
                yield return null;

            menu.OpenStats();
            float waitS = Time.realtimeSinceStartup;
            while (popup != null && popup.StatusMessage.Contains("Đang tải") && Time.realtimeSinceStartup - waitS < 5f)
                yield return null;
            yield return WaitReal(0.2f);
            Debug.Log($"[AG24_ONLINE] status=\"{popup?.StatusMessage}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "stats_online_16x9.jpg"), 1920, 1080, 84);
            SaveCameraWithUI(Path.Combine(OutDir, "stats_online_2200x1000.jpg"), 2200, 1000, 84);
            popup?.Close();
            yield return WaitReal(0.15f);

            // 2. Offline (simulated 127.0.0.1:1)
            string origUrl = api != null ? api.baseUrl : "";
            if (api != null) api.baseUrl = "http://127.0.0.1:1";
            menu.OpenStats();
            float waitOff = Time.realtimeSinceStartup;
            while (popup != null && popup.StatusMessage.Contains("Đang tải") && Time.realtimeSinceStartup - waitOff < 5f)
                yield return null;
            yield return WaitReal(0.2f);
            Debug.Log($"[AG24_OFFLINE] status=\"{popup?.StatusMessage}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "stats_offline.jpg"), 1920, 1080, 84);
            popup?.Close();
            if (api != null) api.baseUrl = origUrl;
            yield return WaitReal(0.15f);

            // 3. New player (0 runs, null accuracy, empty best & symbols)
            var emptyStats = ApiClient.ParsePlayerStatsJson(
                "{\"player_id\":\"new-player\",\"total_runs\":0,\"wins\":0,\"strokes_total\":0,\"strokes_correct\":0,\"accuracy\":null,\"zombies_killed\":0,\"best\":[],\"symbols\":[]}");
            popup.RenderStateForTest(emptyStats, offline: false);
            yield return WaitReal(0.2f);
            Debug.Log($"[AG24_EMPTY] status=\"{popup?.StatusMessage}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "stats_empty.jpg"), 1920, 1080, 84);

            // 4. Long symbol names & 5 symbols with varied accuracies (red/yellow/green bars)
            var longStats = ApiClient.ParsePlayerStatsJson(
                "{\"player_id\":\"long-test\",\"total_runs\":42,\"wins\":35,\"strokes_total\":500,\"strokes_correct\":432,\"zombies_killed\":987," +
                "\"best\":[{\"map\":5,\"stage\":6,\"score\":12450,\"stars\":3},{\"map\":4,\"stage\":6,\"score\":9820,\"stars\":3},{\"map\":3,\"stage\":5,\"score\":7310,\"stars\":2},{\"map\":2,\"stage\":4,\"score\":5100,\"stars\":1},{\"map\":1,\"stage\":1,\"score\":1200,\"stars\":1}]," +
                "\"symbols\":[" +
                "{\"symbol_id\":\"lightningboltlong\",\"correct\":1,\"wrong\":9}," +
                "{\"symbol_id\":\"hexagonshape\",\"correct\":4,\"wrong\":6}," +
                "{\"symbol_id\":\"trianglepoint\",\"correct\":6,\"wrong\":4}," +
                "{\"symbol_id\":\"squarewindow\",\"correct\":8,\"wrong\":2}," +
                "{\"symbol_id\":\"starburstmax\",\"correct\":9,\"wrong\":1}," +
                "{\"symbol_id\":\"circle\",\"correct\":10,\"wrong\":0}]}");
            popup.RenderStateForTest(longStats, offline: false);
            yield return WaitReal(0.2f);
            Debug.Log($"[AG24_LONG] status=\"{popup?.StatusMessage}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "stats_long_names.jpg"), 1920, 1080, 84);
            popup?.Close();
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
