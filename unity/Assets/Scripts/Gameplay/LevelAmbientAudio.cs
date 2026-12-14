using System.Collections;
using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Lightweight code-driven ambient audio for gameplay levels:
    /// - Random zombie groans every 6..14s (scaling slightly faster with alive zombie count) only while >= 1 zombie is alive.
    /// - Night maps (Maps 2 and 4): low-volume looping rain + random thunder every 15..35s.
    /// Respects global mute (AudioListener.volume) and stops cleanly on victory, game over, or return to menu.
    /// </summary>
    public class LevelAmbientAudio : MonoBehaviour
    {
        public const float GroanMinSeconds = 6f;
        public const float GroanMaxSeconds = 14f;
        public const float ThunderMinSeconds = 15f;
        public const float ThunderMaxSeconds = 35f;

        private AudioSource _rainSource;
        private AudioSource _ambientSfxSource;
        private Coroutine _groanRoutine;
        private Coroutine _thunderRoutine;
        private WaveSpawner _spawner;
        private bool _active;

        private const float BaseRainVolume = 0.14f;
        private const float BaseGroanVolume = 0.18f;
        private const float BaseThunderVolume = 0.28f;

        private void OnEnable()
        {
            GameAudioSettings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            GameAudioSettings.Changed -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            if (_rainSource != null)
            {
                _rainSource.volume = BaseRainVolume * GameAudioSettings.SfxVolume;
            }
        }

        private void EnsureSources()
        {
            if (_rainSource == null)
            {
                _rainSource = gameObject.AddComponent<AudioSource>();
                _rainSource.loop = true;
                _rainSource.playOnAwake = false;
                _rainSource.volume = BaseRainVolume * GameAudioSettings.SfxVolume;
            }
            if (_ambientSfxSource == null)
            {
                _ambientSfxSource = gameObject.AddComponent<AudioSource>();
                _ambientSfxSource.loop = false;
                _ambientSfxSource.playOnAwake = false;
                _ambientSfxSource.volume = 1f;
            }
        }

        public static bool IsNightAmbientMap(LevelData level)
        {
            if (level == null) return false;
            return level.mapIndex == 2 || level.mapIndex == 4 || level.isNight;
        }

        public static float ScaleGroanInterval(float baseSeconds, int aliveCount)
        {
            int clamped = Mathf.Clamp(aliveCount, 0, 12);
            float factor = 1f + clamped * 0.04f;
            return Mathf.Max(2.5f, baseSeconds / factor);
        }

        public void BeginLevel(LevelData level, WaveSpawner spawner)
        {
            StopAmbient();
            EnsureSources();

            var assets = PvZAmbientAudioAssets.Instance;
            if (assets == null) return;

            _spawner = spawner;
            _active = true;

            if (assets.zombieGroans != null && assets.zombieGroans.Length > 0)
            {
                _groanRoutine = StartCoroutine(GroanLoop(assets.zombieGroans));
            }

            if (IsNightAmbientMap(level))
            {
                if (assets.rainLoop != null)
                {
                    _rainSource.clip = assets.rainLoop;
                    _rainSource.volume = BaseRainVolume * GameAudioSettings.SfxVolume;
                    _rainSource.Play();
                }
                if (assets.thunderSfx != null)
                {
                    _thunderRoutine = StartCoroutine(ThunderLoop(assets.thunderSfx));
                }
            }
        }

        public void StopAmbient()
        {
            _active = false;
            if (_groanRoutine != null)
            {
                StopCoroutine(_groanRoutine);
                _groanRoutine = null;
            }
            if (_thunderRoutine != null)
            {
                StopCoroutine(_thunderRoutine);
                _thunderRoutine = null;
            }
            if (_rainSource != null)
            {
                _rainSource.Stop();
                _rainSource.clip = null;
            }
            if (_ambientSfxSource != null)
            {
                _ambientSfxSource.Stop();
            }
        }

        private IEnumerator GroanLoop(AudioClip[] clips)
        {
            while (_active)
            {
                int alive = CountAliveZombies();
                float wait = ScaleGroanInterval(Random.Range(GroanMinSeconds, GroanMaxSeconds), alive);
                yield return new WaitForSeconds(wait);
                if (!_active) yield break;

                if (CountAliveZombies() > 0 && _ambientSfxSource != null)
                {
                    var clip = clips[Random.Range(0, clips.Length)];
                    if (clip != null)
                    {
                        _ambientSfxSource.PlayOneShot(clip, BaseGroanVolume * GameAudioSettings.SfxVolume);
                    }
                }
            }
        }

        private IEnumerator ThunderLoop(AudioClip thunder)
        {
            while (_active)
            {
                float wait = Random.Range(ThunderMinSeconds, ThunderMaxSeconds);
                yield return new WaitForSeconds(wait);
                if (!_active) yield break;
                if (thunder != null && _ambientSfxSource != null)
                {
                    _ambientSfxSource.PlayOneShot(thunder, BaseThunderVolume * GameAudioSettings.SfxVolume);
                }
            }
        }

        private int CountAliveZombies()
        {
            if (_spawner == null || _spawner.ActiveZombies == null) return 0;
            int count = 0;
            var list = _spawner.ActiveZombies;
            for (int i = 0; i < list.Count; i++)
            {
                var z = list[i];
                if (z != null && z.IsAlive && !z.IsPendingDeath) count++;
            }
            return count;
        }

        private void OnDestroy()
        {
            StopAmbient();
        }
    }
}
