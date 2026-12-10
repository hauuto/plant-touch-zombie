using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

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

        public int CurrentLevelIndex { get; private set; }
        public int Score { get; private set; }
        public int ComboCount { get; private set; }
        public bool IsPlaying { get; private set; }

        public event Action<int> OnScoreChanged;
        public event Action<float> OnProgressChanged;
        public event Action OnFinalWave;
        public event Action<int> OnVictory;
        public event Action OnGameOver;
        public event Action<string, bool> OnSymbolCastFeedback;

        private PlantController _activePlant;
        private LevelData _currentLevel;
        private List<SymbolEntry> _levelSymbolPool = new List<SymbolEntry>();
        private float _lastMatchTime = -10f;

        private void Awake()
        {
            Application.targetFrameRate = 60;
        }

        private void Start()
        {
            if (levels.Count > 0)
            {
                int idx = GameSession.HasExplicitSelection ? GameSession.SelectedLevelIndex : startLevelIndex;
                StartLevel(Mathf.Clamp(idx, 0, levels.Count - 1));
            }
        }

        public void StartLevel(int levelIndex)
        {
            if (levelIndex < 0 || levelIndex >= levels.Count) return;

            CurrentLevelIndex = levelIndex;
            _currentLevel = levels[levelIndex];
            Score = 0;
            IsPlaying = true;
            OnScoreChanged?.Invoke(Score);

            // Background Day/Night
            if (backgroundRenderer != null)
            {
                backgroundRenderer.sprite = _currentLevel.isNight ? nightBackground : dayBackground;
            }

            // Build level symbol pool
            _levelSymbolPool = symbolDatabase.GetPoolForLevel(_currentLevel.levelNumber, _currentLevel.cumulativeSymbols);

            // Spawn single center-left plant
            if (_activePlant != null) Destroy(_activePlant.gameObject);
            var plantObj = new GameObject("PlayerPlant_" + _currentLevel.plant.plantType);
            plantObj.transform.position = laneLayout.PlantPosition;
            _activePlant = plantObj.AddComponent<PlantController>();
            _activePlant.Initialize(_currentLevel.plant, laneLayout.GetSortingOrderForLane(laneLayout.plantLaneIndex, 5));

            // Wire spawner events
            waveSpawner.OnProgressChanged -= HandleProgressChanged;
            waveSpawner.OnFinalWaveStarted -= HandleFinalWave;
            waveSpawner.OnAllZombiesCleared -= HandleVictory;
            waveSpawner.OnZombieReachedLoseLine -= HandleGameOver;
            waveSpawner.OnZombieDefeated -= HandleZombieDefeated;

            waveSpawner.OnProgressChanged += HandleProgressChanged;
            waveSpawner.OnFinalWaveStarted += HandleFinalWave;
            waveSpawner.OnAllZombiesCleared += HandleVictory;
            waveSpawner.OnZombieReachedLoseLine += HandleGameOver;
            waveSpawner.OnZombieDefeated += HandleZombieDefeated;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayGameplayBgm();
            }

            // Iconic PvZ right-to-left intro camera pan into the ~60% playable yard before starting waves
            var camFitter = Camera.main != null ? Camera.main.GetComponent<CameraFitter2D>() : null;
            if (camFitter != null)
            {
                waveSpawner.StopSpawning();
                waveSpawner.ClearAllZombies();
                camFitter.PlayIntroPan(() =>
                {
                    if (!IsPlaying) return;
                    if (JuiceManager.Instance != null)
                        JuiceManager.Instance.SpawnFloatingPopup(new Vector3(-0.55f, 0.2f, 0f), "CHIẾN ĐẤU!", new Color(1f, 0.92f, 0.3f), 58);
                    waveSpawner.StartLevel(_currentLevel, laneLayout, impZombieData, PickSymbolForZombie);
                });
            }
            else
            {
                waveSpawner.StartLevel(_currentLevel, laneLayout, impZombieData, PickSymbolForZombie);
            }
        }

        public void OnSymbolRecognized(string symbolId)
        {
            if (!IsPlaying || _activePlant == null || _currentLevel == null) return;

            var matching = new List<ZombieController>();
            var active = waveSpawner.ActiveZombies;
            for (int i = 0; i < active.Count; i++)
            {
                var z = active[i];
                if (z != null && z.IsAlive && z.CurrentSymbol != null && z.CurrentSymbol.id == symbolId)
                {
                    matching.Add(z);
                }
            }

            if (matching.Count == 0)
            {
                ComboCount = 0;
                OnSymbolCastFeedback?.Invoke(symbolId, false);
                return;
            }

            // Combo streak within 4.5s
            ComboCount = (Time.time - _lastMatchTime <= 4.5f) ? ComboCount + 1 : 1;
            _lastMatchTime = Time.time;

            // Prioritize zombies closest to the lose line (smallest X)
            matching.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            int maxTargets = Mathf.Max(1, _activePlant.Data.maxMatchingTargets);
            if (matching.Count > maxTargets)
            {
                matching.RemoveRange(maxTargets, matching.Count - maxTargets);
            }

            OnSymbolCastFeedback?.Invoke(symbolId, true);
            _activePlant.FireAtTargets(matching, HandleProjectileImpact);
        }

        private void HandleProjectileImpact(Projectile proj, ZombieController primaryTarget, PlantData plantData)
        {
            if (!IsPlaying || plantData == null) return;

            if (plantData.impactSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(plantData.impactSfx);
            }

            Vector3 impactPos = primaryTarget != null ? primaryTarget.HitPoint : proj.transform.position;
            bool killedPrimary = false;

            if (primaryTarget != null && primaryTarget.IsAlive)
            {
                killedPrimary = primaryTarget.TakeDamage(plantData.damage, PickSymbolForZombie);
            }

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

            // Fire Peashooter rule: splash damage to N nearest living zombies
            if (plantData.extraSplashTargets > 0)
            {
                Vector3 origin = plantData.splashNearHitTarget ? impactPos : _activePlant.transform.position;
                var extraTargets = FindNearestLivingZombies(origin, plantData.extraSplashTargets, primaryTarget);
                for (int i = 0; i < extraTargets.Count; i++)
                {
                    extraTargets[i].TakeDamage(plantData.damage, PickSymbolForZombie);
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
        }

        private List<ZombieController> FindNearestLivingZombies(Vector3 origin, int count, ZombieController exclude)
        {
            var candidates = new List<ZombieController>();
            var active = waveSpawner.ActiveZombies;
            for (int i = 0; i < active.Count; i++)
            {
                var z = active[i];
                if (z != null && z.IsAlive && z != exclude)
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

            // Optional bias to duplicate an existing active zombie's symbol (e.g. Level 3 Threepeater)
            if (_currentLevel != null && _currentLevel.duplicateSymbolBias > 0f && waveSpawner.ActiveZombies.Count > 0)
            {
                if (UnityEngine.Random.value < _currentLevel.duplicateSymbolBias)
                {
                    var active = waveSpawner.ActiveZombies;
                    var sample = active[UnityEngine.Random.Range(0, active.Count)];
                    if (sample != null && sample.IsAlive && sample.CurrentSymbol != null)
                    {
                        return sample.CurrentSymbol;
                    }
                }
            }

            return _levelSymbolPool[UnityEngine.Random.Range(0, _levelSymbolPool.Count)];
        }

        private void HandleZombieDefeated(ZombieController z)
        {
            if (z != null && z.Data != null)
            {
                float mult = 1f + Mathf.Max(0, ComboCount - 1) * 0.2f;
                int gained = Mathf.RoundToInt(z.Data.scoreValue * mult);
                Score += gained;
                OnScoreChanged?.Invoke(Score);

                if (JuiceManager.Instance != null)
                {
                    string label = ComboCount >= 2 ? $"+{gained}\nCOMBO x{ComboCount}!" : $"+{gained}";
                    Color col = ComboCount >= 2 ? new Color(1f, 0.90f, 0.25f) : Color.white;
                    JuiceManager.Instance.SpawnFloatingPopup(z.HitPoint, label, col, ComboCount >= 2 ? 46 : 38);
                }
            }
        }

        private void HandleProgressChanged(float progress) => OnProgressChanged?.Invoke(progress);

        private void HandleFinalWave()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayFinalWaveSfx();
            OnFinalWave?.Invoke();
        }

        private void HandleVictory()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySfx();
            OnVictory?.Invoke(Score);
        }

        private void HandleGameOver(ZombieController z)
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayGameOverSfx();
            OnGameOver?.Invoke();
        }
    }
}
