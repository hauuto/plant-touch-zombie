using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class PartBZombiesSelfTest
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PART B: SPECIAL ZOMBIES & MID-FIELD SPAWN SELF TEST ===");
            sb.AppendLine("Case | Details | Result");
            int failures = 0;

            void Record(string name, string details, bool pass)
            {
                if (!pass) failures++;
                sb.AppendLine($"{name} | {details} | {(pass ? "PASS" : "FAIL")}");
            }

            var cleanup = new List<GameObject>();
            var cleanupAssets = new List<ScriptableObject>();
            var symA = new SymbolEntry { id = "circle", labelVi = "tròn", introducedAtLevel = 1 };
            var symB = new SymbolEntry { id = "wave", labelVi = "gợn sóng", introducedAtLevel = 1 };

            ZombieData MakeData(ZombieType type, int hp, float speed, ZombieMovementTerrain terrain, float[] smash = null)
            {
                var d = ScriptableObject.CreateInstance<ZombieData>();
                d.zombieType = type;
                d.maxHp = hp;
                d.speedMultiplier = speed;
                d.movementTerrain = terrain;
                d.symbolChainLength = 1;
                d.smashPhases = smash ?? new float[0];
                cleanupAssets.Add(d);
                return d;
            }

            ZombieController MakeZombie(ZombieData d, int lane, float x, LaneTerrain lt = LaneTerrain.Land)
            {
                var go = new GameObject("TestZ_" + d.zombieType);
                go.transform.position = new Vector3(x, 0f, 0f);
                cleanup.Add(go);
                var zc = go.AddComponent<ZombieController>();
                zc.Initialize(d, lane, 0.5f, -4.75f, 10, symA, _ => symB);
                zc.SetLaneTerrain(lt,go.AddComponent<LaneLayout>());
                return zc;
            }

            // 1. Newspaper: 1st drawn stroke breaks paper -> speed 0.7 -> 1.8
            {
                var d = MakeData(ZombieType.Newspaper, 3, 0.7f, ZombieMovementTerrain.Land);
                var z = MakeZombie(d, 0, 2f);
                float before = z.EffectiveSpeedMultiplier;
                z.TakeDamage(1, _ => symB);
                float after = z.EffectiveSpeedMultiplier;
                bool pass = Mathf.Approximately(before, 0.7f) && z.IsNewspaperBroken && Mathf.Approximately(after, 1.8f);
                Record("1. Newspaper breaks on 1st drawn stroke -> speed 0.7 to 1.8", $"before={before}, after={after}", pass);
            }

            // 2. ScreenDoor: immune to splash & secondary multi-target, still takes direct hit
            {
                var d = MakeData(ZombieType.ScreenDoor, 4, 0.6f, ZombieMovementTerrain.Land);
                var z = MakeZombie(d, 1, 2f);
                bool immuneFlag = z.IsImmuneToSplashAndMultiTarget;
                z.TakeDamage(1, _ => symB);
                bool pass = immuneFlag && z.CurrentHp == 3;
                Record("2. ScreenDoor flagged splash/multi-target immune & takes direct hit", $"immune={immuneFlag}, hpAfterDirect={z.CurrentHp}", pass);
            }

            // 3. Walking on shore does not consume any of the first dive.
            {
                var d = MakeData(ZombieType.Snorkel, 3, 0.7f, ZombieMovementTerrain.Water);
                var z = MakeZombie(d, 2, 3f, LaneTerrain.Water);
                bool initialUp = !z.IsSubmerged && z.IsTargetable;
                z.transform.position = Vector3.zero;
                z.StepSpecialTimersForTest(2.99f);
                bool subState = z.IsSubmerged && !z.IsTargetable && !z.IsSymbolVisible;
                bool dmgBlocked = !z.TakeDamage(2, _ => symB) && z.CurrentHp == 3;
                Record("3. Snorkel submerged -> not targetable, hidden symbol, immune to damage",
                    $"up={initialUp}, sub={subState}, hp={z.CurrentHp}", initialUp && subState && dmgBlocked);
            }

            // 4. Snorkel: surfaces after 3s submerged -> IsTargetable=true & takes damage again
            {
                var d = MakeData(ZombieType.Snorkel, 3, 0.7f, ZombieMovementTerrain.Water);
                var z = MakeZombie(d, 2, 2f, LaneTerrain.Water);
                z.StepSpecialTimersForTest(.1f); // submerged
                bool surfacedEvent = false;
                z.OnSurfaced += _ => surfacedEvent = true;
                z.StepSpecialTimersForTest(3.1f); // surfaced
                bool upAgain = !z.IsSubmerged && z.IsTargetable && surfacedEvent;
                z.TakeDamage(1, _ => symB);
                Record("4. Snorkel resurfaces after 3s -> targetable & takes damage",
                    $"upAgain={upAgain}, hp={z.CurrentHp}", upAgain && z.CurrentHp == 2);
            }

            // 5. Balloon over Land lane: 1st hit pops balloon -> becomes Land walking zombie keeping remaining HP
            {
                var d = MakeData(ZombieType.Balloon, 2, 0.9f, ZombieMovementTerrain.Flying);
                var z = MakeZombie(d, 0, 2f, LaneTerrain.Land);
                bool startFly = z.RuntimeMovementTerrain == ZombieMovementTerrain.Flying;
                z.TakeDamage(1, _ => symB);
                bool afterLand = z.IsBalloonPopped && z.CurrentHp == 1 && z.RuntimeMovementTerrain == ZombieMovementTerrain.Land;
                Record("5. Balloon popped over Land -> Land zombie with 1 HP",
                    $"startFly={startFly}, popped={z.IsBalloonPopped}, terrain={z.RuntimeMovementTerrain}, hp={z.CurrentHp}", startFly && afterLand);
            }

            // 6. Balloon over Water lane: 1st hit pops balloon -> becomes Water zombie
            {
                var d = MakeData(ZombieType.Balloon, 2, 0.9f, ZombieMovementTerrain.Flying);
                var z = MakeZombie(d, 2, 2f, LaneTerrain.Water);
                z.TakeDamage(1, _ => symB);
                bool pass = z.IsBalloonPopped && z.CurrentHp == 1 && z.RuntimeMovementTerrain == ZombieMovementTerrain.Water;
                Record("6. Balloon popped over Water lane -> Water zombie with 1 HP",
                    $"popped={z.IsBalloonPopped}, terrain={z.RuntimeMovementTerrain}, hp={z.CurrentHp}", pass);
            }

            // 7. BombCart explosion kills nearby non-boss zombies within 1 lane & 1 colWidth
            {
                var cartD = MakeData(ZombieType.BombCart, 5, 0.5f, ZombieMovementTerrain.Land);
                var basicD = MakeData(ZombieType.Basic, 2, 0.7f, ZombieMovementTerrain.Land);
                var cart = MakeZombie(cartD, 2, 1.0f);
                var nearSame = MakeZombie(basicD, 2, 1.5f);
                var nearAdj = MakeZombie(basicD, 3, 0.4f);
                var farZ = MakeZombie(basicD, 2, 3.0f);
                var list = new List<ZombieController> { cart, nearSame, nearAdj, farZ };
                int killed = WaveSpawner.ResolveBombCartExplosion(list, cart.LaneIndex, cart.transform.position.x, 0.8f, cart);
                bool pass = killed == 2 && !nearSame.IsAlive && !nearAdj.IsAlive && farZ.IsAlive;
                Record("7. BombCart explosion kills 2 nearby zombies, leaves far zombie alive",
                    $"killed={killed}, farAlive={farZ.IsAlive}", pass);
            }

            // 8. BombCart explosion does NOT kill Boss
            {
                var cartD = MakeData(ZombieType.BombCart, 5, 0.5f, ZombieMovementTerrain.Land);
                var bossD = MakeData(ZombieType.Gargantuar, 16, 0.2f, ZombieMovementTerrain.Land, new[] { 0.7f });
                var cart = MakeZombie(cartD, 2, 1.0f);
                var boss = MakeZombie(bossD, 2, 1.2f);
                var list = new List<ZombieController> { cart, boss };
                int killed = WaveSpawner.ResolveBombCartExplosion(list, cart.LaneIndex, cart.transform.position.x, 0.8f, cart);
                bool pass = killed == 0 && boss.IsAlive && boss.CurrentHp == 16;
                Record("8. BombCart explosion does NOT kill boss", $"killed={killed}, bossHp={boss.CurrentHp}", pass);
            }

            // 9. Bungee drop completes in 0.5s and fires OnBungeeLanded to spawn 1 Imp
            {
                var bData = MakeData(ZombieType.Bungee, 2, 0.7f, ZombieMovementTerrain.Land);
                var bungee = MakeZombie(bData, 1, 0f);
                bool landedFired = false;
                bungee.OnBungeeLanded += _ => landedFired = true;
                bungee.StartBungeeDrop(3.0f);
                bungee.StepSpecialTimersForTest(0.25f);
                bool midAir = !landedFired && bungee.transform.position.y > 0.1f;
                bungee.StepSpecialTimersForTest(0.30f);
                bool landed = landedFired && Mathf.Abs(bungee.transform.position.y) < 0.01f;
                Record("9. Bungee drops in 0.5s and triggers OnBungeeLanded (spawns Imp)",
                    $"midAir={midAir}, landed={landed}", midAir && landed);
            }

            // 10. M4S5 asset has MidField Imp entries & M5S2 asset has MidField Bungee entries
            {
                var m45 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map4/M4S5.asset");
                var m52 = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map5/M5S2.asset");
                int m45Mid = 0, m52Mid = 0;
                if (m45 != null) foreach (var w in m45.waves) foreach (var e in w.entries) if (e.spawnMode == SpawnMode.MidField) m45Mid += e.count;
                if (m52 != null) foreach (var w in m52.waves) foreach (var e in w.entries) if (e.spawnMode == SpawnMode.MidField) m52Mid += e.count;
                bool pass = m45Mid == 4 && m52Mid == 5;
                Record("10. M4S5 (4 Imps) & M5S2 (5 Bungees) configured with SpawnMode.MidField",
                    $"m45Mid={m45Mid} (exp 4), m52Mid={m52Mid} (exp 5)", pass);
            }

            sb.AppendLine($"=== PARTB_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            foreach (var go in cleanup) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            foreach (var a in cleanupAssets) if (a != null) UnityEngine.Object.DestroyImmediate(a);

            string outPath = ParseArg("-partBTestOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }
            if (failures > 0) UnityEditor.EditorApplication.Exit(1);
        }

        private static string ParseArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == flag) return args[i + 1];
            return null;
        }
    }
}
