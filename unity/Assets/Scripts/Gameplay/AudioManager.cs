using System.Collections;
using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public class AudioManager : MonoBehaviour
    {
        public const float DefaultCrossfadeSeconds = 0.8f;

        public static AudioManager Instance { get; private set; }

        [Header("Background Music")]
        public AudioClip menuBgm;
        public AudioClip gameplayBgm;
        [Tooltip("Optional boss BGM clip (e.g. converted from mainmusic.mo3). Null falls back to gameplayBgm.")]
        public AudioClip bossBgm;
        [Range(0f, 1f)] public float bgmVolume = 0.35f;

        [Header("Common SFX")]
        public AudioClip buttonClickSfx;
        public AudioClip finalWaveSfx;
        public AudioClip hugeWaveSfx;
        public AudioClip victorySfx;
        public AudioClip gameOverSfx;
        public AudioClip screamSfx;
        public AudioClip misfireSfx;     // nét vẽ không khớp zombie nào
        public AudioClip laneCommandSfx; // lệnh chuyển làn nấm được nhận
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        private AudioSource _bgmSource;
        private AudioSource _sfxSource;
        private Coroutine _bgmFadeRoutine;
        private float _fadeMultiplier = 1f;

        public float EffectiveBgmVolume => bgmVolume * GameAudioSettings.MusicVolume * _fadeMultiplier;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            GameAudioSettings.EnsureLoaded();
            GameAudioSettings.Changed += ApplyAudioSettings;

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.volume = EffectiveBgmVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.volume = 1f;
        }

        private void OnDestroy()
        {
            GameAudioSettings.Changed -= ApplyAudioSettings;
            if (Instance == this) Instance = null;
        }

        private void ApplyAudioSettings()
        {
            GameAudioSettings.ApplyListenerVolume();
            if (_bgmSource != null)
            {
                _bgmSource.volume = EffectiveBgmVolume;
            }
        }

        /// <summary>
        /// Pure BGM selection rule by LevelData:
        /// 1) Explicit level.bgm override if assigned.
        /// 2) Boss stages (stageIndex == 6) use bossBgm if available.
        /// 3) Map fallback uses gameplayBgm (falling back to alternateBgm if gameplayBgm is null).
        /// </summary>
        public static AudioClip ResolveBgmForLevel(
            LevelData level,
            AudioClip defaultGameplayBgm,
            AudioClip alternateBgm = null,
            AudioClip optionalBossBgm = null)
        {
            if (level != null && level.bgm != null)
            {
                return level.bgm;
            }

            if (level != null && level.stageIndex == 6 && optionalBossBgm != null)
            {
                return optionalBossBgm;
            }

            // Fallback table by mapIndex using the 2 existing BGM clips (no fabricated tracks).
            if (defaultGameplayBgm != null)
            {
                return defaultGameplayBgm;
            }

            return alternateBgm;
        }

        public void PlayMenuBgm() => PlayBgm(menuBgm);
        public void PlayGameplayBgm() => PlayBgm(gameplayBgm);
        public void PlayBgmForLevel(LevelData level) => PlayBgm(ResolveBgmForLevel(level, gameplayBgm, menuBgm, bossBgm));

        public void PlayBgm(AudioClip clip, float crossfadeSeconds = DefaultCrossfadeSeconds)
        {
            if (clip == null || _bgmSource == null) return;
            if (_bgmSource.clip == clip && _bgmSource.isPlaying) return;

            if (_bgmFadeRoutine != null)
            {
                StopCoroutine(_bgmFadeRoutine);
                _bgmFadeRoutine = null;
            }

            if (_bgmSource.isPlaying && crossfadeSeconds > 0.01f)
            {
                _bgmFadeRoutine = StartCoroutine(CrossfadeBgmRoutine(clip, crossfadeSeconds));
            }
            else
            {
                _fadeMultiplier = 1f;
                _bgmSource.clip = clip;
                _bgmSource.volume = EffectiveBgmVolume;
                _bgmSource.Play();
            }
        }

        private IEnumerator CrossfadeBgmRoutine(AudioClip nextClip, float duration)
        {
            float half = Mathf.Max(0.05f, duration * 0.5f);
            float startMult = _fadeMultiplier;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _fadeMultiplier = Mathf.Lerp(startMult, 0f, Mathf.Clamp01(t / half));
                _bgmSource.volume = EffectiveBgmVolume;
                yield return null;
            }

            _bgmSource.Stop();
            _bgmSource.clip = nextClip;
            _fadeMultiplier = 0f;
            _bgmSource.volume = 0f;
            _bgmSource.Play();

            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _fadeMultiplier = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t / half));
                _bgmSource.volume = EffectiveBgmVolume;
                yield return null;
            }
            _fadeMultiplier = 1f;
            _bgmSource.volume = EffectiveBgmVolume;
            _bgmFadeRoutine = null;
        }

        private void StopBgmImmediate()
        {
            if (_bgmFadeRoutine != null)
            {
                StopCoroutine(_bgmFadeRoutine);
                _bgmFadeRoutine = null;
            }
            if (_bgmSource != null)
            {
                _bgmSource.Stop();
                _bgmSource.clip = null;
            }
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.PlayOneShot(clip, sfxVolume * GameAudioSettings.SfxVolume * volumeScale);
        }

        public void PlayButtonClick() => PlaySfx(buttonClickSfx);
        public void PlayMisfireSfx() => PlaySfx(misfireSfx);
        public void PlayLaneCommandSfx() => PlaySfx(laneCommandSfx);
        public void PlayFinalWaveSfx() => PlaySfx(finalWaveSfx);
        public void PlayHugeWaveSfx() => PlaySfx(hugeWaveSfx != null ? hugeWaveSfx : finalWaveSfx, 0.8f);

        public void PlayVictorySfx()
        {
            StopBgmImmediate();
            PlaySfx(victorySfx);
        }

        public void PlayGameOverSfx()
        {
            StopBgmImmediate();
            PlaySfx(screamSfx);
            PlaySfx(gameOverSfx);
        }
    }
}
