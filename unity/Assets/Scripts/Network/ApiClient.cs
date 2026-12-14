using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using PlantTouchZombie.Gameplay;

namespace PlantTouchZombie.Network
{
    [Serializable]
    public class LevelProgressEntry
    {
        public int map;
        public int stage;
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
        public int map;
        public int stage;
        public int score;
        public int stars;
    }

    public class RunReport
    {
        public int map;
        public int stage;
        public int level;
        public bool won;
        public int score;
        public int stars;
        public float durationS;
        public int strokesTotal;
        public int strokesCorrect;
        public int mistakes;
        public int zombiesKilled;
        public Dictionary<string, (int correct, int wrong)> symbols;
    }

    /// <summary>
    /// FastAPI Cloud Backend client matching backend/main.py:
    /// GET /health, POST /players, POST /players/{id}/scores, POST /players/{id}/runs, GET /players/{id}/progress
    /// with X-API-Key header, persistent retry queue, and PlayerPrefs offline fallback.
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
        public bool HealthChecked { get; private set; }
        public event Action<bool> OnOnlineStateChanged;

        private float _lastHealthCheckTime = -999f;

        private const string KeyPlayerId = "ptz_player_id";
        private const string KeyPendingQueue = "ptz_pending_queue";
        private const string LocalConfigResourcePath = "api_config";
        private const int MaxMap = MapProgress.MapCount;
        private const int MaxStage = MapProgress.StagesPerMap;
        private const int MaxSymbolsPerRun = 32;
        private const int MaxPendingQueueSize = 50;
        private const string QueueTypeRun = "run";
        private const string QueueTypeScore = "score";

        private static readonly Regex SymbolIdRegex = new Regex("^[A-Za-z]{1,16}$", RegexOptions.Compiled);

        [Serializable]
        private class LocalApiConfig
        {
            public string baseUrl;
            public string apiKey;
        }

        [Serializable]
        private class PendingRequest
        {
            public string type;
            public string body;
        }

        [Serializable]
        private class PendingQueueWrapper
        {
            public List<PendingRequest> items = new List<PendingRequest>();
        }

        private readonly List<PendingRequest> _pendingQueue = new List<PendingRequest>();
        private bool _isFlushingQueue;
        private bool _isEnsuringPlayer;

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
            LoadPendingQueue();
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

        public static (int map, int stage) ResolveMapStage(int map, int stage, int legacyFlatLevel)
        {
            if (map > 0 && stage > 0)
            {
                return (Math.Min(Math.Max(map, 1), MaxMap), Math.Min(Math.Max(stage, 1), MaxStage));
            }
            if (legacyFlatLevel > 0)
            {
                int flat = Math.Min(Math.Max(legacyFlatLevel, 1), MaxMap * MaxStage);
                int m = ((flat - 1) / MaxStage) + 1;
                int s = ((flat - 1) % MaxStage) + 1;
                return (m, s);
            }
            return (1, 1);
        }

        public static string BuildRunJson(RunReport r)
        {
            RunReport src = r ?? new RunReport();
            var (map, stage) = ResolveMapStage(src.map, src.stage, src.level);
            int score = Math.Max(src.score, 0);
            int stars = Math.Min(Math.Max(src.stars, 0), 3);
            float duration = (float.IsNaN(src.durationS) || float.IsInfinity(src.durationS) || src.durationS < 0f)
                ? 0f
                : src.durationS;
            int strokesTotal = Math.Max(src.strokesTotal, 0);
            int strokesCorrect = Math.Min(Math.Max(src.strokesCorrect, 0), strokesTotal);
            int mistakes = Math.Max(src.mistakes, 0);
            int zombiesKilled = Math.Max(src.zombiesKilled, 0);

            var sb = new StringBuilder(256);
            sb.Append('{');
            sb.Append("\"map\":").Append(map.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"stage\":").Append(stage.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"won\":").Append(src.won ? "true" : "false");
            sb.Append(",\"score\":").Append(score.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"stars\":").Append(stars.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"duration_s\":").Append(duration.ToString("0.###", CultureInfo.InvariantCulture));
            sb.Append(",\"strokes_total\":").Append(strokesTotal.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"strokes_correct\":").Append(strokesCorrect.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"mistakes\":").Append(mistakes.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"zombies_killed\":").Append(zombiesKilled.ToString(CultureInfo.InvariantCulture));

            if (src.symbols != null && src.symbols.Count > 0)
            {
                var validEntries = new List<KeyValuePair<string, (int correct, int wrong)>>();
                foreach (var kv in src.symbols)
                {
                    if (string.IsNullOrEmpty(kv.Key) || !SymbolIdRegex.IsMatch(kv.Key))
                    {
                        Debug.LogWarning($"[ApiClient] Ignoring invalid symbol_id '{kv.Key}' in RunReport.");
                        continue;
                    }
                    if (validEntries.Count >= MaxSymbolsPerRun)
                    {
                        break;
                    }
                    validEntries.Add(kv);
                }

                if (validEntries.Count > 0)
                {
                    sb.Append(",\"symbols\":{");
                    for (int i = 0; i < validEntries.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        var entry = validEntries[i];
                        int symCorrect = Math.Max(entry.Value.correct, 0);
                        int symWrong = Math.Max(entry.Value.wrong, 0);
                        sb.Append('"').Append(entry.Key).Append("\":{\"correct\":")
                            .Append(symCorrect.ToString(CultureInfo.InvariantCulture))
                            .Append(",\"wrong\":")
                            .Append(symWrong.ToString(CultureInfo.InvariantCulture))
                            .Append('}');
                    }
                    sb.Append('}');
                }
            }

            sb.Append('}');
            return sb.ToString();
        }

        public int GetLocalUnlockedLevel()
        {
            return MapProgress.GetUnlockedFlat();
        }

        public int GetLocalBestScore(int map, int stage)
        {
            return MapProgress.GetBestScore(map, stage);
        }

        public int GetLocalBestScore(int level)
        {
            var (m, s) = ResolveMapStage(0, 0, level);
            return MapProgress.GetBestScore(m, s);
        }

        public int GetLocalBestStars(int map, int stage)
        {
            return MapProgress.GetBestStars(map, stage);
        }

        public int GetLocalBestStars(int level)
        {
            var (m, s) = ResolveMapStage(0, 0, level);
            return MapProgress.GetBestStars(m, s);
        }

        public void SaveLocalProgress(int map, int stage, int score, int stars)
        {
            MapProgress.RecordVictory(map, stage, score, stars);
        }

        public void SaveLocalProgress(int level, int score, int stars)
        {
            var (m, s) = ResolveMapStage(0, 0, level);
            MapProgress.RecordVictory(m, s, score, stars);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && HealthChecked)
            {
                CheckHealthIfStale(0f);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && HealthChecked)
            {
                CheckHealthIfStale(0f);
            }
        }

        public void CheckHealthIfStale(float staleSeconds = 10f, Action<bool> onDone = null)
        {
            float elapsed = Time.realtimeSinceStartup - _lastHealthCheckTime;
            if (!HealthChecked || !IsOnline || elapsed >= staleSeconds)
            {
                StartCoroutine(EnsurePlayerCoroutine(onDone));
            }
            else
            {
                onDone?.Invoke(IsOnline && !string.IsNullOrEmpty(PlayerId));
            }
        }

        public void SetOnlineStateForTest(bool online, bool healthChecked = true)
        {
            SetOnlineState(online, healthChecked);
        }

        private void SetOnlineState(bool online, bool markChecked = true)
        {
            bool prevChecked = HealthChecked;
            bool prevOnline = IsOnline;
            if (markChecked)
            {
                HealthChecked = true;
                _lastHealthCheckTime = Time.realtimeSinceStartup;
            }
            IsOnline = online;
            if (prevOnline != IsOnline || (markChecked && !prevChecked))
            {
                OnOnlineStateChanged?.Invoke(IsOnline);
            }
        }

        public void EnsurePlayer(Action<bool> onDone = null)
        {
            StartCoroutine(EnsurePlayerCoroutine(onDone));
        }

        public void SaveScore(int map, int stage, int score, int stars, Action<bool> onDone = null)
        {
            var (m, s) = ResolveMapStage(map, stage, 0);
            MapProgress.RecordVictory(m, s, score, stars);
            var payload = new SaveScoreRequest
            {
                map = m,
                stage = s,
                score = Mathf.Max(0, score),
                stars = Mathf.Clamp(stars, 1, 3)
            };
            string json = JsonUtility.ToJson(payload);
            StartCoroutine(SendOrQueueCoroutine(QueueTypeScore, json, onDone));
        }

        public void SaveScore(int level, int score, int stars, Action<bool> onDone = null)
        {
            var (m, s) = ResolveMapStage(0, 0, level);
            SaveScore(m, s, score, stars, onDone);
        }

        public void ReportRun(RunReport r)
        {
            string json = BuildRunJson(r);
            StartCoroutine(SendOrQueueCoroutine(QueueTypeRun, json, null));
        }

        public void FetchProgress(Action<List<LevelProgressEntry>> onDone = null)
        {
            StartCoroutine(FetchProgressCoroutine(onDone));
        }

        public void FetchPlayerStats(Action<PlayerStatsResponse> onDone)
        {
            if (string.IsNullOrEmpty(PlayerId))
            {
                onDone?.Invoke(null);
                return;
            }
            StartCoroutine(FetchPlayerStatsCoroutine(onDone));
        }

        public static PlayerStatsResponse ParsePlayerStatsJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var parsed = JsonUtility.FromJson<PlayerStatsResponse>(json);
                if (parsed == null) return null;
                if (parsed.best == null) parsed.best = new List<LevelProgressEntry>();
                if (parsed.symbols == null) parsed.symbols = new List<SymbolStatEntry>();
                parsed.has_accuracy = parsed.strokes_total > 0;
                parsed.accuracy = parsed.has_accuracy
                    ? Mathf.Clamp01((float)parsed.strokes_correct / parsed.strokes_total)
                    : 0f;
                for (int i = 0; i < parsed.best.Count; i++)
                {
                    var b = parsed.best[i];
                    if (b == null) continue;
                    var (m, s) = ResolveMapStage(b.map, b.stage, b.level);
                    b.map = m;
                    b.stage = s;
                    b.level = MapProgress.ToFlatStage(m, s);
                }
                for (int i = 0; i < parsed.symbols.Count; i++)
                {
                    var sym = parsed.symbols[i];
                    if (sym == null) continue;
                    int tot = sym.correct + sym.wrong;
                    sym.has_accuracy = tot > 0;
                    sym.accuracy = sym.has_accuracy ? Mathf.Clamp01((float)sym.correct / tot) : 0f;
                }
                return parsed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ApiClient] Failed to parse /stats JSON: {ex.Message}");
                return null;
            }
        }

        private void LoadPendingQueue()
        {
            _pendingQueue.Clear();
            string raw = PlayerPrefs.GetString(KeyPendingQueue, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;

            try
            {
                var wrapper = JsonUtility.FromJson<PendingQueueWrapper>(raw);
                if (wrapper != null && wrapper.items != null)
                {
                    for (int i = 0; i < wrapper.items.Count; i++)
                    {
                        var item = wrapper.items[i];
                        if (item != null && !string.IsNullOrEmpty(item.type) && !string.IsNullOrEmpty(item.body))
                        {
                            _pendingQueue.Add(item);
                        }
                    }
                    while (_pendingQueue.Count > MaxPendingQueueSize)
                    {
                        _pendingQueue.RemoveAt(0);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ApiClient] Failed to load pending queue ({ex.Message}); resetting queue.");
                _pendingQueue.Clear();
            }
        }

        private void SavePendingQueue()
        {
            if (_pendingQueue.Count == 0)
            {
                PlayerPrefs.DeleteKey(KeyPendingQueue);
                PlayerPrefs.Save();
                return;
            }

            var wrapper = new PendingQueueWrapper { items = new List<PendingRequest>(_pendingQueue) };
            PlayerPrefs.SetString(KeyPendingQueue, JsonUtility.ToJson(wrapper));
            PlayerPrefs.Save();
        }

        private void EnqueuePending(string type, string body)
        {
            if (_pendingQueue.Count >= MaxPendingQueueSize)
            {
                _pendingQueue.RemoveAt(0);
            }
            _pendingQueue.Add(new PendingRequest { type = type, body = body });
            SavePendingQueue();
        }

        private string ResolveEndpointUrl(string type)
        {
            string root = baseUrl.TrimEnd('/');
            if (type == QueueTypeRun) return $"{root}/players/{PlayerId}/runs";
            if (type == QueueTypeScore) return $"{root}/players/{PlayerId}/scores";
            return null;
        }

        private static bool ShouldDropForStatusCode(long responseCode)
        {
            if (responseCode < 400 || responseCode >= 500) return false;
            return responseCode != 401
                && responseCode != 403
                && responseCode != 404
                && responseCode != 408
                && responseCode != 429;
        }

        private IEnumerator EnsurePlayerCoroutine(Action<bool> onDone)
        {
            if (_isEnsuringPlayer)
            {
                while (_isEnsuringPlayer)
                {
                    yield return null;
                }
                onDone?.Invoke(IsOnline && !string.IsNullOrEmpty(PlayerId));
                yield break;
            }

            _isEnsuringPlayer = true;
            bool ok = false;
            try
            {
                // Health check first
                bool healthOk = false;
                using (var healthReq = UnityWebRequest.Get(baseUrl.TrimEnd('/') + "/health"))
                {
                    healthReq.timeout = timeoutSeconds;
                    yield return healthReq.SendWebRequest();
                    healthOk = (healthReq.result == UnityWebRequest.Result.Success);
                }
                SetOnlineState(healthOk, markChecked: true);

                if (IsOnline)
                {
                    if (!string.IsNullOrEmpty(PlayerId))
                    {
                        ok = true;
                    }
                    else
                    {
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
                                    ok = true;
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                _isEnsuringPlayer = false;
            }

            onDone?.Invoke(ok);
            if (ok)
            {
                TriggerFlushPendingQueue();
            }
        }

        private void TriggerFlushPendingQueue()
        {
            if (_isFlushingQueue || _pendingQueue.Count == 0) return;
            if (!IsOnline || string.IsNullOrEmpty(PlayerId)) return;
            StartCoroutine(FlushPendingQueueCoroutine());
        }

        private IEnumerator FlushPendingQueueCoroutine()
        {
            if (_isFlushingQueue) yield break;
            _isFlushingQueue = true;

            try
            {
                while (_pendingQueue.Count > 0 && !string.IsNullOrEmpty(PlayerId))
                {
                    PendingRequest item = _pendingQueue[0];
                    string url = ResolveEndpointUrl(item.type);
                    if (string.IsNullOrEmpty(url))
                    {
                        Debug.LogWarning($"[ApiClient] Dropping unknown queued request type '{item.type}'.");
                        _pendingQueue.RemoveAt(0);
                        SavePendingQueue();
                        continue;
                    }

                    byte[] bodyBytes = Encoding.UTF8.GetBytes(item.body);
                    using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
                    {
                        req.uploadHandler = new UploadHandlerRaw(bodyBytes);
                        req.downloadHandler = new DownloadHandlerBuffer();
                        req.SetRequestHeader("Content-Type", "application/json");
                        req.SetRequestHeader("X-API-Key", apiKey);
                        req.timeout = timeoutSeconds;
                        yield return req.SendWebRequest();

                        if (req.result == UnityWebRequest.Result.Success)
                        {
                            IsOnline = true;
                            _pendingQueue.RemoveAt(0);
                            SavePendingQueue();
                        }
                        else if (ShouldDropForStatusCode(req.responseCode))
                        {
                            Debug.LogWarning($"[ApiClient] Dropping queued '{item.type}' request after HTTP {req.responseCode}.");
                            _pendingQueue.RemoveAt(0);
                            SavePendingQueue();
                        }
                        else
                        {
                            if (req.responseCode == 401 || req.responseCode == 403)
                            {
                                Debug.LogWarning($"[ApiClient] Queued '{item.type}' request returned HTTP {req.responseCode}; API key may be invalid or changed. Keeping in queue.");
                            }
                            IsOnline = false;
                            break;
                        }
                    }
                }
            }
            finally
            {
                _isFlushingQueue = false;
            }
        }

        private IEnumerator SendOrQueueCoroutine(string type, string jsonBody, Action<bool> onDone)
        {
            if (!IsOnline || string.IsNullOrEmpty(PlayerId))
            {
                yield return EnsurePlayerCoroutine(null);
            }

            if (!IsOnline || string.IsNullOrEmpty(PlayerId))
            {
                EnqueuePending(type, jsonBody);
                onDone?.Invoke(false);
                yield break;
            }

            string url = ResolveEndpointUrl(type);
            if (string.IsNullOrEmpty(url))
            {
                onDone?.Invoke(false);
                yield break;
            }

            byte[] body = Encoding.UTF8.GetBytes(jsonBody);
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("X-API-Key", apiKey);
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    IsOnline = true;
                    onDone?.Invoke(true);
                    TriggerFlushPendingQueue();
                }
                else if (ShouldDropForStatusCode(req.responseCode))
                {
                    Debug.LogWarning($"[ApiClient] Request '{type}' rejected with HTTP {req.responseCode}; not retrying.");
                    onDone?.Invoke(false);
                }
                else
                {
                    if (req.responseCode == 401 || req.responseCode == 403)
                    {
                        Debug.LogWarning($"[ApiClient] Request '{type}' returned HTTP {req.responseCode}; API key may be invalid or changed. Queuing for retry.");
                    }
                    SetOnlineState(false, markChecked: true);
                    EnqueuePending(type, jsonBody);
                    onDone?.Invoke(false);
                }
            }
        }

        private IEnumerator FetchProgressCoroutine(Action<List<LevelProgressEntry>> onDone)
        {
            if (string.IsNullOrEmpty(PlayerId) || !HealthChecked)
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
                                var (m, s) = ResolveMapStage(e.map, e.stage, e.level);
                                e.map = m;
                                e.stage = s;
                                e.level = MapProgress.ToFlatStage(m, s);
                                MapProgress.RecordVictory(m, s, e.score, e.stars);
                                merged.Add(e);
                            }
                        }
                    }
                }
            }

            if (merged.Count == 0)
            {
                for (int m = 1; m <= MaxMap; m++)
                {
                    for (int s = 1; s <= MaxStage; s++)
                    {
                        int best = MapProgress.GetBestScore(m, s);
                        if (best > 0)
                        {
                            merged.Add(new LevelProgressEntry
                            {
                                map = m,
                                stage = s,
                                level = MapProgress.ToFlatStage(m, s),
                                score = best,
                                stars = MapProgress.GetBestStars(m, s)
                            });
                        }
                    }
                }
            }

            onDone?.Invoke(merged);
        }

        private IEnumerator FetchPlayerStatsCoroutine(Action<PlayerStatsResponse> onDone)
        {
            if (string.IsNullOrEmpty(PlayerId) || string.IsNullOrEmpty(baseUrl))
            {
                onDone?.Invoke(null);
                yield break;
            }

            string url = $"{baseUrl.TrimEnd('/')}/players/{PlayerId}/stats";
            using (var req = UnityWebRequest.Get(url))
            {
                req.SetRequestHeader("X-API-Key", apiKey);
                req.timeout = timeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    SetOnlineState(true, markChecked: true);
                    onDone?.Invoke(ParsePlayerStatsJson(req.downloadHandler.text));
                }
                else
                {
                    onDone?.Invoke(null);
                }
            }
        }
    }

    [Serializable]
    public class SymbolStatEntry
    {
        public string symbol_id;
        public int correct;
        public int wrong;
        public float accuracy;
        [NonSerialized] public bool has_accuracy;
    }

    [Serializable]
    public class PlayerStatsResponse
    {
        public string player_id;
        public string nickname;
        public int total_runs;
        public int wins;
        public float total_playtime_s;
        public int strokes_total;
        public int strokes_correct;
        public float accuracy;
        [NonSerialized] public bool has_accuracy;
        public int zombies_killed;
        public List<LevelProgressEntry> best = new List<LevelProgressEntry>();
        public List<SymbolStatEntry> symbols = new List<SymbolStatEntry>();
    }
}
