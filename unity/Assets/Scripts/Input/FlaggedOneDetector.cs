using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Geometric rule for the digit "1" written with a flag (vertical stem plus a short hook at its top),
    /// which the 19-class model has no class for. Points use a y-up system (Unity screen coordinates).
    /// </summary>
    public static class FlaggedOneDetector
    {
        public const int MinPoints = 12;
        public const float MinLengthFraction = 0.15f;   // of the drawing surface height
        public const float MaxStemTiltDegrees = 25f;
        public const float MinStemStraightness = 0.90f;
        public const float MinStemShare = 0.65f;
        public const float MinFlagRatio = 0.12f;        // flag length / stem length
        public const float MaxFlagRatio = 0.40f;
        public const float MinFlagAngle = 20f;
        public const float MaxFlagAngle = 85f;
        public const float MinAspect = 1.8f;            // bounding box height / width

        public static bool IsFlaggedOne(IReadOnlyList<Vector2> strokePoints)
            => IsFlaggedOne(strokePoints, 0f);

        /// <param name="surfaceHeight">Height of the drawing surface; 0 skips the minimum-size check.</param>
        public static bool IsFlaggedOne(IReadOnlyList<Vector2> strokePoints, float surfaceHeight)
        {
            if (strokePoints == null || strokePoints.Count < MinPoints) return false;
            float length = Length(strokePoints, 0, strokePoints.Count - 1);
            if (length <= 0f || length < MinLengthFraction * surfaceHeight) return false;

            Vector2 min = strokePoints[0], max = strokePoints[0];
            for (int i = 1; i < strokePoints.Count; i++)
            {
                min = Vector2.Min(min, strokePoints[i]);
                max = Vector2.Max(max, strokePoints[i]);
            }
            if (max.y - min.y < MinAspect * (max.x - min.x)) return false;

            // The flag sits at the top of the stem; the stroke may start at either end.
            var reversed = new List<Vector2>(strokePoints);
            reversed.Reverse();
            return MatchesFlagFirst(strokePoints) || MatchesFlagFirst(reversed);
        }

        private static bool MatchesFlagFirst(IReadOnlyList<Vector2> p)
        {
            int apex = 0;                                // corner between flag and stem: the highest point
            for (int i = 1; i < p.Count; i++)
                if (p[i].y >= p[apex].y) apex = i;
            if (apex == 0 || apex == p.Count - 1) return false;

            Vector2 stem = p[p.Count - 1] - p[apex];
            Vector2 flag = p[0] - p[apex];
            float stemChord = stem.magnitude, flagChord = flag.magnitude;
            float stemPath = Length(p, apex, p.Count - 1), flagPath = Length(p, 0, apex);
            if (stemChord <= 0f || flagChord <= 0f) return false;

            if (Vector2.Angle(stem, Vector2.down) > MaxStemTiltDegrees) return false;
            if (stemChord / stemPath < MinStemStraightness) return false;
            if (stemPath / (stemPath + flagPath) < MinStemShare) return false;
            float ratio = flagChord / stemChord;
            if (ratio < MinFlagRatio || ratio > MaxFlagRatio) return false;
            if (flagChord / flagPath < 0.80f) return false;               // the flag is not a loop
            if (flag.y > -0.2f * flagChord) return false;                 // starts below the apex ("7" does not)
            float angle = Vector2.Angle(flag, stem);
            return angle >= MinFlagAngle && angle <= MaxFlagAngle;
        }

        private static float Length(IReadOnlyList<Vector2> p, int from, int to)
        {
            float sum = 0f;
            for (int i = from + 1; i <= to; i++) sum += Vector2.Distance(p[i - 1], p[i]);
            return sum;
        }
    }

    /// <summary>Turns a flagged "1" into the lane-1 command on mushroom stages only.</summary>
    public static class LaneRule
    {
        public const string LaneOneSymbol = "I";

        /// <param name="acceptedSymbol">Model result, or null when the model rejected the drawing.</param>
        public static bool TryFlaggedOne(string acceptedSymbol, IReadOnlyList<List<Vector2>> strokes, float surfaceHeight)
        {
            if (strokes == null || strokes.Count != 1) return false;
            if (!string.IsNullOrEmpty(acceptedSymbol)
                && PlantTouchZombie.Gameplay.LaneCommandInput.SlugToLaneIndex.ContainsKey(acceptedSymbol))
                return false;                            // a lane command from the model is never overridden
            return FlaggedOneDetector.IsFlaggedOne(strokes[0], surfaceHeight);
        }
    }
}
