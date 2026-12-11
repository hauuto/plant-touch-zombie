using System;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [CreateAssetMenu(menuName = "PlantTouchZombie/Baked Zombie Visuals")]
    public sealed class BakedZombieVisuals : ScriptableObject
    {
        [Serializable]
        public sealed class State
        {
            public string name;
            public Sprite[] symbols;
            public Sprite hiddenSprite;
            // Normalized source texture UVs: head cutout rectangle and face ellipses.
            public Vector4 headRect;
            public Vector4 face0, face1;
        }

        public Material material;
        public State[] states;

        public State Find(string name)
        {
            foreach (var state in states) if (state.name == name) return state;
            return states.Length > 0 ? states[0] : null;
        }

        public static int SymbolIndex(string id)
        {
            return Array.IndexOf(new[] { "dash", "I", "circle", "wave", "V", "L", "heart", "triangle",
                "N", "lightning", "M", "square", "E", "star", "hexagon" }, id);
        }
    }
}
