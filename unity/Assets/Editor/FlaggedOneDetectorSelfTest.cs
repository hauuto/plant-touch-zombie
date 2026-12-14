using System;
using System.Collections.Generic;
using PlantTouchZombie.Input;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    public static class FlaggedOneDetectorSelfTest
    {
        public const float Surface = 1260f;

        /// <summary>Samples a polyline every ~10 px (y up), with optional deterministic jitter.</summary>
        public static List<Vector2> Path(float noise, params float[] xy)
        {
            var rng = new System.Random(7);
            var pts = new List<Vector2>();
            for (int i = 0; i + 3 < xy.Length; i += 2)
            {
                var a = new Vector2(xy[i], xy[i + 1]);
                var b = new Vector2(xy[i + 2], xy[i + 3]);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 10f));
                for (int k = i == 0 ? 0 : 1; k <= n; k++)
                {
                    var p = Vector2.Lerp(a, b, k / (float)n);
                    if (noise > 0f)
                        p += new Vector2((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f) * 2f * noise;
                    pts.Add(p);
                }
            }
            return pts;
        }

        /// <summary>A "1": stem of 400 px tilted by tilt degrees, flag of ratio*400 px at flagAngle from the stem.</summary>
        public static List<Vector2> One(float tilt, float ratio, float flagAngle, int side, bool fromBottom, float noise)
        {
            var apex = new Vector2(600, 800);
            Vector2 down = Quaternion.Euler(0, 0, tilt) * Vector2.down;
            Vector2 foot = apex + down * 400f;
            Vector2 flagDir = Quaternion.Euler(0, 0, -side * flagAngle) * down;   // side -1: flag to the left
            Vector2 tip = apex + flagDir * (400f * ratio);
            var pts = Path(noise, tip.x, tip.y, apex.x, apex.y, foot.x, foot.y);
            if (fromBottom) pts.Reverse();
            return pts;
        }

        private static List<Vector2> Curve(int n, Func<float, Vector2> f)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= n; i++) pts.Add(f(i / (float)n));
            return pts;
        }

        public static List<(string name, List<Vector2> pts)> Positives() => new List<(string, List<Vector2>)>
        {
            ("flag left, top-down", One(0, .25f, 45, -1, false, 0)),
            ("flag right, top-down", One(0, .25f, 45, 1, false, 0)),
            ("flag left, bottom-up", One(0, .25f, 45, -1, true, 0)),
            ("flag right, bottom-up", One(0, .25f, 45, 1, true, 0)),
            ("tilt +15", One(15, .25f, 40, -1, false, 0)),
            ("tilt -15", One(-15, .25f, 40, -1, false, 0)),
            ("tilt +10 bottom-up", One(10, .25f, 40, -1, true, 0)),
            ("short flag 0.15", One(0, .15f, 45, -1, false, 0)),
            ("long flag 0.36", One(0, .36f, 45, -1, false, 0)),
            ("steep flag 30deg", One(0, .30f, 30, -1, false, 0)),
            ("open flag 65deg", One(0, .25f, 65, -1, false, 0)),
            ("noise 3px", One(0, .28f, 45, -1, false, 3)),
            ("noise 3px bottom-up", One(5, .28f, 45, -1, true, 3)),
            ("small but valid", Path(0, 600, 390, 640, 430, 640, 200))
        };

        public static List<(string name, List<Vector2> pts)> Negatives() => new List<(string, List<Vector2>)>
        {
            ("L", Path(0, 500, 800, 500, 400, 700, 400)),
            ("L tall", Path(0, 500, 800, 500, 400, 580, 400)),
            ("flag at bottom", Path(0, 600, 800, 600, 400, 540, 460)),
            ("V", Path(0, 450, 800, 600, 400, 750, 800)),
            ("V narrow", Path(0, 540, 800, 600, 400, 660, 800)),
            ("caret", Path(0, 450, 400, 600, 800, 750, 400)),
            ("N", Path(0, 450, 400, 450, 800, 700, 400, 700, 800)),
            ("N narrow", Path(0, 540, 400, 540, 800, 660, 400, 660, 800)),
            ("M", Path(0, 400, 400, 450, 800, 600, 550, 750, 800, 800, 400)),
            ("E", Path(0, 700, 800, 450, 800, 450, 600, 650, 600, 450, 600, 450, 400, 700, 400)),
            ("7", Path(0, 450, 800, 700, 800, 550, 400)),
            ("7 narrow", Path(0, 540, 800, 660, 800, 600, 400)),
            ("tick", Path(0, 500, 550, 580, 450, 780, 800)),
            ("tick upright", Path(0, 560, 520, 600, 450, 640, 800)),
            ("dash", Path(0, 400, 600, 800, 600)),
            ("I no flag", Path(0, 600, 800, 600, 400)),
            ("I no flag bottom-up", Path(0, 600, 400, 600, 800)),
            ("I jitter", Path(3, 600, 800, 603, 400)),
            ("slash 45", Path(0, 450, 450, 750, 750)),
            ("flag too long 0.7", One(0, .7f, 40, -1, false, 0)),
            ("stem tilt 35", One(35, .25f, 45, -1, false, 0)),
            ("flag level (90deg)", One(0, .25f, 92, -1, false, 0)),
            ("too small", Path(0, 600, 370, 620, 390, 620, 270)),
            ("circle", Curve(60, t => new Vector2(600, 600) + 180f * new Vector2(Mathf.Cos(t * 6.283f), Mathf.Sin(t * 6.283f)))),
            ("heart", Curve(80, t => { float a = t * 6.283f; return new Vector2(600 + 12f * 16f * Mathf.Pow(Mathf.Sin(a), 3),
                600 + 12f * (13f * Mathf.Cos(a) - 5f * Mathf.Cos(2 * a) - 2f * Mathf.Cos(3 * a) - Mathf.Cos(4 * a))); })),
            ("triangle", Path(0, 600, 800, 450, 450, 750, 450, 600, 800)),
            ("square", Path(0, 450, 800, 450, 500, 750, 500, 750, 800, 450, 800)),
            ("star", Path(0, 450, 420, 600, 800, 750, 420, 400, 660, 800, 660, 450, 420)),
            ("wave", Curve(60, t => new Vector2(400 + 400 * t, 600 + 80 * Mathf.Sin(t * 12.566f)))),
            ("hexagon", Path(0, 525, 750, 675, 750, 750, 620, 675, 490, 525, 490, 450, 620, 525, 750)),
            ("lightning", Path(0, 680, 850, 520, 620, 660, 620, 500, 390)),
            ("bracket (", Curve(40, t => new Vector2(600 - 90 * Mathf.Sin(t * 3.1416f), 800 - 400 * t)))
        };

        [MenuItem("PlantTouchZombie/Run Flagged One Self-Test")]
        public static void Run() => RunAll();

        public static (int pass, int total) RunAll()
        {
            int pass = 0, total = 0;
            var report = new System.Text.StringBuilder();
            void Check(string name, bool ok)
            {
                total++;
                if (ok) pass++;
                report.AppendLine($"  {(ok ? "PASS" : "FAIL")} {name}");
            }

            foreach (var c in Positives()) Check("+ " + c.name, FlaggedOneDetector.IsFlaggedOne(c.pts, Surface));
            foreach (var c in Negatives()) Check("- " + c.name, !FlaggedOneDetector.IsFlaggedOne(c.pts, Surface));

            var one = new List<List<Vector2>> { One(0, .25f, 45, -1, false, 0) };
            var realL = new List<List<Vector2>> { Path(0, 500, 800, 500, 400, 700, 400) };
            Check("- two strokes", !LaneRule.TryFlaggedOne(null, new List<List<Vector2>> { one[0], one[0] }, Surface));
            Check("route: AI=L + flag -> I", LaneRule.TryFlaggedOne("L", one, Surface));
            Check("route: AI rejected + flag -> I", LaneRule.TryFlaggedOne(null, one, Surface));
            Check("route: real L stays L", !LaneRule.TryFlaggedOne("L", realL, Surface));
            foreach (var cmd in new[] { "I", "two", "three", "four", "five" })
                Check("route: AI=" + cmd + " is kept", !LaneRule.TryFlaggedOne(cmd, one, Surface));

            string summary = $"[FlaggedOneDetectorSelfTest] {pass}/{total} PASS (positives={Positives().Count}, negatives={Negatives().Count})\n{report}";
            if (pass == total) Debug.Log(summary); else Debug.LogError(summary);
            return (pass, total);
        }
    }
}
