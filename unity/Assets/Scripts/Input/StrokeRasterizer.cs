using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Normalizes raw touch strokes into a square bounding box with padding and
    /// rasterizes them onto a binary Texture2D (white stroke on black background)
    /// so runtime inference matches training preprocessing.
    /// </summary>
    public static class StrokeRasterizer
    {
        public static Texture2D Rasterize(
            List<List<Vector2>> strokes,
            int size = 224,
            float paddingRatio = 0.14f,
            int brushRadius = 4)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var black = new Color32(0, 0, 0, 255);
            var white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = black;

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
            float pad = size * paddingRatio;
            float drawSpan = size - pad * 2f;
            float scale = drawSpan / span;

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
                    DrawLine(pixels, size, ax, ay, bx, by, brushRadius, white);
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
