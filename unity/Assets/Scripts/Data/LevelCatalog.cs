using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "PlantTouchZombie/Level Catalog")]
    public class LevelCatalog : ScriptableObject
    {
        public const string ResourcePath = "LevelCatalog";
        public List<LevelData> levels = new List<LevelData>();
    }
}
