using System;
using UnityEngine;

namespace PvZSymbolZombies
{
    [Serializable]
    public sealed class SymbolEntry
    {
        public SymbolId id;
        public string displayName;
        public int level;
        public Sprite sprite;
    }

    [CreateAssetMenu(menuName = "PvZ Symbols/Symbol Library")]
    public sealed class SymbolLibrary : ScriptableObject
    {
        public SymbolEntry[] entries = new SymbolEntry[0];

        public SymbolEntry Find(SymbolId id)
        {
            if (entries == null) return null;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].id == id) return entries[i];
            return null;
        }
    }
}
