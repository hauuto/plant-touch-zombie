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
        /// Row 0 grass [1.10..2.05]->1.35, Row 1 grass [0.15..1.10]->0.46 (off stone rim),
        /// Row 2 water [-0.64..0.15]->-0.42, Row 3 water [-1.44..-0.64]->-1.22 (0.80 spacing),
        /// Row 4 grass [-2.22..-1.44]->-2.05 (Row 5 [-3.00..-2.22] unmapped in 5-lane mode).
        /// </summary>
        public static readonly float[] PoolMapLaneFeetY = { 1.35f, 0.46f, -0.42f, -1.22f, -2.05f };

        /// <summary>
        /// Roof-calibrated 5-lane feet Y at col 0 (x=-4.05) for Map 5 (03_Roof_Day.jpg 1400x600 @ 100 PPU).
        /// Use GetLaneFeetY(lane, worldX) for X-dependent roof slope elevation across the roof surface.
        /// </summary>
        public static readonly float[] RoofMapLaneFeetY = { 0.75f, -0.05f, -0.85f, -1.65f, -2.45f };

        public const float PoolWaterWorldMinY = -1.44f;
        public const float PoolWaterWorldMaxY = 0.15f;

        public int ActiveMapIndex { get; private set; } = 1;

        [Header("Lawn World Coordinates (1400x600 @ 100 PPU). Measured tiles: 80x100 px, 9 cols from x=255px, 5 rows from y=80px")]
        [Tooltip("Feet Y positions for lanes 0 (top) to 4 (bottom), updated per map via ApplyForMap().")]
        public float[] laneFeetY = new float[LaneCount] { 1.35f, 0.35f, -0.65f, -1.65f, -2.65f };

        /// <summary>
        /// Smooth elevation offset (world Y) along Map 5's pitched roof surface relative to col 0 (x = -4.05):
        /// rises +0.90 wu from col 0 (-4.05) to the roof ridge (+0.35..+2.35), then dips gently to +0.65 wu at spawn (+3.95).
        /// </summary>
        public static float GetRoofElevationOffset(float worldX)
        {
            if (worldX <= -4.05f) return 0f;
            if (worldX <= 0.35f)
            {
                float t = Mathf.InverseLerp(-4.05f, 0.35f, worldX);
                return Mathf.Lerp(0f, 0.90f, t);
            }
            if (worldX <= 2.35f) return 0.90f;
            if (worldX <= 3.95f)
            {
                float t = Mathf.InverseLerp(2.35f, 3.95f, worldX);
                return Mathf.Lerp(0.90f, 0.65f, t);
            }
            return 0.65f;
        }

        public static float[] GetLaneFeetYForMap(int mapIndex)
        {
            if (mapIndex == 5) return RoofMapLaneFeetY;
            if (mapIndex == 3 || mapIndex == 4) return PoolMapLaneFeetY;
            return StandardLaneFeetY;
        }

        public static float GetLaneFeetYForMap(int mapIndex, int laneIndex, float worldX)
        {
            float[] arr = GetLaneFeetYForMap(mapIndex);
            int clamped = Mathf.Clamp(laneIndex, 0, LaneCount - 1);
            float baseY = arr[clamped];
            return mapIndex == 5 ? baseY + GetRoofElevationOffset(worldX) : baseY;
        }

        public void ApplyForMap(int mapIndex)
        {
            ActiveMapIndex = mapIndex > 0 ? mapIndex : 1;
            float[] src = GetLaneFeetYForMap(ActiveMapIndex);
            if (laneFeetY == null || laneFeetY.Length != LaneCount) laneFeetY = new float[LaneCount];
            for (int i = 0; i < LaneCount; i++) laneFeetY[i] = src[i];
        }

        public float plantX = -4.05f;
        public int plantLaneIndex = 2;
        public float spawnX = 3.95f;
        public float loseLineX = -4.75f;

        // Water surface in the day/night backgrounds (pixels 254..958 at 100 PPU).
        public float poolLeftX = -4.46f;
        internal readonly PoolLilyPad[] Pads = new PoolLilyPad[LaneCount];
        public float poolRightX = 2.58f;

        // Authored shark poses extend farther behind the rider (tail) than in front (splash).
        public float SharkCenterX(float x, float scale) =>
            Mathf.Clamp(x, poolLeftX + 1.55f * scale, poolRightX - 1.68f * scale);
        // The lily pad pivots at its centre. Split the visible water (rows 294..443)
        // into two equal lanes instead of anchoring the pad at lawn foot height.
        public float GetHeroY(int lane, bool water)
        {
            if (!water || (lane != 2 && lane != 3)) return GetLaneFeetY(lane, plantX);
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

        public Vector3 GetCellPosition(int lane, int col)
        {
            float x = GetColumnX(col);
            return new Vector3(x, GetLaneFeetY(lane, x), 0f);
        }

        public Vector3 PlantPosition => new Vector3(plantX, GetLaneFeetY(plantLaneIndex, plantX), 0f);

        public float GetLaneY(int laneIndex)
        {
            int clamped = Mathf.Clamp(laneIndex, 0, LaneCount - 1);
            return laneFeetY[clamped];
        }

        /// <summary>
        /// Lane feet Y at a specific world X. On Map 5 (Roof), adds GetRoofElevationOffset(worldX)
        /// so zombies, plants at any column, and projectiles follow the pitched roof surface.
        /// Maps 1..4 return the flat lane feet Y unchanged.
        /// </summary>
        public float GetLaneFeetY(int laneIndex, float worldX)
        {
            float baseY = GetLaneY(laneIndex);
            return ActiveMapIndex == 5 ? baseY + GetRoofElevationOffset(worldX) : baseY;
        }

        public Vector3 GetSpawnPosition(int laneIndex)
        {
            return new Vector3(spawnX, GetLaneFeetY(laneIndex, spawnX), 0f);
        }

        public int GetSortingOrderForLane(int laneIndex, int offset = 0)
        {
            // Lower lanes (higher index) render in front of upper lanes
            return (Mathf.Clamp(laneIndex, 0, LaneCount - 1) + 1) * 20 + offset;
        }
    }
}
