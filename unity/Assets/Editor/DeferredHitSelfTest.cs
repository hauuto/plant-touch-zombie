using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-13 Branch B (damage-on-impact for Straight & Lob projectiles).
    /// Run via: -executeMethod PlantTouchZombie.Editor.DeferredHitSelfTest.Run -deferredTestOut path
    /// </summary>
    public static class DeferredHitSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Deferred Hit Self-Test")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                sb.AppendLine(line);
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            var cleanup = new List<GameObject>();
            var symA = new SymbolEntry { id = "circle", labelVi = "tròn", introducedAtLevel = 1 };
            var symB = new SymbolEntry { id = "wave", labelVi = "gợn sóng", introducedAtLevel = 1 };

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

            var snorkelData = ScriptableObject.CreateInstance<ZombieData>();
            snorkelData.zombieType = ZombieType.Snorkel;
            snorkelData.maxHp = 2;
            snorkelData.speedMultiplier = 0.7f;
            snorkelData.movementTerrain = ZombieMovementTerrain.Water;
            snorkelData.symbolChainLength = 1;

            var melon = ScriptableObject.CreateInstance<PlantData>();
            melon.plantType = PlantType.MelonPult;
            melon.projectileStyle = ProjectileStyle.Lob;
            melon.damage = 2;
            melon.projectileFlightTime = 1.2f;
            melon.extraSplashTargets = 1;
            melon.splashDamage = 1;

            ZombieController MakeZombie(ZombieData zd, float x, int lane = 0)
            {
                var go = new GameObject("DeferredTestZombie_" + zd.zombieType);
                go.transform.position = new Vector3(x, lane * -1f, 0f);
                cleanup.Add(go);
                var zc = go.AddComponent<ZombieController>();
                zc.Initialize(zd, lane, 0.5f, -4.75f, 10, symA, _ => symB);
                return zc;
            }

            Projectile LaunchDeferred(PlantData pd, Vector3 start, ZombieController target, Action<Projectile, ZombieController, PlantData> onImpact)
            {
                target.AddPendingDamage(pd.damage);
                var go = new GameObject("DeferredProj_" + pd.plantType);
                go.transform.position = start;
                cleanup.Add(go);
                var p = go.AddComponent<Projectile>();
                p.Launch(pd, target, (pr, t, d) =>
                {
                    if (t != null && d != null) t.ClearPendingDamage(d.damage);
                    onImpact?.Invoke(pr, t, d);
                }, 0);
                return p;
            }

            try
            {
                // C1: Lob shot does NOT deduct HP or change symbol while in flight; applies ONLY on impact
                {
                    var z = MakeZombie(z5Data, 2f);
                    var p = LaunchDeferred(melon, new Vector3(-4f, 0f, 0f), z, (_, t, d) =>
                    {
                        if (t != null && t.IsTargetable) t.TakeDamage(d.damage, _ => symB);
                    });

                    p.Step(0.5f); // mid-flight (flightTime=1.2s)
                    bool unchangedMidFlight = !p.HasHit && z.CurrentHp == 5 && z.CurrentSymbol == symA && z.PendingIncomingDamage == 2;

                    p.Step(0.8f); // lands
                    bool appliedOnImpact = p.HasHit && z.CurrentHp == 3 && z.CurrentSymbol == symB && z.PendingIncomingDamage == 0;
                    Check("C1_DamageAndSymbolOnlyOnImpact", unchangedMidFlight && appliedOnImpact,
                        $"midFlightOk={unchangedMidFlight}, impactOk={appliedOnImpact} (hp={z.CurrentHp}, sym={z.CurrentSymbol?.id}, pending={z.PendingIncomingDamage})");
                }

                // C2: Target dies before projectile lands -> miss, no double OnDied, pending cleared
                {
                    var z = MakeZombie(z2Data, 2f);
                    int diedCount = 0;
                    z.OnDied += _ => diedCount++;
                    bool hitApplied = false;
                    var p = LaunchDeferred(melon, new Vector3(-4f, 0f, 0f), z, (_, t, d) =>
                    {
                        if (t != null && t.IsTargetable)
                        {
                            t.TakeDamage(d.damage, _ => symB);
                            hitApplied = true;
                        }
                    });

                    p.Step(0.4f);
                    z.TakeDamage(99, null); // killed by another source mid-flight
                    p.Step(0.9f); // projectile arrives at dead target
                    bool ok = p.HasHit && !hitApplied && diedCount == 1 && z.PendingIncomingDamage == 0;
                    Check("C2_MissWhenTargetDiesInFlight", ok, $"hitApplied={hitApplied}, diedCount={diedCount}, pending={z.PendingIncomingDamage}");
                }

                // C3: Target submerges (Snorkel) before projectile arrives -> miss, HP unchanged, pending cleared
                {
                    var z = MakeZombie(snorkelData, 2f, lane: 2);
                    z.SetLaneTerrain(LaneTerrain.Water,z.gameObject.AddComponent<LaneLayout>());
                    z.StepSpecialTimersForTest(3.05f);
                    bool hitApplied = false;
                    var p = LaunchDeferred(melon, new Vector3(-4f, -2f, 0f), z, (_, t, d) =>
                    {
                        if (t != null && t.IsTargetable)
                        {
                            t.TakeDamage(d.damage, _ => symB);
                            hitApplied = true;
                        }
                    });

                    p.Step(0.4f);
                    z.StepSpecialTimersForTest(SubmergeCycle.SnorkelSurfaceSeconds); // Snorkel submerges mid-flight
                    bool submerged = z.IsSubmerged && !z.IsTargetable;
                    p.Step(0.9f); // arrives while submerged
                    bool ok = submerged && p.HasHit && !hitApplied && z.CurrentHp == snorkelData.maxHp && z.PendingIncomingDamage == 0;
                    Check("C3_MissWhenSnorkelSubmergesInFlight", ok,
                        $"submerged={submerged}, hitApplied={hitApplied}, hp={z.CurrentHp}, pending={z.PendingIncomingDamage}");
                }

                // C4: Overkill prevention via HasLethalPendingDamage; real CurrentHp unchanged for WaveGate
                {
                    var z = MakeZombie(z2Data, 2f);
                    z.AddPendingDamage(2); // lethal melon in flight
                    bool flaggedLethal = z.HasLethalPendingDamage;
                    bool realHpUnchanged = z.CurrentHp == 2 && z.IsAlive;
                    // WaveGate sees real HP (2/10 = 20%, not 0%) -> still waits
                    bool waveGateWaits = !WaveGate.ShouldRelease(z.CurrentHp, 10, 6f, 5f, 13f, false, 1);
                    Check("C4_OverkillGuardAndRealHpForWaveGate", flaggedLethal && realHpUnchanged && waveGateWaits,
                        $"lethalPending={flaggedLethal}, realHp={z.CurrentHp}, waveGateWaits={waveGateWaits}");
                }

                // C5: Splash evaluated at impact-time position (neighbor moves closer during flight)
                {
                    var primary = MakeZombie(z5Data, 2f);
                    var farAtFire = MakeZombie(z5Data, 6f);
                    var closeAtFire = MakeZombie(z5Data, 2.5f);

                    var p = LaunchDeferred(melon, new Vector3(-4f, 0f, 0f), primary, (_, t, d) =>
                    {
                        if (t == null || !t.IsTargetable) return;
                        t.TakeDamage(d.damage, _ => symB);
                        // Pick nearest neighbor at IMPACT time
                        ZombieController nearest = Vector3.Distance(farAtFire.transform.position, t.transform.position) <
                                                   Vector3.Distance(closeAtFire.transform.position, t.transform.position)
                            ? farAtFire : closeAtFire;
                        nearest.TakeDamage(d.splashDamage, null);
                    });

                    p.Step(0.5f);
                    farAtFire.transform.position = new Vector3(2.1f, 0f, 0f);
                    closeAtFire.transform.position = new Vector3(5.5f, 0f, 0f);
                    bool noSplashBeforeImpact = farAtFire.CurrentHp == 5 && closeAtFire.CurrentHp == 5;

                    p.Step(0.8f); // impact!
                    bool splashedImpactNearest = farAtFire.CurrentHp == 4 && closeAtFire.CurrentHp == 5;
                    Check("C5_SplashEvaluatedAtImpactTime", noSplashBeforeImpact && splashedImpactNearest,
                        $"before={noSplashBeforeImpact}, farAtFireHp={farAtFire.CurrentHp} (exp 4), closeAtFireHp={closeAtFire.CurrentHp} (exp 5)");
                }
            }
            finally
            {
                foreach (var go in cleanup) if (go != null) UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(z5Data);
                UnityEngine.Object.DestroyImmediate(z2Data);
                UnityEngine.Object.DestroyImmediate(snorkelData);
                UnityEngine.Object.DestroyImmediate(melon);
            }

            sb.AppendLine($"SUMMARY: {pass}/{total} PASS");
            Debug.Log($"[DeferredHitSelfTest] SUMMARY: {pass}/{total} PASS");

            string outPath = GetArg("-deferredTestOut");
            if (!string.IsNullOrEmpty(outPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }

            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        private static string GetArg(string flag)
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
