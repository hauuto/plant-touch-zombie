using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Lightweight geometric recognizer used as a temporary fallback until
    /// Khoi's fine-tuned 15-class ONNX CNN model is plugged into ISymbolRecognizer.
    /// </summary>
    public class SimpleGestureRecognizer : ISymbolRecognizer
    {
        public RecognitionResult Recognize(List<List<Vector2>> strokes, Texture2D binaryRaster)
        {
            if (strokes == null || strokes.Count == 0 || strokes[0].Count < 4)
            {
                return new RecognitionResult { isValid = false };
            }

            var pts = strokes[0];
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            float pathLen = 0f;

            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                if (p.x < minX) minX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.x > maxX) maxX = p.x;
                if (p.y > maxY) maxY = p.y;
                if (i > 0) pathLen += Vector2.Distance(pts[i - 1], p);
            }

            float w = maxX - minX;
            float h = maxY - minY;
            if (pathLen < 30f) return new RecognitionResult { isValid = false };

            Vector2 start = pts[0];
            Vector2 end = pts[pts.Count - 1];
            float startEndDist = Vector2.Distance(start, end);
            float diag = Mathf.Sqrt(w * w + h * h);

            // Straight horizontal line -> dash
            if (w > h * 2.4f && pathLen < w * 1.35f)
                return Hit("dash", 0.85f);

            // Straight vertical line -> I
            if (h > w * 2.4f && pathLen < h * 1.35f)
                return Hit("I", 0.85f);

            // Horizontal wave (wide, longer path than straight width)
            if (w > h * 1.35f && pathLen >= w * 1.35f && startEndDist > w * 0.55f)
                return Hit("wave", 0.75f);

            // Closed shape -> circle / triangle / square
            if (startEndDist < diag * 0.35f && diag > 40f)
                return Hit("circle", 0.80f);

            // V shape: starts high, dips low near middle, ends high
            Vector2 mid = pts[pts.Count / 2];
            if (mid.y < start.y - h * 0.45f && mid.y < end.y - h * 0.45f && Mathf.Abs(start.y - end.y) < h * 0.45f)
                return Hit("V", 0.80f);

            // L shape: starts high-left, goes down, then right
            if (start.y > end.y + h * 0.45f && end.x > start.x + w * 0.45f && mid.y < start.y - h * 0.35f)
                return Hit("L", 0.78f);

            return new RecognitionResult { isValid = false };
        }

        private static RecognitionResult Hit(string id, float conf) =>
            new RecognitionResult { symbolId = id, confidence = conf, isValid = true };
    }
}
