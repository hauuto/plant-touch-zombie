using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "PlantTouchZombie/Level Catalog")]
    public class LevelCatalog : ScriptableObject
    {
        public const string ResourcePath = "LevelCatalog";
        public const string PlantResourcePath = "PlantCatalog";
        public List<LevelData> levels = new List<LevelData>();
        public List<PlantData> allPlants = new List<PlantData>();

        [System.Serializable]
        public struct MapEntry
        {
            public int number;
            public string displayName;
        }

        public List<MapEntry> maps = new List<MapEntry>();

        public static string MapResourcePath(int map) => $"Maps/Map{map}";

        public static LevelCatalog LoadMap(int map) => Resources.Load<LevelCatalog>(MapResourcePath(map));

#if UNITY_EDITOR
        public static List<LevelData> LoadAllLevels()
        {
            var result = new List<LevelData>();
            for (int map = 1; map <= Gameplay.MapProgress.MapCount; map++)
            {
                var catalog = LoadMap(map);
                if (catalog != null) result.AddRange(catalog.levels);
            }
            return result;
        }
#endif

        public LevelData FindLevel(int map, int stage)
        {
            if (levels == null) return null;
            for (int i = 0; i < levels.Count; i++)
            {
                var lv = levels[i];
                if (lv != null && lv.mapIndex == map && lv.stageIndex == stage) return lv;
            }
            if (maps.Exists(entry => entry.number == map))
            {
                var catalog = LoadMap(map);
                if (catalog != null) return catalog.FindLevel(map, stage);
            }
            return null;
        }

        public PlantData FindPlant(PlantType type)
        {
            var plants = allPlants;
            if ((plants == null || plants.Count == 0) && maps.Count > 0)
                plants = Resources.Load<LevelCatalog>(PlantResourcePath)?.allPlants;
            if (plants == null) return null;
            for (int i = 0; i < plants.Count; i++)
            {
                var p = plants[i];
                if (p != null && p.plantType == type) return p;
            }
            return null;
        }
    }
}
