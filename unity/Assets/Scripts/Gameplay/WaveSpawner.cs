using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class WaveSpawner : MonoBehaviour
    {
        public int TotalZombiesPlanned { get; private set; }
        public int ZombiesDefeated { get; private set; }
        public bool AllWavesFinished { get; private set; }
        public int ZombiesSpawned { get; private set; }
        /// <summary>Normalized (0..1) meter positions where each huge/final wave begins.</summary>
        public IReadOnlyList<float> FlagPositions => _flagPositions;

        [Tooltip("Pause after the huge-wave banner before the burst starts (PvZ siren beat).")]
        public float hugeWaveWarningSeconds = 2.5f;
        public IReadOnlyList<ZombieController> ActiveZombies => _activeZombies;

        public event Action<float> OnProgressChanged;
        public event Action OnFinalWaveStarted;
        public event Action<bool> OnHugeWaveIncoming; // arg: isFinal
        public event Action OnAllZombiesCleared;
        public event Action<ZombieController> OnZombieReachedLoseLine;
        public event Action<ZombieController> OnZombieDefeated;

        private readonly List<ZombieController> _activeZombies = new List<ZombieController>();
        private LevelData _levelData;
        private LaneLayout _laneLayout;
        private ZombieData _impData;
        private Func<ZombieController, SymbolEntry> _symbolPicker;
        private Coroutine _spawnRoutine;
        private bool _isRunning;
        private readonly List<float> _flagPositions = new List<float>();
        private readonly List<int> _recentLanes = new List<int>();
        private int _plannedFromWaves;
        private float _highestReportedProgress;
        private bool _isMushroomStage;
        private float _bossSmashWindup = 4.5f;

        public void StartLevel(
            LevelData levelData,
            LaneLayout laneLayout,
            ZombieData impData,
            Func<ZombieController, SymbolEntry> symbolPicker)
        {
            StopSpawning();
            ClearAllZombies();

            _levelData = levelData;
            _laneLayout = laneLayout;
            _impData = impData;
            _symbolPicker = symbolPicker;

            TotalZombiesPlanned = 0;
            ZombiesDefeated = 0;
            ZombiesSpawned = 0;
            _highestReportedProgress = 0f;
            _recentLanes.Clear();
            _flagPositions.Clear();
            AllWavesFinished = false;
            _isRunning = true;
            _isMushroomStage = _levelData != null && _levelData.IsMushroomStage;
            _bossSmashWindup = LevelData.ComputeSmashWindupSeconds(
                _levelData != null ? _levelData.EffectiveSymbolLevel : 1,
                _isMushroomStage);

            foreach (var wave in _levelData.waves)
            {
                foreach (var entry in wave.entries)
                {
                    TotalZombiesPlanned += Mathf.Max(0, entry.count);
                }
            }

            _plannedFromWaves = Mathf.Max(1, TotalZombiesPlanned);
            int before = 0;
            foreach (var wave in _levelData.waves)
            {
                if (wave.IsHuge) _flagPositions.Add((float)before / _plannedFromWaves);
                foreach (var entry in wave.entries) before += Mathf.Max(0, entry.count);
            }

            OnProgressChanged?.Invoke(0f);
            _spawnRoutine = StartCoroutine(SpawnWavesCoroutine());
        }

        public void StopSpawning()
        {
            _isRunning = false;
            if (_spawnRoutine != null)
            {
                StopCoroutine(_spawnRoutine);
                _spawnRoutine = null;
            }
        }

        public void ReleaseLevelData() => _levelData = null;

        public void ClearAllZombies()
        {
            // Clear detached visuals too, including those whose controller already died.
            ZombieFragment.ClearScene(gameObject.scene);
            foreach (var head in FindObjectsByType<FallingZombieHead>())
                if (head.gameObject.scene == gameObject.scene) Destroy(head.gameObject);
            foreach (var head in FindObjectsByType<PlantTouchZombie.AnimationSample.DetachedHeadVisual>())
                if (head.gameObject.scene == gameObject.scene) Destroy(head.gameObject);
            for (int i = _activeZombies.Count - 1; i >= 0; i--)
            {
                if (_activeZombies[i] != null)
                {
                    Destroy(_activeZombies[i].gameObject);
                }
            }
            _activeZombies.Clear();
        }

        public const int BombCartExplosionLaneRadius = 1;
        public const float BombCartExplosionDefaultColumnWidth = 0.8f;

        public event Action<ZombieController> OnBossSmashExecuted;
        public event Action<ZombieController> OnBossSharkSurfaced;
        public event Action<ZombieController, int> OnZombossIceball;
        public event Action<ZombieController, int> OnZombossBungeeImp;

        public static int ResolveBombCartExplosion(
            IReadOnlyList<ZombieController> zombies,
            int centerLane,
            float centerX,
            float columnWidth,
            ZombieController source)
        {
            if (zombies == null) return 0;
            int killed = 0;
            float maxDx = Mathf.Max(0.1f, columnWidth);
            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                var z = zombies[i];
                if (z == null || z == source || !z.IsTargetable || z.IsBoss) continue;
                if (Mathf.Abs(z.LaneIndex - centerLane) <= BombCartExplosionLaneRadius
                    && Mathf.Abs(z.transform.position.x - centerX) <= maxDx)
                {
                    if (z.TakeDamage(9999, null)) killed++;
                }
            }
            return killed;
        }

        private IEnumerator SpawnWavesCoroutine()
        {
            int previousWaveTotalHp = 0;
            for (int w = 0; w < _levelData.waves.Count; w++)
            {
                var wave = _levelData.waves[w];
                bool isFirstWave = w == 0;
                bool isBossWave = WaveContainsBoss(wave);
                float minDelay = Mathf.Max(0f, wave.delayBeforeWave);
                float hardCap = WaveGate.ComputeHardCap(minDelay, wave.IsHuge);

                float elapsed = 0f;
                while (_isRunning && !WaveGate.ShouldRelease(
                    GetAliveTotalHp(),
                    previousWaveTotalHp,
                    elapsed,
                    minDelay,
                    hardCap,
                    wave.IsHuge,
                    GetAliveCount(),
                    isFirstWave,
                    isBossWave))
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                }

                if (!_isRunning) yield break;
                if (wave.IsHuge)
                {
                    OnHugeWaveIncoming?.Invoke(wave.isFinalWave);
                    if (wave.isFinalWave) OnFinalWaveStarted?.Invoke();
                    if (hugeWaveWarningSeconds > 0f) yield return new WaitForSeconds(hugeWaveWarningSeconds);
                }

                int waveTotalHp = 0;
                foreach (var entry in wave.entries)
                {
                    if (entry.zombie == null) continue;
                    for (int i = 0; i < entry.count; i++)
                    {
                        if (!_isRunning) yield break;
                        int lane = PickLane(entry.zombie);
                        bool isMidField = entry.spawnMode == SpawnMode.MidField || entry.zombie.zombieType == ZombieType.Bungee;
                        Vector3 spawnPos = isMidField
                            ? new Vector3(_laneLayout.GetColumnX(entry.spawnColumn), _laneLayout.GetLaneY(lane), 0f)
                            : _laneLayout.GetSpawnPosition(lane);
                        var spawned = SpawnZombie(entry.zombie, lane, spawnPos);
                        if (entry.zombie.zombieType == ZombieType.Bungee && spawned != null)
                        {
                            spawned.StartBungeeDrop();
                        }
                        waveTotalHp += Mathf.Max(1, entry.zombie.maxHp);
                        ZombiesSpawned++;
                        if (entry.interval > 0f)
                        {
                            yield return new WaitForSeconds(entry.interval);
                        }
                    }
                }
                previousWaveTotalHp = waveTotalHp;
            }

            AllWavesFinished = true;
            CheckVictory();
        }

        private static bool WaveContainsBoss(WaveDefinition wave)
        {
            if (wave == null || wave.entries == null) return false;
            for (int i = 0; i < wave.entries.Count; i++)
            {
                var z = wave.entries[i].zombie;
                if (z == null) continue;
                if ((z.smashPhases != null && z.smashPhases.Length > 0)
                    || z.zombieType == ZombieType.Gargantuar
                    || z.zombieType == ZombieType.BossShroomGargantuar
                    || z.zombieType == ZombieType.BossShark
                    || z.zombieType == ZombieType.BossFogGargantuar
                    || z.zombieType == ZombieType.BossZomboss)
                {
                    return true;
                }
            }
            return false;
        }

        private int GetAliveCount()
        {
            int count = 0;
            for (int i = 0; i < _activeZombies.Count; i++)
            {
                var z = _activeZombies[i];
                if (z != null && z.IsAlive && !z.IsPendingDeath) count++;
            }
            return count;
        }

        private int GetAliveTotalHp()
        {
            int total = 0;
            for (int i = 0; i < _activeZombies.Count; i++)
            {
                var z = _activeZombies[i];
                if (z != null && z.IsAlive && !z.IsPendingDeath)
                {
                    total += Mathf.Max(0, z.CurrentHp);
                }
            }
            return total;
        }

        private void NotifyDefeatProgress()
        {
            _highestReportedProgress = WaveGate.ComputeMonotonicProgress(
                ZombiesDefeated,
                TotalZombiesPlanned,
                _highestReportedProgress);
            OnProgressChanged?.Invoke(_highestReportedProgress);
        }

        public static List<int> GetValidLanesForTerrain(
            LaneTerrain[] laneTerrain,
            ZombieMovementTerrain zombieTerrain,
            IReadOnlyList<int> activeLanes = null)
        {
            var valid = new List<int>(LaneLayout.LaneCount);
            bool hasActiveFilter = activeLanes != null && activeLanes.Count > 0;
            for (int l = 0; l < LaneLayout.LaneCount; l++)
            {
                if (hasActiveFilter)
                {
                    bool allowed = false;
                    for (int a = 0; a < activeLanes.Count; a++)
                    {
                        if (activeLanes[a] == l) { allowed = true; break; }
                    }
                    if (!allowed) continue;
                }
                LaneTerrain lt = (laneTerrain != null && l < laneTerrain.Length) ? laneTerrain[l] : LaneTerrain.Land;
                if (zombieTerrain == ZombieMovementTerrain.Flying)
                {
                    valid.Add(l);
                }
                else if (zombieTerrain == ZombieMovementTerrain.Water)
                {
                    if (lt == LaneTerrain.Water) valid.Add(l);
                }
                else
                {
                    if (lt != LaneTerrain.Water) valid.Add(l);
                }
            }
            if (valid.Count == 0)
            {
                for (int l = 0; l < LaneLayout.LaneCount; l++) valid.Add(l);
            }
            return valid;
        }

        // Avoid the two most recently used lanes while respecting terrain and activeLanes restrictions.
        private int PickLane(ZombieData zombieData)
        {
            ZombieMovementTerrain zTerrain = zombieData != null ? zombieData.movementTerrain : ZombieMovementTerrain.Land;
            LaneTerrain[] terrain = _levelData != null ? _levelData.laneTerrain : null;
            IReadOnlyList<int> active = _levelData != null ? _levelData.activeLanes : null;
            List<int> valid = GetValidLanesForTerrain(terrain, zTerrain, active);

            var options = new List<int>(valid.Count);
            for (int i = 0; i < valid.Count; i++)
            {
                if (!_recentLanes.Contains(valid[i])) options.Add(valid[i]);
            }
            int lane = options.Count > 0
                ? options[UnityEngine.Random.Range(0, options.Count)]
                : valid[UnityEngine.Random.Range(0, valid.Count)];
            _recentLanes.Add(lane);
            if (_recentLanes.Count > 2) _recentLanes.RemoveAt(0);
            return lane;
        }

        private ZombieController SpawnZombie(ZombieData data, int laneIndex, Vector3 worldPos)
        {
            var go = data.motionRig == null && data.animatedVisualPrefab == null && data.bakedVisuals == null && data.faceVisualPrefab != null
                ? Instantiate(data.faceVisualPrefab, worldPos, Quaternion.identity)
                : new GameObject();
            go.name = "Zombie_" + data.zombieType;
            go.transform.position = worldPos;

            var zombie = go.GetComponent<ZombieController>();
            if (zombie == null) zombie = go.AddComponent<ZombieController>();
            var symbol = _symbolPicker != null ? _symbolPicker(null) : null;
            int sortOrder = _laneLayout.GetSortingOrderForLane(laneIndex, 2);

            float speedScale = _isMushroomStage ? 0.8f : 1f;
            LaneTerrain lt = (_levelData != null && _levelData.laneTerrain != null && laneIndex >= 0 && laneIndex < _levelData.laneTerrain.Length)
                ? _levelData.laneTerrain[laneIndex]
                : LaneTerrain.Land;
            zombie.SetLaneTerrain(lt, _laneLayout);
            zombie.Initialize(
                data,
                laneIndex,
                _laneLayout.BaseWalkSpeed * speedScale,
                _laneLayout.loseLineX,
                sortOrder,
                symbol,
                _symbolPicker
            );
            if (_levelData != null
                && (_levelData.mapIndex == 3 || _levelData.mapIndex == 4)
                && Mathf.Abs(worldPos.x - _laneLayout.spawnX) < 0.6f
                && data.movementTerrain != ZombieMovementTerrain.Flying)
            {
                zombie.StartPoolWallClimb();
            }
            if (data.smashPhases != null && data.smashPhases.Length > 0)
            {
                zombie.SetSmashWindupOverride(_bossSmashWindup);
            }

            zombie.OnDied += HandleZombieDied;
            zombie.OnReachedLoseLine += HandleZombieReachedLoseLine;
            zombie.OnThrowImpsTriggered += HandleGargantuarThrowImps;
            zombie.OnBombCartExploded += HandleBombCartExploded;
            zombie.OnBungeeLanded += HandleBungeeLanded;
            zombie.OnBossSmashExecuted += z => OnBossSmashExecuted?.Invoke(z);
            zombie.OnSurfaced += HandleZombieSurfaced;
            zombie.OnZombossIceball += (z, lane) => OnZombossIceball?.Invoke(z, lane);
            zombie.OnZombossBungeeImp += (z, lane) => OnZombossBungeeImp?.Invoke(z, lane);

            _activeZombies.Add(zombie);

            if (data.spawnSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(data.spawnSfx);
            }

            // Swimming rigs time their splash to the actual shoreline crossing.
            if (lt == LaneTerrain.Water && data.movementTerrain == ZombieMovementTerrain.Water &&
                data.zombieType != ZombieType.DuckyTube && data.zombieType != ZombieType.Snorkel)
                WaterSplashEffect.PlayEntry(worldPos, sortOrder + 3);

            return zombie;
        }

        private void HandleBombCartExploded(ZombieController cart)
        {
            if (cart == null) return;
            float colW = _laneLayout != null ? _laneLayout.columnWidth : BombCartExplosionDefaultColumnWidth;
            ResolveBombCartExplosion(_activeZombies, cart.LaneIndex, cart.transform.position.x, colW, cart);
            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.SpawnHitBurst(cart.HitPoint, new Color(1f, 0.45f, 0.1f, 1f), 18, JuiceManager.Instance.fireParticleSprite);
                JuiceManager.Instance.Shake(0.28f);
            }
        }

        private void HandleBungeeLanded(ZombieController bungee)
        {
            if (bungee == null || _impData == null) return;
            TotalZombiesPlanned += 1;
            SpawnZombie(_impData, bungee.LaneIndex, new Vector3(bungee.transform.position.x, _laneLayout.GetLaneY(bungee.LaneIndex), 0f));
        }

        private void HandleZombieSurfaced(ZombieController z)
        {
            if (z != null && z.Data != null && z.Data.zombieType == ZombieType.BossShark)
            {
                OnBossSharkSurfaced?.Invoke(z);
            }
        }

        public ZombieController SpawnExtraZombie(ZombieData data, int laneIndex, Vector3 worldPos, bool bungeeDrop = false)
        {
            if (data == null || _laneLayout == null) return null;
            TotalZombiesPlanned += 1;
            var z = SpawnZombie(data, laneIndex, worldPos);
            if (bungeeDrop && z != null) z.StartBungeeDrop();
            return z;
        }

        private void HandleZombieDied(ZombieController zombie)
        {
            _activeZombies.Remove(zombie);
            ZombiesDefeated++;
            NotifyDefeatProgress();

            if (zombie.Data != null && zombie.Data.deathSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(zombie.Data.deathSfx);
            }

            OnZombieDefeated?.Invoke(zombie);

            CheckVictory();
        }

        private void HandleZombieReachedLoseLine(ZombieController zombie)
        {
            StopSpawning();
            OnZombieReachedLoseLine?.Invoke(zombie);
        }

        private void HandleGargantuarThrowImps(ZombieController boss)
        {
            if (_impData == null) return;
            int count = boss.Data != null ? boss.Data.throwImpCount : 3;
            TotalZombiesPlanned += count;

            if (boss.Data != null && boss.Data.specialSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(boss.Data.specialSfx);
            }

            for (int i = 0; i < count; i++)
            {
                int lane = (boss.LaneIndex + i) % LaneLayout.LaneCount;
                float throwX = Mathf.Max(_laneLayout.loseLineX + 1.8f, boss.transform.position.x - 1.2f - i * 0.45f);
                Vector3 pos = new Vector3(throwX, _laneLayout.GetLaneY(lane), 0f);
                var imp = SpawnZombie(_impData, lane, pos);
                if (imp != null && imp.TryGetComponent<RigZombieView>(out var view))
                    view.LaunchFrom(boss.transform.position + Vector3.up * 1.4f);
            }
        }

        private void CheckVictory()
        {
            if (AllWavesFinished && _activeZombies.Count == 0 && _isRunning)
            {
                _isRunning = false;
                OnAllZombiesCleared?.Invoke();
            }
        }
    }
}
