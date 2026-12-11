using System.Collections.Generic;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public struct HeroCombatState
    {
        public PlantData data;
        public int laneIndex;
        public bool onWaterLane;
        public bool canShoot;
    }

    public struct TargetCombatState
    {
        public ZombieMovementTerrain zombieTerrain;
        public LaneTerrain laneTerrain;
        public int laneIndex;
    }

    /// <summary>
    /// Pure firing selection rules for multi-hero and lane-bound mushroom setups (Design Sections 3 & 4):
    /// - Straight projectiles hit Land and Flying zombies, NOT zombies on Water lanes
    ///   (except Map 4 laneBound Straight mushroom standing ON a Water lane).
    /// - Lob projectiles hit Land and Water zombies, NOT Flying zombies.
    /// - Lane-bound plants only hit zombies in the SAME lane and cannot shoot while sliding/frozen.
    /// - If both Straight and Lob heroes can hit, Straight fires (faster).
    /// - If no hero can hit any matching target, returns -1 (no shot, no stun).
    /// </summary>
    public static class HeroFiringRules
    {
        public static bool CanPlantHitTarget(
            PlantData plant,
            ZombieMovementTerrain zombieTerrain,
            LaneTerrain laneTerrain)
        {
            var hero = new HeroCombatState { data = plant, laneIndex = 0, onWaterLane = false, canShoot = true };
            var target = new TargetCombatState { zombieTerrain = zombieTerrain, laneTerrain = laneTerrain, laneIndex = 0 };
            return CanPlantHitTarget(hero, target);
        }

        public static bool CanPlantHitTarget(HeroCombatState hero, TargetCombatState target)
        {
            if (hero.data == null || !hero.canShoot) return false;

            if (hero.data.laneBound && hero.laneIndex != target.laneIndex)
            {
                return false;
            }

            bool isFlying = target.zombieTerrain == ZombieMovementTerrain.Flying;
            bool isInWater = !isFlying && (target.laneTerrain == LaneTerrain.Water || target.zombieTerrain == ZombieMovementTerrain.Water);

            if (hero.data.projectileStyle == ProjectileStyle.Straight)
            {
                if (isInWater)
                {
                    // Design Section 4 (Map 4): laneBound straight mushroom hits water zombies only when itself on a water lane.
                    return hero.data.laneBound && hero.onWaterLane;
                }
                return true;
            }
            if (hero.data.projectileStyle == ProjectileStyle.Lob)
            {
                return !isFlying;
            }
            return false;
        }

        public static int SelectShooterIndex(
            IReadOnlyList<PlantData> heroPlants,
            IReadOnlyList<(ZombieMovementTerrain zombieTerrain, LaneTerrain laneTerrain)> targets,
            out List<int> hittableTargetIndices)
        {
            var heroes = new List<HeroCombatState>(heroPlants != null ? heroPlants.Count : 0);
            if (heroPlants != null)
            {
                for (int i = 0; i < heroPlants.Count; i++)
                {
                    heroes.Add(new HeroCombatState { data = heroPlants[i], laneIndex = 0, onWaterLane = false, canShoot = true });
                }
            }
            var tgt = new List<TargetCombatState>(targets != null ? targets.Count : 0);
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    tgt.Add(new TargetCombatState
                    {
                        zombieTerrain = targets[i].zombieTerrain,
                        laneTerrain = targets[i].laneTerrain,
                        laneIndex = 0
                    });
                }
            }
            return SelectShooterIndex(heroes, tgt, out hittableTargetIndices);
        }

        public static int SelectShooterIndex(
            IReadOnlyList<HeroCombatState> heroes,
            IReadOnlyList<TargetCombatState> targets,
            out List<int> hittableTargetIndices)
        {
            hittableTargetIndices = new List<int>();
            if (heroes == null || heroes.Count == 0 || targets == null || targets.Count == 0)
            {
                return -1;
            }

            int bestStraightIdx = -1;
            List<int> bestStraightHits = null;
            int bestLobIdx = -1;
            List<int> bestLobHits = null;

            for (int p = 0; p < heroes.Count; p++)
            {
                HeroCombatState hero = heroes[p];
                if (hero.data == null || !hero.canShoot) continue;

                var hits = new List<int>();
                for (int t = 0; t < targets.Count; t++)
                {
                    if (CanPlantHitTarget(hero, targets[t]))
                    {
                        hits.Add(t);
                    }
                }

                if (hits.Count == 0) continue;

                if (hero.data.projectileStyle == ProjectileStyle.Straight && bestStraightIdx < 0)
                {
                    bestStraightIdx = p;
                    bestStraightHits = hits;
                }
                else if (hero.data.projectileStyle == ProjectileStyle.Lob && bestLobIdx < 0)
                {
                    bestLobIdx = p;
                    bestLobHits = hits;
                }
            }

            if (bestStraightIdx >= 0)
            {
                hittableTargetIndices = bestStraightHits;
                return bestStraightIdx;
            }
            if (bestLobIdx >= 0)
            {
                hittableTargetIndices = bestLobHits;
                return bestLobIdx;
            }
            return -1;
        }
    }
}
