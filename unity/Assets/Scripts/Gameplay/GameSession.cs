using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public static class GameSession
    {
        public static int SelectedMapIndex = 1;   // 1..5
        public static int SelectedStageIndex = 1; // 1..6
        public static int SelectedLevelIndex = 0; // 0..29 (flat fallback)
        public static bool HasExplicitSelection = false;
        public static readonly List<PlantType> SelectedHeroPlantTypes = new List<PlantType>();

        // Next requests the same picker used by the menu, once per transition.
        private static bool _pickerPending;

        public static bool PrepareNextStage(int index, LevelData level)
        {
            SelectedLevelIndex = index;
            SelectedMapIndex = level != null && level.mapIndex > 0 ? level.mapIndex : index / MapProgress.StagesPerMap + 1;
            SelectedStageIndex = level != null && level.stageIndex > 0 ? level.stageIndex : index % MapProgress.StagesPerMap + 1;
            HasExplicitSelection = true;
            ClearSelectedHeroPlants();
            _pickerPending = level != null ? PlantPickerRules.ShouldShowPicker(level)
                : PlantPickerRules.GetRule(SelectedMapIndex, SelectedStageIndex) != null;
            return _pickerPending;
        }

        public static bool ConsumePickerRequest()
        {
            bool pending = _pickerPending;
            _pickerPending = false;
            return pending;
        }

        public static void ClearSelectedHeroPlants()
        {
            SelectedHeroPlantTypes.Clear();
        }

        public static void SetSelectedHeroPlants(IEnumerable<PlantType> types)
        {
            SelectedHeroPlantTypes.Clear();
            if (types == null) return;
            foreach (var t in types) SelectedHeroPlantTypes.Add(t);
        }
    }

    /// <summary>
    /// Local (map, stage) progression stored in new PlayerPrefs keys.
    /// Legacy single-index keys are intentionally ignored.
    /// </summary>
    public static class MapProgress
    {
        public const int MapCount = 5;
        public const int StagesPerMap = 6;
        public const int TotalStages = MapCount * StagesPerMap;

        public static readonly string[] MapNames =
        {
            "1. Vườn ngày",
            "2. Vườn đêm",
            "3. Sông",
            "4. Sông tối",
            "5. Nóc nhà"
        };

        private const string KeyUnlockedFlat = "ptz_ms_unlocked_flat";

        public static int ToFlatStage(int map, int stage)
        {
            int m = Mathf.Clamp(map, 1, MapCount);
            int s = Mathf.Clamp(stage, 1, StagesPerMap);
            return (m - 1) * StagesPerMap + s;
        }

        public static int GetUnlockedFlat()
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyUnlockedFlat, 1), 1, TotalStages);
        }

        public static bool IsMapUnlocked(int map)
        {
            int firstStageOfMap = ToFlatStage(map, 1);
            return GetUnlockedFlat() >= firstStageOfMap;
        }

        public static bool IsStageUnlocked(int map, int stage)
        {
            return GetUnlockedFlat() >= ToFlatStage(map, stage);
        }

        public static int GetBestScore(int map, int stage)
        {
            return PlayerPrefs.GetInt($"ptz_ms_best_score_m{map}_s{stage}", 0);
        }

        public static int GetBestStars(int map, int stage)
        {
            return PlayerPrefs.GetInt($"ptz_ms_best_stars_m{map}_s{stage}", 0);
        }

        public static void RecordVictory(int map, int stage, int score, int stars)
        {
            int m = Mathf.Clamp(map, 1, MapCount);
            int s = Mathf.Clamp(stage, 1, StagesPerMap);

            int prevScore = GetBestScore(m, s);
            int prevStars = GetBestStars(m, s);
            if (score > prevScore)
            {
                PlayerPrefs.SetInt($"ptz_ms_best_score_m{m}_s{s}", score);
            }
            if (stars > prevStars)
            {
                PlayerPrefs.SetInt($"ptz_ms_best_stars_m{m}_s{s}", stars);
            }

            int nextFlat = Mathf.Min(TotalStages, ToFlatStage(m, s) + 1);
            if (nextFlat > GetUnlockedFlat())
            {
                PlayerPrefs.SetInt(KeyUnlockedFlat, nextFlat);
            }
            PlayerPrefs.Save();
        }

        public static void SavePickedPlants(int map, int stage, IReadOnlyList<PlantType> types)
        {
            string key = $"ptz_ms_picked_plants_m{map}_s{stage}";
            if (types == null || types.Count == 0)
            {
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                return;
            }
            var names = new string[types.Count];
            for (int i = 0; i < types.Count; i++) names[i] = types[i].ToString();
            PlayerPrefs.SetString(key, string.Join(",", names));
            PlayerPrefs.Save();
        }

        public static List<PlantType> LoadPickedPlants(int map, int stage)
        {
            var result = new List<PlantType>();
            string key = $"ptz_ms_picked_plants_m{map}_s{stage}";
            string raw = PlayerPrefs.GetString(key, string.Empty);
            if (string.IsNullOrEmpty(raw)) return result;
            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (Enum.TryParse(parts[i].Trim(), true, out PlantType parsed))
                {
                    result.Add(parsed);
                }
            }
            return result;
        }
    }
}
