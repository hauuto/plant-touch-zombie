using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>Runs deterministic combat checks in the real Gameplay scene, with no backend writes.</summary>
    [InitializeOnLoad]
    public static class ZombieFaceGameplayCheck
    {
        private const string Running = "PTZ.FaceGameplayCheck";
        private const string Started = Running + ".Started";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Types = { "Imp", "Basic", "Conehead", "Pogo", "Buckethead", "Football", "Gargantuar" };
        private static readonly MethodInfo Spawn = typeof(WaveSpawner).GetMethod("SpawnZombie", Private);
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int lastFrame = -1;
        private static GameManager game;
        private static Report report;
        private static readonly Dictionary<string, Texture2D> MarginTextures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, List<Vector2>> InkPixels = new Dictionary<string, List<Vector2>>();

        [Serializable]
        private sealed class Report
        {
            public string unityVersion;
            public string graphicsDevice;
            public bool passed;
            public List<string> checks = new List<string>();
            public List<string> captures = new List<string>();
            public string error = "";
            public bool aiInferenceTested;
            public bool androidTested;
            public List<Readability> readability = new List<Readability>();
            public int faceMarginCases;
        }

        [Serializable] private sealed class Readability
        {
            public string type;
            public int lane;
            public float bodyWorldHeight, faceCanvasAt360px;
        }

        private static string Output
        {
            get
            {
                string configured = Environment.GetEnvironmentVariable("PTZ_CHECK_OUTPUT");
                return string.IsNullOrEmpty(configured)
                    ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/pvz-gameplay")) : configured;
            }
        }

        static ZombieFaceGameplayCheck()
        {
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("PlantTouchZombie/Check Face Zombies in Gameplay")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "gameplay-check.json"), "{\"passed\":false}");
            EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");
            // Disable recognition only in this unsaved check scene. Cast IDs are supplied below.
            foreach (var recognizer in UnityEngine.Object.FindObjectsByType<SentisSymbolRecognizer>(FindObjectsSortMode.None)) recognizer.enabled = false;
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<TouchDrawCanvas>(FindObjectsSortMode.None)) canvas.recognizerMode = RecognizerMode.SimpleFallback;
            // No cloud requests or PlayerPrefs progress changes during victory checks.
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(api.gameObject);
            var manager = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            for (int i = 0; i < manager.levels.Count; i++)
            {
                manager.levels[i] = UnityEngine.Object.Instantiate(manager.levels[i]);
                manager.levels[i].waves[0].delayBeforeWave = 0f;
            }
            var fitter = Camera.main.GetComponent<CameraFitter2D>();
            fitter.introHoldSeconds = fitter.introPanSeconds = 0f;
            SessionState.SetBool(Running, true);
            SessionState.SetString(Started, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(Running, false);
                bool passed = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Output, "gameplay-check.json"))).passed;
                Debug.Log("Face gameplay check " + (passed ? "PASSED" : "FAILED") + ": " + Output);
                if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            }
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (report != null && (type == LogType.Error || type == LogType.Assert || type == LogType.Exception))
                report.error += message + "\n" + stack + "\n";
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Running, false)) return;
            if (DateTime.TryParse(SessionState.GetString(Started, ""), out DateTime started) && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(3))
            {
                if (report == null) report = new Report();
                report.error += "Timed out waiting for gameplay verification.";
                Finish();
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (report == null)
                {
                    report = new Report { unityVersion = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType };
                    Steps.Clear();
                    Steps.Push(CheckGameplay());
                }
                while (Steps.Count > 0)
                {
                    var current = Steps.Peek();
                    if (!current.MoveNext()) { Steps.Pop(); continue; }
                    if (current.Current is IEnumerator nested) { Steps.Push(nested); continue; }
                    return;
                }
                Finish();
            }
            catch (Exception exception)
            {
                report.error += exception + "\n";
                Finish();
            }
        }

        private static IEnumerator CheckGameplay()
        {
            yield return Wait(0.1f);
            game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            Require(game != null, "Missing real Gameplay GameManager.");
            yield return WaitForSpawn();
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            yield return null;
            Camera.main.GetComponent<CameraFitter2D>().ApplyFit();
            yield return Wait(1.2f); // Let the Ready/Set/Plant banner finish before visual captures.
            yield return CheckReadability();

            // Matching before/after fixtures rendered in the real lawn with its HUD.
            CreateLineup(false);
            yield return Wait(0.25f);
            Capture("before-legacy-1920x1080.png", 1920, 1080);
            game.waveSpawner.ClearAllZombies();
            yield return null;
            CreateLineup(true);
            yield return Wait(0.25f);
            Capture("after-faces-1920x1080.png", 1920, 1080);
            Capture("after-faces-2400x1080.png", 2400, 1080);
            report.checks.Add("All seven visual prefabs spawn through WaveSpawner; lane SortingGroups match the lawn.");

            // Test all canonical symbols through the actual controller, including the second boss face.
            foreach (var zombie in game.waveSpawner.ActiveZombies)
            {
                var face = zombie.GetComponent<ZombieFaceView>();
                Require(zombie.GetSymbolChainIds().Length == Mathf.Min(zombie.Data.symbolChainLength, zombie.CurrentHp), "The hidden gameplay chain changed for " + zombie.Data.zombieType);
                RequireFaceOnly(zombie);
                foreach (var symbol in game.symbolDatabase.symbols)
                {
                    zombie.SetSymbol(symbol);
                    RequireFaceOnly(zombie);
                    Require(face.CurrentId == symbol.id, "Face ID does not match gameplay ID.");
                    foreach (var slot in face.FaceSymbols.faces)
                        Require(slot.renderer.enabled && slot.renderer.sprite == face.FaceSymbols.library.Find(face.FaceSymbols.CurrentSymbol).sprite, "Incorrect face sprite.");
                    CheckFaceMargins(zombie);
                }
            }
            report.checks.Add("105 controller-to-face assignments / 120 face slots; no overhead symbol badges on any face prefab; internal chain lengths unchanged.");

            game.waveSpawner.ClearAllZombies();
            yield return null;
            var basic = SpawnOne("Basic", 2, 1.2f);
            basic.SetSymbol(game.symbolDatabase.GetById("dash"));
            int hp = basic.CurrentHp;
            game.OnSymbolRecognized("hexagon");
            Require(game.Mistakes == 1 && basic.CurrentHp == hp && game.IsStunned, "Wrong cast did not preserve HP and apply stun.");
            yield return Wait(0.75f);
            typeof(GameManager).GetField("_levelSymbolPool", Private).SetValue(game, new List<SymbolEntry> { game.symbolDatabase.GetById("circle") });
            game.OnSymbolRecognized("dash");
            yield return Wait(0.75f);
            Require(basic.IsAlive && basic.CurrentHp == hp - 1 && basic.CurrentSymbol.id == "circle", "Correct cast/projectile did not advance the Basic symbol.");
            Require(basic.GetComponent<ZombieFaceView>().CurrentId == "circle", "Face did not update after impact.");
            RequireFaceOnly(basic);
            Capture("basic-after-correct-cast.png", 1920, 1080);
            game.OnSymbolRecognized("circle");
            yield return Wait(0.75f);
            Require(!basic.IsAlive && game.Score > 0 && !game.waveSpawner.ActiveZombies.Contains(basic), "Killing cast did not remove and score Basic.");
            foreach (var slot in basic.GetComponent<ZombieFaceView>().FaceSymbols.faces) Require(!slot.renderer.enabled, "Dead zombie still shows a face symbol.");
            report.checks.Add("Basic: wrong cast -> stun/no damage; two correct casts -> real projectiles, symbol change, death, score and hidden symbols.");
            yield return Wait(1f);

            // Spawn and start each actual level. Retain its normal HP/speed/plant/symbol restrictions.
            for (int i = 0; i < game.levels.Count; i++)
            {
                StartLevel(i);
                yield return WaitForSpawn();
                foreach (var zombie in game.waveSpawner.ActiveZombies)
                    Require(zombie.GetComponent<ZombieFaceView>() != null && zombie.CurrentHp == zombie.Data.maxHp && zombie.CurrentSymbol.introducedAtLevel <= i + 1, "Invalid spawn on level " + (i + 1));
                game.waveSpawner.StopSpawning();
            }
            report.checks.Add("Six real levels start and spawn face zombies with their own stats and allowed symbol pools.");
            game.waveSpawner.ClearAllZombies();
            yield return null;
            var boss = SpawnOne("Gargantuar", 2, 2f);
            boss.SetSymbol(game.symbolDatabase.GetById("heart"));
            Capture("boss-before-throw.png", 1920, 1080);
            int activeBefore = game.waveSpawner.ActiveZombies.Count;
            Func<ZombieController, SymbolEntry> provider = AlternatingProvider();
            boss.TakeDamage(9, provider);
            Require(game.waveSpawner.ActiveZombies.Count == activeBefore + boss.Data.throwImpCount, "Boss did not spawn the configured number of Imps.");
            var bossFace = boss.GetComponent<ZombieFaceView>();
            Require(bossFace.PassengerHidden && !bossFace.FaceSymbols.faces[1].renderer.enabled && boss.IsWindingUp, "Passenger/phase state did not update.");
            RequireFaceOnly(boss);
            var block = new MaterialPropertyBlock();
            bossFace.Body.GetPropertyBlock(block);
            Require(block.GetFloat("_HidePassenger") > 0.5f, "Passenger body cutout was not applied.");
            yield return Wait(0.08f);
            Capture("boss-after-throw.png", 1920, 1080);
            float beforeParryX = boss.transform.position.x;
            for (int hit = 0; hit < 3; hit++)
            {
                boss.TakeDamage(1, provider);
                RequireFaceOnly(boss);
                Require(bossFace.CurrentId == boss.CurrentSymbol.id, "Boss face did not follow the parry sequence.");
            }
            Require(boss.IsAlive && !boss.IsWindingUp && boss.transform.position.x > beforeParryX, "Three-symbol parry did not stun/push back the boss.");
            foreach (var zombie in game.waveSpawner.ActiveZombies) zombie.enabled = false;
            report.checks.Add("Boss throw: three gameplay Imps; passenger ink and baked body hidden; three-symbol parry succeeds.");

            StartLevel(0);
            yield return WaitForSpawn();
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            yield return null;
            var timeoutBoss = SpawnOne("Gargantuar", game.laneLayout.plantLaneIndex, game.laneLayout.plantX + 1f);
            timeoutBoss.TakeDamage(5, AlternatingProvider());
            Require(timeoutBoss.IsWindingUp, "Boss failed to start its smash phase.");
            yield return Wait(timeoutBoss.Data.smashWindupSeconds + 0.2f);
            Require(!game.IsPlaying, "Missing parry did not smash the hero and end the level.");
            report.checks.Add("Missing the boss parry deadline still destroys the hero and triggers Game Over.");

            StartLevel(0);
            yield return WaitForSpawn();
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            yield return null;
            var loser = SpawnOne("Basic", 0, game.laneLayout.loseLineX + 0.01f);
            yield return Wait(0.2f);
            Require(!loser.IsAlive && !game.IsPlaying, "Crossing the lose line did not end the game.");
            report.checks.Add("Lose-line event remains connected through the new prefab.");

            StartLevel(0);
            yield return WaitForSpawn();
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            yield return null;
            var victoryLevel = UnityEngine.Object.Instantiate(game.levels[0]);
            victoryLevel.waves = new List<WaveDefinition> { new WaveDefinition { delayBeforeWave = 0f, entries = new List<WaveSpawnEntry> { new WaveSpawnEntry { zombie = Load("Basic"), count = 1, interval = 0f } } } };
            game.waveSpawner.StartLevel(victoryLevel, game.laneLayout, Load("Imp"), AlternatingProvider());
            var last = game.waveSpawner.ActiveZombies[0];
            last.TakeDamage(last.CurrentHp, AlternatingProvider());
            Require(!game.IsPlaying && game.waveSpawner.AllWavesFinished && game.Score > 0, "Last zombie death did not trigger victory.");
            report.checks.Add("Last zombie death still triggers victory; backend and progress writes were disabled for this check.");
        }

        private static ZombieData Load(string type) => AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/" + type + ".asset");
        private static ZombieController SpawnOne(string type, int lane, float x)
        {
            return (ZombieController)Spawn.Invoke(game.waveSpawner, new object[] { Load(type), lane, new Vector3(x, game.laneLayout.GetLaneY(lane), 0f) });
        }

        private static void RequireFaceOnly(ZombieController zombie)
        {
            for (int i = 0; i < 3; i++)
                Require(!zombie.transform.Find("SymbolChain/Badge" + i).gameObject.activeSelf,
                    "Overhead symbol badge remains visible for " + zombie.Data.zombieType);
        }

        private static Texture2D MarginTexture(Sprite sprite)
        {
            string path = AssetDatabase.GetAssetPath(sprite.texture);
            if (!MarginTextures.TryGetValue(path, out var texture))
            {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.LoadImage(File.ReadAllBytes(path));
                MarginTextures.Add(path, texture);
            }
            return texture;
        }

        private static Vector2 FaceUV(Vector2 uv, Vector4 face, float growth)
        {
            if (face.z <= 0f || face.w <= 0f) return uv;
            var center = new Vector2(face.x, face.y);
            var delta = uv - center;
            float distance = new Vector2(delta.x / face.z, delta.y / face.w).magnitude;
            float falloff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.8f, 3f, distance));
            return center + delta * Mathf.Lerp(1f / growth, 1f, falloff);
        }

        private static void CheckFaceMargins(ZombieController zombie)
        {
            var view = zombie.GetComponent<ZombieFaceView>();
            var body = view.Body.sprite;
            var texture = MarginTexture(body);
            foreach (float pop in new[] { 0f, 1f })
            {
                view.SetFeedback(false, false, pop);
                var block = new MaterialPropertyBlock();
                view.Body.GetPropertyBlock(block);
                Vector4 face0 = block.GetVector("_FaceWarp0"), face1 = block.GetVector("_FaceWarp1");
                float growth = block.GetFloat("_FaceEnlarge");
                foreach (var slot in view.FaceSymbols.faces)
                {
                    var ink = slot.renderer;
                    var source = MarginTexture(ink.sprite);
                    if (!InkPixels.TryGetValue(ink.sprite.name, out var points))
                    {
                        points = new List<Vector2>();
                        var pixels = source.GetPixels32();
                        for (int y = 0; y < source.height; y++)
                            for (int x = 0; x < source.width; x++)
                            {
                                var c = pixels[y * source.width + x];
                                if (c.r < 128 && c.g < 128 && c.b < 128 && c.a > 128) points.Add(new Vector2(x + 0.5f, y + 0.5f));
                            }
                        InkPixels.Add(ink.sprite.name, points);
                    }
                    var bounds = ink.sprite.bounds;
                    var toBody = view.Body.transform.worldToLocalMatrix * ink.transform.localToWorldMatrix;
                    foreach (var point in points)
                        for (int ox = -1; ox <= 1; ox++)
                            for (int oy = -1; oy <= 1; oy++)
                            {
                                var local = new Vector3(bounds.min.x + (point.x + ox * 1.5f) / source.width * bounds.size.x,
                                    bounds.min.y + (point.y + oy * 1.5f) / source.height * bounds.size.y, 0f);
                                var p = toBody.MultiplyPoint3x4(local);
                                var uv = new Vector2((p.x * body.pixelsPerUnit + body.pivot.x) / body.rect.width,
                                    (p.y * body.pixelsPerUnit + body.pivot.y) / body.rect.height);
                                bool inside = uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
                                uv = FaceUV(FaceUV(uv, face0, growth), face1, growth);
                                Color color = texture.GetPixelBilinear(uv.x, uv.y);
                                float high = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                                float low = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
                                if (!inside || color.a < 0.95f || high - low > 0.08f || high < 0.3f || high > 0.8f)
                                    throw new InvalidOperationException($"Ink leaves gray face: {zombie.Data.zombieType}/{zombie.CurrentSymbol.id}, {ink.name}, pulse={pop}, bodyUV={uv}, RGB={color}");
                            }
                    report.faceMarginCases++;
                }
            }
            view.SetFeedback(false, false, 0f);
        }

        private static void CreateLineup(bool faces)
        {
            for (int i = 0; i < Types.Length; i++)
            {
                var data = Load(Types[i]);
                GameObject original = data.faceVisualPrefab;
                if (!faces) data.faceVisualPrefab = null;
                var zombie = SpawnOne(Types[i], i % 5, i < 5 ? 1.2f + i * 0.25f : 3.2f);
                data.faceVisualPrefab = original;
                zombie.enabled = false;
                var face = zombie.GetComponent<ZombieFaceView>();
                if (face != null)
                {
                    Require(zombie.GetComponent<SortingGroup>().sortingOrder == game.laneLayout.GetSortingOrderForLane(zombie.LaneIndex, 2), "Incorrect lane sort order.");
                    Require(!zombie.GetComponent<PvZSymbolZombies.ZombieMover>().enabled, "Kit mover is still active.");
                    if (zombie.LaneIndex == 0) Require(face.Body.bounds.max.y < 3f, "Top-lane body is clipped by the camera.");
                }
            }
        }

        private static Func<ZombieController, SymbolEntry> AlternatingProvider()
        {
            int next = 0;
            return _ => game.symbolDatabase.GetById((next++ % 2) == 0 ? "dash" : "circle");
        }

        private static IEnumerator CheckReadability()
        {
            bool baseline = Environment.GetEnvironmentVariable("PTZ_READABILITY_BASELINE") == "1";
            foreach (string type in Types)
            {
                game.waveSpawner.ClearAllZombies();
                yield return null;
                float firstHeight = 0f;
                for (int lane = 0; lane < 5; lane++)
                {
                    var zombie = SpawnOne(type, lane, -1.2f + lane * 0.55f);
                    zombie.enabled = false;
                    zombie.SetSymbol(game.symbolDatabase.GetById("circle"));
                    var face = zombie.GetComponent<ZombieFaceView>();
                    float height = face.Body.bounds.size.y;
                    if (lane == 0) firstHeight = height;
                    if (!baseline) Require(Mathf.Abs(height - firstHeight) < 0.001f, "Same zombie type changes body size by lane: " + type);
                    var symbol = face.FaceSymbols.faces[0].renderer;
                    float pixels = Mathf.Min(symbol.bounds.size.x, symbol.bounds.size.y) * 360f / (Camera.main.orthographicSize * 2f);
                    if (!baseline) Require(pixels >= 20f, "Face symbol canvas is too small at 360px height: " + type);
                    report.readability.Add(new Readability { type = type, lane = lane, bodyWorldHeight = height, faceCanvasAt360px = pixels });
                }
                yield return Wait(0.05f);
                if (type == "Conehead")
                {
                    Capture("conehead-lanes-1280x720.png", 1280, 720);
                    Capture("conehead-lanes-1280x576.png", 1280, 576);
                }
            }
            game.waveSpawner.ClearAllZombies();
            yield return null;
            for (int i = 0; i < game.symbolDatabase.symbols.Count; i++)
            {
                var zombie = SpawnOne("Conehead", (i / 5) * 2, -3.2f + (i % 5) * 1.6f);
                zombie.enabled = false;
                zombie.SetSymbol(game.symbolDatabase.symbols[i]);
            }
            Capture("conehead-symbols-1280x720.png", 1280, 720);
            Capture("conehead-symbols-1280x576.png", 1280, 576);
            game.waveSpawner.ClearAllZombies();
            yield return null;
        }

        private static void StartLevel(int index)
        {
            Time.timeScale = 1f;
            foreach (var hud in UnityEngine.Object.FindObjectsByType<GameplayHUD>(FindObjectsSortMode.None))
            {
                hud.gameOverPanel.SetActive(false); hud.victoryPanel.SetActive(false);
            }
            game.StartLevel(index);
        }

        private static IEnumerator WaitForSpawn()
        {
            float start = Time.time;
            while (game == null || game.waveSpawner.ActiveZombies.Count == 0)
            {
                Require(Time.time - start < 8f, "Timed out waiting for a level's first zombie.");
                yield return null;
            }
        }
        private static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        private static void Capture(string name, int width, int height)
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var overlay = new List<Canvas>();
            try
            {
                camera.targetTexture = target;
                foreach (var canvas in canvases)
                    if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        overlay.Add(canvas); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5f;
                    }
                Canvas.ForceUpdateCanvases();
                camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(Output, name), texture.EncodeToPNG());
                report.captures.Add(name);
            }
            finally
            {
                foreach (var canvas in overlay) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
                UnityEngine.Object.DestroyImmediate(texture); RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Finish()
        {
            foreach (var texture in MarginTextures.Values) UnityEngine.Object.DestroyImmediate(texture);
            MarginTextures.Clear(); InkPixels.Clear();
            report.passed = string.IsNullOrEmpty(report.error);
            File.WriteAllText(Path.Combine(Output, "gameplay-check.json"), JsonUtility.ToJson(report, true));
            Steps.Clear(); report = null;
            EditorApplication.isPlaying = false;
        }
    }
}
