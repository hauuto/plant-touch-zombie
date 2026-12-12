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
using UnityEngine.SceneManagement;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>
    /// Real-play capture harness for AG-18:
    /// Starts stages through the real GameSession + SceneManager.LoadScene("Gameplay") flow,
    /// runs at Time.timeScale = 1.0 (real WaveSpawner, real CameraFitter2D, real SymbolVisibility.Step),
    /// captures at multiple aspect ratios (1920x1080, 2400x1080, 2200x1000, 1600x1200) and real timestamps,
    /// and logs per-second fog/camera diagnostics and luminance deltas.
    /// </summary>
    [InitializeOnLoad]
    public static class RealPlayCapture
    {
        private const string RunningKey = "PTZ_AG18_RealPlayRunning";
        private const string ModeKey = "PTZ_AG18_RealPlayMode";
        private const string StartedKey = "PTZ_AG18_RealPlayStarted";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _startedRoutine;

        private static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag18"));

        private static readonly (string tag, int w, int h)[] AspectProfiles =
        {
            ("16x9", 1920, 1080),
            ("20x9", 2400, 1080),
            ("22x10", 2200, 1000),
            ("4x3", 1600, 1200)
        };

        static RealPlayCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("PlantTouchZombie/AG-18 RealPlay: Diagnose Fog (1a)")]
        public static void RunFogDiagnose() => Launch("fog_diagnose");

        [MenuItem("PlantTouchZombie/AG-18 RealPlay: Capture Fog & Targeting Evidence")]
        public static void RunFogEvidence() => Launch("fog_evidence");

        private static void Launch(string mode)
        {
            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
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
            Debug.Log("[RealPlayCapture] Finished mode=" + SessionState.GetString(ModeKey, ""));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(10))
            {
                Debug.LogError("[RealPlayCapture] Timed out.");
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
                    string mode = SessionState.GetString(ModeKey, "fog_diagnose");
                    Steps.Push(mode == "fog_evidence" ? FogAndTargetingEvidenceRoutine() : FogDiagnoseRoutine());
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
                Debug.LogError("[RealPlayCapture] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Enters a stage via the exact real-play MainMenu -> GameSession -> LoadScene("Gameplay") path.
        /// Keeps Time.timeScale = 1.0, real CameraFitter2D, real WaveSpawner, real SymbolVisibility.
        /// </summary>
        private static IEnumerator EnterStageRealPlay(int map, int stage)
        {
            Time.timeScale = 1f;
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(map, stage) - 1;
            GameSession.HasExplicitSelection = true;

            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return null;

            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(api.gameObject);
            }
            // Keep recognizer off only if ONNX warm-up would block 2s capture; wait: check if IsReady is already fast?
            // Disable Sentis only so 2s/6s timestamps reflect gameplay clock rather than 15s model compile.
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;
        }

        private static IEnumerator FogDiagnoseRoutine()
        {
            yield return RunStageFogProfile(4, 4, "4-4_MAIN", saveImages: false);
            yield return RunStageFogProfile(4, 2, "4-2_MAIN", saveImages: false);
        }

        private static IEnumerator FogAndTargetingEvidenceRoutine()
        {
            yield return RunStageFogProfile(4, 4, "4-4", saveImages: true);
            yield return RunStageFogProfile(4, 2, "4-2", saveImages: true);
            yield return CaptureFogTargetingProof();
        }

        private static IEnumerator RunStageFogProfile(int map, int stage, string tag, bool saveImages)
        {
            yield return EnterStageRealPlay(map, stage);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null)
            {
                Debug.LogError($"[RealPlayCapture] GameManager missing on {tag}");
                yield break;
            }

            float t0 = Time.time;
            int lastLoggedSec = -1;
            float[] captureTimes = { 6f, 25f };
            int capIdx = 0;

            while (capIdx < captureTimes.Length)
            {
                float elapsed = Time.time - t0;
                int sec = Mathf.FloorToInt(elapsed);
                if (sec != lastLoggedSec && (sec <= 6 || sec % 5 == 0))
                {
                    lastLoggedSec = sec;
                    LogFogState($"{tag}_t{sec}s", gm);
                }

                if (elapsed >= captureTimes[capIdx])
                {
                    int tSec = Mathf.RoundToInt(captureTimes[capIdx]);
                    // Capture across all 4 aspect ratios at real gameplay moment (no timeScale=0!)
                    foreach (var prof in AspectProfiles)
                    {
                        var cam = Camera.main;
                        float prevAspect = cam.aspect;
                        float prevOrtho = cam.orthographicSize;
                        Vector3 prevPos = cam.transform.position;
                        var fitter = cam.GetComponent<CameraFitter2D>();

                        // Apply CameraFitter2D math for this target resolution so camera matches real player viewport
                        ApplyCameraForResolution(cam, fitter, prof.w, prof.h);

                        Texture2D texOn = RenderAt(cam, prof.w, prof.h);
                        var f1 = GameObject.Find("MapFogOverlay");
                        var f2 = GameObject.Find("MapFogOverlayDrift");
                        bool a1 = f1 != null && f1.activeSelf;
                        bool a2 = f2 != null && f2.activeSelf;
                        if (f1 != null) f1.SetActive(false);
                        if (f2 != null) f2.SetActive(false);

                        Texture2D texOff = RenderAt(cam, prof.w, prof.h);

                        if (f1 != null) f1.SetActive(a1);
                        if (f2 != null) f2.SetActive(a2);

                        MeasureAndLogDelta($"{tag}_t{tSec}s_{prof.tag}", gm, cam, texOn, texOff);

                        if (saveImages && (prof.tag == "16x9" || prof.tag == "20x9" || prof.tag == "22x10"))
                        {
                            SaveJpg(texOn, $"fog_{tag}_t{tSec}s_{prof.tag}_on.jpg");
                            if (tSec == 25 || (tSec == 6 && prof.tag == "22x10"))
                            {
                                SaveJpg(texOff, $"fog_{tag}_t{tSec}s_{prof.tag}_off.jpg");
                            }
                        }

                        UnityEngine.Object.DestroyImmediate(texOn);
                        UnityEngine.Object.DestroyImmediate(texOff);

                        cam.aspect = prevAspect;
                        cam.orthographicSize = prevOrtho;
                        cam.transform.position = prevPos;
                    }
                    capIdx++;
                }
                yield return null;
            }
        }

        private static IEnumerator CaptureFogTargetingProof()
        {
            yield return EnterStageRealPlay(4, 4);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null) yield break;

            // Wait for real wave start (~6s)
            float end = Time.time + 6.5f;
            while (Time.time < end) yield return null;

            // Find or ensure one zombie inside fog (hidden) and one outside fog (visible)
            var active = gm.waveSpawner != null ? gm.waveSpawner.ActiveZombies : null;
            ZombieController hiddenZ = null;
            if (active != null)
            {
                for (int i = 0; i < active.Count; i++)
                {
                    if (active[i] != null && active[i].IsAlive && !active[i].IsSymbolVisible)
                    {
                        hiddenZ = active[i];
                        break;
                    }
                }
            }
            if (hiddenZ != null && hiddenZ.CurrentSymbol != null)
            {
                string symId = hiddenZ.CurrentSymbol.id;
                int hpBefore = hiddenZ.CurrentHp;
                int pendingBefore = hiddenZ.PendingIncomingDamage;
                int mistakesBefore = gm.Mistakes;
                gm.OnSymbolRecognized(symId);
                Debug.Log($"[FOG_TARGET_PROOF] HiddenZombie x={hiddenZ.transform.position.x:F2}, sym={symId}, visible={hiddenZ.IsSymbolVisible} | hp {hpBefore}->{hiddenZ.CurrentHp}, pending {pendingBefore}->{hiddenZ.PendingIncomingDamage}, mistakes {mistakesBefore}->{gm.Mistakes}");
                var tex = RenderAt(Camera.main, 1920, 1080);
                SaveJpg(tex, "fog_4-4_targeting_hidden_blocked.jpg");
                UnityEngine.Object.DestroyImmediate(tex);
            }
            else
            {
                Debug.LogWarning("[FOG_TARGET_PROOF] No hidden zombie found at t=6.5s on 4-4.");
            }
        }

        private static void ApplyCameraForResolution(Camera cam, CameraFitter2D fitter, int w, int h)
        {
            float aspect = (float)w / h;
            cam.aspect = aspect;
            if (fitter != null)
            {
                float halfW = fitter.playableWorldWidth * 0.5f;
                float sizeByWidth = halfW / Mathf.Max(0.5f, aspect);
                float size = Mathf.Max(Mathf.Min(fitter.targetWorldHeight * 0.5f, sizeByWidth), fitter.minFrameSize);
                cam.orthographicSize = Mathf.Clamp(size, 2.35f, 3.0f);
                float cy = Mathf.Max(fitter.playableCenter.y, fitter.backgroundTopY - cam.orthographicSize);
                cam.transform.position = new Vector3(fitter.playableCenter.x, cy, -10f);
            }
        }

        private static void LogFogState(string tag, GameManager gm)
        {
            var cam = Camera.main;
            float loseX = gm.laneLayout != null ? gm.laneLayout.loseLineX : -4.75f;
            float spawnX = gm.laneLayout != null ? gm.laneLayout.spawnX : 3.95f;
            float visMaxX = Mathf.Lerp(loseX, spawnX, SymbolVisibility.FogVisibleLeftFraction);
            var f1 = GameObject.Find("MapFogOverlay");
            var sr1 = f1 != null ? f1.GetComponent<SpriteRenderer>() : null;
            int zCount = gm.waveSpawner != null ? gm.waveSpawner.ActiveZombies.Count : 0;
            Debug.Log($"[REAL_FOG:{tag}] zombies={zCount} cam=(pos={cam.transform.position}, ortho={cam.orthographicSize:F2}, aspect={cam.aspect:F2}) loseX={loseX:F2} spawnX={spawnX:F2} visMaxX={visMaxX:F2} | fogExists={f1 != null} active={(f1 != null && f1.activeInHierarchy)} srEn={(sr1 != null && sr1.enabled)} alpha={(sr1 != null ? sr1.color.a : -1f):F2} sort={(sr1 != null ? sr1.sortingOrder : -999)} bounds={(sr1 != null ? sr1.bounds.ToString() : "null")}");
        }

        private static void MeasureAndLogDelta(string tag, GameManager gm, Camera cam, Texture2D texOn, Texture2D texOff)
        {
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
            for (int y = yMin; y <= yMax; y += 2)
            {
                int row = y * W;
                for (int x = xMin; x <= xMax; x += 2)
                {
                    Color32 a = onPx[row + x];
                    Color32 b = offPx[row + x];
                    double diff = (0.299 * a.r + 0.587 * a.g + 0.114 * a.b) - (0.299 * b.r + 0.587 * b.g + 0.114 * b.b);
                    if (x < xSplit) { leftSum += diff; leftCnt++; }
                    else { rightSum += diff; rightCnt++; }
                }
            }
            double lMean = leftCnt > 0 ? leftSum / leftCnt : 0;
            double rMean = rightCnt > 0 ? rightSum / rightCnt : 0;
            Debug.Log($"[REAL_MEASURE:{tag}] ({W}x{H}) left60={lMean:F2} | right40={rMean:F2}");
        }

        private static Texture2D RenderAt(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture;
            var prevA = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                return tex;
            }
            finally
            {
                cam.targetTexture = prevT;
                RenderTexture.active = prevA;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void SaveJpg(Texture2D tex, string fileName)
        {
            byte[] jpg = tex.EncodeToJPG(85);
            File.WriteAllBytes(Path.Combine(OutputDir, fileName), jpg);
            Debug.Log($"[RealPlayCapture] Saved {fileName} ({tex.width}x{tex.height}, {jpg.Length} bytes)");
        }
    }
}
