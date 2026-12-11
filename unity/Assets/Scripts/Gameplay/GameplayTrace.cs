using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Local Editor diagnostics. Record/Raster calls and their arguments are stripped from player builds.</summary>
    public static class GameplayTrace
    {
        [Serializable] public sealed class ZombieState
        {
            public int id, lane, hp, maxHp;
            public string type, symbol, faceSymbol;
            public string[] chain;
            public bool alive, windingUp;
            public float x;
        }

        [Serializable] public sealed class Entry
        {
            public string kind, utc, detail, symbol, source, raster;
            public int sequence, frame, gestureId, castId, projectileId, level, damage, strokeCount, pointCount;
            public float elapsed, confidence, oodDistance, inferenceMs;
            public bool accepted, stunned;
            public ZombieState before, after;
            public ZombieState[] targets;
        }

        private static string directory;
        private static bool failed;
        private static int nextId, sequence;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // IDs correlate one submitted drawing -> cast -> projectile. They do not control gameplay.
        public static int NextId()
        {
#if UNITY_EDITOR
            return ++nextId;
#else
            return 0;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            directory = null;
            failed = false;
            nextId = sequence = 0;
        }

        public static ZombieState Snapshot(ZombieController zombie)
        {
            if (zombie == null) return null;
            var face = zombie.GetComponent<ZombieVisualView>();
            return new ZombieState
            {
                id = zombie.TraceId, lane = zombie.LaneIndex, hp = zombie.CurrentHp,
                maxHp = zombie.Data != null ? zombie.Data.maxHp : 0,
                type = zombie.Data != null ? zombie.Data.zombieType.ToString() : "unknown",
                symbol = zombie.CurrentSymbol != null ? zombie.CurrentSymbol.id : null,
                faceSymbol = face != null ? face.CurrentId : null,
                chain = zombie.GetSymbolChainIds(), alive = zombie.IsAlive,
                windingUp = zombie.IsWindingUp, x = zombie.transform.position.x
            };
        }

        public static ZombieState[] Snapshots(System.Collections.Generic.IReadOnlyList<ZombieController> zombies)
        {
            var states = new ZombieState[zombies.Count];
            for (int i = 0; i < states.Length; i++) states[i] = Snapshot(zombies[i]);
            return states;
        }

        public static int CountPoints(System.Collections.Generic.IReadOnlyList<System.Collections.Generic.List<Vector2>> strokes)
        {
            int count = 0;
            for (int i = 0; i < strokes.Count; i++) count += strokes[i].Count;
            return count;
        }

        [Conditional("UNITY_EDITOR")]
        public static void Record(Entry entry)
        {
            if (failed) return;
            try
            {
                EnsureSession();
                entry.utc = DateTime.UtcNow.ToString("O");
                entry.sequence = ++sequence;
                entry.frame = Time.frameCount;
                entry.elapsed = Time.realtimeSinceStartup;
                entry.confidence = Finite(entry.confidence);
                entry.oodDistance = Finite(entry.oodDistance);
                entry.inferenceMs = Finite(entry.inferenceMs);
                File.AppendAllText(Path.Combine(directory, "events.jsonl"), JsonUtility.ToJson(entry) + "\n", Utf8);
            }
            catch (Exception exception) { Disable(exception); }
        }

        [Conditional("UNITY_EDITOR")]
        public static void Raster(int gestureId, Texture2D texture)
        {
            if (failed) return;
            try
            {
                EnsureSession();
                string file = "gesture-" + gestureId.ToString("D6") + ".png";
                File.WriteAllBytes(Path.Combine(directory, file), texture.EncodeToPNG());
                Record(new Entry { kind = "raster_prepared", gestureId = gestureId, raster = file });
            }
            catch (Exception exception) { Disable(exception); }
        }

        private static void EnsureSession()
        {
            if (directory != null) return;
            string root = Environment.GetEnvironmentVariable("PTZ_TRACE_ROOT");
            if (string.IsNullOrEmpty(root)) root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/gameplay-traces"));
            directory = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(root, "latest.txt"), directory, Utf8);
            // Set the directory before Record so the session header cannot recurse.
            Record(new Entry { kind = "session_start", detail = "Local Editor trace; Unity " + Application.unityVersion + "; " + Application.dataPath });
        }

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
        private static void Disable(Exception exception)
        {
            failed = true;
            UnityEngine.Debug.LogWarning("[GameplayTrace] Local diagnostics disabled: " + exception.Message);
        }
    }
}
