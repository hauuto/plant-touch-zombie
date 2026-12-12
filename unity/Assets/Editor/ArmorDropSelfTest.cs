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

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test + real-play Conehead evidence capture for AG-18 Task 3 (L3 Armor Drop).
    /// Run test: -executeMethod PlantTouchZombie.Editor.ArmorDropSelfTest.Run
    /// Run evidence: -executeMethod PlantTouchZombie.Editor.ArmorDropSelfTest.CaptureConeheadEvidence
    /// </summary>
    [InitializeOnLoad]
    public static class ArmorDropSelfTest
    {
        private const string RunningKey = "PTZ_AG18_ArmorCapRunning";
        private static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
        private static int _lastFrame = -1;
        private static bool _started;

        static ArmorDropSelfTest()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnState;
        }

        [MenuItem("PlantTouchZombie/Configure ArmorDrop Sprites")]
        public static void ConfigureSprites()
        {
            string dir = "Assets/Resources/ArmorDrops";
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { dir });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    if (ti.textureType != TextureImporterType.Sprite)
                    {
                        ti.textureType = TextureImporterType.Sprite;
                        ti.spriteImportMode = SpriteImportMode.Single;
                        ti.alphaIsTransparency = true;
                        ti.mipmapEnabled = false;
                        ti.SaveAndReimport();
                    }
                }
            }
        }

        [MenuItem("PlantTouchZombie/Run Armor Drop Self-Test")]
        public static void Run()
        {
            ConfigureSprites();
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

            var symA = new SymbolEntry { id = "dash", labelVi = "Gạch ngang" };
            var symB = new SymbolEntry { id = "circle", labelVi = "Tròn" };

            // C1: All 5 armor drop sprites + unarmored body sprite exist in Resources/ArmorDrops
            {
                string[] paths = { "ArmorDrops/Armor_Cone", "ArmorDrops/Armor_Bucket", "ArmorDrops/Armor_Helmet", "ArmorDrops/Armor_ScreenDoor", "ArmorDrops/Armor_Newspaper", "ArmorDrops/Unarmored_BasicBody" };
                int loaded = 0;
                foreach (var p in paths) if (Resources.Load<Sprite>(p) != null) loaded++;
                Check("C1_ArmorResourcesLoaded", loaded == paths.Length, $"loaded={loaded}/{paths.Length}");
            }

            // C2: Conehead (maxHp=3, breakHp=2): drops once on 1st hit, does NOT drop twice on 2nd hit, keeps symbol valid
            {
                var d = ScriptableObject.CreateInstance<ZombieData>();
                d.zombieType = ZombieType.Conehead; d.maxHp = 3; d.speedMultiplier = 1f;
                var go = new GameObject("TestConehead");
                var z = go.AddComponent<ZombieController>();
                int dropCount = 0;
                z.OnArmorDropped += _ => dropCount++;
                z.Initialize(d, 2, 0.5f, -4.75f, 60, symA, _ => symB);

                bool before = !z.ArmorDropped && dropCount == 0;
                z.TakeDamage(1, _ => symB); // hp 3 -> 2 (armor breaks!)
                bool after1 = z.ArmorDropped && dropCount == 1 && z.CurrentHp == 2 && z.CurrentSymbol != null && z.CurrentSymbol.id == "circle";
                z.TakeDamage(1, _ => symA); // hp 2 -> 1 (must NOT drop twice)
                bool after2 = z.ArmorDropped && dropCount == 1 && z.CurrentHp == 1 && z.CurrentSymbol != null;

                Check("C2_ConeheadDropsOnceAndKeepsSymbol", before && after1 && after2,
                    $"before={before}, after1={after1}, after2={after2}, drops={dropCount}, sym={z.CurrentSymbol?.id}");
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(d);
                foreach (var f in UnityEngine.Object.FindObjectsByType<FallingArmorPiece>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(f.gameObject);
            }

            // C3: Buckethead (maxHp=5, breakHp=2): light hit (5->4, 4->3) does NOT drop; 3rd hit (3->2) drops ONCE
            {
                var d = ScriptableObject.CreateInstance<ZombieData>();
                d.zombieType = ZombieType.Buckethead; d.maxHp = 5; d.speedMultiplier = 1f;
                var go = new GameObject("TestBuckethead");
                var z = go.AddComponent<ZombieController>();
                int dropCount = 0;
                z.OnArmorDropped += _ => dropCount++;
                z.Initialize(d, 2, 0.5f, -4.75f, 60, symA, _ => symB);

                z.TakeDamage(1, _ => symB); // hp 4 -> no drop
                bool noDropAt4 = !z.ArmorDropped && dropCount == 0;
                z.TakeDamage(1, _ => symA); // hp 3 -> no drop
                bool noDropAt3 = !z.ArmorDropped && dropCount == 0;
                z.TakeDamage(1, _ => symB); // hp 2 -> drops!
                bool dropAt2 = z.ArmorDropped && dropCount == 1;
                z.TakeDamage(1, _ => symA); // hp 1 -> still 1
                bool still1 = dropCount == 1;

                Check("C3_BucketheadOnlyDropsAtArmorBreak", noDropAt4 && noDropAt3 && dropAt2 && still1,
                    $"no4={noDropAt4}, no3={noDropAt3}, drop2={dropAt2}, drops={dropCount}");
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(d);
                foreach (var f in UnityEngine.Object.FindObjectsByType<FallingArmorPiece>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(f.gameObject);
            }

            // C4: Football (6), ScreenDoor (4), Newspaper (3) all drop exactly once at break threshold
            {
                bool allOk = true;
                foreach (var (zt, hp) in new[] { (ZombieType.Football, 6), (ZombieType.ScreenDoor, 4), (ZombieType.Newspaper, 3) })
                {
                    var d = ScriptableObject.CreateInstance<ZombieData>();
                    d.zombieType = zt; d.maxHp = hp; d.speedMultiplier = 1f;
                    var go = new GameObject("Test_" + zt);
                    var z = go.AddComponent<ZombieController>();
                    int drops = 0;
                    z.OnArmorDropped += _ => drops++;
                    z.Initialize(d, 2, 0.5f, -4.75f, 60, symA, _ => symB);
                    for (int h = 0; h < hp - 1; h++) z.TakeDamage(1, _ => symB);
                    if (!z.ArmorDropped || drops != 1) allOk = false;
                    UnityEngine.Object.DestroyImmediate(go);
                    UnityEngine.Object.DestroyImmediate(d);
                }
                foreach (var f in UnityEngine.Object.FindObjectsByType<FallingArmorPiece>(FindObjectsSortMode.None))
                    UnityEngine.Object.DestroyImmediate(f.gameObject);
                Check("C4_FootballScreenDoorNewspaperDropOnce", allOk, $"allOk={allOk}");
            }

            // C5: Basic (unarmored) zombie NEVER drops armor
            {
                var d = ScriptableObject.CreateInstance<ZombieData>();
                d.zombieType = ZombieType.Basic; d.maxHp = 2; d.speedMultiplier = 1f;
                var go = new GameObject("TestBasic");
                var z = go.AddComponent<ZombieController>();
                int drops = 0;
                z.OnArmorDropped += _ => drops++;
                z.Initialize(d, 2, 0.5f, -4.75f, 60, symA, _ => symB);
                z.TakeDamage(1, _ => symB);
                z.TakeDamage(1, _ => symA);
                Check("C5_BasicZombieNeverDropsArmor", !z.ArmorDropped && drops == 0, $"dropped={z.ArmorDropped}, drops={drops}");
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(d);
            }

            Debug.Log($"[ArmorDropSelfTest] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }

        [MenuItem("PlantTouchZombie/AG-18 Capture Conehead Armor Drop Evidence")]
        public static void CaptureConeheadEvidence()
        {
            ConfigureSprites();
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RunningKey, false)) return;
            SessionState.SetBool(RunningKey, false);
            _started = false;
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying || _lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            if (!_started) { _started = true; Steps.Clear(); Steps.Push(CaptureConeheadRoutine()); }
            while (Steps.Count > 0)
            {
                var c = Steps.Peek();
                if (!c.MoveNext()) { Steps.Pop(); continue; }
                if (c.Current is IEnumerator n) { Steps.Push(n); continue; }
                return;
            }
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator CaptureConeheadRoutine()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "evidence", "ag18"));
            Directory.CreateDirectory(outDir);

            Time.timeScale = 1f;
            GameSession.ClearSelectedHeroPlants();
            GameSession.SelectedMapIndex = 1;
            GameSession.SelectedStageIndex = 2;
            GameSession.SelectedLevelIndex = 1;
            GameSession.HasExplicitSelection = true;

            var op = SceneManager.LoadSceneAsync("Gameplay");
            while (op != null && !op.isDone) yield return null;
            yield return null;
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(api.gameObject);
            var rec = UnityEngine.Object.FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (rec != null) rec.enabled = false;

            float waitEnd = Time.time + 3.6f;
            while (Time.time < waitEnd) yield return null;

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var coneData = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Conehead.asset");
            if (gm != null && gm.waveSpawner != null && coneData != null)
            {
                var z = gm.waveSpawner.SpawnExtraZombie(coneData, 2, new Vector3(0.5f, gm.laneLayout.GetLaneY(2), 0f));
                yield return null;
                SaveCamJpg(Path.Combine(outDir, "armor_conehead_before.jpg"));

                if (z != null)
                {
                    z.TakeDamage(1, null);
                    float tDrop = Time.time + 0.18f;
                    while (Time.time < tDrop) yield return null;
                    SaveCamJpg(Path.Combine(outDir, "armor_conehead_dropping.jpg"));

                    float tAfter = Time.time + 1.05f;
                    while (Time.time < tAfter) yield return null;
                    SaveCamJpg(Path.Combine(outDir, "armor_conehead_after.jpg"));
                }
            }
        }

        private static void SaveCamJpg(string path)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture; var prevA = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                byte[] jpg = tex.EncodeToJPG(82);
                File.WriteAllBytes(path, jpg);
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"[ArmorDropSelfTest] Saved {Path.GetFileName(path)} ({jpg.Length} bytes)");
            }
            finally { cam.targetTexture = prevT; RenderTexture.active = prevA; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }
}
