using System.Collections.Generic;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public sealed class PlantPickerRule
    {
        public int requiredCount;
        public bool requireStraightAndLobPair;
        public PlantType[] candidates;
        public string promptVi;
    }

    /// <summary>
    /// Single source of truth for plant picker candidate pools and validation rules
    /// on stages with LevelData.playerPicksPlants == true (1-6, 3-5, 3-6, 5-5, 5-6).
    /// </summary>
    public static class PlantPickerRules
    {
        public static readonly PlantType[] Map1Stage6Candidates =
        {
            PlantType.Peashooter,
            PlantType.SnowPea,
            PlantType.Threepeater
        };

        public static readonly PlantType[] Map3PairCandidates =
        {
            PlantType.SnowPea,
            PlantType.Threepeater,
            PlantType.FirePeashooter,
            PlantType.Repeater,
            PlantType.CabbagePult,
            PlantType.MelonPult
        };

        public static readonly PlantType[] Map5Pick8Candidates =
        {
            PlantType.Peashooter,
            PlantType.SnowPea,
            PlantType.Threepeater,
            PlantType.FirePeashooter,
            PlantType.Repeater,
            PlantType.CabbagePult,
            PlantType.MelonPult,
            PlantType.StraightShroom
        };

        public static bool ShouldShowPicker(LevelData level)
        {
            return level != null && level.playerPicksPlants;
        }

        public static PlantPickerRule GetRule(int map, int stage)
        {
            if (map == 1 && stage == 6)
            {
                return new PlantPickerRule
                {
                    requiredCount = 1,
                    requireStraightAndLobPair = false,
                    candidates = Map1Stage6Candidates,
                    promptVi = "Chọn 1 cây cho màn 1-6"
                };
            }
            if (map == 3 && (stage == 5 || stage == 6))
            {
                return new PlantPickerRule
                {
                    requiredCount = 2,
                    requireStraightAndLobPair = true,
                    candidates = Map3PairCandidates,
                    promptVi = $"Chọn 1 cây đạn thẳng + 1 cây vòng cầu cho màn 3-{stage}"
                };
            }
            if (map == 5 && (stage == 5 || stage == 6))
            {
                return new PlantPickerRule
                {
                    requiredCount = 1,
                    requireStraightAndLobPair = false,
                    candidates = Map5Pick8Candidates,
                    promptVi = $"Chọn 1 trong 8 cây cho màn 5-{stage}"
                };
            }
            return null;
        }

        public static bool ValidateSelection(int map, int stage, IReadOnlyList<PlantData> selected)
        {
            var rule = GetRule(map, stage);
            if (rule == null || selected == null || selected.Count != rule.requiredCount)
            {
                return false;
            }

            var allowed = new HashSet<PlantType>(rule.candidates);
            bool hasStraight = false;
            bool hasLob = false;

            for (int i = 0; i < selected.Count; i++)
            {
                var p = selected[i];
                if (p == null || !allowed.Contains(p.plantType)) return false;
                if (p.projectileStyle == ProjectileStyle.Straight) hasStraight = true;
                if (p.projectileStyle == ProjectileStyle.Lob) hasLob = true;
            }

            if (rule.requireStraightAndLobPair)
            {
                return hasStraight && hasLob;
            }
            return true;
        }

        public static List<PlantType> GetDefaultSelection(int map, int stage)
        {
            if (map == 3 && (stage == 5 || stage == 6))
            {
                return new List<PlantType> { PlantType.Threepeater, PlantType.MelonPult };
            }
            if (map == 5 && (stage == 5 || stage == 6))
            {
                return new List<PlantType> { PlantType.FirePeashooter };
            }
            return new List<PlantType> { PlantType.Peashooter };
        }
    }
}
