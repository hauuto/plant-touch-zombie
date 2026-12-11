using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public static class GameSession
    {
        public static int SelectedMapIndex = 1;   // 1..5
        public static int SelectedStageIndex = 1; // 1..6
        public static int SelectedLevelIndex = 0; // 0..29 (flat fallback)
        public static bool HasExplicitSelection = false;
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
    }
}
