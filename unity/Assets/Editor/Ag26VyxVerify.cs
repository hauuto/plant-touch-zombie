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
    public static class Ag26VyxVerify
    {
        private const string RunningKey = "PTZ_AG26_Running";
        private const string StartedKey = "PTZ_AG26_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;
        private static int _consoleErrors;
        private static int _consoleExceptions;
        private static readonly List<string> _errorSamples = new List<string>();

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag26"));

        static Ag26VyxVerify()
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

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert)
            {
                _consoleErrors++;
                if (_errorSamples.Count < 10) _errorSamples.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Exception)
            {
                _consoleExceptions++;
                if (_errorSamples.Count < 10) _errorSamples.Add($"[Exception] {condition}");
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            Application.logMessageReceived -= OnLog;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log($"[AG26_DONE] consoleErrors={_consoleErrors} consoleExceptions={_consoleExceptions}");
            foreach (var s in _errorSamples) Debug.Log("[AG26_ERR_SAMPLE] " + s);
            if (Application.isBatchMode)
                EditorApplication.Exit(_consoleErrors == 0 && _consoleExceptions == 0 ? 0 : 1);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[AG26] Timed out.");
                Application.logMessageReceived -= OnLog;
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
                    _errorSamples.Clear();
                    Application.logMessageReceived += OnLog;
                    Steps.Clear();
                    Steps.Push(RunAll());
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
                Debug.LogError("[AG26] Exception: " + ex);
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

        private static IEnumerator LoadStage(int map, int stage, int levelIdx, PlantType[] overridePlants = null)
        {
            GameSession.ClearSelectedHeroPlants();
            if (overridePlants != null && overridePlants.Length > 0)
                GameSession.SetSelectedHeroPlants(overridePlants);
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = levelIdx;
            GameSession.HasExplicitSelection = true;
            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return WaitReal(0.4f);
        }

        private static IEnumerator CloseGuideIfOpen()
        {
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            if (guide != null && guide.isActiveAndEnabled)
            {
                var next = guide.transform.Find("Next")?.GetComponent<UnityEngine.UI.Button>();
                for (int i = 0; i < 6 && guide != null && guide.isActiveAndEnabled && next != null; i++)
                {
                    next.onClick.Invoke();
                    yield return WaitReal(0.08f);
                }
            }
        }

        private static IEnumerator WaitForPlaying(GameManager gm, float timeout = 6f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (gm != null && !gm.IsPlaying && Time.realtimeSinceStartup - t0 < timeout)
                yield return null;
            // Wait for Ready/Set/Plant intro so WaveSpawner.StartWaves initializes _laneLayout
            yield return WaitReal(3.8f);
        }

        private static IEnumerator RunAll()
        {
            // 1. Stage 3-1 Melon-pult FirstLevelGuide
            yield return VerifyMelonPultGuide31();

            // 2. Pool death in Stage 3-2
            yield return VerifyPoolDeath32();

            // 3. SnowPea Frost (on, death while frosted, thaw)
            yield return VerifySnowPeaFrost();

            // 4. FirePeashooter Fire Splash
            yield return VerifyFireSplash();

            // 5. Football Head Alignment (normal + falling head)
            yield return VerifyFootballHead();
        }

        private static IEnumerator VerifyMelonPultGuide31()
        {
            yield return LoadStage(3, 1, 12);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            bool opened = guide != null && guide.isActiveAndEnabled;
            Debug.Log($"[AG26_GUIDE_31] opened={opened}");

            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);
            SaveCameraWithUI(Path.Combine(OutDir, "guide_3_1_16x9.jpg"), 1920, 1080, 82);
            if (fitter != null) fitter.ApplyFitForAspect(22f / 9f);
            SaveCameraWithUI(Path.Combine(OutDir, "guide_3_1_22x9.jpg"), 2640, 1080, 82);
            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);

            yield return CloseGuideIfOpen();
            bool closedAfter = guide == null || !guide.isActiveAndEnabled;
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            yield return WaitForPlaying(gm, 6f);

            bool playingAfter = gm != null && gm.IsPlaying;
            bool shotWorked = false;
            if (playingAfter)
            {
                gm.waveSpawner.StopSpawning();
                gm.waveSpawner.ClearAllZombies();
                var ducky = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
                var z = gm.waveSpawner.SpawnExtraZombie(ducky, 2, new Vector3(2.8f, gm.laneLayout.GetLaneY(2), 0f));
                yield return WaitReal(0.25f);
                if (z != null)
                {
                    int hpBefore = z.CurrentHp;
                    gm.OnSymbolRecognized(z.CurrentSymbol?.id, 1);
                    yield return WaitReal(1.6f);
                    shotWorked = z == null || !z.IsAlive || z.CurrentHp < hpBefore;
                }
            }
            Debug.Log($"[AG26_GUIDE_31_RESULT] opened={opened} closedAfter={closedAfter} playingAfter={playingAfter} shotWorked={shotWorked}");
            if (!opened || !closedAfter || !playingAfter || !shotWorked)
                Debug.LogError("[AG26_FAIL] MelonPult 3-1 guide check failed.");
        }

        private static IEnumerator VerifyPoolDeath32()
        {
            yield return LoadStage(3, 2, 13);
            yield return CloseGuideIfOpen();
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            yield return WaitForPlaying(gm, 6f);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);

            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var ducky = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/DuckyTube.asset");
            var z = gm.waveSpawner.SpawnExtraZombie(ducky, 2, new Vector3(1.8f, gm.laneLayout.GetLaneY(2), 0f));
            yield return WaitReal(0.25f);

            // Shoot until dead, polling per-frame to catch the splash/sink moment
            float t0 = Time.realtimeSinceStartup;
            float nextShot = 0f;
            while (z != null && z.IsAlive && Time.realtimeSinceStartup - t0 < 8f)
            {
                if (Time.realtimeSinceStartup >= nextShot && !string.IsNullOrEmpty(z.CurrentSymbol?.id))
                {
                    gm.OnSymbolRecognized(z.CurrentSymbol.id, 1);
                    nextShot = Time.realtimeSinceStartup + 0.55f;
                }
                yield return null;
            }
            bool diedInPool = z == null || !z.IsAlive;
            // Capture mid-sink/splash right after lethal impact
            yield return WaitReal(0.22f);
            SaveCameraWithUI(Path.Combine(OutDir, "pool_death_3_2.jpg"), 1920, 1080, 82);
            // Wait for sink cleanup
            yield return WaitReal(2.8f);
            bool cleanedUp = z == null || !z.gameObject.activeInHierarchy;
            Debug.Log($"[AG26_POOL_DEATH] diedInPool={diedInPool} cleanedUp={cleanedUp}");
            if (!diedInPool || !cleanedUp)
                Debug.LogError("[AG26_FAIL] Pool death check failed.");
        }

        private static IEnumerator VerifySnowPeaFrost()
        {
            yield return LoadStage(1, 6, 5, new[] { PlantType.SnowPea });
            yield return CloseGuideIfOpen();
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            yield return WaitForPlaying(gm, 6f);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);

            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var bucket = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Buckethead.asset");
            var basic = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");
            var zBucket = gm.waveSpawner.SpawnExtraZombie(bucket, 2, new Vector3(2.2f, gm.laneLayout.GetLaneY(2), 0f));
            var zBasic = gm.waveSpawner.SpawnExtraZombie(basic, 3, new Vector3(2.8f, gm.laneLayout.GetLaneY(3), 0f));
            yield return WaitReal(0.2f);

            // SnowPea slows the nearest other living zombie ON KILL: kill zBasic so zBucket gets frosted!
            float tKill = Time.realtimeSinceStartup;
            while (zBasic != null && zBasic.IsAlive && Time.realtimeSinceStartup - tKill < 6f)
            {
                if (!string.IsNullOrEmpty(zBasic.CurrentSymbol?.id))
                    gm.OnSymbolRecognized(zBasic.CurrentSymbol.id, 1);
                yield return WaitReal(0.55f);
            }
            bool basicDiedCleanly = zBasic == null || !zBasic.IsAlive;

            Transform bucketFrost = null;
            float tFrost = Time.realtimeSinceStartup;
            while (zBucket != null && Time.realtimeSinceStartup - tFrost < 2.5f)
            {
                bucketFrost = zBucket.transform.Find("Frost");
                if (bucketFrost != null && bucketFrost.gameObject.activeSelf) break;
                yield return null;
            }
            yield return WaitReal(0.25f);
            bool frostActive = bucketFrost != null && bucketFrost.gameObject.activeSelf;
            SaveCameraWithUI(Path.Combine(OutDir, "frost_active.jpg"), 1920, 1080, 82);

            // Wait for Buckethead frost to thaw completely
            float tThaw = Time.realtimeSinceStartup;
            while (bucketFrost != null && bucketFrost.gameObject.activeSelf && Time.realtimeSinceStartup - tThaw < 7f)
                yield return WaitReal(0.25f);
            bool thawed = bucketFrost == null || !bucketFrost.gameObject.activeSelf;
            SaveCameraWithUI(Path.Combine(OutDir, "frost_thawed.jpg"), 1920, 1080, 82);

            Debug.Log($"[AG26_FROST] frostActive={frostActive} basicDiedCleanly={basicDiedCleanly} thawed={thawed}");
            if (!frostActive || !basicDiedCleanly || !thawed)
                Debug.LogError("[AG26_FAIL] SnowPea frost check failed.");
        }

        private static IEnumerator VerifyFireSplash()
        {
            yield return LoadStage(5, 5, 28, new[] { PlantType.FirePeashooter });
            yield return CloseGuideIfOpen();
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            yield return WaitForPlaying(gm, 6f);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);

            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var cone = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset");
            var z1 = gm.waveSpawner.SpawnExtraZombie(cone, 2, new Vector3(2.0f, gm.laneLayout.GetLaneY(2), 0f));
            var z2 = gm.waveSpawner.SpawnExtraZombie(cone, 2, new Vector3(2.55f, gm.laneLayout.GetLaneY(2), 0f));
            var z3 = gm.waveSpawner.SpawnExtraZombie(cone, 2, new Vector3(3.05f, gm.laneLayout.GetLaneY(2), 0f));
            yield return WaitReal(0.2f);
            int hp1Before = z1.CurrentHp, hp2Before = z2.CurrentHp, hp3Before = z3.CurrentHp;

            gm.OnSymbolRecognized(z1.CurrentSymbol?.id, 1);
            // Poll for impact so we capture the fire blast mid-explosion!
            float t0 = Time.realtimeSinceStartup;
            while (z1 != null && z1.CurrentHp == hp1Before && Time.realtimeSinceStartup - t0 < 3f)
                yield return null;
            yield return WaitReal(0.06f);
            SaveCameraWithUI(Path.Combine(OutDir, "fire_splash.jpg"), 1920, 1080, 82);
            yield return WaitReal(0.35f);

            bool primaryHit = z1 == null || z1.CurrentHp < hp1Before;
            bool splashHit = (z2 == null || z2.CurrentHp < hp2Before) || (z3 == null || z3.CurrentHp < hp3Before);
            Debug.Log($"[AG26_FIRE_SPLASH] primaryHit={primaryHit} splashHit={splashHit} hp1={hp1Before}->{z1?.CurrentHp} hp2={hp2Before}->{z2?.CurrentHp} hp3={hp3Before}->{z3?.CurrentHp}");
            if (!primaryHit || !splashHit)
                Debug.LogError("[AG26_FAIL] FirePeashooter splash check failed.");
        }

        private static IEnumerator VerifyFootballHead()
        {
            yield return LoadStage(1, 6, 5, new[] { PlantType.Peashooter });
            yield return CloseGuideIfOpen();
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            yield return WaitForPlaying(gm, 6f);
            var fitter = UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>();
            if (fitter != null) fitter.ApplyFitForAspect(16f / 9f);

            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();
            var football = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Football.asset");
            var z1 = gm.waveSpawner.SpawnExtraZombie(football, 2, new Vector3(1.6f, gm.laneLayout.GetLaneY(2), 0f));
            var z2 = gm.waveSpawner.SpawnExtraZombie(football, 3, new Vector3(3.0f, gm.laneLayout.GetLaneY(3), 0f));
            yield return WaitReal(0.35f);
            SaveCameraWithUI(Path.Combine(OutDir, "football_head_normal.jpg"), 1920, 1080, 82);

            int hpBefore = z1.CurrentHp;
            gm.OnSymbolRecognized(z1.CurrentSymbol?.id, 1);
            float t0 = Time.realtimeSinceStartup;
            while (z1 != null && z1.CurrentHp == hpBefore && Time.realtimeSinceStartup - t0 < 3f)
                yield return null;
            yield return WaitReal(0.14f);
            SaveCameraWithUI(Path.Combine(OutDir, "football_head_hit.jpg"), 1920, 1080, 82);
            Debug.Log($"[AG26_FOOTBALL] hit={z1 != null && z1.CurrentHp < hpBefore} hp={hpBefore}->{z1?.CurrentHp}");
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
