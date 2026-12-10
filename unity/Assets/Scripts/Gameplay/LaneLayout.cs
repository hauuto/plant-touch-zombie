using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public class LaneLayout : MonoBehaviour
    {
        public const int LaneCount = 5;

        [Header("Lawn World Coordinates (1400x600 @ 100 PPU, 60% Yard Framing)")]
        [Tooltip("Feet Y positions for lanes 0 (top) to 4 (bottom), aligned to the 5 grass rows.")]
        public float[] laneFeetY = new float[LaneCount] { 1.15f, 0.28f, -0.59f, -1.46f, -2.33f };

        public float plantX = -3.65f;
        public int plantLaneIndex = 2;
        public float spawnX = 3.95f;
        public float loseLineX = -4.40f;

        [Header("Baseline Speed (Design: x1.0 pace across 60% playable lawn)")]
        public float baseCrossTimeSeconds = 16.5f;

        public float BaseWalkSpeed => Mathf.Abs(spawnX - loseLineX) / Mathf.Max(1f, baseCrossTimeSeconds);

        public Vector3 PlantPosition => new Vector3(plantX, GetLaneY(plantLaneIndex), 0f);

        public float GetLaneY(int laneIndex)
        {
            int clamped = Mathf.Clamp(laneIndex, 0, LaneCount - 1);
            return laneFeetY[clamped];
        }

        public Vector3 GetSpawnPosition(int laneIndex)
        {
            return new Vector3(spawnX, GetLaneY(laneIndex), 0f);
        }

        public int GetSortingOrderForLane(int laneIndex, int offset = 0)
        {
            // Lower lanes (higher index) render in front of upper lanes
            return (Mathf.Clamp(laneIndex, 0, LaneCount - 1) + 1) * 20 + offset;
        }
    }
}
