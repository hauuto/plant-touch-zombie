using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("BGM")]
        public AudioClip menuBgm;
        public AudioClip gameplayBgm;

        [Header("Common SFX")]
        public AudioClip buttonClickSfx;
        public AudioClip finalWaveSfx;
        public AudioClip victorySfx;
        public AudioClip gameOverSfx;
        public AudioClip screamSfx;
        [Tooltip("Played when a non-final huge wave is announced. Falls back to finalWaveSfx.")]
        public AudioClip hugeWaveSfx;

        [Range(0f, 1f)] public float bgmVolume = 0.18f;
        [Range(0f, 1f)] public float sfxVolume = 0.55f;

        private AudioSource _bgmSource;
        private AudioSource _sfxSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = true;
            _bgmSource.volume = bgmVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.volume = sfxVolume;
        }

        public void PlayMenuBgm() => PlayBgm(menuBgm);
        public void PlayGameplayBgm() => PlayBgm(gameplayBgm);

        private void PlayBgm(AudioClip clip)
        {
            if (clip == null || (_bgmSource.clip == clip && _bgmSource.isPlaying)) return;
            _bgmSource.clip = clip;
            _bgmSource.volume = bgmVolume;
            _bgmSource.Play();
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
        }

        public void PlayButtonClick() => PlaySfx(buttonClickSfx);
        public void PlayFinalWaveSfx() => PlaySfx(finalWaveSfx);
        public void PlayHugeWaveSfx() => PlaySfx(hugeWaveSfx != null ? hugeWaveSfx : finalWaveSfx, 0.8f);

        public void PlayVictorySfx()
        {
            _bgmSource.Stop();
            _bgmSource.clip = null;
            PlaySfx(victorySfx);
        }

        public void PlayGameOverSfx()
        {
            _bgmSource.Stop();
            _bgmSource.clip = null;
            PlaySfx(screamSfx);
            PlaySfx(gameOverSfx);
        }
    }
}
