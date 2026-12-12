using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    [InitializeOnLoad]
    public static class BakedZombieIntegrationCheck
    {
        private const string Key = "PTZ.BakedIntegrationCheck";
        private static readonly MethodInfo SpawnMethod = typeof(WaveSpawner).GetMethod("SpawnZombie", BindingFlags.NonPublic | BindingFlags.Instance);
        private static IEnumerator steps;
        private static Report report;
        private static GameManager game;
        private static int frame = -1;
        [Serializable] private sealed class Report
        {
            public bool passed, aiInferenceTested, androidTested;
            public string unityVersion, error = "";
            public int stages, newTypes, stateCases, symbolCases, damageCases;
            public List<string> checks = new List<string>();
            public List<string> captures = new List<string>();
        }
        private static string Output => Environment.GetEnvironmentVariable("PTZ_INTEGRATION_OUTPUT")
            ?? Path.GetFullPath("../.utmp/main-zombie-integration");

        static BakedZombieIntegrationCheck()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false);
                bool pass = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Output, "integration-check.json"))).passed;
                if (Application.isBatchMode) EditorApplication.Exit(pass ? 0 : 1);
            };
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (report != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                    report.error += message + "\n" + stack + "\n";
            };
        }

        [MenuItem("Tools/PvZ Symbols/7. Check Legacy Art And Falling Heads")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PlantTouchZombie.Editor.PartBZombiesSelfTest.Run();
            PlantTouchZombie.Editor.PartCBossFogSelfTest.Run();
            PlantTouchZombie.Editor.LobProjectileSelfTest.Run();
            PlantTouchZombie.Editor.WaveGateSelfTest.Run();
            PlantTouchZombie.Editor.AudioSelectionSelfTest.Run();
            BakedZombieAssetBuilder.Build();
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "integration-check.json"), "{\"passed\":false}");
            EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");
            foreach (var recognizer in UnityEngine.Object.FindObjectsByType<SentisSymbolRecognizer>(FindObjectsSortMode.None)) recognizer.enabled = false;
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<TouchDrawCanvas>(FindObjectsSortMode.None)) canvas.enabled = false;
            foreach (var api in UnityEngine.Object.FindObjectsByType<ApiClient>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(api.gameObject);
            var fitter = Camera.main.GetComponent<CameraFitter2D>();
            fitter.introHoldSeconds = fitter.introPanSeconds = 0f;
            SessionState.SetBool(Key, true);
            SessionState.SetString(Key + ".Start", DateTime.UtcNow.ToString("O"));
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (DateTime.TryParse(SessionState.GetString(Key + ".Start", ""), out var start) && DateTime.UtcNow - start.ToUniversalTime() > TimeSpan.FromMinutes(4))
            {
                if (report == null) report = new Report();
                report.error += "Timed out";
                Finish(); return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount == frame) return;
            frame = Time.frameCount;
            try
            {
                if (report == null) { report = new Report { unityVersion = Application.unityVersion }; steps = Check(); }
                if (!steps.MoveNext()) Finish();
            }
            catch (Exception exception) { report.error += exception; Finish(); }
        }

        private static ZombieController Spawn(ZombieData data, int lane = 2, float x = 0f)
        {
            // This suite exercises the original baked and face-prefab fallback paths.
            var fallback = UnityEngine.Object.Instantiate(data);
            fallback.motionRig = null;
            fallback.animatedVisualPrefab = null;
            fixtures.Add(fallback);
            var z = (ZombieController)SpawnMethod.Invoke(game.waveSpawner, new object[] { fallback, lane, new Vector3(x, game.laneLayout.GetLaneY(lane), 0f) });
            z.SetSymbol(game.symbolDatabase.GetById("dash"));
            z.enabled = false;
            return z;
        }

        private static readonly List<ZombieData> fixtures = new();
        private static int HeadCount => UnityEngine.Object.FindObjectsByType<FallingZombieHead>(FindObjectsSortMode.None).Length;
        private static SymbolEntry Next(ZombieController _) => game.symbolDatabase.GetById("circle");
        private static void Clear()
        {
            game.waveSpawner.StopSpawning();
            game.waveSpawner.ClearAllZombies();
            foreach (var fixture in fixtures) UnityEngine.Object.Destroy(fixture);
            fixtures.Clear();
            foreach (var head in UnityEngine.Object.FindObjectsByType<FallingZombieHead>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(head.gameObject);
        }

        private static IEnumerator Check()
        {
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            Require(game != null, "Missing Gameplay manager");
            game.StopAllCoroutines();
            Clear();
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            Require(catalog != null && catalog.levels.Count == 30 && game.levels.Count == 30, "30-stage catalog is not active");
            var newTypes = new HashSet<ZombieType>();
            for (int i = 0; i < catalog.levels.Count; i++)
            {
                var level = catalog.levels[i];
                game.StartLevel(i);
                game.StopAllCoroutines();
                game.waveSpawner.StartLevel(level, game.laneLayout, game.impZombieData, Next);
                game.waveSpawner.StopSpawning();
                var types = level.waves.SelectMany(w => w.entries).Select(e => e.zombie).Distinct().ToArray();
                foreach (var data in types)
                {
                    Require(data != null, "Missing wave zombie in " + level.name);
                    int lane = WaveSpawner.GetValidLanesForTerrain(level.laneTerrain, data.movementTerrain, level.activeLanes)[0];
                    var zombie = Spawn(data, lane);
                    if ((int)data.zombieType >= 7)
                    {
                        newTypes.Add(data.zombieType);
                        Require(zombie.GetComponent<BakedZombieView>() != null && zombie.GetComponent<PvZSymbolZombies.ZombieSymbol>() == null,
                            "New type still uses placeholder face prefab: " + data.name);
                    }
                }
                report.stages++;
                Clear();
                yield return null;
            }
            Require(newTypes.Count == 11, "Not all 11 new zombie types occur in waves");
            report.newTypes = newTypes.Count;
            report.checks.Add("Real Gameplay loads 30 stages; WaveSpawner instantiates correct art for every wave type on valid terrain.");

            var all = AssetDatabase.FindAssets("t:ZombieData", new[] { "Assets/Data/Zombies" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ZombieData>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(d => d.zombieType).ToArray();
            foreach (var data in all.Where(d => d.bakedVisuals != null))
            {
                foreach (var state in data.bakedVisuals.states)
                {
                    if (state.hiddenSprite == null) Require(state.symbols.Length == 15 && state.symbols.All(s => s != null), "Incomplete state: " + data.name + "/" + state.name);
                    report.stateCases++;
                }
                var z = Spawn(data);
                var view = z.GetComponent<BakedZombieView>();
                foreach (var symbol in game.symbolDatabase.symbols)
                {
                    z.SetSymbol(symbol);
                    Require(view.CurrentId == symbol.id && view.Body.sprite == data.bakedVisuals.Find(view.StateName).symbols[BakedZombieVisuals.SymbolIndex(symbol.id)], "Symbol mismatch: " + data.name);
                    Require(GameplayTrace.Snapshot(z).faceSymbol == symbol.id, "Trace face mismatch: " + data.name);
                    report.symbolCases++;
                }
                Clear(); yield return null;
            }

            foreach (var data in all)
            {
                var fixture = UnityEngine.Object.Instantiate(data);
                fixture.maxHp = Mathf.Max(2, data.maxHp);
                var zombie = Spawn(fixture);
                int hp = zombie.CurrentHp, before = HeadCount;
                zombie.TakeDamage(1, Next);
                Require(zombie.CurrentHp == hp - 1 && HeadCount == before + 1 && zombie.CurrentSymbol.id == "circle", "Nonlethal hit: " + data.name);
                Require(UnityEngine.Object.FindObjectsByType<FallingZombieHead>(FindObjectsSortMode.None).Any(h => h.SymbolId == "dash"), "Old face missing: " + data.name);
                before = HeadCount;
                zombie.TakeDamage(0, Next);
                Require(HeadCount == before && zombie.CurrentHp == hp - 1, "Zero damage dropped a head");
                zombie.TakeDamage(9999, Next);
                Require(!zombie.IsAlive && HeadCount == before + 1, "Fatal hit did not drop exactly one head: " + data.name);
                zombie.TakeDamage(1, Next);
                Require(HeadCount == before + 1, "Dead zombie dropped another head");
                report.damageCases += 4;
                Clear(); UnityEngine.Object.Destroy(fixture); yield return null;
            }

            var newspaper = all.Single(d => d.zombieType == ZombieType.Newspaper);
            var pending = Spawn(newspaper);
            int heads = HeadCount;
            pending.TakeDamageImmediate(999, Next, true);
            Require(pending.IsPendingDeath && pending.IsAlive && HeadCount == heads + 1, "Lob pending death");
            pending.TakeDamage(1, Next);
            pending.CompletePendingDeath();
            pending.CompletePendingDeath();
            Require(!pending.IsAlive && HeadCount == heads + 1, "Lob dropped a second head on impact");
            Clear(); yield return null;

            var snorkel = Spawn(all.Single(d => d.zombieType == ZombieType.Snorkel));
            snorkel.SetLaneTerrain(LaneTerrain.Water,game.laneLayout); yield return null;
            Require(snorkel.GetComponent<BakedZombieView>().StateName == "submerged", "Snorkel hidden sprite");
            heads = HeadCount; int initialHp = snorkel.CurrentHp;
            snorkel.TakeDamage(1, Next);
            Require(HeadCount == heads && snorkel.CurrentHp == initialHp, "Submerged damage was not ignored");
            snorkel.StepSpecialTimersForTest(3.1f); yield return null;
            Require(snorkel.GetComponent<BakedZombieView>().StateName == "surface", "Snorkel surface sprite");
            Clear(); yield return null;

            foreach (var data in all.Where(d => d.bakedVisuals != null))
            {
                var z = Spawn(data);
                var view = z.GetComponent<BakedZombieView>();
                if (data.zombieType == ZombieType.Bungee) { z.StartBungeeDrop(); yield return null; Require(view.StateName == "airborne", "Bungee airborne"); z.StepSpecialTimersForTest(0.6f); }
                if (data.zombieType == ZombieType.Newspaper) z.TakeDamage(1, Next);
                if (data.zombieType == ZombieType.Balloon) z.TakeDamage(1, Next);
                if (data.zombieType == ZombieType.ScreenDoor) { z.TakeDamage(1, Next); yield return null; Require(view.StateName == "damage1", "Door damage1"); z.TakeDamage(1, Next); }
                if (data.zombieType == ZombieType.BossZomboss) { z.TakeDamage(13, Next); yield return null; Require(view.StateName == "damage1", "Zomboss damage1"); z.TakeDamage(7, Next); }
                yield return null;
                string expected = data.zombieType == ZombieType.Newspaper ? "angry" : data.zombieType == ZombieType.Balloon ? "grounded"
                    : data.zombieType == ZombieType.ScreenDoor || data.zombieType == ZombieType.BossZomboss ? "damage2" : data.zombieType == ZombieType.Bungee ? "landed" : BakedZombieView.SelectState(z);
                Require(view.StateName == expected, "State transition: " + data.name);
                z.SetExternalSymbolHidden(true);
                var block = new MaterialPropertyBlock(); view.Body.GetPropertyBlock(block);
                Require(block.GetFloat("_SymbolsHidden") > 0.5f, "Fog did not hide baked symbol");
                z.SetExternalSymbolHidden(false);
                Clear(); yield return null;
            }
            report.checks.Add("All 18 types drop exactly one old head per positive hit; zero, dead and submerged hits do not; lob death does not duplicate.");
            report.checks.Add("Special state transitions, 15 canonical IDs, fog hiding and resurfacing use authored PNGs.");

            // Five representative type lineups, on their actual map backgrounds.
            for (int map = 1; map <= 5; map++)
            {
                var level = catalog.FindLevel(map, 6);
                game.StartLevel(catalog.levels.IndexOf(level)); game.StopAllCoroutines();
                game.waveSpawner.StartLevel(level, game.laneLayout, game.impZombieData, Next); game.waveSpawner.StopSpawning();
                var types = catalog.levels.Where(l => l.mapIndex == map).SelectMany(l => l.waves).SelectMany(w => w.entries).Select(e => e.zombie).Distinct().ToArray();
                for (int i = 0; i < types.Length; i++) Spawn(types[i], 2 + i / 5, -2.4f + i % 5 * 1.3f);
                yield return null;
                Capture("map-" + map + "-zombies.png");
                Clear(); yield return null;
            }

            game.StartLevel(0); game.StopAllCoroutines();
            game.waveSpawner.StartLevel(catalog.levels[0], game.laneLayout, game.impZombieData, Next); game.waveSpawner.StopSpawning();
            var demoTypes = new[] { ZombieType.Basic, ZombieType.Newspaper, ZombieType.Balloon, ZombieType.ScreenDoor };
            var demos = demoTypes.Select((t, i) => Spawn(all.Single(d => d.zombieType == t), 2, -2.5f + i * 1.7f)).ToArray();
            yield return null;
            Capture("heads-before-hit.png");
            foreach (var z in demos) z.TakeDamage(1, Next);
            float until = Time.time + 0.40f;
            while (Time.time < until) yield return null;
            Capture("heads-after-damage.png");
            foreach (var z in demos) z.TakeDamage(9999, Next);
            until = Time.time + 0.48f;
            while (Time.time < until) yield return null;
            foreach (var z in demos)
                Require(Mathf.Abs(Mathf.DeltaAngle(z.GetComponent<ZombieVisualView>().Body.transform.localEulerAngles.z, 0f)) < 0.01f, "Body still falls over on death");
            Capture("heads-after-kill.png");
            report.checks.Add("Rendered before-hit, after-damage and death snapshots; dead bodies stay upright and fade while detached heads fall.");
            Clear();
        }

        private static void Capture(string file)
        {
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
            var camera = Camera.main;
            camera.GetComponent<CameraFitter2D>().ApplyFit();
            var target = RenderTexture.GetTemporary(1600, 900, 24);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(Output, file), texture.EncodeToPNG()); report.captures.Add(file);
            }
            finally
            {
                camera.targetTexture = previous; RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(texture); RenderTexture.ReleaseTemporary(target);
            }
        }
        private static void Require(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }
        private static void Finish()
        {
            report.passed = string.IsNullOrEmpty(report.error);
            File.WriteAllText(Path.Combine(Output, "integration-check.json"), JsonUtility.ToJson(report, true));
            report = null; steps = null;
            EditorApplication.isPlaying = false;
        }
    }
}
