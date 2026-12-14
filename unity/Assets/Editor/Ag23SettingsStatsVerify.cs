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

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag23SettingsStatsVerify
    {
        private const string RunningKey = "PTZ_AG23_Running";
        private const string StartedKey = "PTZ_AG23_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag23"));

        static Ag23SettingsStatsVerify()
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
            Debug.Log("[AG23_DONE]");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(8))
            {
                Debug.LogError("[AG23] Timed out.");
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
                    Steps.Push(VerifyFlow());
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
                Debug.LogError("[AG23] Exception: " + ex);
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

        private static IEnumerator VerifyFlow()
        {
            // Reset audio settings to clean default before starting
            GameAudioSettings.SetMusicVolume(1f, save: true);
            GameAudioSettings.SetSfxVolume(1f, save: true);
            GameAudioSettings.SetMuted(false, save: true);

            yield return WaitReal(0.8f);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            var api = ApiClient.Instance;
            Debug.Log($"[AG23_MENU] menuFound={menu != null} muteLabel=\"{menu?.muteLabel?.text}\" apiFound={api != null} hasPlayerId={!string.IsNullOrEmpty(api?.PlayerId)}");

            // 1. MainMenu with Settings & Stats buttons
            SaveCameraWithUI(Path.Combine(OutDir, "menu_home_buttons.jpg"), 1920, 1080, 82);

            // 2. Open Settings on MainMenu, adjust sliders & mute
            menu.OpenSettings();
            yield return WaitReal(0.25f);
            GameAudioSettings.SetMusicVolume(0.6f, save: true);
            GameAudioSettings.SetSfxVolume(0.8f, save: true);
            GameAudioSettings.SetMuted(true, save: true);
            yield return WaitReal(0.2f);
            SaveCameraWithUI(Path.Combine(OutDir, "menu_settings_popup.jpg"), 1920, 1080, 82);

            var settingsPopup = UnityEngine.Object.FindAnyObjectByType<AudioSettingsPopup>(FindObjectsInactive.Include);
            settingsPopup?.Close();
            yield return WaitReal(0.15f);
            Debug.Log($"[AG23_MUTE_MENU] muted={GameAudioSettings.Muted} listenerVol={AudioListener.volume:F1} menuLabel=\"{menu.muteLabel?.text}\"");

            // 3. Stats popup ONLINE (wait for EnsurePlayer if needed, up to 3s)
            float waitP = Time.realtimeSinceStartup;
            while (api != null && string.IsNullOrEmpty(api.PlayerId) && Time.realtimeSinceStartup - waitP < 3f)
                yield return null;
            menu.OpenStats();
            var statsPopup = UnityEngine.Object.FindAnyObjectByType<PlayerStatsPopup>(FindObjectsInactive.Include);
            float waitS = Time.realtimeSinceStartup;
            while (statsPopup != null && statsPopup.StatusMessage.Contains("Đang tải") && Time.realtimeSinceStartup - waitS < 5f)
                yield return null;
            yield return WaitReal(0.2f);
            Debug.Log($"[AG23_STATS_ONLINE] status=\"{statsPopup?.StatusMessage}\" hasPlayerId={!string.IsNullOrEmpty(api?.PlayerId)}");
            SaveCameraWithUI(Path.Combine(OutDir, "menu_stats_online.jpg"), 1920, 1080, 82);
            statsPopup?.Close();
            yield return WaitReal(0.15f);

            // 4. Stats popup OFFLINE (simulated via invalid local URL, never touches Azure)
            string origBaseUrl = api != null ? api.baseUrl : "";
            if (api != null) api.baseUrl = "http://127.0.0.1:1";
            menu.OpenStats();
            float waitOff = Time.realtimeSinceStartup;
            while (statsPopup != null && statsPopup.StatusMessage.Contains("Đang tải") && Time.realtimeSinceStartup - waitOff < 5f)
                yield return null;
            yield return WaitReal(0.2f);
            Debug.Log($"[AG23_STATS_OFFLINE] status=\"{statsPopup?.StatusMessage}\"");
            SaveCameraWithUI(Path.Combine(OutDir, "menu_stats_offline.jpg"), 1920, 1080, 82);
            statsPopup?.Close();
            if (api != null) api.baseUrl = origBaseUrl;
            yield return WaitReal(0.15f);

            // 5. Enter Gameplay stage 1-2 (no FirstLevelGuide!) while Muted=true
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = 1;
            GameSession.SelectedStageIndex = 2;
            GameSession.SelectedLevelIndex = 1;
            GameSession.HasExplicitSelection = true;
            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return WaitReal(4.2f);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var hud = UnityEngine.Object.FindAnyObjectByType<GameplayHUD>();
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            Debug.Log($"[AG23_GAMEPLAY_ENTER_MUTED] muted={GameAudioSettings.Muted} listenerVol={AudioListener.volume:F1} hudLabel=\"{hud?.muteButtonLabel?.text}\"");

            // Open Settings in Gameplay -> must pause Time.timeScale = 0
            hud.OpenSettings();
            yield return WaitReal(0.2f);
            float tsWhileOpen = Time.timeScale;
            SaveCameraWithUI(Path.Combine(OutDir, "gameplay_settings_16x9.jpg"), 1920, 1080, 82);
            SaveCameraWithUI(Path.Combine(OutDir, "gameplay_settings_2200x1000.jpg"), 2200, 1000, 82);

            // Unmute in Gameplay, close Settings -> must resume Time.timeScale = 1
            GameAudioSettings.SetMuted(false, save: true);
            var gpSettings = UnityEngine.Object.FindAnyObjectByType<AudioSettingsPopup>(FindObjectsInactive.Include);
            gpSettings?.Close();
            yield return WaitReal(0.2f);
            float tsAfterClose = Time.timeScale;

            // Shoot a zombie to prove gameplay continues cleanly after closing Settings
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var z = gm.waveSpawner.SpawnExtraZombie(basic, 2, new Vector3(1.2f, gm.laneLayout.GetLaneY(2), 0f));
            yield return WaitReal(0.25f);
            string sym = z?.CurrentSymbol?.id;
            int hpBefore = z != null ? z.CurrentHp : -1;
            if (!string.IsNullOrEmpty(sym)) gm.OnSymbolRecognized(sym);
            int pendingNow = z != null ? z.PendingIncomingDamage : -1;
            yield return WaitReal(0.6f);
            int hpAfter = z != null ? z.CurrentHp : -1;
            bool shotOk = z != null && (pendingNow > 0 || hpAfter < hpBefore);
            Debug.Log($"[AG23_GAMEPLAY_SETTINGS] tsWhileOpen={tsWhileOpen:F1} tsAfterClose={tsAfterClose:F1} isPlaying={gm.IsPlaying} hudLabelAfterUnmute=\"{hud?.muteButtonLabel?.text}\" listenerVol={AudioListener.volume:F1} sym={sym} hp={hpBefore}->{hpAfter} pending={pendingNow} shotAfterClose={shotOk}");

            // 6. Return to MainMenu and verify mute label is synced back to "ÂM THANH: BẬT"
            var opMenu = SceneManager.LoadSceneAsync("MainMenu");
            while (opMenu != null && !opMenu.isDone) yield return null;
            yield return WaitReal(0.4f);
            menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Debug.Log($"[AG23_RETURN_MENU] muted={GameAudioSettings.Muted} listenerVol={AudioListener.volume:F1} menuLabel=\"{menu?.muteLabel?.text}\"");

            // Clean defaults
            GameAudioSettings.SetMusicVolume(1f, save: true);
            GameAudioSettings.SetSfxVolume(1f, save: true);
            GameAudioSettings.SetMuted(false, save: true);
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
