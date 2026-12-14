using System;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Single source of truth for audio settings (music volume, SFX volume, global mute),
    /// persisted in PlayerPrefs and shared across MainMenu, GameplayHUD, AudioManager, and LevelAmbientAudio.
    /// </summary>
    public static class GameAudioSettings
    {
        public const string KeyMusicVolume = "ptz_audio_music";
        public const string KeySfxVolume = "ptz_audio_sfx";
        public const string KeyMuted = "ptz_audio_muted";

        private static bool _loaded;
        private static float _musicVolume = 1f;
        private static float _sfxVolume = 1f;
        private static bool _muted;

        public static event Action Changed;

        public static float MusicVolume
        {
            get { EnsureLoaded(); return _musicVolume; }
        }

        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfxVolume; }
        }

        public static bool Muted
        {
            get { EnsureLoaded(); return _muted; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeOnLoad()
        {
            EnsureLoaded();
            ApplyListenerVolume();
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, 1f));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, 1f));
            _muted = PlayerPrefs.GetInt(KeyMuted, 0) != 0;
            _loaded = true;
            ApplyListenerVolume();
        }

        public static void SetMusicVolume(float value, bool save = true)
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            bool diff = !Mathf.Approximately(_musicVolume, clamped);
            _musicVolume = clamped;
            if (save) Save();
            if (diff) Changed?.Invoke();
        }

        public static void SetSfxVolume(float value, bool save = true)
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            bool diff = !Mathf.Approximately(_sfxVolume, clamped);
            _sfxVolume = clamped;
            if (save) Save();
            if (diff) Changed?.Invoke();
        }

        public static void SetMuted(bool muted, bool save = true)
        {
            EnsureLoaded();
            bool diff = _muted != muted;
            _muted = muted;
            ApplyListenerVolume();
            if (save) Save();
            if (diff) Changed?.Invoke();
        }

        public static void ToggleMute()
        {
            SetMuted(!Muted, save: true);
        }

        public static void Save()
        {
            EnsureLoaded();
            PlayerPrefs.SetFloat(KeyMusicVolume, _musicVolume);
            PlayerPrefs.SetFloat(KeySfxVolume, _sfxVolume);
            PlayerPrefs.SetInt(KeyMuted, _muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ApplyListenerVolume()
        {
            AudioListener.volume = _muted ? 0f : 1f;
        }

        /// <summary>Clears in-memory cache and re-reads from PlayerPrefs (used by self-tests).</summary>
        public static void ReloadFromPrefsForTest()
        {
            _loaded = false;
            EnsureLoaded();
            Changed?.Invoke();
        }
    }
}
