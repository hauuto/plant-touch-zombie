using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Lightweight geometric recognizer used as an offline fallback when neither
    /// Sentis ONNX nor HTTP /predict is enabled.
    /// </summary>
    public class SimpleGestureRecognizer : ISymbolRecognizer
    {
        public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
        {
            onResult?.Invoke(RecognizeSync(strokes));
        }

        public RecognitionResult RecognizeSync(List<List<Vector2>> strokes)
        {
            if (strokes == null || strokes.Count == 0 || strokes[0].Count < 4)
            {
                return new RecognitionResult { isValid = false, rejectReason = "Too few points" };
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
            if (pathLen < 30f) return new RecognitionResult { isValid = false, rejectReason = "Stroke too short" };

            Vector2 start = pts[0];
            Vector2 end = pts[pts.Count - 1];
            float startEndDist = Vector2.Distance(start, end);
            float diag = Mathf.Sqrt(w * w + h * h);

            if (w > h * 2.4f && pathLen < w * 1.35f)
                return Hit("dash", 0.85f);

            if (h > w * 2.4f && pathLen < h * 1.35f)
                return Hit("I", 0.85f);

            if (w > h * 1.35f && pathLen >= w * 1.35f && startEndDist > w * 0.55f)
                return Hit("wave", 0.75f);

            if (startEndDist < diag * 0.35f && diag > 40f)
                return Hit("circle", 0.80f);

            Vector2 mid = pts[pts.Count / 2];
            if (mid.y < start.y - h * 0.45f && mid.y < end.y - h * 0.45f && Mathf.Abs(start.y - end.y) < h * 0.45f)
                return Hit("V", 0.80f);

            if (start.y > end.y + h * 0.45f && end.x > start.x + w * 0.45f && mid.y < start.y - h * 0.35f)
                return Hit("L", 0.78f);

            return new RecognitionResult { isValid = false, rejectReason = "Unrecognized" };
        }

        private static RecognitionResult Hit(string id, float conf) =>
            new RecognitionResult { symbolId = id, confidence = conf, isValid = true };
    }
}
