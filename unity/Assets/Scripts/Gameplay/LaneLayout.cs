using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public class LaneLayout : MonoBehaviour
    {
        public const int LaneCount = 5;

        [Header("Lawn World Coordinates (1400x600 @ 100 PPU). Measured tiles: 80x100 px, 9 cols from x=255px, 5 rows from y=80px")]
        [Tooltip("Feet Y positions for lanes 0 (top) to 4 (bottom), aligned to the 5 grass rows.")]
        public float[] laneFeetY = new float[LaneCount] { 1.35f, 0.35f, -0.65f, -1.65f, -2.65f };

        public float plantX = -4.05f;
        public int plantLaneIndex = 2;
        public float spawnX = 3.95f;
        public float loseLineX = -4.75f;

        // Water surface in the day/night backgrounds (pixels 254..958 at 100 PPU).
        public float poolLeftX = -4.46f;
        public float poolRightX = 2.58f;
        // The lily pad pivots at its centre. Split the visible water (rows 294..443)
        // into two equal lanes instead of anchoring the pad at lawn foot height.
        public float GetHeroY(int lane, bool water)
        {
            if (!water || (lane != 2 && lane != 3)) return GetLaneY(lane);
            return Mathf.Lerp(0.06f, -1.43f, lane == 2 ? 0.25f : 0.75f);
        }

        [Header("Baseline Speed (Design: x1.0 pace across 60% playable lawn)")]
        public float baseCrossTimeSeconds = 17.2f;

        public float BaseWalkSpeed => Mathf.Abs(spawnX - loseLineX) / Mathf.Max(1f, baseCrossTimeSeconds);

        [Header("Planting Grid (PvZ tiles are 80px = 0.8 units)")]
        public int columnCount = 9;
        public float columnWidth = 0.8f;
        public float rowHeight = 1.0f;
        [Tooltip("Feet sit this far above the tile's bottom edge.")]
        public float feetAboveTileBottom = 0.15f;

        /// <summary>Visual centre of a tile (feet are near the bottom of the tile).</summary>
        public float GetTileCenterY(int lane) => GetLaneY(lane) - feetAboveTileBottom + rowHeight * 0.5f;

        /// <summary>Column 0 is the hero plant's column.</summary>
        public float GetColumnX(int col) => plantX + col * columnWidth;

        /// <summary>Maps a world point (finger on a tile) to a lawn cell. Tiles extend from a lane's feet up ~0.87.</summary>
        public bool TryGetCell(Vector3 world, out int lane, out int col)
        {
            lane = -1; col = -1;
            float best = float.MaxValue;
            for (int l = 0; l < LaneCount; l++)
            {
                float d = Mathf.Abs(world.y - GetTileCenterY(l));
                if (d < best) { best = d; lane = l; }
            }
            if (best > rowHeight * 0.5f) { lane = -1; return false; }
            col = Mathf.RoundToInt((world.x - plantX) / columnWidth);
            if (col < 0 || col >= columnCount) { col = -1; return false; }
            return true;
        }

        public Vector3 GetCellPosition(int lane, int col) => new Vector3(GetColumnX(col), GetLaneY(lane), 0f);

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
