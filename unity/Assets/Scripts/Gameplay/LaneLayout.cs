using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public class LaneLayout : MonoBehaviour
    {
        public const int LaneCount = 5;

        /// <summary>Default 5-row lawn lane feet Y (Maps 1, 2: 5 rows in y_px=80..580).</summary>
        public static readonly float[] StandardLaneFeetY = { 1.35f, 0.35f, -0.65f, -1.65f, -2.65f };

        /// <summary>
        /// Pool-calibrated 5-lane feet Y for Maps 3 and 4 (6-row PvZ pool image 1400x600 @ 100 PPU):
        /// Water rectangle sits at y_px=285..444 -> world Y in [-1.44, +0.15].
        /// Lanes 2 and 3 sit cleanly inside the two water rows; Lanes 0, 1, 4 sit cleanly on grass.
        /// </summary>
        public static readonly float[] PoolMapLaneFeetY = { 1.35f, 0.40f, -0.38f, -1.15f, -2.20f };

        /// <summary>
        /// Roof-calibrated 5-lane feet Y for Map 5 (03_Roof_Day.jpg 1400x600 @ 100 PPU):
        /// At col 0 (x=-4.05), red roof shingles span world Y in [-2.99 .. +1.03];
        /// uniform 0.80 wu spacing places all 45 (lane 0..4, col 0..8) feet & 60% plant widths strictly on roof shingles.
        /// </summary>
        public static readonly float[] RoofMapLaneFeetY = { 0.75f, -0.05f, -0.85f, -1.65f, -2.45f };

        public const float PoolWaterWorldMinY = -1.44f;
        public const float PoolWaterWorldMaxY = 0.15f;

        [Header("Lawn World Coordinates (1400x600 @ 100 PPU). Measured tiles: 80x100 px, 9 cols from x=255px, 5 rows from y=80px")]
        [Tooltip("Feet Y positions for lanes 0 (top) to 4 (bottom), updated per map via ApplyForMap().")]
        public float[] laneFeetY = new float[LaneCount] { 1.35f, 0.35f, -0.65f, -1.65f, -2.65f };

        public static float[] GetLaneFeetYForMap(int mapIndex)
        {
            if (mapIndex == 5) return RoofMapLaneFeetY;
            if (mapIndex == 3 || mapIndex == 4) return PoolMapLaneFeetY;
            return StandardLaneFeetY;
        }

        public void ApplyForMap(int mapIndex)
        {
            float[] src = GetLaneFeetYForMap(mapIndex);
            if (laneFeetY == null || laneFeetY.Length != LaneCount) laneFeetY = new float[LaneCount];
            for (int i = 0; i < LaneCount; i++) laneFeetY[i] = src[i];
        }

        public float plantX = -4.05f;
        public int plantLaneIndex = 2;
        public float spawnX = 3.95f;
        public float loseLineX = -4.75f;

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
