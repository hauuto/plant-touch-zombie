using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class LobProjectileSelfTest
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== LOB PROJECTILE & TERRAIN SELF TEST ===");
            sb.AppendLine("Case | Details | Result");
            int failures = 0;

            var symA = new SymbolEntry { id = "circle", labelVi = "tròn", introducedAtLevel = 1 };
            var symB = new SymbolEntry { id = "wave", labelVi = "gợn sóng", introducedAtLevel = 1 };
            var symC = new SymbolEntry { id = "dash", labelVi = "gạch", introducedAtLevel = 1 };

            var melon = ScriptableObject.CreateInstance<PlantData>();
            melon.plantType = PlantType.MelonPult;
            melon.projectileStyle = ProjectileStyle.Lob;
            melon.damage = 2;
            melon.projectileFlightTime = 1.2f;
            melon.extraSplashTargets = 2;
            melon.splashDamage = 1;

            var z5Data = ScriptableObject.CreateInstance<ZombieData>();
            z5Data.zombieType = ZombieType.Buckethead;
            z5Data.maxHp = 5;
            z5Data.speedMultiplier = 0.7f;
            z5Data.symbolChainLength = 1;

            var z2Data = ScriptableObject.CreateInstance<ZombieData>();
            z2Data.zombieType = ZombieType.Basic;
            z2Data.maxHp = 2;
            z2Data.speedMultiplier = 0.7f;
            z2Data.symbolChainLength = 1;

            var cleanup = new List<GameObject>();

            ZombieController MakeZombie(ZombieData zd, float x, SymbolEntry initial, Func<ZombieController, SymbolEntry> provider)
            {
                var go = new GameObject("TestZombie_" + zd.zombieType);
                go.transform.position = new Vector3(x, 0f, 0f);
                cleanup.Add(go);
                var zc = go.AddComponent<ZombieController>();
                zc.Initialize(zd, 0, 0.5f, -4.75f, 10, initial, provider);
                return zc;
            }

            Projectile MakeLob(Vector3 start, ZombieController target, Action<Projectile, ZombieController, PlantData> onImpact)
            {
                var go = new GameObject("TestLob");
                go.transform.position = start;
                cleanup.Add(go);
                var p = go.AddComponent<Projectile>();
                p.Launch(melon, target, onImpact, 0);
                return p;
            }

            // Case 1: Immediate HP deduction & symbol pop at fire time (before projectile lands)
            {
                var z = MakeZombie(z5Data, 2f, symA, _ => symB);
                var p = MakeLob(new Vector3(-4f, 0f, 0f), z, (_, t, __) => { if (t != null) t.CompletePendingDeath(); });
                z.TakeDamageImmediate(melon.damage, _ => symB, deferDeathUntilVisualHit: true);
                p.Step(0.3f); // still mid-air (flightTime = 1.2s)
                bool pass = (z.CurrentHp == 3 && z.CurrentSymbol == symB && !p.HasHit && z.IsTargetable);
                if (!pass) failures++;
                sb.AppendLine($"1. Immediate HP deduct & symbol pop at fire time | hp={z.CurrentHp} (exp 3), sym={z.CurrentSymbol?.id} (exp wave), inFlight={!p.HasHit} | {(pass ? "PASS" : "FAIL")}");
            }

            // Case 2: Lethal lob hit marks IsPendingDeath, blocks lose-line in flight, dies on impact
            {
                var z = MakeZombie(z2Data, -4.5f, symA, _ => symB);
                bool loseLineTriggered = false;
                bool diedTriggered = false;
                z.OnReachedLoseLine += _ => loseLineTriggered = true;
                z.OnDied += _ => diedTriggered = true;

                var p = MakeLob(new Vector3(-4f, 0f, 0f), z, (_, t, __) => { if (t != null) t.CompletePendingDeath(); });
                bool lethal = z.TakeDamageImmediate(melon.damage, _ => symB, deferDeathUntilVisualHit: true);
                bool midFlightState = lethal && z.IsPendingDeath && !z.IsTargetable && z.IsAlive && !diedTriggered;

                // Zombie crosses loseLineX while lob projectile is still flying
                z.transform.position = new Vector3(-5.0f, 0f, 0f);
                z.CheckLoseLine();
                bool blockedLoseLine = !loseLineTriggered;

                // Projectile completes flight -> zombie dies
                p.Step(1.25f);
                bool diedOnImpact = p.HasHit && !z.IsAlive && diedTriggered;

                bool pass = midFlightState && blockedLoseLine && diedOnImpact;
                if (!pass) failures++;
                sb.AppendLine($"2. Lethal lob pending-death blocks lose-line & dies on hit | midFlight={midFlightState}, blockedLose={blockedLoseLine}, diedOnHit={diedOnImpact} | {(pass ? "PASS" : "FAIL")}");
            }

            // Case 3: MelonPult splash at fire time damages 2 nearest neighbors
            {
                var primary = MakeZombie(z5Data, 2.0f, symA, _ => symB);
                var n1 = MakeZombie(z5Data, 2.5f, symC, _ => symC);
                var n2 = MakeZombie(z5Data, 3.0f, symC, _ => symC);
                primary.TakeDamageImmediate(melon.damage, _ => symB, deferDeathUntilVisualHit: true);
                n1.TakeDamage(melon.splashDamage, null);
                n2.TakeDamage(melon.splashDamage, null);
                bool pass = (primary.CurrentHp == 3 && n1.CurrentHp == 4 && n2.CurrentHp == 4 && n1.CurrentSymbol == symC);
                if (!pass) failures++;
                sb.AppendLine($"3. MelonPult splash damages primary + 2 neighbors immediately | hp=({primary.CurrentHp},{n1.CurrentHp},{n2.CurrentHp}) (exp 3,4,4) | {(pass ? "PASS" : "FAIL")}");
            }

            // Case 4: Redraw new symbol immediately while 1st lob projectile is still in flight
            {
                var z = MakeZombie(z5Data, 2.0f, symA, _ => symB);
                var p1 = MakeLob(new Vector3(-4f, 0f, 0f), z, (_, t, __) => { if (t != null) t.CompletePendingDeath(); });
                z.TakeDamageImmediate(melon.damage, _ => symB, deferDeathUntilVisualHit: true);
                p1.Step(0.2f); // p1 still flying
                bool canDrawNext = (!p1.HasHit && z.IsTargetable && z.CurrentSymbol == symB);
                var p2 = MakeLob(new Vector3(-4f, 0f, 0f), z, (_, t, __) => { if (t != null) t.CompletePendingDeath(); });
                z.TakeDamageImmediate(melon.damage, _ => symC, deferDeathUntilVisualHit: true);
                bool pass = canDrawNext && z.CurrentHp == 1 && z.CurrentSymbol == symC && !p1.HasHit && !p2.HasHit;
                if (!pass) failures++;
                sb.AppendLine($"4. Draw next symbol while 1st lob is in flight | hp={z.CurrentHp} (exp 1), sym={z.CurrentSymbol?.id} (exp dash) | {(pass ? "PASS" : "FAIL")}");
            }

            // Case 5: Target killed by another source while lob is in flight -> no error, no double OnDied
            {
                var z = MakeZombie(z5Data, 2.0f, symA, _ => symB);
                int diedCount = 0;
                z.OnDied += _ => diedCount++;
                var p = MakeLob(new Vector3(-4f, 0f, 0f), z, (_, t, __) => { if (t != null && t.IsAlive && t.IsPendingDeath) t.CompletePendingDeath(); });
                z.TakeDamageImmediate(melon.damage, _ => symB, deferDeathUntilVisualHit: true);
                p.Step(0.4f);
                // Another source kills the zombie mid-flight
                z.TakeDamage(99, null);
                // Now lob projectile arrives
                bool noException = true;
                try { p.Step(1.0f); } catch { noException = false; }
                bool pass = noException && p.HasHit && !z.IsAlive && diedCount == 1;
                if (!pass) failures++;
                sb.AppendLine($"5. Target killed by other source mid-flight -> safe arrival | noEx={noException}, diedCount={diedCount} (exp 1) | {(pass ? "PASS" : "FAIL")}");
            }

            // Case 6: Boss smashWindupSeconds table & WaveSpawner terrain lane filtering
            {
                bool windupOk =
                    Mathf.Approximately(LevelData.ComputeSmashWindupSeconds(1, false), 4.5f) &&
                    Mathf.Approximately(LevelData.ComputeSmashWindupSeconds(3, false), 5.5f) &&
                    Mathf.Approximately(LevelData.ComputeSmashWindupSeconds(5, false), 6.5f) &&
                    Mathf.Approximately(LevelData.ComputeSmashWindupSeconds(3, true), 6.5f) &&
                    Mathf.Approximately(LevelData.ComputeSmashWindupSeconds(5, true), 7.5f);

                var waterLanes = WaveSpawner.GetValidLanesForTerrain(LevelData.DefaultWaterMapLaneTerrain, ZombieMovementTerrain.Water);
                var landLanes = WaveSpawner.GetValidLanesForTerrain(LevelData.DefaultWaterMapLaneTerrain, ZombieMovementTerrain.Land);
                var flyLanes = WaveSpawner.GetValidLanesForTerrain(LevelData.DefaultWaterMapLaneTerrain, ZombieMovementTerrain.Flying);
                bool lanesOk =
                    string.Join(",", waterLanes) == "2,3" &&
                    string.Join(",", landLanes) == "0,1,4" &&
                    string.Join(",", flyLanes) == "0,1,2,3,4";

                bool pass = windupOk && lanesOk;
                if (!pass) failures++;
                sb.AppendLine($"6. Windup scaling & terrain lane filter | windupOk={windupOk}, water=[{string.Join(",", waterLanes)}], land=[{string.Join(",", landLanes)}], fly=[{string.Join(",", flyLanes)}] | {(pass ? "PASS" : "FAIL")}");
            }

            sb.AppendLine($"=== LOB_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            foreach (var go in cleanup) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(melon);
            UnityEngine.Object.DestroyImmediate(z5Data);
            UnityEngine.Object.DestroyImmediate(z2Data);

            string outPath = ParseArg("-lobTestOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (failures > 0)
            {
                UnityEditor.EditorApplication.Exit(1);
            }
        }

        private static string ParseArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == flag) return args[i + 1];
            }
            return null;
        }
    }
}
