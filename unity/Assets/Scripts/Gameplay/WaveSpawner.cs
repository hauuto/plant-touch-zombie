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
        public IReadOnlyList<ZombieController> ActiveZombies => _activeZombies;

        public event Action<float> OnProgressChanged;
        public event Action OnFinalWaveStarted;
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
            AllWavesFinished = false;
            _isRunning = true;

            foreach (var wave in _levelData.waves)
            {
                foreach (var entry in wave.entries)
                {
                    TotalZombiesPlanned += Mathf.Max(0, entry.count);
                }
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

        public void ClearAllZombies()
        {
            for (int i = _activeZombies.Count - 1; i >= 0; i--)
            {
                if (_activeZombies[i] != null)
                {
                    Destroy(_activeZombies[i].gameObject);
                }
            }
            _activeZombies.Clear();
        }

        private IEnumerator SpawnWavesCoroutine()
        {
            for (int w = 0; w < _levelData.waves.Count; w++)
            {
                var wave = _levelData.waves[w];
                if (wave.delayBeforeWave > 0f)
                {
                    yield return new WaitForSeconds(wave.delayBeforeWave);
                }

                if (wave.isFinalWave)
                {
                    OnFinalWaveStarted?.Invoke();
                }

                foreach (var entry in wave.entries)
                {
                    if (entry.zombie == null) continue;
                    for (int i = 0; i < entry.count; i++)
                    {
                        if (!_isRunning) yield break;
                        int lane = UnityEngine.Random.Range(0, LaneLayout.LaneCount);
                        SpawnZombie(entry.zombie, lane, _laneLayout.GetSpawnPosition(lane));
                        if (entry.interval > 0f)
                        {
                            yield return new WaitForSeconds(entry.interval);
                        }
                    }
                }
            }

            AllWavesFinished = true;
            CheckVictory();
        }

        private ZombieController SpawnZombie(ZombieData data, int laneIndex, Vector3 worldPos)
        {
            var go = new GameObject("Zombie_" + data.zombieType);
            go.transform.position = worldPos;

            var zombie = go.AddComponent<ZombieController>();
            var symbol = _symbolPicker != null ? _symbolPicker(null) : null;
            int sortOrder = _laneLayout.GetSortingOrderForLane(laneIndex, 2);

            zombie.Initialize(
                data,
                laneIndex,
                _laneLayout.BaseWalkSpeed,
                _laneLayout.loseLineX,
                sortOrder,
                symbol
            );

            zombie.OnDied += HandleZombieDied;
            zombie.OnReachedLoseLine += HandleZombieReachedLoseLine;
            zombie.OnThrowImpsTriggered += HandleGargantuarThrowImps;

            _activeZombies.Add(zombie);

            if (data.spawnSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(data.spawnSfx);
            }

            return zombie;
        }

        private void HandleZombieDied(ZombieController zombie)
        {
            _activeZombies.Remove(zombie);
            ZombiesDefeated++;

            if (zombie.Data != null && zombie.Data.deathSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(zombie.Data.deathSfx);
            }

            OnZombieDefeated?.Invoke(zombie);
            float progress = TotalZombiesPlanned > 0 ? Mathf.Clamp01((float)ZombiesDefeated / TotalZombiesPlanned) : 1f;
            OnProgressChanged?.Invoke(progress);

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
                SpawnZombie(_impData, lane, pos);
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
