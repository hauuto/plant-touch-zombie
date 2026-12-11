using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PvZSymbolZombies;

namespace PvZSymbolZombiesEditor
{
    // Checks the imported demo in actual Play Mode, without loading the game's scenes.
    [InitializeOnLoad]
    public static class PvZSymbolDemoCheck
    {
        private const string Running = "PvZSymbols.DemoCheck.Running";
        private const string Started = "PvZSymbols.DemoCheck.Started";
        private static SymbolDemoUI demo;
        private static Vector3[] startPositions;
        private static float startTime;
        private static int stage;
        private static int frames;

        [Serializable]
        private sealed class Result
        {
            public string unityVersion;
            public string graphicsDevice;
            public bool passed;
            public int symbolAssignments;
            public int faceAssignments;
            public int movingZombies;
            public string error;
            public string[] captures;
        }

        private static Result result;
        private static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/pvz-symbols"));

        static PvZSymbolDemoCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Tools/PvZ Symbols/4. Check Demo in Play Mode")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before checking the demo.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PvZSymbolSetup.ValidateKit();
            string scene = "Assets/PvZSymbolZombies/Generated/SymbolsDemo.unity";
            if (!File.Exists(scene)) scene = "Assets/PvZSymbolZombies/Generated/Scenes/SymbolsDemo.unity";
            EditorSceneManager.OpenScene(scene);
            Directory.CreateDirectory(Output);
            // A stopped or interrupted run must never reuse a previous passing report.
            File.WriteAllText(Path.Combine(Output, "demo-check.json"), JsonUtility.ToJson(new Result
            {
                unityVersion = Application.unityVersion,
                error = "Verification has not completed."
            }, true));
            SessionState.SetBool(Running, true);
            SessionState.SetString(Started, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () =>
            {
                Debug.Log("PvZ demo check: requesting Play Mode.");
                EditorApplication.isPlaying = true;
            };
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false)) return;
            Debug.Log("PvZ demo check state: " + state);
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                BeginResult();
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(Running, false);
                string path = Path.Combine(Output, "demo-check.json");
                bool passed = File.Exists(path) && JsonUtility.FromJson<Result>(File.ReadAllText(path)).passed;
                Debug.Log("PvZ demo check " + (passed ? "PASSED" : "FAILED") + ": " + path);
                if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            }
        }

        private static void BeginResult()
        {
            if (result != null) return;
            result = new Result
            {
                unityVersion = Application.unityVersion,
                graphicsDevice = SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType,
                captures = new string[17]
            };
            stage = 0;
            frames = 0;
            Debug.Log("PvZ demo check: Play Mode verification started.");
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (result != null && SessionState.GetBool(Running, false) &&
                (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                result.error = (result.error ?? "") + message + "\n" + stack + "\n";
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Running, false)) return;
            if (DateTime.TryParse(SessionState.GetString(Started, ""), null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime started) &&
                DateTime.UtcNow - started > TimeSpan.FromMinutes(2))
            {
                BeginResult();
                result.error = "Play Mode verification timed out.";
                Finish(false);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying) return;
            BeginResult();
            try
            {
                if (++frames < 8) return; // Allow Start and rendering to initialize.
                if (stage == 0)
                {
                    demo = UnityEngine.Object.FindAnyObjectByType<SymbolDemoUI>();
                    Require(demo != null && demo.zombies.Length == 7 && demo.demoCamera != null, "Demo must contain seven zombies and its camera.");
                    int faces = 0;
                    foreach (ZombieSymbol zombie in demo.zombies)
                    {
                        Require(zombie != null && zombie.library.entries.Length == 15, "Missing zombie or symbol library.");
                        faces += zombie.faces.Length;
                        foreach (SpriteRenderer renderer in zombie.GetComponentsInChildren<SpriteRenderer>())
                            Require(renderer.sharedMaterial != null && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), "Shader has compilation errors.");
                    }
                    Require(faces == 8, "Expected eight face anchors, including the Imp passenger.");
                    for (int id = 0; id < 15; id++)
                    {
                        foreach (ZombieSymbol zombie in demo.zombies)
                        {
                            zombie.SetSymbol((SymbolId)id);
                            Require((int)zombie.CurrentSymbol == id, "Symbol selection did not update.");
                            result.symbolAssignments++;
                            foreach (FaceSymbolSlot face in zombie.faces)
                            {
                                Require(face.renderer.sprite == zombie.library.Find((SymbolId)id).sprite, "A face shows the wrong symbol.");
                                Require(face.renderer.transform.IsChildOf(zombie.transform), "Face is detached from its zombie.");
                                result.faceAssignments++;
                            }
                        }
                        result.captures[id] = Capture("symbol-" + id.ToString("D2") + "-1920x1080.png", 1920, 1080);
                    }
                    for (int i = 0; i < demo.zombies.Length; i++)
                    {
                        demo.zombies[i].SetSymbol((SymbolId)((i * 2) % 15));
                        ZombieMover mover = demo.zombies[i].GetComponent<ZombieMover>();
                        mover.demoLoop = false;
                        mover.walking = true;
                    }
                    result.captures[15] = Capture("mixed-2400x1080.png", 2400, 1080);
                    startPositions = new Vector3[7];
                    for (int i = 0; i < 7; i++) startPositions[i] = demo.zombies[i].transform.position;
                    startTime = Time.time;
                    stage = 1;
                }
                else if (stage == 1 && Time.time - startTime >= 0.8f)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        ZombieSymbol zombie = demo.zombies[i];
                        Require(zombie.transform.position.x < startPositions[i].x - 0.1f, "A zombie did not move left.");
                        foreach (FaceSymbolSlot face in zombie.faces)
                            Require(face.renderer.transform.IsChildOf(zombie.GetComponent<ZombieMover>().visualRoot), "A face does not follow Visual.");
                        result.movingZombies++;
                        zombie.GetComponent<ZombieMover>().walking = false;
                    }
                    result.captures[16] = Capture("after-moving-1920x1080.png", 1920, 1080);
                    Finish(string.IsNullOrEmpty(result.error));
                }
            }
            catch (Exception exception)
            {
                result.error = (result.error ?? "") + exception;
                Finish(false);
            }
        }

        private static string Capture(string name, int width, int height)
        {
            Camera camera = demo.demoCamera;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            float previousSize = camera.orthographicSize;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.orthographicSize = Mathf.Max(4.5f, 12f / ((float)width / height));
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                string path = Path.Combine(Output, name);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                return path;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.orthographicSize = previousSize;
                RenderTexture.active = previousActive;
                UnityEngine.Object.DestroyImmediate(texture);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(bool passed)
        {
            result.passed = passed;
            File.WriteAllText(Path.Combine(Output, "demo-check.json"), JsonUtility.ToJson(result, true));
            result = null;
            EditorApplication.isPlaying = false;
        }
    }
}
