using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.Gameplay
{
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        public LaneLayout laneLayout;
        public WaveSpawner waveSpawner;
        public SpriteRenderer backgroundRenderer;
        public Sprite dayBackground;
        public Sprite nightBackground;

        [Header("Databases & Level")]
        public SymbolDatabase symbolDatabase;
        public ZombieData impZombieData;
        public List<LevelData> levels = new List<LevelData>();
        public int startLevelIndex = 0;

        [Header("Lawn Plants & Sun")]
        [Tooltip("Sun economy + buying/placing support plants. Off = classic draw-only mode.")]
        public bool enablePlanting = false;
        public AudioClip chompSfx;
        public AudioClip explodeSfx;
        public AudioClip plantSfx;

        [Header("Lawn Plant Art (optional - empty = code-drawn placeholder)")]
        public Sprite sunSprite;
        public Sprite sunflowerSprite;
        public Sprite[] wallNutSprites; // healthy, cracked, very cracked
        public Sprite cherryBombSprite;
        public RuntimeAnimatorController sunflowerAnimator;
        public RuntimeAnimatorController wallNutAnimator;
        public RuntimeAnimatorController cherryBombAnimator;

        public int CurrentLevelIndex { get; private set; }
        public int CurrentMapIndex => _currentLevel != null && _currentLevel.mapIndex > 0 ? _currentLevel.mapIndex : 1;
        public int CurrentStageIndex => _currentLevel != null && _currentLevel.stageIndex > 0 ? _currentLevel.stageIndex : (CurrentLevelIndex + 1);
        public bool HasLaneBoundHero
        {
            get
            {
                for (int i = 0; i < _heroPlants.Count; i++)
                {
                    if (_heroPlants[i] != null && _heroPlants[i].Data != null && _heroPlants[i].Data.laneBound) return true;
                }
                return _currentLevel != null && _currentLevel.IsMushroomStage;
            }
        }
        public int Score { get; private set; }
        public int ComboCount { get; private set; }
        public bool IsPlaying { get; private set; }
        public bool EnteringHouse { get; private set; }
        private HouseEntry _entry;
        private Coroutine _defeat;
        public int Mistakes { get; private set; }
        public bool IsStunned => Time.time < _stunUntil;

        [Header("Balance")]
        [Tooltip("Wrong stroke punishment: the plant is dazed and ignores input for this long.")]
        public float misfireStunSeconds = 0.6f;

        private readonly WaveProgressTracker _progress = new WaveProgressTracker();
        public float WaveProgress => _progress.Progress;
        public LevelData CurrentLevel => _currentLevel;
        public event Action<float> OnProgressChanged;
        public event Action<int> OnScoreChanged;
        public event Action OnFinalWave;
        public event Action<int> OnVictory;
        public event Action OnGameOver;
        public event Action<string, bool> OnSymbolCastFeedback;
        public event Action<string> OnRedundantLethalCastFeedback;
        public event Action<bool> OnHugeWave;            // arg: isFinal
        public event Action<int> OnCountdownStep;        // 0 = Ready, 1 = Set, 2 = Plant
        public int RedundantLethalCasts { get; private set; }

        private readonly List<PlantController> _heroPlants = new List<PlantController>();
        private readonly List<GameObject> _poolLilyPads = new List<GameObject>();
        public IReadOnlyList<GameObject> PoolLilyPads => _poolLilyPads;
        private PlantController PrimaryActivePlant => _heroPlants.Count > 0 ? _heroPlants[0] : null;
        private readonly SymbolVisibility _symbolVisibility = new SymbolVisibility();
        private SunManager _sun;
        private PlantingController _planting;
        private PlantContext _plantCtx;
        private LevelData _currentLevel;
        private bool _loadCatalogMaps;
        private int _loadedMap;
        private List<SymbolEntry> _levelSymbolPool = new List<SymbolEntry>();
        private float _lastMatchTime = -10f;
        private float _stunUntil;
        private Coroutine _countdown;
        private UI.FirstLevelGuide _guide;
        private bool _firstSceneStart = true;
        private int _strokesTotal;
        private int _strokesCorrect;
        private int _zombiesKilled;
        private float _levelStartTime;
        private readonly Dictionary<string, (int correct, int wrong)> _symbolStats = new Dictionary<string, (int correct, int wrong)>();

        private void Awake()
        {
            Application.targetFrameRate = 60;
            LawnArt.sun = sunSprite; LawnArt.sunflower = sunflowerSprite; LawnArt.wallNut = wallNutSprites; LawnArt.cherryBomb = cherryBombSprite;
            LawnArt.sunflowerAnim = sunflowerAnimator; LawnArt.wallNutAnim = wallNutAnimator; LawnArt.cherryBombAnim = cherryBombAnimator;
            _sun = GetComponent<SunManager>();
            if (_sun == null) _sun = gameObject.AddComponent<SunManager>();
            _planting = GetComponent<PlantingController>();
            if (_planting == null) _planting = gameObject.AddComponent<PlantingController>();
        }

        private void RebuildFixedPoolLilyPads()
        {
            for (int i = 0; i < _poolLilyPads.Count; i++)
            {
                if (_poolLilyPads[i] != null) Destroy(_poolLilyPads[i]);
            }
            _poolLilyPads.Clear();
            if (laneLayout) System.Array.Clear(laneLayout.Pads, 0, laneLayout.Pads.Length);

            if (_currentLevel == null || laneLayout == null) return;
            if (_currentLevel.mapIndex != 3 && _currentLevel.mapIndex != 4) return;

            var waterAssets = PvZWaterAssets.Instance;
            Sprite padSprite = waterAssets != null ? waterAssets.lilyPad : null;

            for (int l = 0; l < laneLayout.ActiveLaneCount; l++)
            {
                if (GetLaneTerrain(l) != LaneTerrain.Water) continue;
                var pad = new GameObject($"PoolLilyPad_Lane{l}");
                pad.transform.position = laneLayout.GetLilyPadPosition(l);
                pad.transform.localScale = new Vector3(LaneLayout.LilyPadScale, LaneLayout.LilyPadScale, 1f);
                var sr = pad.AddComponent<SpriteRenderer>();
                sr.sprite = padSprite;
                sr.sortingOrder = laneLayout.GetSortingOrderForLane(l);
                if (padSprite)
                {
                    var surface = pad.AddComponent<PoolLilyPad>();
                    surface.Initialize(l, sr.sortingOrder, waveSpawner);
                    laneLayout.Pads[l] = surface;
                }
                _poolLilyPads.Add(pad);
            }
        }

        private PlantData FindPlantData(PlantType type)
        {
            foreach (var lv in levels)
            {
                var p = lv != null ? lv.PrimaryPlant : null;
                if (p != null && p.plantType == type) return p;
            }
            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            return catalog != null ? catalog.FindPlant(type) : null;
        }

        private void Start()
        {
            UI.LaneSelectButtons.Attach(this);
            _loadCatalogMaps = levels.Count == 0;
            if (_loadCatalogMaps)
            {
                // Keep flat indices stable for progress and the Next button.
                levels.AddRange(new LevelData[MapProgress.TotalStages]);
                int index = GameSession.HasExplicitSelection
                    ? MapProgress.ToFlatStage(GameSession.SelectedMapIndex, GameSession.SelectedStageIndex) - 1
                    : Mathf.Clamp(startLevelIndex, 0, levels.Count - 1);
                StartLevel(index);
                return;
            }
            if (levels.Count > 0)
            {
                int idx = startLevelIndex;
                if (GameSession.HasExplicitSelection)
                {
                    int found = FindLevelIndex(GameSession.SelectedMapIndex, GameSession.SelectedStageIndex);
                    idx = found >= 0 ? found : GameSession.SelectedLevelIndex;
                }
                StartLevel(Mathf.Clamp(idx, 0, levels.Count - 1));
            }
        }

        private int FindLevelIndex(int mapIndex, int stageIndex)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                var lv = levels[i];
                if (lv != null && lv.mapIndex == mapIndex && lv.stageIndex == stageIndex)
                {
                    return i;
                }
            }
            return -1;
        }

        public static List<PlantData> ResolveHeroPlantsForLevel(LevelData level, IReadOnlyList<PlantType> sessionOverride, LevelCatalog catalog)
        {
            var result = new List<PlantData>();
            if (level == null) return result;

            if (level.playerPicksPlants && sessionOverride != null && sessionOverride.Count > 0 && catalog != null)
            {
                var resolved = new List<PlantData>();
                for (int i = 0; i < sessionOverride.Count && resolved.Count < 2; i++)
                {
                    var pd = catalog.FindPlant(sessionOverride[i]);
                    if (pd != null) resolved.Add(pd);
                }
                if (PlantPickerRules.ValidateSelection(level.mapIndex, level.stageIndex, resolved))
                {
                    // Pool slots are ordered bank first, lily pad second, regardless of click order.
                    if (resolved.Count == 2 && resolved[0].projectileStyle == ProjectileStyle.Lob
                        && resolved[1].projectileStyle == ProjectileStyle.Straight)
                    {
                        resolved.Reverse();
                    }
                    return resolved;
                }
            }

            if (level.heroPlants != null && level.heroPlants.Count > 0)
            {
                for (int i = 0; i < level.heroPlants.Count && result.Count < 2; i++)
                {
                    if (level.heroPlants[i] != null) result.Add(level.heroPlants[i]);
                }
            }
            if (result.Count == 0 && level.PrimaryPlant != null)
            {
                result.Add(level.PrimaryPlant);
            }
            return result;
        }
        private bool LoadMapForLevel(int levelIndex)
        {
            int map = levelIndex / MapProgress.StagesPerMap + 1;
            var catalog = LevelCatalog.LoadMap(map);
            if (catalog == null) return false;

            int first = (map - 1) * MapProgress.StagesPerMap;
            if (catalog.FindLevel(map, levelIndex - first + 1) == null) return false;

            for (int i = 0; i < levels.Count; i++) levels[i] = null;
            for (int stage = 1; stage <= MapProgress.StagesPerMap; stage++)
            {
                levels[first + stage - 1] = catalog.FindLevel(map, stage);
            }
            _loadedMap = map;
            return true;
        }

        public void StartLevel(int levelIndex)
        {
            if (levelIndex < 0 || levelIndex >= levels.Count) return;
            if (_defeat != null) StopCoroutine(_defeat);
            _defeat = null;
            _entry?.Dispose();
            _entry = null;
            EnteringHouse = false;

            int previousMap = _loadedMap;
            if (_loadCatalogMaps && levels[levelIndex] == null && !LoadMapForLevel(levelIndex))
            {
                Debug.LogError($"Missing level data for stage index {levelIndex}.");
                return;
            }
            if (levels[levelIndex] == null) return;

            if (_guide) _guide.Close();
            bool enteringStage = _firstSceneStart || CurrentLevelIndex != levelIndex;
            bool showGuide = enteringStage && UI.FirstLevelGuide.Supports(levels[levelIndex]);
            _firstSceneStart = false;
            CurrentLevelIndex = levelIndex;
            _currentLevel = levels[levelIndex];
            Score = 0;
            ComboCount = 0;
            Mistakes = 0;
            _strokesTotal = 0;
            _strokesCorrect = 0;
            _zombiesKilled = 0;
            RedundantLethalCasts = 0;
            _symbolStats.Clear();
            _levelStartTime = Time.time;
            bool isMap4 = _currentLevel != null && _currentLevel.mapIndex == 4;
            _symbolVisibility.Reset(_currentLevel.fogEnabled, decorativeFog: isMap4);

            // Apply per-map lane Y coordinates (Maps 3 & 4 align water lanes 2 & 3 inside the pool rectangle)
            if (laneLayout != null)
            {
                laneLayout.ApplyForMap(_currentLevel != null ? _currentLevel.mapIndex : 1);
            }
            RebuildFixedPoolLilyPads();
            _stunUntil = 0f;
            _lastMatchTime = -10f;
            IsPlaying = true;
            _progress.Reset(_currentLevel.waves.Count);
            OnProgressChanged?.Invoke(0f);
            PlantData primaryPlant = _currentLevel.PrimaryPlant;
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "level_start", level = _currentLevel.levelNumber, damage = primaryPlant != null ? primaryPlant.damage : 1,
                source = primaryPlant != null ? primaryPlant.plantType.ToString() : "None", detail = "enablePlanting=" + enablePlanting
            });
            if (_countdown != null) { StopCoroutine(_countdown); _countdown = null; }
            OnScoreChanged?.Invoke(Score);

            // Background Day/Night or mapTheme
            if (backgroundRenderer != null)
            {
                if (_currentLevel.mapTheme != null)
                    backgroundRenderer.sprite = _currentLevel.mapTheme;
                else
                    backgroundRenderer.sprite = _currentLevel.isNight ? nightBackground : dayBackground;

                // Keep the top edge fixed so art rows map to the same world Y; taller art grows downwards.
                if (backgroundRenderer.sprite != null)
                {
                    var bgTransform = backgroundRenderer.transform;
                    var bgPos = bgTransform.position;
                    bgPos.y = LaneLayout.BackgroundTopWorldY
                        - backgroundRenderer.sprite.bounds.max.y * bgTransform.lossyScale.y;
                    bgTransform.position = bgPos;
                }

                var cam = Camera.main;
                var fitter = cam != null ? cam.GetComponent<CameraFitter2D>() : null;
                if (fitter != null)
                {
                    bool sixLanes = LaneLayout.GetLaneCountForMap(_currentLevel.mapIndex) == LaneLayout.PoolLaneCount;
                    fitter.SetRequiredVerticalRange(
                        sixLanes ? LaneLayout.PoolViewMinY : float.NaN,
                        sixLanes ? LaneLayout.PoolViewMaxY : float.NaN);
                    fitter.BindBackground(backgroundRenderer);
                }
            }

            // Reset lawn plants & economy
            SupportPlant.DestroyAll();
            _sun.Stop(); _sun.ClearAll();
            _planting.Stop();
            _plantCtx = new PlantContext
            {
                game = this, layout = laneLayout, peaData = FindPlantData(PlantType.Peashooter),
                chompSfx = chompSfx, explodeSfx = explodeSfx, plantSfx = plantSfx
            };

            // Spawn 1 or 2 hero plants on the left column (1 hero -> lane 2; 2 heroes -> lanes 1 and 3)
            for (int i = 0; i < _heroPlants.Count; i++)
            {
                if (_heroPlants[i] != null) Destroy(_heroPlants[i].gameObject);
            }
            _heroPlants.Clear();

            var catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            var spawnList = ResolveHeroPlantsForLevel(_currentLevel, GameSession.SelectedHeroPlantTypes, catalog);

            int[] heroLanes = spawnList.Count == 2
                ? new[] { 1, 3 }
                : new[] { laneLayout.plantLaneIndex };

            for (int i = 0; i < spawnList.Count; i++)
            {
                PlantData pd = spawnList[i];
                int lane = heroLanes[i];
                var plantObj = new GameObject($"PlayerPlant_{i}_{pd.plantType}");
                bool water = GetLaneTerrain(lane) == LaneTerrain.Water;
                plantObj.transform.position = new Vector3(laneLayout.plantX, laneLayout.GetHeroY(lane, water), 0f);
                var pc = plantObj.AddComponent<PlantController>();
                pc.Board = laneLayout;
                pc.Initialize(pd, laneLayout.GetSortingOrderForLane(lane, 5));
                pc.SetLane(lane, water);
                pc.FitVisualToWaterLane(laneLayout, lane, water);
                var heroSlot = plantObj.AddComponent<SupportPlant>();
                heroSlot.Init(SupportPlantKind.Hero, lane, 0, 0, _plantCtx);
                heroSlot.OnDied += slot => {
                    if (slot.LastBiter) slot.gameObject.SetActive(false);
                    HandleGameOver(slot.LastBiter);
                };
                _heroPlants.Add(pc);
            }

            // Build level symbol pool AFTER spawning hero plants so player-picked laneBound plants
            // (e.g. StraightShroom on 5-5/5-6) also exclude lane-command "I" from zombie symbols.
            _levelSymbolPool = symbolDatabase.GetPoolForLevel(_currentLevel, HasLaneBoundHero);

            // Wire spawner events
            waveSpawner.OnFinalWaveStarted -= HandleFinalWave;
            waveSpawner.OnAllZombiesCleared -= HandleVictory;
            waveSpawner.OnZombieReachedLoseLine -= HandleGameOver;
            waveSpawner.OnZombieDefeated -= HandleZombieDefeated;
            waveSpawner.OnWaveStarted -= _progress.Begin;
            waveSpawner.OnHugeWaveIncoming -= HandleHugeWave;
            waveSpawner.OnBossSmashExecuted -= HandleBossSmashExecuted;
            waveSpawner.OnBossSharkSurfaced -= HandleBossSharkSurfaced;
            waveSpawner.OnZombossIceball -= HandleZombossIceball;
            waveSpawner.OnZombossBungeeImp -= HandleZombossBungeeImp;

            waveSpawner.OnFinalWaveStarted += HandleFinalWave;
            waveSpawner.OnAllZombiesCleared += HandleVictory;
            waveSpawner.OnZombieReachedLoseLine += HandleGameOver;
            waveSpawner.OnZombieDefeated += HandleZombieDefeated;
            waveSpawner.OnWaveStarted += _progress.Begin;
            waveSpawner.OnHugeWaveIncoming += HandleHugeWave;
            waveSpawner.OnBossSmashExecuted += HandleBossSmashExecuted;
            waveSpawner.OnBossSharkSurfaced += HandleBossSharkSurfaced;
            waveSpawner.OnZombossIceball += HandleZombossIceball;
            waveSpawner.OnZombossBungeeImp += HandleZombossBungeeImp;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayBgmForLevel(_currentLevel);
            }

            if (_ambientAudio == null)
            {
                _ambientAudio = GetComponent<LevelAmbientAudio>();
                if (_ambientAudio == null) _ambientAudio = gameObject.AddComponent<LevelAmbientAudio>();
            }
            _ambientAudio.BeginLevel(_currentLevel, waveSpawner);

            // Iconic PvZ right-to-left intro camera pan into the ~60% playable yard before starting waves.
            // Wait for SentisSymbolRecognizer.IsReady so ReadySetPlantThenStart never runs under the loading overlay.
            waveSpawner.StopSpawning();
            waveSpawner.ClearAllZombies();
            if (previousMap != 0 && previousMap != _loadedMap)
            {
                waveSpawner.ReleaseLevelData();
                StartCoroutine(UnloadPreviousMap());
            }
            if (showGuide)
            {
                var hud = FindAnyObjectByType<UI.GameplayHUD>();
                if (hud && hud.gameManager == this)
                {
                    IsPlaying = false;
                    _guide = UI.FirstLevelGuide.Open(hud, BeginIntro);
                    return;
                }
            }
            BeginIntro();
        }

        private void BeginIntro()
        {
            _guide = null;
            _levelStartTime = Time.time;
            IsPlaying = true;
            _countdown = StartCoroutine(WaitForRecognizerThenStartIntro());
        }

        private IEnumerator UnloadPreviousMap()
        {
            // Let deferred destruction of the old plants and zombies finish first.
            yield return null;
            yield return Resources.UnloadUnusedAssets();
        }

        private IEnumerator WaitForRecognizerThenStartIntro()
        {
            var recognizer = FindFirstObjectByType<PlantTouchZombie.Input.SentisSymbolRecognizer>();
            if (recognizer != null && recognizer.isActiveAndEnabled)
            {
                while (recognizer != null && !recognizer.IsReady)
                {
                    yield return null;
                }
            }
            if (!IsPlaying)
            {
                _countdown = null;
                yield break;
            }

            var camFitter = Camera.main != null ? Camera.main.GetComponent<CameraFitter2D>() : null;
            if (camFitter != null)
            {
                bool panDone = false;
                camFitter.PlayIntroPan(() => panDone = true);
                while (!panDone && IsPlaying)
                {
                    yield return null;
                }
                if (!IsPlaying)
                {
                    _countdown = null;
                    yield break;
                }
            }

            yield return StartCoroutine(ReadySetPlantThenStart());
        }

        // PvZ "Ready... Set... PLANT!" beat before the first wave timer begins.
        private IEnumerator ReadySetPlantThenStart()
        {
            OnCountdownStep?.Invoke(0);
            yield return new WaitForSeconds(0.55f);
            OnCountdownStep?.Invoke(1);
            yield return new WaitForSeconds(0.55f);
            OnCountdownStep?.Invoke(2);
            yield return new WaitForSeconds(0.40f);
            _countdown = null;
            if (!IsPlaying) yield break;
            if (enablePlanting)
            {
                _sun.Begin(laneLayout, _currentLevel.startingSun);
                _planting.Begin(laneLayout, _plantCtx, SupportPlantCatalog.ForLevel(_currentLevel.levelNumber));
            }
            waveSpawner.StartLevel(_currentLevel, laneLayout, impZombieData, PickSymbolForZombie);
        }

        /// <summary>True if a targetable, symbol-visible zombie currently shows this symbol at the front of its chain.</summary>
        public bool HasTargetFor(string symbolId)
        {
            if (!IsPlaying || waveSpawner == null || string.IsNullOrEmpty(symbolId)) return false;
            var zs = waveSpawner.ActiveZombies;
            for (int i = 0; i < zs.Count; i++)
            {
                var z = zs[i];
                if (z == null || !z.IsTargetable) continue;
                if (!z.IsSymbolVisible && !_symbolVisibility.IsAllHidden) continue;
                if (z.CurrentSymbol != null && z.CurrentSymbol.id == symbolId) return true;
            }
            return false;
        }

        public void OnSymbolRecognized(string symbolId)
        {
            OnSymbolRecognized(symbolId, 0);
        }

        public void OnSymbolRecognized(string symbolId, int traceGestureId)
        {
            int traceCastId = GameplayTrace.NextId();
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "cast_received", castId = traceCastId, gestureId = traceGestureId, symbol = symbolId,
                source = traceGestureId == 0 ? "direct_symbol_id" : "recognizer", stunned = IsStunned
            });
            if (!IsPlaying || _heroPlants.Count == 0 || _currentLevel == null)
            {
                GameplayTrace.Record(new GameplayTrace.Entry { kind = "cast_ignored", castId = traceCastId, detail = "game_not_ready_or_not_playing" });
                return;
            }
            if (IsStunned)
            {
                GameplayTrace.Record(new GameplayTrace.Entry { kind = "cast_ignored", castId = traceCastId, detail = "plant_already_stunned" });
                return;
            }

            // "six" is a button/Editor command only; on 5-lane maps it is ignored (never a wrong stroke).
            if (HasLaneBoundHero && symbolId == "six" && laneLayout != null
                && laneLayout.ActiveLaneCount < LaneLayout.MaxLaneCount)
            {
                GameplayTrace.Record(new GameplayTrace.Entry { kind = "cast_ignored", castId = traceCastId, detail = "lane_not_on_map" });
                return;
            }

            int activeLanes = laneLayout != null ? laneLayout.ActiveLaneCount : LaneLayout.StandardLaneCount;
            // On 5-lane maps, lane-6 command ("six") is ignored completely (no score, combo, mistakes, or plant change).
            if (string.Equals(symbolId, "six", StringComparison.OrdinalIgnoreCase) && activeLanes < LaneLayout.MaxLaneCount)
            {
                return;
            }

            // Lane-move commands on mushroom stages (digits 1..6 -> lanes 0..5; do NOT affect combo or symbol_stats)
            if (HasLaneBoundHero && LaneCommandInput.TryParseLaneCommand(symbolId, true, out int targetLane, activeLanes))
            {
                _strokesTotal++;
                ExecuteLaneMoveCommand(targetLane);
                return;
            }

            var matching = new List<ZombieController>();
            var matchingWithLethalPending = new List<ZombieController>();
            var active = waveSpawner.ActiveZombies;
            for (int i = 0; i < active.Count; i++)
            {
                var z = active[i];
                if (z != null && z.IsTargetable && z.CurrentSymbol != null && z.CurrentSymbol.id == symbolId)
                {
                    // L2: Zombies hidden inside persistent zone fog (4-4 / 4-6 right 40%) CANNOT be targeted by drawn symbols.
                    // Global temporary hide (IsAllHidden: boss/spores) still permits memory-based casting.
                    bool hiddenByZoneFog = laneLayout != null
                        && _symbolVisibility.IsHiddenByZoneFogAtX(z.transform.position.x, laneLayout.loseLineX, laneLayout.spawnX);
                    if (hiddenByZoneFog || (!z.IsSymbolVisible && !_symbolVisibility.IsAllHidden))
                    {
                        continue;
                    }
                    if (z.HasLethalPendingDamage)
                    {
                        matchingWithLethalPending.Add(z);
                        continue;
                    }
                    matching.Add(z);
                }
            }

            if (matching.Count == 0 && matchingWithLethalPending.Count > 0)
            {
                // A lethal projectile is already in flight to the matching zombie(s):
                // give neutral "Đã xử lý" feedback + subtle pulse without firing, stunning, or skewing accuracy.
                RedundantLethalCasts++;
                for (int i = 0; i < matchingWithLethalPending.Count; i++)
                {
                    if (matchingWithLethalPending[i] != null)
                        matchingWithLethalPending[i].TriggerNeutralPulse();
                }
                OnRedundantLethalCastFeedback?.Invoke(symbolId);
                GameplayTrace.Record(new GameplayTrace.Entry
                {
                    kind = "cast_already_handled", castId = traceCastId, symbol = symbolId,
                    detail = "matching_zombie_already_has_lethal_pending_damage"
                });
                return;
            }

            if (matching.Count == 0)
            {
                // Note: symbolId is the AI-recognized symbol, not necessarily the symbol the player intended to draw.
                _strokesTotal++;
                RecordSymbolStat(symbolId, false);
                GameplayTrace.Record(new GameplayTrace.Entry
                {
                    kind = "cast_mismatch", castId = traceCastId, symbol = symbolId,
                    detail = "no_matching_live_zombie; plant_stunned", targets = GameplayTrace.Snapshots(active)
                });
                ComboCount = 0;
                Mistakes++;
                _stunUntil = Time.time + misfireStunSeconds;
                for (int i = 0; i < _heroPlants.Count; i++)
                {
                    if (_heroPlants[i] != null) _heroPlants[i].Daze(misfireStunSeconds);
                }
                if (AudioManager.Instance != null) AudioManager.Instance.PlayMisfireSfx();
                OnSymbolCastFeedback?.Invoke(symbolId, false);
                return;
            }

            // Prioritize zombies closest to the lose line (smallest X)
            matching.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            // Select which hero plant can hit matching targets (Straight preferred over Lob, respecting laneBound/water/sliding/frozen)
            var heroStates = new List<HeroCombatState>(_heroPlants.Count);
            for (int i = 0; i < _heroPlants.Count; i++)
            {
                var hp = _heroPlants[i];
                heroStates.Add(new HeroCombatState
                {
                    data = hp != null ? hp.Data : null,
                    laneIndex = hp != null ? hp.CurrentLane : 0,
                    onWaterLane = hp != null && GetLaneTerrain(hp.CurrentLane) == LaneTerrain.Water,
                    canShoot = hp != null && hp.CanShootNow
                });
            }
            var targetInfos = new List<TargetCombatState>(matching.Count);
            for (int i = 0; i < matching.Count; i++)
            {
                var z = matching[i];
                targetInfos.Add(new TargetCombatState
                {
                    zombieTerrain = z.RuntimeMovementTerrain,
                    laneTerrain = GetLaneTerrain(z.LaneIndex),
                    laneIndex = z.LaneIndex
                });
            }

            int shooterIndex = HeroFiringRules.SelectShooterIndex(heroStates, targetInfos, out var hittableIndices);
            if (shooterIndex < 0)
            {
                // Valid symbol on a live zombie, but no hero plant can reach its terrain: no shot, no stun, no wrong combo.
                GameplayTrace.Record(new GameplayTrace.Entry
                {
                    kind = "cast_unreachable", castId = traceCastId, symbol = symbolId,
                    detail = "no_hero_can_hit_target_terrain; no_stun", targets = GameplayTrace.Snapshots(matching)
                });
                if (JuiceManager.Instance != null)
                {
                    JuiceManager.Instance.SpawnFloatingPopup(matching[0].HitPoint, "KHÔNG TRÚNG!", new Color(1f, 0.85f, 0.35f), 32);
                }
                return;
            }

            PlantController shooter = _heroPlants[shooterIndex];

            // Note: symbolId is the AI-recognized symbol, not necessarily the symbol the player intended to draw.
            _strokesTotal++;
            _strokesCorrect++;
            RecordSymbolStat(symbolId, true);

            // Combo streak within 4.5s
            ComboCount = (Time.time - _lastMatchTime <= 4.5f) ? ComboCount + 1 : 1;
            _lastMatchTime = Time.time;

            var chosenTargets = new List<ZombieController>(hittableIndices.Count);
            int maxTargets = Mathf.Max(1, shooter.Data.maxMatchingTargets);
            for (int i = 0; i < hittableIndices.Count && chosenTargets.Count < maxTargets; i++)
            {
                var candidate = matching[hittableIndices[i]];
                // ScreenDoor is immune to secondary multi-target hits (still takes primary direct hit at index 0).
                if (chosenTargets.Count > 0 && candidate.IsImmuneToSplashAndMultiTarget) continue;
                chosenTargets.Add(candidate);
            }

            OnSymbolCastFeedback?.Invoke(symbolId, true);
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "cast_matched", castId = traceCastId, symbol = symbolId,
                damage = shooter.Data.damage, targets = GameplayTrace.Snapshots(chosenTargets)
            });

            // Unified damage-on-impact rule (AG-13 B1) for both Straight and Lob projectiles:
            // record pending incoming damage at fire time, then deduct HP, swap symbol, drop head,
            // and evaluate splash/slow effects ONLY when the projectile lands in HandleProjectileImpact.
            for (int i = 0; i < chosenTargets.Count; i++)
            {
                chosenTargets[i].AddPendingDamage(shooter.Data.damage);
            }
            shooter.FireAtTargets(chosenTargets, HandleProjectileImpact, traceCastId);
        }

        private void ResolveLobImmediateHit(ZombieController primaryTarget, PlantData plantData)
        {
            if (primaryTarget == null || !primaryTarget.IsTargetable || plantData == null) return;

            Vector3 impactPos = primaryTarget.HitPoint;
            primaryTarget.TakeDamageImmediate(plantData.damage, PickSymbolForZombie, deferDeathUntilVisualHit: true);

            if (plantData.extraSplashTargets > 0)
            {
                var extraTargets = SplashTargets(plantData, primaryTarget, impactPos);
                for (int i = 0; i < extraTargets.Count; i++)
                {
                    extraTargets[i].TakeDamage(Mathf.Max(0, plantData.splashDamage), null);
                }
            }

            if (plantData.adjacentLaneSplash > 0)
            {
                ApplyAdjacentLaneSplash(primaryTarget.LaneIndex, plantData.adjacentLaneSplash, primaryTarget);
            }
        }

        private void ApplyAdjacentLaneSplash(int centerLane, int splashDamage, ZombieController exclude)
        {
            if (waveSpawner == null) return;
            var active = waveSpawner.ActiveZombies;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var z = active[i];
                if (z == null || !z.IsTargetable || z == exclude || z.IsImmuneToSplashAndMultiTarget) continue;
                if (Mathf.Abs(z.LaneIndex - centerLane) == 1)
                {
                    z.TakeDamage(splashDamage, null);
                }
            }
        }

        private void ExecuteLaneMoveCommand(int targetLane)
        {
            var lanes = new List<int>(_heroPlants.Count);
            for (int i = 0; i < _heroPlants.Count; i++)
            {
                lanes.Add(_heroPlants[i] != null ? _heroPlants[i].CurrentLane : 0);
            }
            LaneMovePlan plan = LaneCommandInput.PlanLaneMove(lanes, targetLane,
                laneLayout != null ? laneLayout.ActiveLaneCount : LaneLayout.StandardLaneCount);
            if (plan.isNoOp || plan.movedPlantIndex < 0 || _heroPlants[plan.movedPlantIndex] == null
                || (plan.swappedPlantIndex >= 0 && _heroPlants[plan.swappedPlantIndex] == null))
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayMisfireSfx();
                return;
            }

            var mover = _heroPlants[plan.movedPlantIndex];
            if (plan.swappedPlantIndex >= 0)
            {
                var other = _heroPlants[plan.swappedPlantIndex];
                int moverOldLane = mover.CurrentLane;
                int otherOldLane = other.CurrentLane;
                Slide(mover, otherOldLane);
                Slide(other, moverOldLane);
            }
            else
            {
                Slide(mover, plan.targetLane);
            }

            void Slide(PlantController plant, int lane)
            {
                bool water = GetLaneTerrain(lane) == LaneTerrain.Water;
                plant.SlideToLane(lane, laneLayout.GetHeroY(lane, water), plan.slideDuration,
                    laneLayout.GetSortingOrderForLane(lane, 5), water);
                plant.FitVisualToWaterLane(laneLayout, lane, water);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayLaneCommandSfx();
        }

        private void HandleLobVisualImpact(Projectile proj, ZombieController primaryTarget, PlantData plantData)
        {
            if (plantData != null && plantData.impactSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(plantData.impactSfx);
            }

            Vector3 impactPos = primaryTarget != null ? primaryTarget.HitPoint : (proj != null ? proj.transform.position : Vector3.zero);
            bool killedPrimary = false;
            if (primaryTarget != null && primaryTarget.IsAlive && primaryTarget.IsPendingDeath)
            {
                primaryTarget.CompletePendingDeath();
                killedPrimary = true;
            }

            if (JuiceManager.Instance != null)
            {
                Color burstCol = new Color(0.55f, 0.95f, 0.28f, 1f);
                JuiceManager.Instance.SpawnHitBurst(impactPos, burstCol, killedPrimary ? 14 : 8, JuiceManager.Instance.peaParticleSprite);
                JuiceManager.Instance.Shake(killedPrimary ? 0.16f : 0.07f);
                if (killedPrimary) JuiceManager.Instance.HitStop(0.035f);
            }
        }

        private void HandleProjectileImpact(Projectile proj, ZombieController primaryTarget, PlantData plantData)
        {
            int damage = proj ? proj.Damage : (plantData ? plantData.damage : 0);
            if (primaryTarget != null && plantData != null)
            {
                primaryTarget.ClearPendingDamage(damage);
            }

            if (!IsPlaying || plantData == null)
            {
                GameplayTrace.Record(new GameplayTrace.Entry
                {
                    kind = "impact_ignored", castId = proj.TraceCastId, projectileId = proj.TraceId,
                    detail = "game_not_playing_or_missing_plant_data", before = GameplayTrace.Snapshot(primaryTarget)
                });
                return;
            }

            // Edge case: if target died, left the field, or submerged (Snorkel/BossShark) before arrival,
            // the shot misses cleanly without deducting HP, changing symbols, or affecting wave progress.
            if (primaryTarget == null || !primaryTarget.IsTargetable)
            {
                GameplayTrace.Record(new GameplayTrace.Entry
                {
                    kind = "impact_missed", castId = proj.TraceCastId, projectileId = proj.TraceId,
                    detail = "target_dead_or_untargetable_on_arrival", before = GameplayTrace.Snapshot(primaryTarget)
                });
                return;
            }

            if (plantData.impactSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(plantData.impactSfx);
            }

            Vector3 impactPos = primaryTarget.HitPoint;
            int impactLane = primaryTarget.LaneIndex;
            bool killedPrimary = primaryTarget.TakeDamage(damage, PickSymbolForZombie);

            // Impact Juice: particle burst, micro-shake, brief hit-stop on kill
            if (JuiceManager.Instance != null)
            {
                Color burstCol = plantData.plantType == PlantType.SnowPea
                    ? new Color(0.55f, 0.92f, 1f, 1f)
                    : (plantData.plantType == PlantType.FirePeashooter
                        ? new Color(1f, 0.50f, 0.12f, 1f)
                        : new Color(0.55f, 0.95f, 0.28f, 1f));
                Sprite pSprite = plantData.plantType == PlantType.SnowPea
                    ? JuiceManager.Instance.snowParticleSprite
                    : (plantData.plantType == PlantType.FirePeashooter
                        ? JuiceManager.Instance.fireParticleSprite
                        : JuiceManager.Instance.peaParticleSprite);

                JuiceManager.Instance.SpawnHitBurst(impactPos, burstCol, killedPrimary ? 14 : 8, pSprite);
                JuiceManager.Instance.Shake(killedPrimary ? 0.16f : 0.07f);
                if (killedPrimary) JuiceManager.Instance.HitStop(0.035f);
            }

            // Snow Pea rule: ONLY on killing blow -> slow nearest living zombie to the killed zombie
            if (plantData.slowNearestOnKill && killedPrimary)
            {
                var nearest = FindNearestLivingZombies(impactPos, 1, primaryTarget);
                if (nearest.Count > 0)
                {
                    nearest[0].ApplySlow(plantData.slowSpeedMultiplier, plantData.slowDuration);
                    if (JuiceManager.Instance != null)
                        JuiceManager.Instance.SpawnFloatingPopup(nearest[0].HitPoint, "LÀM CHẬM!", new Color(0.55f, 0.95f, 1f), 34);
                    if (plantData.specialSfx != null && AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlaySfx(plantData.specialSfx);
                    }
                }
            }

            // Evaluate range only once the projectile actually hits.
            if (plantData.extraSplashTargets > 0)
            {
                var extraTargets = SplashTargets(plantData, primaryTarget, impactPos);
                if (plantData.plantType == PlantType.FirePeashooter && JuiceManager.Instance != null)
                    JuiceManager.Instance.SpawnFireBlast(impactPos, extraTargets.Count > 0 ? extraTargets[0].HitPoint : (Vector3?)null);
                for (int i = 0; i < extraTargets.Count; i++)
                {
                    extraTargets[i].TakeDamage(Mathf.Max(0, plantData.splashDamage), null);
                    if (JuiceManager.Instance != null)
                        JuiceManager.Instance.SpawnHitBurst(extraTargets[i].HitPoint, new Color(1f, 0.45f, 0.1f, 1f), 10, JuiceManager.Instance.fireParticleSprite);
                }
                if (extraTargets.Count > 0)
                {
                    if (JuiceManager.Instance != null) JuiceManager.Instance.Shake(0.24f);
                    if (plantData.specialSfx != null && AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlaySfx(plantData.specialSfx);
                    }
                }
            }

            // LobShroom rule: adjacent-lane splash evaluated at impact time
            if (plantData.adjacentLaneSplash > 0)
            {
                ApplyAdjacentLaneSplash(impactLane, plantData.adjacentLaneSplash, primaryTarget);
            }
        }

        private List<ZombieController> SplashTargets(PlantData plant, ZombieController primary, Vector3 impact)
        {
            if (plant.plantType != PlantType.FirePeashooter)
            {
                var origin = plant.splashNearHitTarget || PrimaryActivePlant == null
                    ? impact : PrimaryActivePlant.transform.position;
                return FindNearestLivingZombies(origin, plant.extraSplashTargets, primary);
            }

            // Lane indices and column widths measure tiles independently of sprite height and hop animation.
            var hits = new List<ZombieController>(1);
            if (plant.fireRadiusTiles <= 0f || laneLayout == null || laneLayout.columnWidth <= 0f) return hits;
            float best = plant.fireRadiusTiles * plant.fireRadiusTiles;
            ZombieController nearest = null;
            foreach (var z in waveSpawner.ActiveZombies)
            {
                if (z == null || z == primary || !z.IsTargetable || z.IsImmuneToSplashAndMultiTarget) continue;
                float dx = (z.transform.position.x - impact.x) / laneLayout.columnWidth;
                int dy = z.LaneIndex - primary.LaneIndex;
                float distance = dx * dx + dy * dy;
                if (distance > best || (nearest != null && distance == best)) continue;
                best = distance;
                nearest = z;
            }
            if (nearest != null) hits.Add(nearest);
            return hits;
        }

        private List<ZombieController> FindNearestLivingZombies(Vector3 origin, int count, ZombieController exclude)
        {
            var candidates = new List<ZombieController>();
            var active = waveSpawner.ActiveZombies;
            for (int i = 0; i < active.Count; i++)
            {
                var z = active[i];
                if (z != null && z.IsTargetable && z != exclude && !z.IsImmuneToSplashAndMultiTarget)
                {
                    candidates.Add(z);
                }
            }

            candidates.Sort((a, b) =>
                (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));

            if (candidates.Count > count)
            {
                candidates.RemoveRange(count, candidates.Count - count);
            }
            return candidates;
        }

        private SymbolEntry PickSymbolForZombie(ZombieController zombie)
        {
            if (_levelSymbolPool == null || _levelSymbolPool.Count == 0) return null;
            if (zombie != null && zombie.Data.zombieType == ZombieType.Snorkel)
            {
                int start = UnityEngine.Random.Range(0, _levelSymbolPool.Count);
                SymbolEntry alternative = null;
                for (int i=0; i<_levelSymbolPool.Count; i++)
                {
                    var entry = _levelSymbolPool[(start+i)%_levelSymbolPool.Count];
                    if (entry == null || entry.id == zombie.CurrentSymbol?.id) continue;
                    if (entry.id != zombie.LastBreathSymbol) return entry;
                    alternative = entry;
                }
                return alternative ?? _levelSymbolPool[start];
            }

            // Optional bias to duplicate an existing active zombie's symbol (e.g. Level 3 Threepeater)
            if (_currentLevel != null && _currentLevel.duplicateSymbolBias > 0f && waveSpawner.ActiveZombies.Count > 0)
            {
                if (UnityEngine.Random.value < _currentLevel.duplicateSymbolBias)
                {
                    var active = waveSpawner.ActiveZombies;
                    var sample = active[UnityEngine.Random.Range(0, active.Count)];
                    if (sample != null && sample.IsAlive && sample.CurrentSymbol != null
                        && !SymbolDatabase.IsLaneCommandDigit(sample.CurrentSymbol.id)
                        && (!HasLaneBoundHero || !SymbolDatabase.IsLaneCommandI(sample.CurrentSymbol.id)))
                    {
                        return sample.CurrentSymbol;
                    }
                }
            }

            return _levelSymbolPool[UnityEngine.Random.Range(0, _levelSymbolPool.Count)];
        }

        private void HandleZombieDefeated(ZombieController z)
        {
            if (z != null)
            {
                _zombiesKilled++;
            }
            if (z != null && z.Data != null)
            {
                float mult = 1f + Mathf.Max(0, ComboCount - 1) * 0.2f;
                int gained = Mathf.RoundToInt(z.Data.scoreValue * mult);
                // Score is kept only for the backend leaderboard; PvZ shows no on-screen score.
                Score += gained;
                OnScoreChanged?.Invoke(Score);
            }
        }

        private LaneTerrain GetLaneTerrain(int laneIndex)
        {
            if (_currentLevel != null && _currentLevel.laneTerrain != null
                && laneIndex >= 0 && laneIndex < _currentLevel.laneTerrain.Length)
            {
                return _currentLevel.laneTerrain[laneIndex];
            }
            return LaneTerrain.Land;
        }

        private void RecordSymbolStat(string symbolId, bool correct)
        {
            if (string.IsNullOrEmpty(symbolId)) return;
            _symbolStats.TryGetValue(symbolId, out var counts);
            if (correct) counts.correct++;
            else counts.wrong++;
            _symbolStats[symbolId] = counts;
        }

        public RunReport BuildRunReport(bool won, int score, int stars)
        {
            int mapIdx = CurrentMapIndex;
            int stageIdx = CurrentStageIndex;
            return new RunReport
            {
                map = mapIdx,
                stage = stageIdx,
                level = MapProgress.ToFlatStage(mapIdx, stageIdx),
                won = won,
                score = score,
                stars = stars,
                durationS = Mathf.Max(0f, Time.time - _levelStartTime),
                strokesTotal = _strokesTotal,
                strokesCorrect = _strokesCorrect,
                mistakes = Mistakes,
                zombiesKilled = _zombiesKilled,
                symbols = new Dictionary<string, (int correct, int wrong)>(_symbolStats)
            };
        }

        public RunReport BuildRunReport(bool won)
        {
            return BuildRunReport(won, Score, won ? ComputeStars() : 0);
        }

        private void Update()
        {
            if (!IsPlaying || laneLayout == null || waveSpawner == null) return;
            float before = WaveProgress;
            _progress.Tick(Time.deltaTime);
            if (WaveProgress != before) OnProgressChanged?.Invoke(WaveProgress);
            _symbolVisibility.Step(Time.deltaTime, laneLayout.loseLineX, laneLayout.spawnX);
            var active = waveSpawner.ActiveZombies;
            for (int i = 0; i < active.Count; i++)
            {
                var z = active[i];
                if (z == null || !z.IsAlive) continue;
                bool hidden = _symbolVisibility.ShouldHideSymbolAtX(z.transform.position.x, laneLayout.loseLineX, laneLayout.spawnX);
                z.SetExternalSymbolHidden(hidden);
            }
        }

        private void OnDestroy()
        {
            if (_guide) _guide.Close();
            _entry?.Dispose();
            _symbolVisibility.Cleanup();
        }

        private void HandleBossSmashExecuted(ZombieController boss)
        {
            if (boss == null || boss.Data == null) return;
            if (boss.Data.zombieType == ZombieType.BossShroomGargantuar)
            {
                _symbolVisibility.HideAllFor(SymbolVisibility.ShroomBossSporeSeconds, "spores");
                // A successful parry never raises OnBossSmashExecuted.
                if (IsPlaying)
                    foreach (var plant in _heroPlants)
                        if (plant && plant.TryGetComponent<SupportPlant>(out var slot))
                            slot.ApplySporePoison();
            }
            else if (boss.Data.zombieType == ZombieType.BossFogGargantuar)
            {
                _symbolVisibility.HideAllFor(SymbolVisibility.FogBossFullFogSeconds, "fog");
            }
        }

        private void HandleBossSharkSurfaced(ZombieController boss)
        {
            if (boss == null || waveSpawner == null || laneLayout == null || _currentLevel == null) return;
            ZombieData duckyData = FindZombieDataInLevel(ZombieType.DuckyTube);
            if (duckyData == null) return;
            var waterLanes = WaveSpawner.GetValidLanesForTerrain(_currentLevel.laneTerrain, ZombieMovementTerrain.Water);
            for (int i = 0; i < 2; i++)
            {
                int lane = waterLanes[i % waterLanes.Count];
                float spawnX = Mathf.Min(laneLayout.spawnX, boss.transform.position.x + 0.6f + i * 0.4f);
                waveSpawner.SpawnExtraZombie(duckyData, lane, new Vector3(spawnX, laneLayout.GetLaneY(lane), 0f));
            }
        }

        private void HandleZombossIceball(ZombieController boss, int laneIndex)
        {
            for (int i = 0; i < _heroPlants.Count; i++)
            {
                var hp = _heroPlants[i];
                if (hp != null && hp.CurrentLane == laneIndex)
                {
                    hp.ApplyFreeze(ZombieController.ZombossFreezeDurationSeconds);
                }
            }
        }

        private void HandleZombossBungeeImp(ZombieController boss, int laneIndex)
        {
            if (impZombieData == null || waveSpawner == null || laneLayout == null) return;
            Vector3 pos = new Vector3(laneLayout.GetColumnX(4), laneLayout.GetLaneY(laneIndex), 0f);
            waveSpawner.SpawnExtraZombie(impZombieData, laneIndex, pos, bungeeDrop: true);
        }

        private ZombieData FindZombieDataInLevel(ZombieType type)
        {
            if (_currentLevel == null || _currentLevel.waves == null) return null;
            for (int w = 0; w < _currentLevel.waves.Count; w++)
            {
                var entries = _currentLevel.waves[w].entries;
                if (entries == null) continue;
                for (int e = 0; e < entries.Count; e++)
                {
                    if (entries[e].zombie != null && entries[e].zombie.zombieType == type)
                        return entries[e].zombie;
                }
            }
            return null;
        }


        private void HandleHugeWave(int index, bool isFinal)
        {
            _progress.Warn(index);
            OnProgressChanged?.Invoke(WaveProgress);
            if (!isFinal && AudioManager.Instance != null) AudioManager.Instance.PlayHugeWaveSfx();
            OnHugeWave?.Invoke(isFinal);
        }

        /// <summary>1-3 stars based on wrong strokes (accuracy is the skill in this game).</summary>
        public int ComputeStars() => Mistakes <= 2 ? 3 : (Mistakes <= 6 ? 2 : 1);

        private void HandleFinalWave()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayFinalWaveSfx();
            OnFinalWave?.Invoke();
        }

        private LevelAmbientAudio _ambientAudio;

        public void StopAmbientAudio()
        {
            if (_ambientAudio != null) _ambientAudio.StopAmbient();
        }

        private void HandleVictory()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            _sun.Stop(); _planting.Stop();
            StopAmbientAudio();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySfx();
            _progress.Complete();
            OnProgressChanged?.Invoke(WaveProgress);
            OnVictory?.Invoke(Score);
        }

        private void HandleGameOver(ZombieController z)
        {
            if (!IsPlaying) return;
            GameplayTrace.Record(new GameplayTrace.Entry { kind = "game_over", before = GameplayTrace.Snapshot(z), detail = z != null ? "zombie_reached_lose_line" : "hero_destroyed" });
            IsPlaying = false;
            _sun.Stop(); _planting.Stop();
            StopAmbientAudio();
            waveSpawner.StopSpawning();
            foreach (var zombie in waveSpawner.ActiveZombies)
                if (zombie && zombie.IsAlive) zombie.EndCombat(zombie == z);
            foreach (var plant in SupportPlant.All)
                if (plant && plant.gameObject.scene == gameObject.scene) plant.enabled = false;
            if (z && z.Data.zombieType != ZombieType.BossShark && backgroundRenderer && backgroundRenderer.sprite && Camera.main)
            {
                EnteringHouse = true;
                _entry = new HouseEntry(backgroundRenderer, Camera.main, CurrentMapIndex);
                _defeat = StartCoroutine(PlayDefeat(z));
                return;
            }
            FinishDefeat();
        }

        private IEnumerator PlayDefeat(ZombieController zombie)
        {
            yield return _entry.Play(zombie);
            _defeat = null;
            FinishDefeat();
        }

        private void FinishDefeat()
        {
            EnteringHouse = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayGameOverSfx();
            OnGameOver?.Invoke();
        }
    }
}
