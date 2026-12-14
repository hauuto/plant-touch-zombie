using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Visible (alpha > 50%) pixel bounds and centroid of sprites, in world space. Cached per sprite.</summary>
    public static class SpriteOpaque
    {
        private struct Stats
        {
            public Rect local;        // opaque rectangle in sprite-local units
            public Vector2 centroid;  // alpha centroid in sprite-local units
            public float area;        // opaque area in local units^2
        }

        private static readonly Dictionary<Sprite, Stats> Cache = new Dictionary<Sprite, Stats>();

        /// <summary>Union of the enabled SpriteRenderers under root (root included).</summary>
        public static bool TryMeasure(Transform root, out Rect bounds, out Vector2 centroid)
        {
            bounds = default; centroid = default;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, weight = 0f;
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!sr.enabled || sr.sprite == null || sr.color.a <= 0.5f) continue;
                Stats s = Get(sr.sprite);
                if (s.area <= 0f) continue;
                var m = sr.transform.localToWorldMatrix;
                float fx = sr.flipX ? -1f : 1f, fy = sr.flipY ? -1f : 1f;
                for (int i = 0; i < 4; i++)
                {
                    var p = m.MultiplyPoint3x4(new Vector3(fx * (i % 2 == 0 ? s.local.xMin : s.local.xMax),
                        fy * (i < 2 ? s.local.yMin : s.local.yMax), 0f));
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
                var c = m.MultiplyPoint3x4(new Vector3(fx * s.centroid.x, fy * s.centroid.y, 0f));
                float w = s.area * Mathf.Abs(sr.transform.lossyScale.x * sr.transform.lossyScale.y);
                centroid += new Vector2(c.x, c.y) * w;
                weight += w;
            }
            if (weight <= 0f) return false;
            centroid /= weight;
            bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private static Stats Get(Sprite sprite)
        {
            if (Cache.TryGetValue(sprite, out var cached)) return cached;
            var stats = Compute(sprite);
            Cache[sprite] = stats;
            return stats;
        }

        private static Stats Compute(Sprite sprite)
        {
            int w, h;
            var pixels = ReadPixels(sprite, out w, out h);
                int x0 = w, y0 = h, x1 = -1, y1 = -1, count = 0;
                double sx = 0, sy = 0;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (pixels[y * w + x].a <= 127) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    sx += x + 0.5; sy += y + 0.5; count++;
                }
                if (count == 0) return default;
                float ppu = sprite.pixelsPerUnit;
                Vector2 origin = sprite.textureRectOffset - sprite.pivot;   // texture-rect pixel -> pivot space
                return new Stats
                {
                    local = Rect.MinMaxRect((x0 + origin.x) / ppu, (y0 + origin.y) / ppu,
                        (x1 + 1 + origin.x) / ppu, (y1 + 1 + origin.y) / ppu),
                    centroid = new Vector2((float)(sx / count) + origin.x, (float)(sy / count) + origin.y) / ppu,
                    area = count / (ppu * ppu)
                };
        }

        private static Color32[] ReadPixels(Sprite sprite, out int w, out int h)
        {
            var source = sprite.texture;
            Rect rect = sprite.textureRect;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            w = Mathf.Max(1, (int)rect.width);
            h = Mathf.Max(1, (int)rect.height);
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(rect.x, rect.y, w, h), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (Application.isPlaying) Object.Destroy(copy); else Object.DestroyImmediate(copy);
            }
        }

        /// <summary>
        /// World-space footprint of the plant's root: the opaque pixels in the lowest BaseBand of the
        /// lowest sprite under root. Arms, leaves and launchers higher up are ignored.
        /// </summary>
        public static bool TryMeasureBase(Transform root, out Rect footprint)
        {
            footprint = default;
            SpriteRenderer lowest = null;
            float lowestY = float.MaxValue;
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!sr.enabled || sr.sprite == null || sr.color.a <= 0.5f) continue;
                Stats s = Get(sr.sprite);
                if (s.area <= 0f) continue;
                float y = sr.transform.TransformPoint(new Vector3(0f, sr.flipY ? -s.local.yMax : s.local.yMin, 0f)).y;
                if (y < lowestY) { lowestY = y; lowest = sr; }
            }
            if (lowest == null) return false;

            Rect local = GetBase(lowest.sprite);
            float x0 = lowest.flipX ? -local.xMax : local.xMin, x1 = lowest.flipX ? -local.xMin : local.xMax;
            float y0 = lowest.flipY ? -local.yMax : local.yMin, y1 = lowest.flipY ? -local.yMin : local.yMax;
            Vector3 a = lowest.transform.TransformPoint(new Vector3(x0, y0, 0f));
            Vector3 b = lowest.transform.TransformPoint(new Vector3(x1, y1, 0f));
            footprint = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        private const float BaseBand = 0.2f;
        private static readonly Dictionary<Sprite, Rect> BaseCache = new Dictionary<Sprite, Rect>();

        private static Rect GetBase(Sprite sprite)
        {
            if (BaseCache.TryGetValue(sprite, out var cached)) return cached;
            int w, h;
            var pixels = ReadPixels(sprite, out w, out h);
            int bottom = h, top = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (pixels[y * w + x].a > 127) { bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y); }
            int limit = bottom + Mathf.Max(1, Mathf.RoundToInt((top - bottom + 1) * BaseBand));
            int left = w, right = -1;
            for (int y = bottom; y < limit && y < h; y++)
            for (int x = 0; x < w; x++)
                if (pixels[y * w + x].a > 127) { left = Mathf.Min(left, x); right = Mathf.Max(right, x); }
            float ppu = sprite.pixelsPerUnit;
            Vector2 origin = sprite.textureRectOffset - sprite.pivot;
            var result = Rect.MinMaxRect((left + origin.x) / ppu, (bottom + origin.y) / ppu,
                (right + 1 + origin.x) / ppu, (limit + origin.y) / ppu);
            BaseCache[sprite] = result;
            return result;
        }
    }
}
