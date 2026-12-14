using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [Serializable]
    public class SymbolEntry
    {
        public string id;
        public string labelVi;
        public int introducedAtLevel;
        public Sprite icon;
    }

    [CreateAssetMenu(fileName = "SymbolDatabase", menuName = "PlantTouchZombie/Symbol Database")]
    public class SymbolDatabase : ScriptableObject
    {
        [Tooltip("Must preserve exact class index order from shared/symbols.json (0..14).")]
        public List<SymbolEntry> symbols = new List<SymbolEntry>();

        public SymbolEntry GetByIndex(int classIndex)
        {
            if (classIndex < 0 || classIndex >= symbols.Count) return null;
            return symbols[classIndex];
        }

        public SymbolEntry GetById(string id)
        {
            for (int i = 0; i < symbols.Count; i++)
            {
                if (symbols[i].id == id) return symbols[i];
            }
            return null;
        }

        public List<SymbolEntry> GetPoolForLevel(int level, bool cumulative = true)
        {
            var pool = new List<SymbolEntry>();
            for (int i = 0; i < symbols.Count; i++)
            {
                var s = symbols[i];
                if (cumulative ? (s.introducedAtLevel <= level) : (s.introducedAtLevel == level))
                {
                    pool.Add(s);
                }
            }
            return pool;
        }

        public static bool IsLaneCommandI(string id)
        {
            return !string.IsNullOrEmpty(id) && string.Equals(id, "I", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLaneCommandDigit(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.Length == 1 && id[0] >= '0' && id[0] <= '9') return true;
            return string.Equals(id, "two", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "three", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "four", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "five", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "six", StringComparison.OrdinalIgnoreCase);
        }

        public static List<SymbolEntry> FilterPoolForStage(List<SymbolEntry> pool, bool excludeLaneCommandI)
        {
            if (pool == null) return new List<SymbolEntry>();
            pool.RemoveAll(s => s == null
                || IsLaneCommandDigit(s.id)
                || (excludeLaneCommandI && IsLaneCommandI(s.id)));
            return pool;
        }

        public List<SymbolEntry> GetPoolForLevel(LevelData levelData)
        {
            return GetPoolForLevel(levelData, hasLaneBoundHero: false);
        }

        public List<SymbolEntry> GetPoolForLevel(LevelData levelData, bool hasLaneBoundHero)
        {
            if (levelData == null) return new List<SymbolEntry>();
            int effectiveLevel = levelData.symbolLevel > 0 ? levelData.symbolLevel : levelData.levelNumber;
            var pool = GetPoolForLevel(effectiveLevel, levelData.cumulativeSymbols);
            if (levelData.excludedSymbols != null && levelData.excludedSymbols.Count > 0)
            {
                var excluded = new HashSet<string>(levelData.excludedSymbols, StringComparer.OrdinalIgnoreCase);
                pool.RemoveAll(s => s != null && excluded.Contains(s.id));
            }
            bool excludeI = hasLaneBoundHero || levelData.IsMushroomStage;
            return FilterPoolForStage(pool, excludeI);
        }
    }
}
