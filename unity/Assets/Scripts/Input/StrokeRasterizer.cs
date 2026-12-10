using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Normalizes raw touch strokes into a square bounding box with padding and
    /// rasterizes them onto a Texture2D (black stroke on white background, pad=0.12)
    /// to match ml/best_vit_b16_lr/common.py Preprocess 1-to-1.
    /// </summary>
    public static class StrokeRasterizer
    {
        public static Texture2D Rasterize(
            List<List<Vector2>> strokes,
            int size = 224,
            float paddingRatio = 0.12f,
            int brushRadius = 5)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var bgWhite = new Color32(255, 255, 255, 255);
            var inkBlack = new Color32(0, 0, 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bgWhite;

            if (strokes == null || strokes.Count == 0)
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                return tex;
            }

            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            int totalPts = 0;

            foreach (var stroke in strokes)
            {
                foreach (var p in stroke)
                {
                    if (p.x < minX) minX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y > maxY) maxY = p.y;
                    totalPts++;
                }
            }

            if (totalPts < 2)
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                return tex;
            }

            float w = Mathf.Max(1f, maxX - minX);
            float h = Mathf.Max(1f, maxY - minY);
            float span = Mathf.Max(w, h);
            // Match common.py: side = max(w, h) * (1 + 2 * pad)
            float side = span * (1f + 2f * paddingRatio);
            float scale = (size - 1f) / side;

            float offsetX = (size - w * scale) * 0.5f;
            float offsetY = (size - h * scale) * 0.5f;

            foreach (var stroke in strokes)
            {
                for (int i = 1; i < stroke.Count; i++)
                {
                    Vector2 a = stroke[i - 1];
                    Vector2 b = stroke[i];
                    int ax = Mathf.RoundToInt((a.x - minX) * scale + offsetX);
                    int ay = Mathf.RoundToInt((a.y - minY) * scale + offsetY);
                    int bx = Mathf.RoundToInt((b.x - minX) * scale + offsetX);
                    int by = Mathf.RoundToInt((b.y - minY) * scale + offsetY);
                    DrawLine(pixels, size, ax, ay, bx, by, brushRadius, inkBlack);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static void DrawLine(Color32[] pixels, int size, int x0, int y0, int x1, int y1, int r, Color32 col)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                for (int dy = -r; dy <= r; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= size) continue;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r) continue;
                        int px = cx + dx;
                        if (px < 0 || px >= size) continue;
                        pixels[py * size + px] = col;
                    }
                }
            }
        }
    }
}
