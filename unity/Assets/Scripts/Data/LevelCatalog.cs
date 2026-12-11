using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "PlantTouchZombie/Level Catalog")]
    public class LevelCatalog : ScriptableObject
    {
        public const string ResourcePath = "LevelCatalog";
        public List<LevelData> levels = new List<LevelData>();
        public List<PlantData> allPlants = new List<PlantData>();

        public LevelData FindLevel(int map, int stage)
        {
            if (levels == null) return null;
            for (int i = 0; i < levels.Count; i++)
            {
                var lv = levels[i];
                if (lv != null && lv.mapIndex == map && lv.stageIndex == stage) return lv;
            }
            return null;
        }

        public PlantData FindPlant(PlantType type)
        {
            if (allPlants == null) return null;
            for (int i = 0; i < allPlants.Count; i++)
            {
                var p = allPlants[i];
                if (p != null && p.plantType == type) return p;
            }
            return null;
        }
    }
}
