using System;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    public sealed class ZombieMotionRig : ScriptableObject
    {
        public TextAsset motion;
        public Sprite[] parts, symbolSprites;
        public Sprite headSprite;
        public ZombieHeadArt headArt, passengerArt;
        public Material inkMaterial;

        [Serializable] public struct Pose
        {
            public int i;
            public float x, y, r, sx, sy, a;
        }

        [Serializable] public class Clip
        {
            public string name;
            public float stride;
            public Pose[] poses; // frame-major, one entry per layer
        }

        [Serializable] public class Timeline
        {
            public string[] names;
            public int head, fps;
            public bool authored;
            public int[] skins;
            public Clip[] clips;
            public Clip Find(string name)
            {
                foreach (var clip in clips) if (clip.name == name) return clip;
                throw new InvalidOperationException("Unknown zombie motion: " + name);
            }
        }

        [NonSerialized] Timeline cache;
        public Timeline Motion => cache ??= JsonUtility.FromJson<Timeline>(motion.text);
        void OnValidate() => cache = null;
    }
}
