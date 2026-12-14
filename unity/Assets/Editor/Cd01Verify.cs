using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Input;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>CD-01: 6-lane pool maps. EditMode checks plus a Play-mode measure-and-capture run.</summary>
    [InitializeOnLoad]
    public static class Cd01Verify
    {
        private const string RunningKey = "PTZ_CD01_Running";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static readonly StringBuilder Report = new StringBuilder();
        private static int _lastFrame = -1, _errors, _failures;
        private static bool _started;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "cd01"));

        static Cd01Verify()
        {
            EditorApplication.update += Tick;
        }

        private static void Check(string name, bool ok, string detail)
        {
            string msg = $"[CD01][{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
            Report.AppendLine(msg);
            if (!ok) { _failures++; Debug.LogWarning(msg); } else Debug.Log(msg);
        }

        [MenuItem("PlantTouchZombie/Run CD-01 Self-Test")]
        public static void RunSelfTest()
        {
            Report.Clear();
            _failures = 0;

            bool counts = Enumerable.Range(1, 5).All(m => LaneLayout.GetLaneCountForMap(m) == (m == 3 || m == 4 ? 6 : 5));
            Check("C1_LaneCountPerMap", counts, "maps 3/4 = 6, maps 1/2/5 = 5");

            // Rows measured on the new art (pixel y, background top = world 3).
            int[,] rows = { { 64, 170 }, { 170, 263 }, { 299, 381 }, { 381, 463 }, { 465, 547 }, { 547, 629 } };
            var feet = LaneLayout.PoolMapLaneFeetY;
            bool inRows = feet.Length == 6;
            for (int i = 0; inRows && i < 6; i++)
                inRows = feet[i] <= 3f - rows[i, 0] / 100f && feet[i] >= 3f - rows[i, 1] / 100f;
            Check("C2_PoolFeetInsideRows", inRows, string.Join(",", feet.Select(v => v.ToString("F2"))));

            var levels = AssetDatabase.FindAssets("t:LevelData", new[] { "Assets/Data/Levels" })
                .Select(g => AssetDatabase.LoadAssetAtPath<LevelData>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            var bad = levels.Where(l =>
            {
                bool pool = l.mapIndex == 3 || l.mapIndex == 4;
                if (l.laneTerrain == null || l.laneTerrain.Length != (pool ? 6 : 5)) return true;
                if (l.activeLanes != null && l.activeLanes.Any(a => a < 0 || a >= (pool ? 6 : 5))) return true;
                return pool && !l.laneTerrain.Select((t, i) => (t == LaneTerrain.Water) == (i == 2 || i == 3)).All(x => x);
            }).Select(l => l.name).ToList();
            Check("C3_LevelLaneTerrain", bad.Count == 0 && levels.Count(l => l.mapIndex == 3 || l.mapIndex == 4) == 12,
                $"levels={levels.Count}, bad=[{string.Join(",", bad)}]");

            bool spawnOk = levels.All(l => new[] { ZombieMovementTerrain.Land, ZombieMovementTerrain.Water, ZombieMovementTerrain.Flying }
                .All(t => WaveSpawner.GetValidLanesForTerrain(l.laneTerrain, t, l.activeLanes).All(x => x >= 0 && x < l.laneTerrain.Length)));
            var poolLevel = levels.First(l => l.mapIndex == 3 && l.stageIndex == 1);
            var land = WaveSpawner.GetValidLanesForTerrain(poolLevel.laneTerrain, ZombieMovementTerrain.Land, poolLevel.activeLanes);
            var water = WaveSpawner.GetValidLanesForTerrain(poolLevel.laneTerrain, ZombieMovementTerrain.Water, poolLevel.activeLanes);
            Check("C4_SpawnLanes", spawnOk && land.SequenceEqual(new[] { 0, 1, 4, 5 }) && water.SequenceEqual(new[] { 2, 3 }),
                $"3-1 land=[{string.Join(",", land)}] water=[{string.Join(",", water)}]");

            var go = new GameObject("CD01_Layout");
            try
            {
                var layout = go.AddComponent<LaneLayout>();
                var sb = new StringBuilder();
                bool grid = true;
                for (int m = 1; m <= 5; m++)
                {
                    layout.ApplyForMap(m);
                    int cells = 0;
                    for (int l = 0; l < layout.ActiveLaneCount; l++)
                        for (int c = 0; c < layout.columnCount; c++)
                        {
                            var p = new Vector3(layout.GetColumnX(c), layout.GetTileCenterY(l), 0f);
                            if (layout.TryGetCell(p, out int gl, out int gc) && gl == l && gc == c) cells++;
                        }
                    grid &= cells == LaneLayout.GetLaneCountForMap(m) * 9;
                    sb.Append($"map{m}={cells} ");
                }
                Check("C5_PlantingGrid", grid, sb.ToString());
                layout.ApplyForMap(3);
                float gap = PlantController.GetLilyPadRect(layout, 2).xMin - layout.poolLeftX;
                Check("C6_LilyPadGapFromPoolWall", gap >= 0.10f && gap <= 0.20f, $"gap={gap:F3}");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }

            bool six = LaneCommandInput.TryParseLaneCommand("six", true, out int sixLane) && sixLane == 5;
            var plan6 = LaneCommandInput.PlanLaneMove(new[] { 1, 3 }, 5, 6);
            var plan5 = LaneCommandInput.PlanLaneMove(new[] { 1, 3 }, 5, 5);
            Check("C7_LaneCommandSix", six && plan6.targetLane == 5 && plan6.movedPlantIndex == 1 && plan5.targetLane == 4,
                $"six->{sixLane}, clamp6={plan6.targetLane}, clamp5={plan5.targetLane}");

            var (fp, ft) = PlantTouchZombie.Editor.FlaggedOneDetectorSelfTest.RunAll();
            Check("C8_FlaggedOne", fp == ft, $"{fp}/{ft}");

            var camGo = new GameObject("CD01_Cam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                var fitter = camGo.AddComponent<CameraFitter2D>();
                fitter.backgroundMinX = -7.8f; fitter.backgroundMaxX = 7.8f;
                fitter.backgroundMinY = -3.5f; fitter.backgroundTopY = 3f;
                fitter.SetRequiredVerticalRange(LaneLayout.PoolViewMinY, LaneLayout.PoolViewMaxY);
                foreach (var (name, aspect) in new[] { ("16:9", 16f / 9f), ("2:1", 2f), ("2.222:1", 2800f / 1260f), ("2.4:1", 2.4f) })
                {
                    fitter.ApplyFitForAspect(aspect);
                    float bottom = fitter.BasePosition.y - cam.orthographicSize, top = fitter.BasePosition.y + cam.orthographicSize;
                    float halfW = cam.orthographicSize * aspect, x = fitter.BasePosition.x;
                    float clearance = LaneLayout.PoolMapLaneFeetY[5] - bottom;
                    bool ok = clearance >= 0.249f && top >= LaneLayout.PoolViewMaxY - 0.001f
                        && x - halfW >= -7.8f && x + halfW <= 7.8f && bottom >= -3.5f && top <= 3f;
                    Check("C9_Camera_" + name, ok,
                        $"view x=[{x - halfW:F3},{x + halfW:F3}] y=[{bottom:F3},{top:F3}] lane6FeetAboveBottom={clearance:F3}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(camGo); }

            Debug.Log($"[CD01_SELFTEST] failures={_failures}\n{Report}");
        }

        // ------------------------------------------------------------------ Play mode

        [MenuItem("PlantTouchZombie/Run CD-01 Capture")]
        public static void RunCapture()
        {
            Directory.CreateDirectory(OutDir);
            RunSelfTest();
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors++;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying || _lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            try
            {
                if (!_started)
                {
                    _started = true;
                    _errors = 0;
                    Application.runInBackground = true;   // editor is usually unfocused when driven by MCP
                    Application.logMessageReceived += OnLog;
                    Steps.Clear();
                    Steps.Push(Captures());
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
                Check("Capture_Exception", false, exception.ToString());
                Finish();
            }
        }

        private static void Finish()
        {
            Application.logMessageReceived -= OnLog;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Report.AppendLine($"[CD01] consoleErrors={_errors} failures={_failures}");
            File.WriteAllText(Path.Combine(OutDir, "measurements.txt"), Report.ToString());
            Debug.Log($"[CD01_CAPTURE_DONE] consoleErrors={_errors} failures={_failures}");
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator Load(int map, int stage)
        {
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = map;
            GameSession.SelectedStageIndex = stage;
            GameSession.SelectedLevelIndex = (map - 1) * 6 + stage - 1;
            GameSession.HasExplicitSelection = true;
            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return Wait(0.35f);
            var guide = UnityEngine.Object.FindAnyObjectByType<FirstLevelGuide>();
            for (int i = 0; i < 6 && guide != null && guide.isActiveAndEnabled; i++)
            {
                var next = guide.transform.Find("Next")?.GetComponent<Button>();
                if (next == null) break;
                next.onClick.Invoke();
                yield return Wait(0.06f);
            }
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            float t0 = Time.realtimeSinceStartup;
            while (game != null && !game.IsPlaying && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            yield return Wait(3.8f);
        }

        private static ZombieData Zombie(string name)
            => AssetDatabase.LoadAssetAtPath<ZombieData>($"Assets/Data/Zombies/{name}.asset");

        private static List<PlantController> Heroes()
            => UnityEngine.Object.FindObjectsByType<PlantController>()
                .Where(p => p.name.StartsWith("PlayerPlant")).OrderBy(p => p.name).ToList();

        private static ZombieController Spawn(GameManager game, string data, int lane, float x)
            => game.waveSpawner.SpawnExtraZombie(Zombie(data), lane, new Vector3(x, game.laneLayout.GetLaneFeetY(lane, x), 0f));

        private static void Capture(string name, int width, int height)
        {
            var cam = Camera.main;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>()
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var previous = canvases.Select(c => c.sortingOrder).ToArray();
            foreach (var c in canvases)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 5f;
                c.sortingOrder += 1000;   // overlay UI stays above world sprites
            }
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var target = cam.targetTexture;
            var active = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = target;
            RenderTexture.active = active;
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(OutDir, $"{name}_{width}x{height}.jpg"), tex.EncodeToJPG(85));
            UnityEngine.Object.DestroyImmediate(tex);
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                canvases[i].sortingOrder = previous[i];
            }
        }

        private static IEnumerator Shoot(string name)
        {
            foreach (var (w, h) in new[] { (2800, 1260), (1920, 1080) })
            {
                PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, $"CD01 {w}x{h}");
                yield return Wait(0.3f);
                UnityEngine.Object.FindAnyObjectByType<CameraFitter2D>().ApplyFitForAspect((float)w / h);
                yield return null;
                Capture(name, w, h);
            }
        }

        private static void MeasurePlants(string tag, GameManager game, int[] padLanes)
        {
            foreach (var plant in Heroes())
            {
                int lane = plant.CurrentLane;
                if (!padLanes.Contains(lane)) continue;
                var pivot = plant.transform.Find("VisualPivot");
                if (!SpriteOpaque.TryMeasure(pivot, out Rect seen, out Vector2 centre)) continue;
                Rect pad = PlantController.GetLilyPadRect(game.laneLayout, lane);
                string detail;
                bool seated = Seated(pivot, pad, PoolLilyPadLift(lane), out detail);
                Check($"{tag}_{plant.Data.plantType}_L{lane + 1}", seated, $"{detail}; size={seen.width:F2}x{seen.height:F2}");
            }
        }

        // Plants keep their land size; only the root footprint has to sit on the pad.
        private static bool Seated(Transform pivot, Rect pad, float lift, out string detail)
        {
            SpriteOpaque.TryMeasureBase(pivot, out Rect foot);
            float dx = foot.center.x - pad.center.x, height = (foot.yMin - pad.yMin - lift) / pad.height;
            detail = $"base dx={dx:F3} height={height:F2} of pad; base width={foot.width:F2} pad width={pad.width:F2}";
            return Mathf.Abs(dx) <= .03f && height >= .2f && height <= .5f && foot.xMin >= pad.xMin && foot.xMax <= pad.xMax;
        }

        private static float PoolLilyPadLift(int row) => .019f * Mathf.Sin(Time.time * 2.4f + row * 1.7f);

        private static Rect Visible(ZombieController zombie)
        {
            SpriteOpaque.TryMeasure(zombie.transform, out Rect rect, out _);
            return rect;
        }

        private static void MeasureWaterZombie(string tag, GameManager game, ZombieController zombie)
        {
            var rig = zombie.GetComponent<RigZombieView>();
            float padY = PlantController.GetLilyPadRect(game.laneLayout, zombie.LaneIndex).center.y;
            var field = typeof(RigZombieView).GetField("equipment", BindingFlags.Instance | BindingFlags.NonPublic);
            SpriteRenderer ring = null;
            if (rig != null && field != null && field.GetValue(rig) is IDictionary map && map.Contains("patch"))
            {
                object slot = map["patch"];
                ring = slot.GetType().GetField("Item2").GetValue(slot) as SpriteRenderer;
            }
            Rect whole = Visible(zombie);
            if (ring != null && SpriteOpaque.TryMeasure(ring.transform, out Rect r, out Vector2 c))
                Check($"{tag}_ring_L{zombie.LaneIndex + 1}", Mathf.Abs(r.center.y - padY) <= 0.05f,
                    $"ringCentreY={r.center.y:F3} centroidY={c.y:F3} padCentreY={padY:F3} dy={r.center.y - padY:F3} whole=[{whole.yMin:F2},{whole.yMax:F2}]");
            else
                Report.AppendLine($"[CD01][INFO] {tag}_{zombie.Data.name}_L{zombie.LaneIndex + 1}: visible y=[{whole.yMin:F2},{whole.yMax:F2}] centre={whole.center.y:F3} padCentreY={padY:F3}");
        }

        private static IEnumerator PoolStage(int map, int stage)
        {
            yield return Load(map, stage);
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            string tag = $"{map}-{stage}";
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            var layout = game.laneLayout;
            var pads = game.PoolLilyPads;
            Check(tag + "_setup", layout.ActiveLaneCount == 6 && pads.Count == 2
                && Heroes().Select(h => h.CurrentLane).SequenceEqual(new[] { 1, 3 }),
                $"lanes={layout.ActiveLaneCount} pads={pads.Count} heroLanes={string.Join(",", Heroes().Select(h => h.CurrentLane))}");

            var land = new[] { Spawn(game, "Basic", 0, 0.2f), Spawn(game, "Basic", 1, 1.6f), Spawn(game, "Basic", 4, -0.2f), Spawn(game, "Basic", 5, 1.2f) };
            var ducks = new[] { Spawn(game, "DuckyTube", 2, 0.4f), Spawn(game, "DuckyTube", 3, 2.0f) };
            yield return Wait(0.9f);
            MeasurePlants(tag, game, new[] { 3 });
            if (map == 3 && stage == 1) yield return EveryPlantOnWater(game);
            foreach (var duck in ducks) MeasureWaterZombie(tag, game, duck);
            var cam = Camera.main;
            float viewBottom = cam.transform.position.y - cam.orthographicSize;
            foreach (var z in land)
            {
                Rect r = Visible(z);
                float overlap = z.LaneIndex >= 4 ? Mathf.Max(0f, r.yMax - LaneLayout.PoolWaterWorldMinY) : 0f;
                Report.AppendLine($"[CD01][INFO] {tag}_land_L{z.LaneIndex + 1}: feetY={z.transform.position.y:F2} visibleY=[{r.yMin:F2},{r.yMax:F2}] waterOverlap={overlap:F2} feetAboveViewBottom={z.transform.position.y - viewBottom:F2}");
            }
            yield return Shoot($"map{tag}");
            if (stage == 1)
            {
                game.waveSpawner.ClearAllZombies();
                var others = new[] { Spawn(game, "Snorkel", 2, 0.4f), Spawn(game, "BossShark", 3, 1.6f) };
                yield return Wait(0.9f);
                foreach (var z in others) MeasureWaterZombie(tag + "_extra", game, z);
                yield return Shoot($"map{tag}_snorkel_shark");
                float limit = Time.realtimeSinceStartup + 8f;
                while (others[0] != null && others[0].IsSubmerged && Time.realtimeSinceStartup < limit) yield return null;
                yield return Wait(0.25f);
                if (others[0] != null)
                {
                    Report.AppendLine($"[CD01][INFO] {tag}_snorkelSurfaced submerged={others[0].IsSubmerged}");
                    MeasureWaterZombie(tag + "_surfaced", game, others[0]);
                    Capture($"map{tag}_snorkel_surfaced", 1920, 1080);
                }
                game.waveSpawner.ClearAllZombies();
            }
        }

        private static IEnumerator EveryPlantOnWater(GameManager game)
        {
            var hero = Heroes().First(h => h.CurrentLane == 3);
            var original = hero.Data;
            var layout = game.laneLayout;
            foreach (var type in new[] { "SnowPea", "Threepeater", "FirePeashooter", "Repeater", "CabbagePult", "MelonPult", "StraightShroom", "LobShroom" })
            {
                var data = AssetDatabase.LoadAssetAtPath<PlantData>($"Assets/Data/Plants/{type}.asset");
                if (data == null) { Check("AllPlants_" + type, false, "asset missing"); continue; }
                var probe = new GameObject("PlayerPlant_probe_" + type).AddComponent<PlantController>();
                probe.transform.position = hero.transform.position;
                hero.gameObject.SetActive(false);
                probe.Initialize(data, layout.GetSortingOrderForLane(3, 5));
                probe.SetLane(3, true);
                probe.FitVisualToWaterLane(layout, 3, true);
                yield return Wait(0.3f);
                var pivot = probe.transform.Find("VisualPivot");
                SpriteOpaque.TryMeasure(pivot, out Rect seen, out Vector2 centre);
                Rect pad = PlantController.GetLilyPadRect(layout, 3);
                string detail;
                bool seated = Seated(pivot, pad, PoolLilyPadLift(3), out detail);
                Check($"AllPlants_{type}", seated, detail);
                Capture("plant_" + type, 1920, 1080);
                UnityEngine.Object.DestroyImmediate(probe.gameObject);
                hero.gameObject.SetActive(true);
            }
            if (hero.Data != original) Check("AllPlants_restore", false, "hero changed");
        }

        // Every lane: a zombie on that lane is damaged by its own symbol.
        private static IEnumerator ShotsAndButtons(int map, int stage)
        {
            yield return Load(map, stage);
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            string tag = $"{map}-{stage}";
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            int lanes = game.laneLayout.ActiveLaneCount;
            bool mushrooms = game.CurrentLevel.IsMushroomStage;
            var result = new StringBuilder();
            bool allHit = true, allButtons = true;
            var root = GameObject.Find("Lane selection");
            for (int lane = 0; lane < lanes; lane++)
            {
                if (mushrooms)
                {
                    var button = root != null ? root.transform.Find("Lane " + (lane + 1))?.GetComponent<Button>() : null;
                    if (button != null) button.onClick.Invoke();
                    yield return Wait(2.2f);
                    bool there = button != null && Heroes().Any(h => h.CurrentLane == lane);
                    allButtons &= there;
                    if (game.PoolLilyPads.Count > 0) MeasurePlants($"{tag}_move{lane + 1}", game, new[] { 2, 3 });
                }
                bool wet = game.CurrentLevel.laneTerrain[lane] == LaneTerrain.Water;
                var zombie = Spawn(game, wet ? "DuckyTube" : "Basic", lane, 0.5f);
                yield return Wait(0.25f);
                int hp = zombie.CurrentHp;
                game.OnSymbolRecognized(zombie.CurrentSymbol.id);
                float t0 = Time.realtimeSinceStartup;
                while (zombie != null && zombie.CurrentHp == hp && Time.realtimeSinceStartup - t0 < 4f) yield return null;
                bool hit = zombie == null || zombie.CurrentHp < hp;
                allHit &= hit;
                result.Append($"L{lane + 1}={(hit ? "hit" : "MISS")} ");
                game.waveSpawner.ClearAllZombies();
                yield return Wait(0.6f);
            }
            Check(tag + "_sameLaneHit", allHit, result.ToString());
            if (!mushrooms) yield break;
            int active = root != null ? root.GetComponentsInChildren<Button>(false).Length : 0;
            Check(tag + "_laneButtons", allButtons && active == lanes, $"activeButtons={active}, expected={lanes}");

            // A flagged "1" drawn through the real stroke pipeline, with the model faked to answer "L".
            var draw = UnityEngine.Object.FindAnyObjectByType<TouchDrawCanvas>();
            var previous = draw.RecognizerOverride;
            draw.RecognizerOverride = new FixedRecognizer("L");
            var two = root.transform.Find("Lane 4").GetComponent<Button>();
            two.onClick.Invoke();
            yield return Wait(2.2f);
            bool laneOneFree = !Heroes().Any(h => h.CurrentLane == 0);
            var stroke = PlantTouchZombie.Editor.FlaggedOneDetectorSelfTest.One(0, .28f, 45, -1, false, 0);
            float scale = Screen.height / 1260f;
            draw.BeginStroke(stroke[0] * scale);
            foreach (var p in stroke) draw.AppendStroke(p * scale);
            draw.EndStroke(stroke[stroke.Count - 1] * scale);
            yield return Wait(2.5f);
            Check(tag + "_flaggedOneMovesToLane1", laneOneFree && Heroes().Any(h => h.CurrentLane == 0),
                $"heroLanes={string.Join(",", Heroes().Select(h => h.CurrentLane + 1))}, screen={Screen.width}x{Screen.height}");
            draw.RecognizerOverride = previous;
        }

        private sealed class FixedRecognizer : ISymbolRecognizer
        {
            private readonly string _symbol;
            public FixedRecognizer(string symbol) { _symbol = symbol; }
            public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> done)
                => done(new RecognitionResult { isValid = true, symbolId = _symbol, confidence = 0.99f });
        }

        private static IEnumerator FiveLaneStage(int map, int stage)
        {
            yield return Load(map, stage);
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            for (int lane = 0; lane < game.laneLayout.ActiveLaneCount; lane++) Spawn(game, "Basic", lane, -0.6f + lane * 0.6f);
            yield return Wait(0.6f);
            var cam = Camera.main;
            Check($"{map}-{stage}_fiveLanes", game.laneLayout.ActiveLaneCount == 5 && game.PoolLilyPads.Count == 0
                    && Mathf.Approximately(game.backgroundRenderer.transform.position.y, 0f),
                $"lanes={game.laneLayout.ActiveLaneCount} bgY={game.backgroundRenderer.transform.position.y:F2} ortho={cam.orthographicSize:F3} camY={cam.transform.position.y:F3}");
            yield return Shoot($"map{map}-{stage}");
        }

        private static IEnumerator Captures()
        {
            PlayModeWindow.SetCustomRenderingResolution(2800, 1260, "CD01 2800x1260");
            foreach (var (map, stage) in new[] { (3, 1), (3, 2), (3, 3), (4, 1), (4, 2), (4, 4) })
                yield return PoolStage(map, stage);
            yield return FiveLaneStage(1, 1);
            yield return FiveLaneStage(5, 1);
            PlayModeWindow.SetCustomRenderingResolution(2800, 1260, "CD01 2800x1260");
            yield return ShotsAndButtons(3, 1);
            yield return ShotsAndButtons(4, 1);
            yield return ShotsAndButtons(2, 3);
        }
    }
}
