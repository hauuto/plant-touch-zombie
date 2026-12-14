using System;
using System.Collections.Generic;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    public static class SpeculativeRecognitionSelfTest
    {
        private sealed class FakeRecognizer : ISymbolRecognizer
        {
            public int CallCount { get; private set; }
            public int LastStrokeCount { get; private set; }
            public Action<RecognitionResult> PendingCallback { get; private set; }
            public bool AutoComplete { get; set; }
            public RecognitionResult NextResult { get; set; }

            public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
            {
                CallCount++;
                LastStrokeCount = strokes != null ? strokes.Count : 0;
                if (AutoComplete)
                {
                    PendingCallback = null;
                    onResult?.Invoke(NextResult);
                }
                else
                {
                    PendingCallback = onResult;
                }
            }

            public void CompleteNow(RecognitionResult res)
            {
                var cb = PendingCallback;
                PendingCallback = null;
                cb?.Invoke(res);
            }
        }

        [MenuItem("PlantTouchZombie/Run Speculative Recognition Self-Test")]
        public static void Run()
        {
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            var root = new GameObject("SpeculativeTestRoot");
            var camGo = new GameObject("SpecCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;

            var gm = root.AddComponent<GameManager>();
            var ws = root.AddComponent<WaveSpawner>();
            var ll = root.AddComponent<LaneLayout>();
            gm.waveSpawner = ws;
            gm.laneLayout = ll;
            var m1s1 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map1/M1S1.asset");
            typeof(GameManager).GetField("_currentLevel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm, m1s1);
            typeof(GameManager).GetProperty("IsPlaying").SetValue(gm, true);

            var plantGo = new GameObject("TestPlant");
            var pc = plantGo.AddComponent<PlantController>();
            var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
            pc.Initialize(pea, 25);
            var heroList = (List<PlantController>)typeof(GameManager).GetField("_heroPlants", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(gm);
            heroList.Add(pc);

            var activeList = (List<ZombieController>)typeof(WaveSpawner).GetField("_activeZombies", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ws);
            var zData = ScriptableObject.CreateInstance<ZombieData>();
            zData.zombieType = ZombieType.Basic;
            zData.maxHp = 5;
            zData.speedMultiplier = 1f;
            var symCircle = new SymbolEntry { id = "circle", labelVi = "Tròn" };

            var zGo = new GameObject("SpecZombie");
            zGo.transform.position = new Vector3(1.0f, ll.GetLaneY(2), 0f);
            var z = zGo.AddComponent<ZombieController>();
            z.Initialize(zData, 2, 0.5f, ll.loseLineX, 40, symCircle, _ => symCircle);
            activeList.Add(z);

            var canvasGo = new GameObject("TestDrawCanvas");
            var draw = canvasGo.AddComponent<TouchDrawCanvas>();
            draw.gameManager = gm;
            draw.mainCamera = cam;
            draw.multiStrokeGraceSeconds = 0.35f;
            draw.instantFireConfidence = 0.85f;
            var fake = new FakeRecognizer();
            draw.RecognizerOverride = fake;

            var processQueue = typeof(TouchDrawCanvas).GetMethod("ProcessQueue", BindingFlags.Instance | BindingFlags.NonPublic);
            var submitStrokes = typeof(TouchDrawCanvas).GetMethod("SubmitStrokes", BindingFlags.Instance | BindingFlags.NonPublic);
            var resetInput = typeof(TouchDrawCanvas).GetMethod("ResetInput", BindingFlags.Instance | BindingFlags.NonPublic);

            int completedEvents = 0;
            RecognitionResult lastCompleted = default;
            draw.OnRecognitionCompleted += r => { completedEvents++; lastCompleted = r; };

            void DrawOneStroke(float y)
            {
                draw.BeginStroke(new Vector2(100, y));
                draw.AppendStroke(new Vector2(200, y + 40));
                draw.EndStroke(new Vector2(250, y + 60));
            }

            try
            {
                // C1: High-confidence hit on visible zombie fires IMMEDIATELY before 0.35s grace expires (and never double-fires)
                completedEvents = 0;
                fake.AutoComplete = true;
                fake.NextResult = new RecognitionResult { isValid = true, symbolId = "circle", confidence = 0.96f };
                DrawOneStroke(100f);
                processQueue.Invoke(draw, null);
                int afterSpec = completedEvents;
                int pendingAfterSpec = z.PendingIncomingDamage;
                // Simulate grace timer expiring later -> must NOT fire a second time
                submitStrokes.Invoke(draw, null);
                bool c1 = afterSpec == 1 && completedEvents == 1 && pendingAfterSpec > 0;
                Check("C1_HighConfHitFiresImmediatelyNoDoubleFire", c1,
                    $"eventsAfterSpec={afterSpec}, eventsAfterGrace={completedEvents}, pending={pendingAfterSpec}");

                // C2: Multi-stroke symbol: 2nd stroke starts during grace -> 1st speculation discarded, combined 2-stroke submitted once
                resetInput.Invoke(draw, null);
                completedEvents = 0;
                int callsBefore = fake.CallCount;
                fake.AutoComplete = false;
                DrawOneStroke(120f);
                processQueue.Invoke(draw, null); // spec in-flight for 1 stroke
                DrawOneStroke(180f); // 2nd stroke invalidates epoch
                fake.CompleteNow(new RecognitionResult { isValid = true, symbolId = "circle", confidence = 0.99f }); // stale result arrives
                bool staleIgnored = completedEvents == 0;
                submitStrokes.Invoke(draw, null); // grace elapses -> submits both strokes together
                processQueue.Invoke(draw, null);
                int strokesSent = fake.LastStrokeCount;
                fake.CompleteNow(new RecognitionResult { isValid = true, symbolId = "circle", confidence = 0.95f });
                bool c2 = staleIgnored && strokesSent == 2 && completedEvents == 1 && (fake.CallCount - callsBefore) == 2;
                Check("C2_MultiStrokeCancelsSpecAndSubmitsWhole", c2,
                    $"staleIgnored={staleIgnored}, strokesSent={strokesSent}, events={completedEvents}");

                // C3: Low-confidence result waits until grace expires before applying
                resetInput.Invoke(draw, null);
                completedEvents = 0;
                fake.AutoComplete = true;
                fake.NextResult = new RecognitionResult { isValid = true, symbolId = "circle", confidence = 0.72f };
                DrawOneStroke(140f);
                processQueue.Invoke(draw, null);
                bool heldBeforeGrace = completedEvents == 0;
                submitStrokes.Invoke(draw, null);
                bool appliedAtGrace = completedEvents == 1;
                Check("C3_LowConfidenceWaitsForGrace", heldBeforeGrace && appliedAtGrace,
                    $"heldBeforeGrace={heldBeforeGrace}, appliedAtGrace={appliedAtGrace}");

                // C4: Hidden zombie in fog -> HasTargetFor returns false (does not fire early); instantFireConfidence=1.0 disables instant fire
                z.SetExternalSymbolHidden(true);
                bool fogTarget = gm.HasTargetFor("circle");
                z.SetExternalSymbolHidden(false);
                bool visTarget = gm.HasTargetFor("circle");
                resetInput.Invoke(draw, null);
                completedEvents = 0;
                draw.instantFireConfidence = 1.0f;
                fake.AutoComplete = true;
                fake.NextResult = new RecognitionResult { isValid = true, symbolId = "circle", confidence = 1.0f };
                DrawOneStroke(150f);
                processQueue.Invoke(draw, null);
                bool disabledAt1 = completedEvents == 0;
                submitStrokes.Invoke(draw, null);
                bool appliedAfterGraceAt1 = completedEvents == 1;
                draw.instantFireConfidence = 0.85f;
                Check("C4_FogTargetGuardAndDisableFlag", !fogTarget && visTarget && disabledAt1 && appliedAfterGraceAt1,
                    $"fogTarget={fogTarget}, visTarget={visTarget}, disabledAt1={disabledAt1}, appliedAtGrace={appliedAfterGraceAt1}");

                // C5: Lane commands (I, two, three, four, five) are never dropped (delivered cleanly on grace)
                var shroom = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/StraightShroom.asset");
                pc.Initialize(shroom, 25);
                pc.SetLane(2, false);
                string[] cmds = { "I", "two", "three", "four", "five" };
                int cmdsDelivered = 0;
                foreach (string cmd in cmds)
                {
                    resetInput.Invoke(draw, null);
                    completedEvents = 0;
                    fake.AutoComplete = true;
                    fake.NextResult = new RecognitionResult { isValid = true, symbolId = cmd, confidence = 0.95f };
                    DrawOneStroke(160f);
                    processQueue.Invoke(draw, null);
                    submitStrokes.Invoke(draw, null);
                    if (completedEvents == 1 && lastCompleted.symbolId == cmd) cmdsDelivered++;
                }
                Check("C5_LaneCommandsNeverDropped", cmdsDelivered == 5, $"delivered={cmdsDelivered}/5");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
                UnityEngine.Object.DestroyImmediate(zGo);
                UnityEngine.Object.DestroyImmediate(zData);
                UnityEngine.Object.DestroyImmediate(plantGo);
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(root);
            }

            Debug.Log($"[SpeculativeRecognitionSelfTest] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
