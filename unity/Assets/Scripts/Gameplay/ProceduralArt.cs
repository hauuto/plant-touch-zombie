using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Code-drawn cartoon sprites (thick dark outline, soft shading) for content that has no art
    /// asset: sun, Sunflower, Wall-nut (3 damage stages), Cherry Bomb and placement highlight.
    /// </summary>
    public static class ProceduralArt
    {
        const int Size = 128;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Color Ink = new Color32(38, 26, 12, 255);

        public static Sprite Sun() => Get("sun", DrawSun, new Vector2(0.5f, 0.5f));
        public static Sprite Sunflower() => Get("sunflower", DrawSunflower, new Vector2(0.5f, 0.06f));
        public static Sprite WallNut(int stage) => Get("wallnut" + stage, c => DrawWallNut(c, stage), new Vector2(0.5f, 0.06f));
        public static Sprite CherryBomb() => Get("cherry", DrawCherry, new Vector2(0.5f, 0.06f));
        public static Sprite CellHighlight() => Get("cell", DrawCell, new Vector2(0.5f, 0.5f));

        static Sprite Get(string key, System.Action<Canvas> draw, Vector2 pivot)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var c = new Canvas(Size);
            draw(c);
            s = c.ToSprite(pivot);
            s.name = "Proc_" + key;
            Cache[key] = s;
            return s;
        }

        // ---------- drawings (coordinates in 0..128, y up) ----------

        static void DrawSun(Canvas c)
        {
            Color glow = new Color(1f, 0.85f, 0.2f, 0.35f);
            c.Disc(64, 64, 60, glow);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                c.Ellipse(64 + Mathf.Cos(a) * 40, 64 + Mathf.Sin(a) * 40, 12, 5, a, new Color32(255, 196, 40, 255), true);
            }
            c.Disc(64, 64, 34, Ink);
            c.Disc(64, 64, 31, new Color32(255, 214, 48, 255));
            c.Disc(58, 72, 16, new Color32(255, 246, 170, 255));
        }

        static void DrawSunflower(Canvas c)
        {
            Color stem = new Color32(70, 150, 40, 255);
            c.Rect(60, 6, 68, 56, Ink); c.Rect(62, 6, 66, 56, stem);
            c.Ellipse(44, 20, 20, 9, 0.5f, new Color32(84, 176, 52, 255), true);
            c.Ellipse(84, 20, 20, 9, -0.5f, new Color32(84, 176, 52, 255), true);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                c.Ellipse(64 + Mathf.Cos(a) * 34, 82 + Mathf.Sin(a) * 34, 17, 9, a, new Color32(255, 204, 30, 255), true);
            }
            c.Disc(64, 82, 27, Ink);
            c.Disc(64, 82, 24, new Color32(150, 92, 36, 255));
            c.Disc(56, 89, 5, Ink); c.Disc(72, 89, 5, Ink);
            c.Disc(57, 91, 2, Color.white); c.Disc(73, 91, 2, Color.white);
            c.Arc(64, 80, 10, 3.6f, 5.8f, 2.4f, Ink);
        }

        static void DrawWallNut(Canvas c, int stage)
        {
            c.Ellipse(64, 60, 44, 54, 0f, new Color32(190, 128, 62, 255), true);
            c.Ellipse(54, 78, 18, 22, 0f, new Color32(214, 158, 88, 255), false);
            // eyes
            c.Disc(50, 74, 10, Ink); c.Disc(50, 74, 8, Color.white); c.Disc(53, 73, 4, Ink);
            c.Disc(80, 74, 10, Ink); c.Disc(80, 74, 8, Color.white); c.Disc(83, 73, 4, Ink);
            if (stage == 0) c.Arc(66, 50, 9, 3.8f, 5.6f, 2f, Ink);
            else c.Line(56, 46, 76, 44, 2.4f, Ink);
            if (stage >= 1) { c.Line(30, 96, 44, 82, 2.6f, Ink); c.Line(44, 82, 38, 70, 2.6f, Ink); }
            if (stage >= 2) { c.Line(96, 40, 82, 52, 2.6f, Ink); c.Line(82, 52, 90, 62, 2.6f, Ink); c.Line(40, 30, 52, 22, 2.6f, Ink); }
        }

        static void DrawCherry(Canvas c)
        {
            Color stem = new Color32(70, 140, 40, 255);
            c.Line(46, 52, 64, 100, 3.4f, Ink); c.Line(46, 52, 64, 100, 2f, stem);
            c.Line(84, 46, 64, 100, 3.4f, Ink); c.Line(84, 46, 64, 100, 2f, stem);
            c.Ellipse(74, 104, 14, 7, 0.4f, new Color32(90, 176, 52, 255), true);
            c.Disc(44, 40, 27, Ink); c.Disc(44, 40, 24, new Color32(214, 30, 36, 255));
            c.Disc(86, 36, 27, Ink); c.Disc(86, 36, 24, new Color32(200, 24, 30, 255));
            c.Disc(36, 50, 6, new Color32(255, 170, 170, 255)); c.Disc(78, 46, 6, new Color32(255, 170, 170, 255));
            c.Line(36, 34, 52, 36, 2f, Ink); c.Line(78, 30, 94, 32, 2f, Ink); // angry brows
        }

        static void DrawCell(Canvas c)
        {
            c.RoundRect(6, 6, 122, 122, 18, new Color(1f, 1f, 1f, 0.55f));
            c.RoundRect(12, 12, 116, 116, 14, new Color(1f, 1f, 1f, 0.18f));
        }

        // ---------- tiny anti-aliased raster ----------

        class Canvas
        {
            readonly int _n;
            readonly Color[] _px;
            public Canvas(int n) { _n = n; _px = new Color[n * n]; }

            void Blend(int x, int y, Color col, float cov)
            {
                if (x < 0 || y < 0 || x >= _n || y >= _n || cov <= 0f) return;
                float a = col.a * Mathf.Clamp01(cov);
                var d = _px[y * _n + x];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                Color o = (col * a + d * d.a * (1f - a)) / outA;
                o.a = outA;
                _px[y * _n + x] = o;
            }

            void Shape(float minX, float minY, float maxX, float maxY, System.Func<float, float, float> sdf, Color col)
            {
                int x0 = Mathf.Max(0, (int)minX - 2), x1 = Mathf.Min(_n - 1, (int)maxX + 2);
                int y0 = Mathf.Max(0, (int)minY - 2), y1 = Mathf.Min(_n - 1, (int)maxY + 2);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        Blend(x, y, col, 0.5f - sdf(x + 0.5f, y + 0.5f));
            }

            public void Disc(float cx, float cy, float r, Color col) =>
                Shape(cx - r, cy - r, cx + r, cy + r, (x, y) => Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - r, col);

            public void Ellipse(float cx, float cy, float rx, float ry, float angle, Color col, bool outlined)
            {
                if (outlined) EllipseRaw(cx, cy, rx + 2.6f, ry + 2.6f, angle, Ink);
                EllipseRaw(cx, cy, rx, ry, angle, col);
            }

            void EllipseRaw(float cx, float cy, float rx, float ry, float angle, Color col)
            {
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle), m = Mathf.Max(rx, ry);
                Shape(cx - m, cy - m, cx + m, cy + m, (x, y) =>
                {
                    float dx = x - cx, dy = y - cy;
                    float u = (dx * ca + dy * sa) / rx, v = (-dx * sa + dy * ca) / ry;
                    return (Mathf.Sqrt(u * u + v * v) - 1f) * Mathf.Min(rx, ry);
                }, col);
            }

            public void Rect(float x0, float y0, float x1, float y1, Color col) =>
                Shape(x0, y0, x1, y1, (x, y) => Mathf.Max(Mathf.Max(x0 - x, x - x1), Mathf.Max(y0 - y, y - y1)), col);

            public void RoundRect(float x0, float y0, float x1, float y1, float r, Color col)
            {
                float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, hx = (x1 - x0) * 0.5f - r, hy = (y1 - y0) * 0.5f - r;
                Shape(x0, y0, x1, y1, (x, y) =>
                {
                    float qx = Mathf.Abs(x - cx) - hx, qy = Mathf.Abs(y - cy) - hy;
                    return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                }, col);
            }

            public void Line(float ax, float ay, float bx, float by, float w, Color col)
            {
                Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by);
                Shape(Mathf.Min(ax, bx) - w, Mathf.Min(ay, by) - w, Mathf.Max(ax, bx) + w, Mathf.Max(ay, by) + w, (x, y) =>
                {
                    Vector2 p = new Vector2(x, y), ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                    return Vector2.Distance(p, a + ab * t) - w;
                }, col);
            }

            public void Arc(float cx, float cy, float r, float a0, float a1, float w, Color col)
            {
                int steps = 16;
                for (int i = 0; i < steps; i++)
                {
                    float t0 = Mathf.Lerp(a0, a1, (float)i / steps), t1 = Mathf.Lerp(a0, a1, (float)(i + 1) / steps);
                    Line(cx + Mathf.Cos(t0) * r, cy + Mathf.Sin(t0) * r, cx + Mathf.Cos(t1) * r, cy + Mathf.Sin(t1) * r, w, col);
                }
            }

            public Sprite ToSprite(Vector2 pivot)
            {
                var tex = new Texture2D(_n, _n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                tex.SetPixels(_px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, _n, _n), pivot, _n);
            }
        }
    }
}
