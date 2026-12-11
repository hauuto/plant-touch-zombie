using System.Collections.Generic;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Pure firing selection rules for multi-hero setups (Design Section 4):
    /// - Straight projectiles hit Land and Flying zombies, NOT zombies on Water lanes.
    /// - Lob projectiles hit Land and Water zombies, NOT Flying zombies.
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
            if (plant == null) return false;
            bool isFlying = zombieTerrain == ZombieMovementTerrain.Flying;
            bool isInWater = !isFlying && (laneTerrain == LaneTerrain.Water || zombieTerrain == ZombieMovementTerrain.Water);

            if (plant.projectileStyle == ProjectileStyle.Straight)
            {
                return !isInWater;
            }
            if (plant.projectileStyle == ProjectileStyle.Lob)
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
            hittableTargetIndices = new List<int>();
            if (heroPlants == null || heroPlants.Count == 0 || targets == null || targets.Count == 0)
            {
                return -1;
            }

            int bestStraightIdx = -1;
            List<int> bestStraightHits = null;
            int bestLobIdx = -1;
            List<int> bestLobHits = null;

            for (int p = 0; p < heroPlants.Count; p++)
            {
                PlantData plant = heroPlants[p];
                if (plant == null) continue;

                var hits = new List<int>();
                for (int t = 0; t < targets.Count; t++)
                {
                    if (CanPlantHitTarget(plant, targets[t].zombieTerrain, targets[t].laneTerrain))
                    {
                        hits.Add(t);
                    }
                }

                if (hits.Count == 0) continue;

                if (plant.projectileStyle == ProjectileStyle.Straight && bestStraightIdx < 0)
                {
                    bestStraightIdx = p;
                    bestStraightHits = hits;
                }
                else if (plant.projectileStyle == ProjectileStyle.Lob && bestLobIdx < 0)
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
