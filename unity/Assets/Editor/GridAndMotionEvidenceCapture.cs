using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// Captures AG-18 Branch 2 visual evidence into docs/evidence/ag18/:
    /// - grid_1..grid_5.jpg: Editor-only lane x column grid overlay with red feet dots and plants at cols 0, 4, 8 across all 5 lanes.
    /// - roof_5-5_motion.jpg: Map 5 zombies walking along the curved roof surface at right, mid, and left X.
    /// - wall_3-2_climbing/landed.jpg and wall_4-2_climbing/landed.jpg: Pool right-wall climb entry.
    /// </summary>
    [InitializeOnLoad]
    public static class GridAndMotionEvidenceCapture
    {
        private const string RunningKey = "PTZ_AG18_GridCapRunning";
        private const string StartedKey = "PTZ_AG18_GridCapStarted";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        private static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag18"));

        static GridAndMotionEvidenceCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnState;
        }

        [MenuItem("PlantTouchZombie/AG-18 Capture Grid, Roof & Wall-Climb Evidence")]
        public static void Run()
        {
            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(StartedKey, DateTime.UtcNow.ToString("O"));
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            Debug.Log("[GridAndMotionEvidenceCapture] Finished.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            if (DateTime.TryParse(SessionState.GetString(StartedKey, ""), out DateTime started)
                && DateTime.UtcNow - started.ToUniversalTime() > TimeSpan.FromMinutes(6))
            {
                Debug.LogError("[GridAndMotionEvidenceCapture] Timed out.");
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
                    Steps.Push(CaptureRoutine());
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
                Debug.LogError("[GridAndMotionEvidenceCapture] Exception: " + ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static IEnumerator EnterStage(int map, int stage)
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

            // Wait for intro pan + Ready/Set/Plant (~3.6s) so WaveSpawner.StartLevel has initialized
            float end = Time.time + 3.6f;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator CaptureRoutine()
        {
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            var basicZ = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Basic.asset");

            // 1. Grid overlay screenshots grid_1..grid_5 (cols 0, 4, 8 across all 5 lanes, large plants on water lanes in Maps 3 & 4)
            int[] sampleStages = { 1, 1, 2, 2, 5 };
            for (int m = 1; m <= 5; m++)
            {
                yield return EnterStage(m, sampleStages[m - 1]);
                var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                if (gm == null || gm.laneLayout == null) continue;

                var extras = new List<GameObject>();
                int[] cols = { 0, 4, 8 };
                PlantType[] rowPlants = (m == 3 || m == 4)
                    ? new[] { PlantType.Peashooter, PlantType.StraightShroom, PlantType.CabbagePult, PlantType.MelonPult, PlantType.Peashooter }
                    : new[] { PlantType.Peashooter, PlantType.Repeater, PlantType.CabbagePult, PlantType.MelonPult, PlantType.Peashooter };

                foreach (int col in cols)
                {
                    for (int l = 0; l < LaneLayout.LaneCount; l++)
                    {
                        PlantData pd = catalog != null ? catalog.FindPlant(rowPlants[l]) : null;
                        if (pd == null) continue;
                        var go = new GameObject($"GridPlant_m{m}_l{l}_c{col}");
                        go.transform.position = gm.laneLayout.GetCellPosition(l, col);
                        var pc = go.AddComponent<PlantController>();
                        pc.Initialize(pd, gm.laneLayout.GetSortingOrderForLane(l, 6));
                        if ((m == 3 || m == 4) && PlantController.IsLargePlantType(pd.plantType))
                            pc.SetMapScaleMultiplier(PlantController.PoolMapLargePlantScaleMultiplier);
                        extras.Add(go);
                    }
                }
                yield return null;
                var cam = Camera.main;
                float prevAspect = cam.aspect;
                cam.aspect = 16f / 9f;
                var tex = RenderAt(cam, 1920, 1080);
                DrawGridOverlayOnTexture(tex, cam, gm.laneLayout);
                cam.aspect = prevAspect;
                SaveJpg(tex, $"grid_{m}.jpg");
                UnityEngine.Object.DestroyImmediate(tex);
                foreach (var g in extras) if (g != null) UnityEngine.Object.Destroy(g);
            }

            // 2. Map 5 Roof motion: zombies at right (x=3.4), mid (x=0.4), left (x=-2.4) walking along curved roof
            yield return EnterStage(5, 5);
            var gm5 = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            if (gm5 != null && gm5.waveSpawner != null && basicZ != null)
            {
                gm5.waveSpawner.SpawnExtraZombie(basicZ, 0, new Vector3(3.4f, gm5.laneLayout.GetLaneFeetY(0, 3.4f), 0f));
                gm5.waveSpawner.SpawnExtraZombie(basicZ, 2, new Vector3(0.4f, gm5.laneLayout.GetLaneFeetY(2, 0.4f), 0f));
                gm5.waveSpawner.SpawnExtraZombie(basicZ, 4, new Vector3(-2.4f, gm5.laneLayout.GetLaneFeetY(4, -2.4f), 0f));
                float wEnd = Time.time + 0.6f;
                while (Time.time < wEnd) yield return null;
                var tex = RenderAt(Camera.main, 1920, 1080);
                SaveJpg(tex, "roof_5-5_motion.jpg");
                UnityEngine.Object.DestroyImmediate(tex);
            }

            // 3. Map 3-2 & 4-2 Pool wall-climb entry (climbing at t=0.25s, landed at t=1.5s)
            foreach (var (m, s) in new[] { (3, 2), (4, 2) })
            {
                yield return EnterStage(m, s);
                var gmP = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                if (gmP != null && gmP.waveSpawner != null && basicZ != null)
                {
                    gmP.waveSpawner.SpawnExtraZombie(basicZ, 0, gmP.laneLayout.GetSpawnPosition(0));
                    gmP.waveSpawner.SpawnExtraZombie(basicZ, 4, gmP.laneLayout.GetSpawnPosition(4));
                    float tClimb = Time.time + 0.25f;
                    while (Time.time < tClimb) yield return null;
                    var texC = RenderAt(Camera.main, 1920, 1080);
                    SaveJpg(texC, $"wall_{m}-{s}_climbing.jpg");
                    UnityEngine.Object.DestroyImmediate(texC);

                    float tLand = Time.time + 1.35f;
                    while (Time.time < tLand) yield return null;
                    var texL = RenderAt(Camera.main, 1920, 1080);
                    SaveJpg(texL, $"wall_{m}-{s}_landed.jpg");
                    UnityEngine.Object.DestroyImmediate(texL);
                }
            }
        }

        private static void DrawGridOverlayOnTexture(Texture2D tex, Camera cam, LaneLayout layout)
        {
            int W = tex.width, H = tex.height;
            Color32 lineCol = new Color32(255, 230, 40, 255);
            Color32 dotCol = new Color32(255, 40, 40, 255);

            void SetPx(int x, int y, Color32 c)
            {
                if (x >= 0 && x < W && y >= 0 && y < H) tex.SetPixel(x, y, c);
            }

            void DrawLine(Vector3 w0, Vector3 w1, Color32 c)
            {
                Vector3 p0 = cam.WorldToViewportPoint(w0);
                Vector3 p1 = cam.WorldToViewportPoint(w1);
                int x0 = Mathf.RoundToInt(p0.x * W), y0 = Mathf.RoundToInt(p0.y * H);
                int x1 = Mathf.RoundToInt(p1.x * W), y1 = Mathf.RoundToInt(p1.y * H);
                int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                for (int i = 0; i <= steps; i++)
                {
                    int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, (float)i / steps));
                    int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, (float)i / steps));
                    SetPx(x, y, c); SetPx(x + 1, y, c); SetPx(x, y + 1, c);
                }
            }

            // Draw cell boxes and red feet dots for all 5 lanes x 9 columns
            for (int l = 0; l < LaneLayout.LaneCount; l++)
            {
                for (int col = 0; col < layout.columnCount; col++)
                {
                    float cx = layout.GetColumnX(col);
                    float fy = layout.GetLaneFeetY(l, cx);
                    float hw = layout.columnWidth * 0.5f;
                    float yBot = fy - layout.feetAboveTileBottom;
                    float yTop = yBot + (layout.ActiveMapIndex == 3 || layout.ActiveMapIndex == 4 ? 0.80f : (layout.ActiveMapIndex == 5 ? 0.80f : layout.rowHeight));

                    DrawLine(new Vector3(cx - hw, yBot, 0f), new Vector3(cx + hw, yBot, 0f), lineCol);
                    DrawLine(new Vector3(cx - hw, yTop, 0f), new Vector3(cx + hw, yTop, 0f), lineCol);
                    DrawLine(new Vector3(cx - hw, yBot, 0f), new Vector3(cx - hw, yTop, 0f), lineCol);
                    DrawLine(new Vector3(cx + hw, yBot, 0f), new Vector3(cx + hw, yTop, 0f), lineCol);

                    Vector3 vp = cam.WorldToViewportPoint(new Vector3(cx, fy, 0f));
                    int dx0 = Mathf.RoundToInt(vp.x * W), dy0 = Mathf.RoundToInt(vp.y * H);
                    for (int dy = -5; dy <= 5; dy++)
                        for (int dx = -5; dx <= 5; dx++)
                            if (dx * dx + dy * dy <= 25) SetPx(dx0 + dx, dy0 + dy, dotCol);
                }
            }
            tex.Apply();
        }

        private static Texture2D RenderAt(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture; var prevA = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                return tex;
            }
            finally { cam.targetTexture = prevT; RenderTexture.active = prevA; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }

        private static void SaveJpg(Texture2D tex, string fileName)
        {
            byte[] jpg = tex.EncodeToJPG(78);
            File.WriteAllBytes(Path.Combine(OutputDir, fileName), jpg);
            Debug.Log($"[GridAndMotionEvidenceCapture] Saved {fileName} ({tex.width}x{tex.height}, {jpg.Length} bytes)");
        }
    }
}
