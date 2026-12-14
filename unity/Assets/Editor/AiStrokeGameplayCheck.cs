using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>Synthetic pointer replay through collection, rasterization, real Sentis inference and combat.</summary>
    [InitializeOnLoad]
    public static class AiStrokeGameplayCheck
    {
        private const string Running = "PTZ.AiStrokeCheck";
        private const string Started = Running + ".Started";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static readonly MethodInfo Spawn = typeof(WaveSpawner).GetMethod("SpawnZombie", BindingFlags.Instance | BindingFlags.NonPublic);
        private static int lastFrame = -1;
        private static Report report;
        private static GameManager game;
        private static TouchDrawCanvas draw;
        private static StrokeCase currentCase;
        private static RecognitionResult latest;
        private static float[] latestProbabilities;
        private static int responses;
        private static string Output => Environment.GetEnvironmentVariable("PTZ_AI_CHECK_OUTPUT")
            ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/ai/unity"));

        [Serializable] private sealed class Cases { public string kind; public StrokeCase[] cases; }
        [Serializable] private sealed class StrokeCase { public string name; public string expectedId; public string targetId; public Stroke[] strokes; }
        [Serializable] private sealed class Stroke { public Vector2[] points; }
        [Serializable] private sealed class ModelHash { public string onnx_sha256; }
        [Serializable] private sealed class Observation
        {
            public string name, expectedId, targetId, predictedId, rejectReason, faceAfter;
            public bool accepted, top1Correct;
            public float confidence, oodDistance, inferenceMs, totalMs;
            public int hpBefore, hpAfter, mistakesDelta, strokeCount;
            public string raster;
            public float[] probabilities;
        }
        [Serializable] private sealed class Report
        {
            public bool passed;
            public string scope = "Synthetic pointer coordinates, real raster/Sentis/projectile/face pipeline; no human handwriting or Android evaluation.";
            public string unityVersion, graphicsDevice, backend;
            public string onnxSha256;
            public float probabilityThreshold, distanceThreshold;
            public int minInkPixels, canonicalCases, correctTop1, acceptedCanonical;
            public int modelClasses, digitCases, digitCorrectTop1, digitAccepted, laneCommandsVerified;
            public int screenWidth, screenHeight;
            public bool diagnosticInputReadback = true;
            public string targetType = "Buckethead";
            public bool tapRejected, wrongTargetPunished, multiStrokeSingleResponse;
            public string error = "";
            public List<Observation> cases = new List<Observation>();
            public List<string> captures = new List<string>();
        }

        static AiStrokeGameplayCheck()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnState;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("PlantTouchZombie/Check AI Stroke Gameplay")]
        public static void Run()
        {
            ValidateClassMappings();
            if (!AiRecognitionSetup.ConfigureScene()) return;
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Path.Combine(Output, "rasters"));
            File.WriteAllText(Path.Combine(Output, "ai-stroke-check.json"), "{\"passed\":false}");
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(api.gameObject);
            var manager = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            manager.enabled = false; // Start the level after the first GPU warm-up has completed.
            manager.startLevelIndex = 5;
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

        public static void ValidateClassMappings()
        {
            string[] expected = { "two", "three", "four", "five", "E", "I", "L", "M", "N", "V",
                "dash", "wave", "hexagon", "lightning", "star", "triangle", "heart", "circle", "square" };
            Require(SymbolSlugMapper.IsSupportedClassOrder(SymbolSlugMapper.LegacyModelClassSlugs)
                && SymbolSlugMapper.IsSupportedClassOrder(SymbolSlugMapper.ModelClassSlugs19), "Legacy/new class orders invalid.");
            for (int i = 0; i < expected.Length; i++)
                Require(SymbolSlugMapper.FromModelClassIndex(i, SymbolSlugMapper.ModelClassSlugs19) == expected[i], "Wrong 19-class ID at " + i);
            for (int i = 0; i < 15; i++)
                Require(SymbolSlugMapper.FromModelClassIndex(i, SymbolSlugMapper.LegacyModelClassSlugs) == expected[i + 4], "Legacy mapping changed at " + i);
            var invalid = (string[])SymbolSlugMapper.ModelClassSlugs19.Clone();
            invalid[0] = "3";
            Require(!SymbolSlugMapper.IsSupportedClassOrder(invalid)
                && !SymbolSlugMapper.IsSupportedClassOrder(new string[16]), "Invalid metadata order accepted.");
            Require(SymbolSlugMapper.FromModelClassIndex(19, SymbolSlugMapper.ModelClassSlugs19) == null
                && SymbolSlugMapper.FromModelClassIndex(-1, SymbolSlugMapper.ModelClassSlugs19) == null, "Out-of-range class accepted.");
            Debug.Log("Model class mapping validated: 19 exact IDs, 15 legacy IDs, invalid orders and invalid indices.");
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Running, false)) return;
            SessionState.SetBool(Running, false);
            bool passed = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Output, "ai-stroke-check.json"))).passed;
            Debug.Log("AI stroke gameplay check " + (passed ? "PASSED" : "FAILED") + ": " + Output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (report != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                report.error += message + "\n" + stack + "\n";
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Running, false)) return;
            if (DateTime.TryParse(SessionState.GetString(Started, ""), out DateTime started) && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(5))
            {
                if (report == null) report = new Report();
                report.error += "Timed out waiting for AI stroke verification.";
                Finish();
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try
            {
                if (report == null)
                {
                    report = new Report { unityVersion = Application.unityVersion, graphicsDevice = SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType };
                    Steps.Clear(); Steps.Push(Check());
                }
                while (Steps.Count > 0)
                {
                    var routine = Steps.Peek();
                    if (!routine.MoveNext()) { Steps.Pop(); continue; }
                    if (routine.Current is IEnumerator nested) { Steps.Push(nested); continue; }
                    return;
                }
                Finish();
            }
            catch (Exception exception) { report.error += exception + "\n"; Finish(); }
        }

        private static IEnumerator Check()
        {
            yield return Wait(0.1f);
            game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            draw = UnityEngine.Object.FindAnyObjectByType<TouchDrawCanvas>();
            var sentis = draw.sentisRecognizer;
            float readyDeadline = Time.realtimeSinceStartup + 90f;
            while (!sentis.IsReady)
            {
                Require(string.IsNullOrEmpty(sentis.InitializationError), "Model initialization: " + sentis.InitializationError);
                Require(Time.realtimeSinceStartup < readyDeadline, "Timed out warming the ONNX model.");
                yield return null;
            }
            Require(sentis.IsInitialized, "Sentis worker was not initialized: " + sentis.InitializationError);
            Require(draw.recognizerMode == RecognizerMode.SentisOnDevice, "Replay must use real Sentis, not fallback recognition.");
            report.backend = sentis.ActiveBackend;
            report.probabilityThreshold = sentis.probThreshold;
            report.distanceThreshold = sentis.distThreshold;
            report.minInkPixels = sentis.minInkPixels;
            report.modelClasses = sentis.ConfiguredClassCount;
            report.onnxSha256 = JsonUtility.FromJson<ModelHash>(sentis.modelMetadata.text).onnx_sha256;
            report.screenWidth = Screen.width;
            report.screenHeight = Screen.height;
            game.enabled = true;
            float spawnDeadline = Time.realtimeSinceStartup + 15f;
            while (game.waveSpawner.ActiveZombies.Count == 0)
            {
                Require(Time.realtimeSinceStartup < spawnDeadline, "Gameplay did not start after model warm-up.");
                yield return null;
            }
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            yield return null;
            draw.OnRecognitionCompleted += result => { latest = result; responses++; };
            draw.OnRasterPrepared += raster =>
            {
                File.WriteAllBytes(Path.Combine(Output, "rasters", currentCase.name + ".png"), raster.EncodeToPNG());
            };
            sentis.OnDiagnosticInput += values =>
            {
                var bytes = new byte[values.Length * sizeof(float)];
                Buffer.BlockCopy(values,0,bytes,0,bytes.Length);
                File.WriteAllBytes(Path.Combine(Output,"rasters",currentCase.name + ".f32"),bytes);
            };
            sentis.OnDiagnosticOutput += (probabilities, _) => latestProbabilities = probabilities;
            var cases = JsonUtility.FromJson<Cases>(File.ReadAllText("Assets/Editor/Fixtures/ai-stroke-cases.json"));
            Require(cases.kind == "synthetic_pointer_replay" && (cases.cases.Length == 23 || cases.cases.Length == 24), "Unexpected replay fixture set.");
            foreach (var test in cases.cases)
            {
                currentCase = test;
                latestProbabilities = null;
                game.waveSpawner.ClearAllZombies();
                yield return null;
                while (game.IsStunned) yield return null;
                var data = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Buckethead.asset");
                var target = (ZombieController)Spawn.Invoke(game.waveSpawner, new object[] { data, 2, new Vector3(1.3f, game.laneLayout.GetLaneY(2), 0f) });
                target.SetSymbol(game.symbolDatabase.GetById(test.targetId));
                target.enabled = false; // Keep a controlled target on screen while timing inference.
                int before = responses;
                int hp = target.CurrentHp;
                int mistakes = game.Mistakes;
                float started = Time.realtimeSinceStartup;
                foreach (var stroke in test.strokes)
                {
                    var points = stroke.points;
                    draw.BeginStroke(ScreenPoint(points[0]));
                    for (int i = 1; i < points.Length; i++) draw.AppendStroke(ScreenPoint(points[i]));
                    draw.EndStroke(ScreenPoint(points[points.Length - 1]));
                    yield return Wait(0.08f);
                    Require(responses == before, "A multi-stroke symbol was submitted before its last stroke.");
                }
                if (test.name == "circle" || test.name == "E") Capture(test.name + "-input.png");
                float deadline = Time.realtimeSinceStartup + 20f;
                while (responses == before)
                {
                    Require(Time.realtimeSinceStartup < deadline, "No recognition callback for " + test.name);
                    yield return null;
                }
                float totalMs = (Time.realtimeSinceStartup - started) * 1000f;
                Require(responses == before + 1, "One gesture produced more than one callback.");
                Require(latest.rejectReason == null || !latest.rejectReason.Contains("failed") && !latest.rejectReason.Contains("not initialized"), "Model execution failed: " + latest.rejectReason);
                if (test.name == "E") report.multiStrokeSingleResponse = true;
                if (test.name == "circle" || test.name == "E") Capture(test.name + "-recognition.png");
                yield return Wait(0.8f); // Let the real projectile reach the stationary target.
                var activeLv = game.levels[game.CurrentLevelIndex];
                int plantDmg = activeLv != null && activeLv.PrimaryPlant != null ? activeLv.PrimaryPlant.damage : 1;
                int expectedDamage = latest.isValid && latest.symbolId == test.targetId ? plantDmg : 0;
                Require(target.CurrentHp == hp - expectedDamage, "Recognition and projectile damage disagree for " + test.name);
                Require(target.GetComponent<ZombieVisualView>().CurrentId == target.CurrentSymbol.id, "Face did not follow the symbol changed by the projectile.");
                int expectedMistakes = latest.isValid && latest.symbolId != test.targetId && latest.symbolId != "six" ? 1 : 0;
                Require(game.Mistakes - mistakes == expectedMistakes, "Rejected/incorrect recognition affected mistakes incorrectly.");
                var observation = new Observation
                {
                    name = test.name, expectedId = test.expectedId, targetId = test.targetId,
                    predictedId = latest.symbolId, accepted = latest.isValid,
                    top1Correct = latest.symbolId == test.expectedId, confidence = latest.confidence,
                    oodDistance = latest.oodDistance, inferenceMs = latest.inferenceMs, totalMs = totalMs,
                    rejectReason = latest.rejectReason, hpBefore = hp, hpAfter = target.CurrentHp,
                    mistakesDelta = game.Mistakes - mistakes, faceAfter = target.CurrentSymbol.id,
                    strokeCount = test.strokes.Length, raster = "rasters/" + test.name + ".png", probabilities = latestProbabilities
                };
                report.cases.Add(observation);
                if (test.name == test.expectedId)
                {
                    report.canonicalCases++;
                    if (observation.top1Correct) report.correctTop1++;
                    if (observation.accepted) report.acceptedCanonical++;
                }
                if (test.name == "single_tap") report.tapRejected = !latest.isValid && target.CurrentHp == hp;
                if (test.name.StartsWith("valid_",StringComparison.Ordinal) && latest.isValid && latest.symbolId != test.targetId)
                    report.wrongTargetPunished |= game.Mistakes == mistakes + 1;
                Debug.Log($"[AI replay] {test.name}: {latest.symbolId}, accepted={latest.isValid}, p={latest.confidence:F4}, distance={latest.oodDistance:F4}, model={latest.inferenceMs:F0}ms");
            }
            Require(report.canonicalCases == 15 && report.tapRejected && report.multiStrokeSingleResponse && report.wrongTargetPunished, "Incomplete AI pipeline coverage.");
            if (sentis.ConfiguredClassCount >= 19) yield return CheckDigits();
        }

        private static IEnumerator CheckDigits()
        {
            game.StartLevel(6); // Map 2-1: one lane-bound mushroom, no symbol-I enemy targets.
            var guide = UnityEngine.Object.FindAnyObjectByType<PlantTouchZombie.UI.FirstLevelGuide>();
            if (guide != null)
            {
                var nextBtn = guide.transform.Find("Next")?.GetComponent<UnityEngine.UI.Button>();
                for (int g = 0; g < 4 && guide != null && guide.isActiveAndEnabled && nextBtn != null; g++)
                    nextBtn.onClick.Invoke();
            }
            game.StopAllCoroutines();
            game.waveSpawner.StopSpawning(); game.waveSpawner.ClearAllZombies();
            yield return null;
            Require(game.HasLaneBoundHero, "Digit replay requires a mushroom stage.");
            var hero = UnityEngine.Object.FindAnyObjectByType<PlantController>();
            Require(hero != null && hero.Data.laneBound, "Missing mushroom hero.");
            var digits = JsonUtility.FromJson<Cases>(File.ReadAllText("Assets/Editor/Fixtures/ai-digit-cases.json"));
            Require(digits.cases.Length == 4, "Missing 2..5 digit fixtures.");
            foreach (var test in digits.cases)
            {
                test.name = "cmd_" + test.name;
                while (game.IsStunned) yield return null;
                currentCase = test; latestProbabilities = null;
                int before = responses, mistakes = game.Mistakes;
                foreach (var stroke in test.strokes)
                {
                    draw.BeginStroke(ScreenPoint(stroke.points[0]));
                    for (int i = 1; i < stroke.points.Length; i++) draw.AppendStroke(ScreenPoint(stroke.points[i]));
                    draw.EndStroke(ScreenPoint(stroke.points[stroke.points.Length - 1]));
                    yield return Wait(0.08f);
                    Require(responses == before, "Digit submitted before its final stroke.");
                }
                float deadline = Time.realtimeSinceStartup + 20f;
                while (responses == before)
                {
                    Require(Time.realtimeSinceStartup < deadline, "No digit inference callback.");
                    yield return null;
                }
                Require(responses == before + 1 && latestProbabilities != null && latestProbabilities.Length == report.modelClasses, "Digit did not use configured-class inference.");
                report.digitCases++;
                if (latest.symbolId == test.expectedId) report.digitCorrectTop1++;
                if (latest.isValid) report.digitAccepted++;
                report.cases.Add(new Observation { name = test.name, expectedId = test.expectedId, targetId = "lane-command",
                    predictedId = latest.symbolId, accepted = latest.isValid, top1Correct = latest.symbolId == test.expectedId,
                    confidence = latest.confidence, oodDistance = latest.oodDistance, inferenceMs = latest.inferenceMs,
                    rejectReason = latest.rejectReason, mistakesDelta = game.Mistakes - mistakes, strokeCount = test.strokes.Length,
                    raster = "rasters/" + test.name + ".png", probabilities = latestProbabilities });
                if (latest.isValid && LaneCommandInput.TryParseLaneCommand(latest.symbolId, true, out int lane))
                {
                    yield return Wait(1.9f);
                    Require(hero.CurrentLane == lane && game.Mistakes == mistakes, "Recognized digit routed to wrong lane or caused misfire.");
                }
                else yield return Wait(0.65f);
            }
            // Verify all five command IDs independently of whether a synthetic handwritten digit is accepted.
            foreach (string id in new[] { "I", "two", "three", "four", "five" })
            {
                while (game.IsStunned) yield return null;
                Require(LaneCommandInput.TryParseLaneCommand(id, true, out int lane)
                    && !LaneCommandInput.TryParseLaneCommand(id, false, out _), "Command leaked into a non-mushroom stage.");
                int score = game.Score, combo = game.ComboCount, mistakes = game.Mistakes;
                game.OnSymbolRecognized(id);
                yield return Wait(1.9f);
                Require(hero.CurrentLane == lane && game.Score == score && game.ComboCount == combo && game.Mistakes == mistakes,
                    "Lane command changed score/combo/mistakes or reached the wrong lane.");
                report.laneCommandsVerified++;
            }
        }

        private static Vector2 ScreenPoint(Vector2 normalized)
        {
            float side = Mathf.Min(Screen.width, Screen.height) * 0.38f;
            return new Vector2(Screen.width * 0.45f + (normalized.x - 0.5f) * side, Screen.height * 0.5f + (0.5f - normalized.y) * side);
        }
        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }
        private static void Capture(string name)
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(1920, 1080, 24);
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var texture = new Texture2D(1920,1080,TextureFormat.RGB24,false);
            var overlays = new List<Canvas>();
            try
            {
                camera.targetTexture = target;
                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    { overlays.Add(canvas); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5f; }
                Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0,0,1920,1080),0,0); texture.Apply();
                File.WriteAllBytes(Path.Combine(Output,name),texture.EncodeToPNG()); report.captures.Add(name);
            }
            finally
            {
                foreach (var canvas in overlays) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
                UnityEngine.Object.DestroyImmediate(texture); RenderTexture.ReleaseTemporary(target);
            }
        }
        private static void Require(bool condition,string message) { if (!condition) throw new InvalidOperationException(message); }
        private static void Finish()
        {
            report.passed = string.IsNullOrEmpty(report.error);
            File.WriteAllText(Path.Combine(Output,"ai-stroke-check.json"),JsonUtility.ToJson(report,true));
            Steps.Clear(); report = null; EditorApplication.isPlaying = false;
        }
    }
}
