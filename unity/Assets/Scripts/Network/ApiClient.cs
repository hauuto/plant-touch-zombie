using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PlantTouchZombie.Network
{
    [Serializable]
    public class LevelProgressEntry
    {
        public int level;
        public int score;
        public int stars;
    }

    [Serializable]
    public class ProgressResponse
    {
        public LevelProgressEntry[] levels;
    }

    [Serializable]
    public class CreatePlayerResponse
    {
        public string player_id;
    }

    [Serializable]
    public class SaveScoreRequest
    {
        public int level;
        public int score;
        public int stars;
    }

    /// <summary>
    /// FastAPI Cloud Backend client matching backend/main.py:
    /// GET /health, POST /players, POST /players/{id}/scores, GET /players/{id}/progress
    /// with X-API-Key header and automatic PlayerPrefs offline fallback.
    /// </summary>
    public class ApiClient : MonoBehaviour
    {
        public static ApiClient Instance { get; private set; }

        [Header("Backend Configuration")]
        [Tooltip("Azure VM HTTPS URL or local FastAPI URL (e.g. http://127.0.0.1:8000).")]
        public string baseUrl = "http://127.0.0.1:8000";
        public string apiKey = "dev-api-key";
        public int timeoutSeconds = 5;

        public string PlayerId { get; private set; }
        public bool IsOnline { get; private set; }

        private const string KeyPlayerId = "ptz_player_id";
        private const string KeyUnlockedLevel = "ptz_unlocked_level";
        private const string LocalConfigResourcePath = "api_config";

        [Serializable]
        private class LocalApiConfig
        {
            public string baseUrl;
            public string apiKey;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadLocalConfig();
            PlayerId = PlayerPrefs.GetString(KeyPlayerId, string.Empty);
        }

        private void LoadLocalConfig()
        {
            TextAsset configAsset = Resources.Load<TextAsset>(LocalConfigResourcePath);
            if (configAsset == null)
            {
                Debug.LogWarning("[ApiClient] Missing Resources/api_config.json; using default baseUrl and apiKey.");
                return;
            }

            try
            {
                LocalApiConfig cfg = JsonUtility.FromJson<LocalApiConfig>(configAsset.text);
                if (cfg == null)
                {
                    Debug.LogWarning("[ApiClient] Invalid Resources/api_config.json; using default baseUrl and apiKey.");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(cfg.baseUrl))
                {
                    baseUrl = cfg.baseUrl.Trim();
                }

                if (!string.IsNullOrWhiteSpace(cfg.apiKey))
                {
                    apiKey = cfg.apiKey.Trim();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ApiClient] Failed to parse Resources/api_config.json ({ex.Message}); using default baseUrl and apiKey.");
            }
        }

        private void Start()
        {
            StartCoroutine(EnsurePlayerCoroutine(null));
        }

        public int GetLocalUnlockedLevel()
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyUnlockedLevel, 1), 1, 6);
        }

        public int GetLocalBestScore(int level)
        {
            return PlayerPrefs.GetInt("ptz_best_score_" + level, 0);
        }

        public int GetLocalBestStars(int level)
        {
            return PlayerPrefs.GetInt("ptz_best_stars_" + level, 0);
        }

        public void SaveLocalProgress(int level, int score, int stars)
        {
            int prevScore = GetLocalBestScore(level);
            int prevStars = GetLocalBestStars(level);
            if (score > prevScore) PlayerPrefs.SetInt("ptz_best_score_" + level, score);
            if (stars > prevStars) PlayerPrefs.SetInt("ptz_best_stars_" + level, stars);

            int unlocked = GetLocalUnlockedLevel();
            if (level >= unlocked && level < 6)
            {
                PlayerPrefs.SetInt(KeyUnlockedLevel, level + 1);
            }
            PlayerPrefs.Save();
        }

        public void EnsurePlayer(Action<bool> onDone = null)
        {
            StartCoroutine(EnsurePlayerCoroutine(onDone));
        }

        public void SaveScore(int level, int score, int stars, Action<bool> onDone = null)
        {
            SaveLocalProgress(level, score, stars);
            StartCoroutine(SaveScoreCoroutine(level, score, stars, onDone));
        }

        public void FetchProgress(Action<List<LevelProgressEntry>> onDone = null)
        {
            StartCoroutine(FetchProgressCoroutine(onDone));
        }

        private IEnumerator EnsurePlayerCoroutine(Action<bool> onDone)
        {
            // Health check first
            using (var healthReq = UnityWebRequest.Get(baseUrl.TrimEnd('/') + "/health"))
            {
                healthReq.timeout = timeoutSeconds;
                yield return healthReq.SendWebRequest();
                IsOnline = (healthReq.result == UnityWebRequest.Result.Success);
            }

            if (!IsOnline)
            {
                onDone?.Invoke(false);
                yield break;
            }

            if (!string.IsNullOrEmpty(PlayerId))
            {
                onDone?.Invoke(true);
                yield break;
            }

            using (var req = new UnityWebRequest(baseUrl.TrimEnd('/') + "/players", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Array.Empty<byte>());
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("X-API-Key", apiKey);
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    var resp = JsonUtility.FromJson<CreatePlayerResponse>(req.downloadHandler.text);
                    if (resp != null && !string.IsNullOrEmpty(resp.player_id))
                    {
                        PlayerId = resp.player_id;
                        PlayerPrefs.SetString(KeyPlayerId, PlayerId);
                        PlayerPrefs.Save();
                        onDone?.Invoke(true);
                        yield break;
                    }
                }
            }

            onDone?.Invoke(false);
        }

        private IEnumerator SaveScoreCoroutine(int level, int score, int stars, Action<bool> onDone)
        {
            if (string.IsNullOrEmpty(PlayerId))
            {
                yield return EnsurePlayerCoroutine(null);
            }

            if (!IsOnline || string.IsNullOrEmpty(PlayerId))
            {
                onDone?.Invoke(false);
                yield break;
            }

            var payload = new SaveScoreRequest
            {
                level = Mathf.Clamp(level, 1, 6),
                score = score,
                stars = Mathf.Clamp(stars, 1, 3)
            };
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            string url = $"{baseUrl.TrimEnd('/')}/players/{PlayerId}/scores";

            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("X-API-Key", apiKey);
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                bool ok = req.result == UnityWebRequest.Result.Success;
                IsOnline = ok;
                onDone?.Invoke(ok);
            }
        }

        private IEnumerator FetchProgressCoroutine(Action<List<LevelProgressEntry>> onDone)
        {
            if (string.IsNullOrEmpty(PlayerId))
            {
                yield return EnsurePlayerCoroutine(null);
            }

            var merged = new List<LevelProgressEntry>();

            if (IsOnline && !string.IsNullOrEmpty(PlayerId))
            {
                string url = $"{baseUrl.TrimEnd('/')}/players/{PlayerId}/progress";
                using (var req = UnityWebRequest.Get(url))
                {
                    req.SetRequestHeader("X-API-Key", apiKey);
                    req.timeout = timeoutSeconds;
                    yield return req.SendWebRequest();

                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        var resp = JsonUtility.FromJson<ProgressResponse>(req.downloadHandler.text);
                        if (resp != null && resp.levels != null)
                        {
                            foreach (var e in resp.levels)
                            {
                                SaveLocalProgress(e.level, e.score, e.stars);
                                merged.Add(e);
                            }
                        }
                    }
                }
            }

            if (merged.Count == 0)
            {
                for (int lv = 1; lv <= 6; lv++)
                {
                    int s = GetLocalBestScore(lv);
                    if (s > 0)
                    {
                        merged.Add(new LevelProgressEntry { level = lv, score = s, stars = GetLocalBestStars(lv) });
                    }
                }
            }

            onDone?.Invoke(merged);
        }
    }
}
