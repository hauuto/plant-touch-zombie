using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Editor
{
    public static class PartALaneSelfTest
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PART A: LANE-BOUND & LANE COMMAND SELF TEST ===");
            sb.AppendLine("Case | Details | Result");
            int failures = 0;

            void Record(string name, string details, bool pass)
            {
                if (!pass) failures++;
                sb.AppendLine($"{name} | {details} | {(pass ? "PASS" : "FAIL")}");
            }

            // 1. Tie-break: two mushrooms equidistant from target -> upper lane (smaller index) moves
            {
                var plan = LaneCommandInput.PlanLaneMove(new[] { 1, 3 }, 2);
                bool pass = !plan.isNoOp && plan.movedPlantIndex == 0 && plan.swappedPlantIndex == -1
                    && plan.targetLane == 2 && Mathf.Approximately(plan.slideDuration, 0.35f);
                Record("1. Equidistant tie -> upper lane (lane 1) moves to lane 2",
                    $"mover={plan.movedPlantIndex}, swap={plan.swappedPlantIndex}, dur={plan.slideDuration:0.00}s", pass);
            }

            // 2. Swap: target lane occupied by other mushroom -> both swap, duration = dist * 0.35s
            {
                var plan = LaneCommandInput.PlanLaneMove(new[] { 1, 4 }, 4);
                bool pass = !plan.isNoOp && plan.movedPlantIndex == 0 && plan.swappedPlantIndex == 1
                    && Mathf.Approximately(plan.slideDuration, 3 * 0.35f);
                Record("2. Target occupied -> two mushrooms swap (dist=3, dur=1.05s)",
                    $"mover={plan.movedPlantIndex}, swap={plan.swappedPlantIndex}, dur={plan.slideDuration:0.00}s", pass);
            }

            // 3. Two mushrooms never end up in the same lane after any command
            {
                bool allDistinct = true;
                int[] lanes = { 1, 3 };
                for (int tgt = 0; tgt < 5; tgt++)
                {
                    var p = LaneCommandInput.PlanLaneMove(lanes, tgt);
                    int l0 = lanes[0], l1 = lanes[1];
                    if (p.swappedPlantIndex >= 0) { int tmp = l0; l0 = l1; l1 = tmp; }
                    else if (p.movedPlantIndex == 0) l0 = p.targetLane;
                    else if (p.movedPlantIndex == 1) l1 = p.targetLane;
                    if (l0 == l1) allDistinct = false;
                }
                Record("3. Two mushrooms never occupy the same lane", $"allDistinct={allDistinct}", allDistinct);
            }

            // 4. Sliding mushroom cannot shoot
            {
                var shroom = ScriptableObject.CreateInstance<PlantData>();
                shroom.projectileStyle = ProjectileStyle.Straight;
                shroom.laneBound = true;
                var hero = new HeroCombatState { data = shroom, laneIndex = 2, onWaterLane = false, canShoot = false };
                var target = new TargetCombatState { zombieTerrain = ZombieMovementTerrain.Land, laneTerrain = LaneTerrain.Land, laneIndex = 2 };
                bool canHit = HeroFiringRules.CanPlantHitTarget(hero, target);
                UnityEngine.Object.DestroyImmediate(shroom);
                Record("4. Sliding mushroom cannot shoot (canShoot=false)", $"canHit={canHit} (exp False)", !canHit);
            }

            // 5. Lane-bound mushroom only hits SAME lane (not adjacent lane)
            {
                var shroom = ScriptableObject.CreateInstance<PlantData>();
                shroom.projectileStyle = ProjectileStyle.Straight;
                shroom.laneBound = true;
                var h = new HeroCombatState { data = shroom, laneIndex = 1, onWaterLane = false, canShoot = true };
                bool same = HeroFiringRules.CanPlantHitTarget(h, new TargetCombatState { zombieTerrain = ZombieMovementTerrain.Land, laneTerrain = LaneTerrain.Land, laneIndex = 1 });
                bool diff = HeroFiringRules.CanPlantHitTarget(h, new TargetCombatState { zombieTerrain = ZombieMovementTerrain.Land, laneTerrain = LaneTerrain.Land, laneIndex = 2 });
                UnityEngine.Object.DestroyImmediate(shroom);
                Record("5. Lane-bound mushroom hits same lane only", $"same={same}, diff={diff}", same && !diff);
            }

            // 6. Unrecognized slug does NOT parse as lane command (falls through to mismatch -> 0.6s stun)
            {
                bool parsed = LaneCommandInput.TryParseLaneCommand("nine_unknown", true, out _);
                Record("6. Unrecognized number slug is not a lane command (causes stun)", $"parsed={parsed} (exp False)", !parsed);
            }

            // 7. Slug "I": lane 1 command on mushroom stage, normal symbol on non-mushroom stage
            {
                bool onMush = LaneCommandInput.TryParseLaneCommand("I", true, out int laneMush);
                bool onNorm = LaneCommandInput.TryParseLaneCommand("I", false, out _);
                bool pass = onMush && laneMush == 0 && !onNorm;
                Record("7. 'I' = lane 1 on mushroom stage, normal symbol on normal stage",
                    $"onMush={onMush}(lane={laneMush}), onNorm={onNorm}", pass);
            }

            // 8. Map 4 rule: StraightShroom ON water lane hits water zombie; ON land lane does NOT
            {
                var sShroom = ScriptableObject.CreateInstance<PlantData>();
                sShroom.projectileStyle = ProjectileStyle.Straight;
                sShroom.laneBound = true;
                var onWater = new HeroCombatState { data = sShroom, laneIndex = 2, onWaterLane = true, canShoot = true };
                var onLand = new HeroCombatState { data = sShroom, laneIndex = 2, onWaterLane = false, canShoot = true };
                var waterZ = new TargetCombatState { zombieTerrain = ZombieMovementTerrain.Water, laneTerrain = LaneTerrain.Water, laneIndex = 2 };
                bool hitFromWater = HeroFiringRules.CanPlantHitTarget(onWater, waterZ);
                bool hitFromLand = HeroFiringRules.CanPlantHitTarget(onLand, waterZ);
                UnityEngine.Object.DestroyImmediate(sShroom);
                Record("8. Map 4 StraightShroom hits water zombie only when on water lane",
                    $"onWater={hitFromWater} (exp True), onLand={hitFromLand} (exp False)", hitFromWater && !hitFromLand);
            }

            // 9. LobShroom hits water zombie on same lane & has adjacentLaneSplash=1
            {
                var lShroom = ScriptableObject.CreateInstance<PlantData>();
                lShroom.projectileStyle = ProjectileStyle.Lob;
                lShroom.laneBound = true;
                lShroom.adjacentLaneSplash = 1;
                var h = new HeroCombatState { data = lShroom, laneIndex = 2, onWaterLane = true, canShoot = true };
                var waterZ = new TargetCombatState { zombieTerrain = ZombieMovementTerrain.Water, laneTerrain = LaneTerrain.Water, laneIndex = 2 };
                bool canHit = HeroFiringRules.CanPlantHitTarget(h, waterZ);
                bool pass = canHit && lShroom.adjacentLaneSplash == 1;
                UnityEngine.Object.DestroyImmediate(lShroom);
                Record("9. LobShroom hits water zombie on same lane + adjacentLaneSplash=1",
                    $"canHit={canHit}, adjSplash={lShroom.adjacentLaneSplash}", pass);
            }

            // 10. M2S1 activeLanes = [1,2,3] restricts spawning to 3 middle lanes
            {
                var lanes21 = WaveSpawner.GetValidLanesForTerrain(null, ZombieMovementTerrain.Land, new[] { 1, 2, 3 });
                bool pass = string.Join(",", lanes21) == "1,2,3";
                Record("10. M2S1 activeLanes restricts spawns to 3 middle lanes",
                    $"lanes=[{string.Join(",", lanes21)}] (exp 1,2,3)", pass);
            }

            sb.AppendLine($"=== PARTA_TEST_FAILURES={failures} ===");
            Debug.Log(sb.ToString());

            string outPath = ParseArg("-partATestOut");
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
