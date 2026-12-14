using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public struct LaneMovePlan
    {
        public int movedPlantIndex;
        public int swappedPlantIndex; // -1 if single slide
        public int targetLane;        // 0..5
        public float slideDuration;
        public bool isNoOp;
    }

    /// <summary>
    /// Maps recognized digit slugs to target lanes (0..5) on mushroom stages and computes
    /// deterministic single-slide or swap plans per Design Section 3.
    /// Digits 2..5 (19-class) or 2..6 (20-class) come from the model via SymbolSlugMapper; Editor keys also issue these commands.
    /// </summary>
    public static class LaneCommandInput
    {
        public const float SlideSecondsPerLane = 0.35f;

        // Single source of truth for lane command slugs (1..6 -> lane indices 0..5)
        public static readonly Dictionary<string, int> SlugToLaneIndex = new Dictionary<string, int>
        {
            { "I", 0 },      // Lane 1 (only interpreted as lane command on mushroom stages)
            { "two", 1 },    // Lane 2
            { "three", 2 },  // Lane 3
            { "four", 3 },   // Lane 4
            { "five", 4 },   // Lane 5
            { "six", 5 }     // Lane 6 (6-lane maps; buttons, Editor key 6, or 20-class model)
        };

        public static bool TryParseLaneCommand(string symbolId, bool isMushroomStage, out int targetLaneIndex,
            int activeLaneCount = LaneLayout.MaxLaneCount)
        {
            targetLaneIndex = -1;
            if (!isMushroomStage || string.IsNullOrEmpty(symbolId)) return false;
            if (!SlugToLaneIndex.TryGetValue(symbolId, out int lane)) return false;
            if (lane < 0 || lane >= activeLaneCount) return false;
            targetLaneIndex = lane;
            return true;
        }

        public static LaneMovePlan PlanLaneMove(IReadOnlyList<int> currentLanes, int targetLane,
            int laneCount = LaneLayout.MaxLaneCount)
        {
            var plan = new LaneMovePlan
            {
                movedPlantIndex = -1,
                swappedPlantIndex = -1,
                targetLane = Mathf.Clamp(targetLane, 0, laneCount - 1),
                slideDuration = 0f,
                isNoOp = true
            };

            if (currentLanes == null || currentLanes.Count == 0) return plan;

            int occupant = -1;
            for (int i = 0; i < currentLanes.Count; i++)
            {
                if (currentLanes[i] == plan.targetLane)
                {
                    occupant = i;
                    break;
                }
            }

            if (occupant >= 0)
            {
                if (currentLanes.Count == 1)
                {
                    return plan; // Already on target lane
                }

                // Target lane already occupied by another mushroom -> SWAP with closest other mushroom (tie: upper lane)
                int other = PickClosestPlant(currentLanes, plan.targetLane, excludeIndex: occupant);
                if (other < 0) return plan;

                int dist = Math.Abs(currentLanes[other] - currentLanes[occupant]);
                plan.movedPlantIndex = other;
                plan.swappedPlantIndex = occupant;
                plan.slideDuration = dist * SlideSecondsPerLane;
                plan.isNoOp = false;
                return plan;
            }

            int mover = PickClosestPlant(currentLanes, plan.targetLane, excludeIndex: -1);
            if (mover < 0) return plan;

            int moveDist = Math.Abs(currentLanes[mover] - plan.targetLane);
            plan.movedPlantIndex = mover;
            plan.swappedPlantIndex = -1;
            plan.slideDuration = moveDist * SlideSecondsPerLane;
            plan.isNoOp = moveDist == 0;
            return plan;
        }

        private static int PickClosestPlant(IReadOnlyList<int> currentLanes, int targetLane, int excludeIndex)
        {
            int bestIdx = -1;
            int bestDist = int.MaxValue;
            int bestLane = int.MaxValue;

            for (int i = 0; i < currentLanes.Count; i++)
            {
                if (i == excludeIndex) continue;
                int dist = Math.Abs(currentLanes[i] - targetLane);
                if (dist < bestDist || (dist == bestDist && currentLanes[i] < bestLane))
                {
                    bestDist = dist;
                    bestLane = currentLanes[i];
                    bestIdx = i;
                }
            }
            return bestIdx;
        }
    }
}
