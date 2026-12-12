using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Editor;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace PlantTouchZombie.EditorTools
{
    [InitializeOnLoad]
    public static class Ag20DiagnosticsAndCapture
    {
        private const string RunningKey = "PTZ_AG20_Running";
        private const string PhaseKey = "PTZ_AG20_Phase";
        private const string StartedKey = "PTZ_AG20_Started";

        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        private static string Ag20Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag20"));

        static Ag20DiagnosticsAndCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void RunAllSelfTestsAndInspect()
        {
            Debug.Log($"[AG20] ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget} ActiveGroup={EditorUserBuildSettings.selectedBuildTargetGroup}");

            var runners = new (string name, Action action)[]
            {
                ("ArmorDropSelfTest", ArmorDropSelfTest.Run),
                ("AudioSelectionSelfTest", AudioSelectionSelfTest.Run),
                ("DeferredHitSelfTest", DeferredHitSelfTest.Run),
                ("FogTargetingSelfTest", FogTargetingSelfTest.Run),
                ("HeroFiringRulesSelfTest", HeroFiringRulesSelfTest.Run),
                ("LaneAlignmentSelfTest", LaneAlignmentSelfTest.Run),
                ("LobProjectileSelfTest", LobProjectileSelfTest.Run),
                ("Map4FogSelfTest", Map4FogSelfTest.Run),
                ("NoIOnLaneBoundSelfTest", NoIOnLaneBoundSelfTest.Run),
                ("P0FeedbackAndBudgetSelfTest", P0FeedbackAndBudgetSelfTest.Run),
                ("PartALaneSelfTest", PartALaneSelfTest.Run),
                ("PartAPlantPickerSelfTest", PartAPlantPickerSelfTest.Run),
                ("PartBZombiesSelfTest", PartBZombiesSelfTest.Run),
                ("PartCBossFogSelfTest", PartCBossFogSelfTest.Run),
                ("PlantPickerLayoutSelfTest", PlantPickerLayoutSelfTest.Run),
                ("PlantScaleAndTrajectorySelfTest", PlantScaleAndTrajectorySelfTest.Run),
                ("PlantStatsTextSelfTest", PlantStatsTextSelfTest.Run),
                ("RoofWallAndGridSelfTest", RoofWallAndGridSelfTest.Run),
                ("SymbolSlugMapperSelfTest", SymbolSlugMapperSelfTest.Run),
                ("WaveGateSelfTest", WaveGateSelfTest.Run),
            };

            int suitesRun = 0;
            int suiteErrors = 0;
            foreach (var (name, action) in runners)
            {
                suitesRun++;
                try
                {
                    Debug.Log($"[AG20_SUITE_START] {name}");
                    action();
                    Debug.Log($"[AG20_SUITE_END] {name} OK");
                }
                catch (Exception ex)
                {
                    suiteErrors++;
                    Debug.LogError($"[AG20_SUITE_FAIL] {name}: {ex}");
                }
            }

            Debug.Log("[AG20_AUDIT_START]");
            try
            {
                LevelTableGenerator.AuditGeneratedLevelsAndSymbolPools();
            }
            catch (Exception ex)
            {
                suiteErrors++;
                Debug.LogError($"[AG20_AUDIT_FAIL] {ex}");
            }

            InspectHeadTexturesAndPixelRectScan();
            Debug.Log($"[AG20_EDITMODE_DONE] suitesRun={suitesRun} suiteErrors={suiteErrors}");
            if (suiteErrors > 0 && Application.isBatchMode) EditorApplication.Exit(1);
        }

        public static void InspectHeadTexturesAndPixelRectScan()
        {
            Debug.Log("=== [AG20_TASK2D] HeadArt Importer Settings ===");
            string[] headPaths =
            {
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/olive.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/DuckyTube.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/skull.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/wide.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/neck.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/front.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/back.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/dent_front.png",
                "Assets/ZombieAnimation/Rigs/HeadArt/Classic/dent_back.png"
            };

            foreach (var path in headPaths)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp))
                {
                    Debug.Log($"[AG20_T2D] {path} -> NOT_FOUND");
                    continue;
                }
                imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                var def = imp.GetDefaultPlatformTextureSettings();
                var andr = imp.GetPlatformTextureSettings("Android");
                var std = imp.GetPlatformTextureSettings("Standalone");
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Debug.Log($"[AG20_T2D] {path} | source={sw}x{sh} | loaded={(tex != null ? $"{tex.width}x{tex.height}" : "null")} | defaultMax={def.maxTextureSize} | android(ovr={andr.overridden},max={andr.maxTextureSize},fmt={andr.format}) | standalone(ovr={std.overridden},max={std.maxTextureSize})");
            }

            Debug.Log("=== [AG20_TASK3] Pixel-Rect Texture Scan (Assets/ZombieAnimation & Assets/Resources) ===");
            var headArtTextures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] headArtGuids = AssetDatabase.FindAssets("t:ZombieHeadArt");
            foreach (string guid in headArtGuids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                var art = AssetDatabase.LoadAssetAtPath<ZombieHeadArt>(assetPath);
                if (art == null) continue;
                var fields = typeof(ZombieHeadArt).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var f in fields)
                {
                    if (f.FieldType != typeof(ZombieHeadArt.Layer)) continue;
                    var piece = (ZombieHeadArt.Layer)f.GetValue(art);
                    if (piece == null || piece.source == null) continue;
                    string texPath = AssetDatabase.GetAssetPath(piece.source);
                    if (string.IsNullOrEmpty(texPath)) continue;
                    string info = $"{assetPath}:{f.Name}(rect={piece.origin.x},{piece.origin.y},{piece.size.x}x{piece.size.y},maxXY={piece.origin.x + piece.size.x}x{piece.origin.y + piece.size.y})";
                    if (headArtTextures.TryGetValue(texPath, out var existing))
                        headArtTextures[texPath] = existing + "; " + info;
                    else
                        headArtTextures[texPath] = info;
                }
            }

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ZombieAnimation", "Assets/Resources" });
            int totalScanned = 0;
            int pixelRectCount = 0;
            int mismatchCount = 0;
            foreach (string guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                totalScanned++;
                bool isMultiple = imp.spriteImportMode == SpriteImportMode.Multiple;
                bool isHeadArt = headArtTextures.TryGetValue(path, out string headInfo);
                if (!isMultiple && !isHeadArt) continue;

                pixelRectCount++;
                imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                var def = imp.GetDefaultPlatformTextureSettings();
                var andr = imp.GetPlatformTextureSettings("Android");
                int effectiveDefault = Mathf.Min(Mathf.Max(sw, sh), def.maxTextureSize);
                int effectiveAndroid = andr.overridden ? Mathf.Min(Mathf.Max(sw, sh), andr.maxTextureSize) : effectiveDefault;
                bool smallerThanDefault = andr.overridden && andr.maxTextureSize < def.maxTextureSize;
                bool downscalesSource = effectiveAndroid < effectiveDefault;

                if (smallerThanDefault || downscalesSource)
                {
                    mismatchCount++;
                    Debug.Log($"[AG20_T3_CANDIDATE] {path} | mode={imp.spriteImportMode} | source={sw}x{sh} | defMax={def.maxTextureSize} (eff={effectiveDefault}) | andrMax={andr.maxTextureSize} (ovr={andr.overridden}, eff={effectiveAndroid}) | downscales={downscalesSource} | headArt={(isHeadArt ? headInfo : "none")}");
                }
                else
                {
                    Debug.Log($"[AG20_T3_OK] {path} | mode={imp.spriteImportMode} | source={sw}x{sh} | defMax={def.maxTextureSize} | andrMax={andr.maxTextureSize} (ovr={andr.overridden}) | headArt={(isHeadArt ? headInfo : "none")}");
                }
            }
            Debug.Log($"[AG20_T3_SUMMARY] totalScanned={totalScanned} pixelRectTextures={pixelRectCount} androidSmallerThanDefault={mismatchCount}");
        }

        public static void CaptureHeadsStandalone()
        {
            SwitchTargetIfNeeded(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, "StandaloneWindows64");
            LaunchPlayMode("standalone");
        }

        public static void CaptureHeadsAndroidAndWallClimb()
        {
            SwitchTargetIfNeeded(BuildTargetGroup.Android, BuildTarget.Android, "Android");
            LaunchPlayMode("android_and_wall");
        }

        private static void SwitchTargetIfNeeded(BuildTargetGroup group, BuildTarget target, string label)
        {
            var prev = EditorUserBuildSettings.activeBuildTarget;
            if (prev == target)
            {
                Debug.Log($"[AG20_SWITCH] Already on {label} ({target}), switchTime=0.0s");
                return;
            }
            var sw = Stopwatch.StartNew();
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            sw.Stop();
            Debug.Log($"[AG20_SWITCH] {prev} -> {target} ({label}) ok={ok} switchTime={sw.Elapsed.TotalSeconds:F2}s");
        }

        private static void LaunchPlayMode(string phase)
        {
            Directory.CreateDirectory(Ag20Dir);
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
            Debug.Log("[AG20_PLAYMODE_DONE] phase=" + SessionState.GetString(PhaseKey, ""));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(10))
            {
                Debug.LogError("[AG20] Timed out.");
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
                    string phase = SessionState.GetString(PhaseKey, "standalone");
                    Steps.Push(phase == "standalone" ? StandaloneRoutine() : AndroidAndWallRoutine());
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
                Debug.LogError("[AG20] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator StandaloneRoutine()
        {
            Debug.Log($"[AG20_CAPTURE] Starting Standalone capture. ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget}");
            yield return CaptureHeadsForPlatform("standalone");
        }

        private static IEnumerator AndroidAndWallRoutine()
        {
            Debug.Log($"[AG20_CAPTURE] Starting Android + WallClimb capture. ActiveBuildTarget={EditorUserBuildSettings.activeBuildTarget}");
            yield return CaptureHeadsForPlatform("android");
            yield return CapturePoolWallClimb3_2();
        }

        private static IEnumerator EnterStage(int map, int stage, float extraWait = 3.5f)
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
                UnityEngine.Object.Destroy(api.gameObject);
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;

            float end = Time.time + extraWait;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator CaptureHeadsForPlatform(string tag)
        {
            yield return EnterStage(1, 1, 4.2f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null || gm.waveSpawner == null)
            {
                Debug.LogError("[AG20] GameManager/WaveSpawner missing.");
                yield break;
            }
            gm.waveSpawner.StopSpawning();
            gm.waveSpawner.ClearAllZombies();

            // 1. Focused 6-zombie lineup: Basic, Conehead, Buckethead, DuckyTube + Controls (Pogo, Football)
            string[] focusNames = { "Basic", "Conehead", "Buckethead", "DuckyTube", "Pogo", "Football" };
            var spawnedFocus = new List<ZombieController>();
            for (int i = 0; i < focusNames.Length; i++)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{focusNames[i]}.asset");
                if (zd == null) { Debug.LogWarning($"[AG20] Missing ZombieData {focusNames[i]}"); continue; }
                float x = -3.0f + i * 1.25f;
                int lane = 2;
                var z = gm.waveSpawner.SpawnExtraZombie(zd, lane, new Vector3(x, gm.laneLayout.GetLaneY(lane), 0f));
                if (z != null) spawnedFocus.Add(z);
            }
            yield return Wait(0.3f);

            foreach (var z in spawnedFocus)
            {
                LogZombieFaceSpriteInfo(tag, z);
            }
            SaveCamera(Path.Combine(Ag20Dir, $"heads_{tag}_6types.jpg"), 1920, 1080, 85);

            // 2. Full 18-zombie lineup
            gm.waveSpawner.ClearAllZombies();
            string[] all18Names =
            {
                "Basic", "Conehead", "Buckethead", "Pogo", "Football", "Imp", "Gargantuar",
                "Newspaper", "DuckyTube", "Snorkel", "Balloon", "ScreenDoor", "Bungee", "BombCart",
                "BossShroomGargantuar", "BossShark", "BossFogGargantuar", "BossZomboss"
            };
            for (int i = 0; i < all18Names.Length; i++)
            {
                var zd = AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{all18Names[i]}.asset");
                if (zd == null) continue;
                int row = i < 9 ? 0 : 1;
                int col = i % 9;
                float x = -3.8f + col * 0.92f;
                float y = row == 0 ? 0.45f : -2.15f;
                gm.waveSpawner.SpawnExtraZombie(zd, row == 0 ? 1 : 4, new Vector3(x, y, 0f));
            }
            yield return Wait(0.3f);
            SaveCamera(Path.Combine(Ag20Dir, $"heads_{tag}_lineup18.jpg"), 1920, 1080, 85);
        }

        private static void LogZombieFaceSpriteInfo(string tag, ZombieController z)
        {
            var renderers = z.GetComponentsInChildren<SpriteRenderer>(true);
            var faceInfo = new List<string>();
            foreach (var sr in renderers)
            {
                if (sr == null || sr.sprite == null) continue;
                string n = sr.gameObject.name;
                if (n.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Skull", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var sp = sr.sprite;
                    var tex = sp.texture;
                    faceInfo.Add($"{n}(sp={sp.name},tex={(tex != null ? $"{tex.name}:{tex.width}x{tex.height}" : "null")},rect={sp.rect.x:F0},{sp.rect.y:F0},{sp.rect.width:F0}x{sp.rect.height:F0})");
                }
            }
            Debug.Log($"[AG20_FACE_{tag.ToUpperInvariant()}] {z.Data.name} | {string.Join(" | ", faceInfo)}");
        }

        private static IEnumerator CapturePoolWallClimb3_2()
        {
            Debug.Log("=== [AG20_TASK4] Real-Play Map 3-2 Pool Wall Climb ===");
            // Enter 3-2 with short wait so we catch the natural wave spawn from the right edge!
            yield return EnterStage(3, 2, 0.5f);
            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm == null || gm.waveSpawner == null)
            {
                Debug.LogError("[AG20_T4] GameManager/WaveSpawner missing.");
                yield break;
            }

            // Wait for the first natural wave zombie to spawn (up to 15s)
            ZombieController tracked = null;
            float waitStart = Time.time;
            while (Time.time - waitStart < 15f)
            {
                var all = UnityEngine.Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None);
                foreach (var z in all)
                {
                    if (z != null && z.IsAlive)
                    {
                        tracked = z;
                        break;
                    }
                }
                if (tracked != null) break;
                yield return null;
            }

            if (tracked == null)
            {
                Debug.LogWarning("[AG20_T4] No natural wave zombie spawned within 15s on 3-2.");
                yield break;
            }

            float laneY = gm.laneLayout.GetLaneY(tracked.LaneIndex);
            Debug.Log($"[AG20_T4_SPAWN] naturalZombie={tracked.Data.name} lane={tracked.LaneIndex} laneY={laneY:F3} spawnX={gm.laneLayout.spawnX:F3} pos=({tracked.transform.position.x:F3},{tracked.transform.position.y:F3}) isClimbing={tracked.IsClimbingWall}");

            float t0 = Time.time;
            float nextLog = 0f;
            float[] frameTimes = { 0.0f, 0.2f, 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.5f };
            int nextFrameIdx = 0;

            while (tracked != null && (Time.time - t0) <= 1.85f)
            {
                float elapsed = Time.time - t0;
                if (elapsed >= nextLog - 0.005f)
                {
                    var p = tracked.transform.position;
                    float tiltZ = tracked.transform.eulerAngles.z;
                    if (tiltZ > 180f) tiltZ -= 360f;
                    string state = tracked.IsClimbingWall ? "climb" : (tracked.IsInPool ? "swim" : "walk");
                    Debug.Log($"[AG20_T4_TELEM] t={elapsed:F2}s | name={tracked.Data.name} | lane={tracked.LaneIndex} | x={p.x:F3} | y={p.y:F3} | laneY={laneY:F3} | dy={p.y - laneY:+0.000;-0.000;0.000} | tiltZ={tiltZ:F1} | state={state}");
                    nextLog += 0.1f;
                }
                if (nextFrameIdx < frameTimes.Length && elapsed >= frameTimes[nextFrameIdx] - 0.005f)
                {
                    SaveCamera(Path.Combine(Ag20Dir, $"wall_f{nextFrameIdx + 1}.jpg"), 1280, 720, 82);
                    Debug.Log($"[AG20_T4_FRAME] Saved wall_f{nextFrameIdx + 1}.jpg at t={elapsed:F2}s");
                    nextFrameIdx++;
                }
                yield return null;
            }
        }

        private static void SaveCamera(string path, int width, int height, int quality)
        {
            var cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) { Debug.LogError("[AG20] No camera to capture " + path); return; }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);

            File.WriteAllBytes(path, tex.EncodeToJPG(quality));
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
