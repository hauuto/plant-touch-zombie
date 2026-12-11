using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class PartCBossFogSelfTest
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PART C: FOG, SPORES & BOSSES SELF TEST ===");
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

            // 1. SymbolVisibility global hide (spores 2.5s) hides then restores on timer expiry
            {
                var vis = new SymbolVisibility();
                vis.Reset(false);
                vis.HideAllFor(2.5f, "spores");
                bool hiddenAt1s = vis.IsAllHidden && vis.ShouldHideSymbolAtX(-2f, -4.75f, 3.95f);
                vis.Step(1.5f);
                bool stillHidden = vis.IsAllHidden;
                vis.Step(1.1f);
                bool restored = !vis.IsAllHidden && !vis.ShouldHideSymbolAtX(-2f, -4.75f, 3.95f);
                Record("1. Spores hide all symbols for 2.5s then restore",
                    $"at0={hiddenAt1s}, at1.5s={stillHidden}, at2.6s={!restored}", hiddenAt1s && stillHidden && restored);
            }

            // 2. Map 4 fog (60% left visible, 40% right hidden)
            {
                var vis = new SymbolVisibility();
                vis.Reset(true);
                float loseX = -4.75f, spawnX = 3.95f;
                // 60% boundary = -4.75 + 0.6 * 8.7 = 0.47
                bool rightHidden = vis.ShouldHideSymbolAtX(2.0f, loseX, spawnX);
                bool leftVisible = !vis.ShouldHideSymbolAtX(-1.0f, loseX, spawnX);
                Record("2. Fog hides right 40% (x=2.0) and shows left 60% (x=-1.0)",
                    $"rightHidden={rightHidden}, leftVisible={leftVisible}", rightHidden && leftVisible);
            }

            // 3. Guarantula Nấm (14 HP) & Sương (16 HP) smash trigger durations match spec
            {
                bool pass = Mathf.Approximately(SymbolVisibility.ShroomBossSporeSeconds, 2.5f)
                    && Mathf.Approximately(SymbolVisibility.FogBossFullFogSeconds, 3.0f);
                var shroomBoss = UnityEditor.AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossShroomGargantuar.asset");
                var fogBoss = UnityEditor.AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/BossFogGargantuar.asset");
                bool assetsOk = shroomBoss != null && shroomBoss.maxHp == 14 && shroomBoss.smashPhases.Length == 2
                    && fogBoss != null && fogBoss.maxHp == 16 && fogBoss.smashPhases.Length == 3;
                Record("3. BossShroomGargantuar (14 HP, 2.5s spores) & BossFogGargantuar (16 HP, 3s fog)",
                    $"durationsOk={pass}, assetsOk={assetsOk}", pass && assetsOk);
            }

            // 4. BossShark submerges (3s down / 6s up), immune while submerged, fires OnSurfaced
            {
                var sharkD = ScriptableObject.CreateInstance<ZombieData>();
                sharkD.zombieType = ZombieType.BossShark;
                sharkD.maxHp = 20;
                sharkD.speedMultiplier = 0.2f;
                sharkD.movementTerrain = ZombieMovementTerrain.Water;
                sharkD.smashPhases = new[] { 0.6f };
                cleanupAssets.Add(sharkD);

                var go = new GameObject("TestShark");
                cleanup.Add(go);
                var shark = go.AddComponent<ZombieController>();
                shark.Initialize(sharkD, 2, 0.5f, -4.75f, 10, symA, _ => symB);
                int surfaceCount = 0;
                shark.OnSurfaced += _ => surfaceCount++;

                shark.StepSpecialTimersForTest(6.1f); // enters 3s submerge
                bool subImmune = shark.IsSubmerged && !shark.TakeDamage(5, _ => symB) && shark.CurrentHp == 20;
                shark.StepSpecialTimersForTest(3.1f); // surfaces -> triggers OnSurfaced (spawns 2 DuckyTube)
                bool surfacedOk = !shark.IsSubmerged && surfaceCount == 1;
                Record("4. BossShark immune while submerged & fires OnSurfaced (2 DuckyTube)",
                    $"subImmune={subImmune}, surfacedOk={surfacedOk}, surfaceCount={surfaceCount}", subImmune && surfacedOk);
            }

            // 5. Dr. Zomboss 2-phase (26 = 13 + 13): transitions at HP<=13 and stuns 2s
            {
                var zBossD = ScriptableObject.CreateInstance<ZombieData>();
                zBossD.zombieType = ZombieType.BossZomboss;
                zBossD.maxHp = 26;
                zBossD.speedMultiplier = 0.2f;
                zBossD.smashPhases = new[] { 0.5f };
                cleanupAssets.Add(zBossD);

                var go = new GameObject("TestZomboss");
                cleanup.Add(go);
                var boss = go.AddComponent<ZombieController>();
                boss.Initialize(zBossD, 2, 0.5f, -4.75f, 10, symA, _ => symB);

                bool phase1 = boss.BossPhase == 1;
                boss.TakeDamage(13, _ => symB); // drops to 13 -> Phase 2 + 2s transition stun
                bool enteredPhase2 = boss.BossPhase == 2 && boss.IsBossTransitionStunned && boss.CurrentHp == 13;
                boss.StepSpecialTimersForTest(2.1f);
                bool stunEnded = !boss.IsBossTransitionStunned;
                Record("5. Dr. Zomboss transitions Phase 1->2 at HP 13 with 2s immobile stun",
                    $"p1={phase1}, p2Stun={enteredPhase2}, stunEnded={stunEnded}", phase1 && enteredPhase2 && stunEnded);
            }

            // 6. Dr. Zomboss periodic 8s Bungee Imp & 10s Iceball events
            {
                var zBossD = ScriptableObject.CreateInstance<ZombieData>();
                zBossD.zombieType = ZombieType.BossZomboss;
                zBossD.maxHp = 26;
                zBossD.smashPhases = new[] { 0.5f };
                cleanupAssets.Add(zBossD);

                var go = new GameObject("TestZombossEvents");
                cleanup.Add(go);
                var boss = go.AddComponent<ZombieController>();
                boss.Initialize(zBossD, 2, 0.5f, -4.75f, 10, symA, _ => symB);

                int impEvents = 0, iceEvents = 0;
                boss.OnZombossBungeeImp += (_, __) => impEvents++;
                boss.OnZombossIceball += (_, __) => iceEvents++;

                boss.StepSpecialTimersForTest(8.1f);
                bool impFired = impEvents == 1 && iceEvents == 0;
                boss.StepSpecialTimersForTest(2.1f);
                bool iceFired = iceEvents == 1;
                Record("6. Dr. Zomboss fires Bungee Imp at 8s and Iceball at 10s",
                    $"impAt8s={impFired}, iceAt10s={iceFired}", impFired && iceFired);
            }

            // 7. Iceball freezes hero plant on target lane for 4s then releases
            {
                var pData = ScriptableObject.CreateInstance<PlantData>();
                pData.projectileStyle = ProjectileStyle.Straight;
                cleanupAssets.Add(pData);
                var pGo = new GameObject("TestHeroIce");
                cleanup.Add(pGo);
                var pc = pGo.AddComponent<PlantController>();
                pc.Initialize(pData, 20);
                pc.SetLane(2, false);

                pc.ApplyFreeze(ZombieController.ZombossFreezeDurationSeconds);
                bool frozenAtStart = pc.IsFrozen && !pc.CanShootNow;
                pc.StepTimersForTest(2.0f);
                bool stillFrozen = pc.IsFrozen && !pc.CanShootNow;
                pc.StepTimersForTest(2.1f);
                bool unfrozen = !pc.IsFrozen && pc.CanShootNow;
                Record("7. Iceball locks plant on lane for 4s then releases",
                    $"at0={frozenAtStart}, at2s={stillFrozen}, at4.1s={unfrozen}", frozenAtStart && stillFrozen && unfrozen);
            }

            // 8. Defeating boss kills it cleanly (IsAlive=false, fires OnDied) -> enables victory
            {
                var zBossD = ScriptableObject.CreateInstance<ZombieData>();
                zBossD.zombieType = ZombieType.BossZomboss;
                zBossD.maxHp = 26;
                zBossD.smashPhases = new[] { 0.5f };
                cleanupAssets.Add(zBossD);

                var go = new GameObject("TestBossKill");
                cleanup.Add(go);
                var boss = go.AddComponent<ZombieController>();
                boss.Initialize(zBossD, 2, 0.5f, -4.75f, 10, symA, _ => symB);
                bool died = false;
                boss.OnDied += _ => died = true;
                boss.TakeDamage(13, _ => symB); // phase 2
                boss.TakeDamage(13, _ => symB); // lethal
                bool pass = died && !boss.IsAlive && boss.CurrentHp <= 0;
                Record("8. Defeating Zomboss (13+13) triggers OnDied cleanly",
                    $"died={died}, alive={boss.IsAlive}, hp={boss.CurrentHp}", pass);
            }

            sb.AppendLine($"=== PARTC_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            foreach (var go in cleanup) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            foreach (var a in cleanupAssets) if (a != null) UnityEngine.Object.DestroyImmediate(a);

            string outPath = ParseArg("-partCTestOut");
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
