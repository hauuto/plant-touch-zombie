using System;
using System.Reflection;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.Editor
{
    public static class AudioSettingsSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Audio Settings & Stats Self-Test")]
        public static void Run()
        {
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string msg = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(msg);
                else Debug.LogError(msg);
            }

            // Snapshot existing PlayerPrefs so we leave them completely clean
            bool hadMusic = PlayerPrefs.HasKey(GameAudioSettings.KeyMusicVolume);
            bool hadSfx = PlayerPrefs.HasKey(GameAudioSettings.KeySfxVolume);
            bool hadMuted = PlayerPrefs.HasKey(GameAudioSettings.KeyMuted);
            float prevMusic = PlayerPrefs.GetFloat(GameAudioSettings.KeyMusicVolume, 1f);
            float prevSfx = PlayerPrefs.GetFloat(GameAudioSettings.KeySfxVolume, 1f);
            int prevMuted = PlayerPrefs.GetInt(GameAudioSettings.KeyMuted, 0);

            try
            {
                PlayerPrefs.DeleteKey(GameAudioSettings.KeyMusicVolume);
                PlayerPrefs.DeleteKey(GameAudioSettings.KeySfxVolume);
                PlayerPrefs.DeleteKey(GameAudioSettings.KeyMuted);
                GameAudioSettings.ReloadFromPrefsForTest();

                // C1: PlayerPrefs save / reload round-trip
                GameAudioSettings.SetMusicVolume(0.35f, save: true);
                GameAudioSettings.SetSfxVolume(0.72f, save: true);
                GameAudioSettings.SetMuted(true, save: true);
                GameAudioSettings.ReloadFromPrefsForTest();
                bool c1 = Mathf.Approximately(GameAudioSettings.MusicVolume, 0.35f)
                    && Mathf.Approximately(GameAudioSettings.SfxVolume, 0.72f)
                    && GameAudioSettings.Muted;
                Check("C1_PlayerPrefsRoundTrip", c1,
                    $"music={GameAudioSettings.MusicVolume:F2}, sfx={GameAudioSettings.SfxVolume:F2}, muted={GameAudioSettings.Muted}");

                // C2: Clamping 0..1
                GameAudioSettings.SetMusicVolume(-0.5f, save: false);
                float mLow = GameAudioSettings.MusicVolume;
                GameAudioSettings.SetMusicVolume(2.5f, save: false);
                float mHigh = GameAudioSettings.MusicVolume;
                GameAudioSettings.SetSfxVolume(-1f, save: false);
                float sLow = GameAudioSettings.SfxVolume;
                GameAudioSettings.SetSfxVolume(3f, save: false);
                float sHigh = GameAudioSettings.SfxVolume;
                bool c2 = Mathf.Approximately(mLow, 0f) && Mathf.Approximately(mHigh, 1f)
                    && Mathf.Approximately(sLow, 0f) && Mathf.Approximately(sHigh, 1f);
                Check("C2_VolumeClamping", c2, $"music=[{mLow},{mHigh}], sfx=[{sLow},{sHigh}]");

                // C3: Muted controls AudioListener.volume
                GameAudioSettings.SetMuted(true, save: false);
                float vMuted = AudioListener.volume;
                GameAudioSettings.SetMuted(false, save: false);
                float vUnmuted = AudioListener.volume;
                Check("C3_MutedControlsAudioListener", Mathf.Approximately(vMuted, 0f) && Mathf.Approximately(vUnmuted, 1f),
                    $"mutedVol={vMuted}, unmutedVol={vUnmuted}");

                // C4: MainMenuController & GameplayHUD sync via shared GameAudioSettings
                var menuGo = new GameObject("TestMenuSync");
                var hudGo = new GameObject("TestHudSync");
                try
                {
                    var menu = menuGo.AddComponent<MainMenuController>();
                    var menuLbl = new GameObject("MenuLbl").AddComponent<Text>();
                    menuLbl.transform.SetParent(menuGo.transform);
                    menu.muteLabel = menuLbl;

                    var hud = hudGo.AddComponent<GameplayHUD>();
                    var hudLbl = new GameObject("HudLbl").AddComponent<Text>();
                    hudLbl.transform.SetParent(hudGo.transform);
                    hud.muteButtonLabel = hudLbl;

                    // Subscribe menu handler (Start doesn't run in EditMode)
                    var menuRefresh = typeof(MainMenuController).GetMethod("RefreshMuteLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                    var menuToggle = typeof(MainMenuController).GetMethod("ToggleMute", BindingFlags.Instance | BindingFlags.NonPublic);
                    var hudRefresh = typeof(GameplayHUD).GetMethod("RefreshMuteLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                    var hudToggle = typeof(GameplayHUD).GetMethod("ToggleMute", BindingFlags.Instance | BindingFlags.NonPublic);
                    Action onMenu = () => menuRefresh.Invoke(menu, null);
                    Action onHud = () => hudRefresh.Invoke(hud, null);
                    GameAudioSettings.Changed += onMenu;
                    GameAudioSettings.Changed += onHud;
                    try
                    {
                        GameAudioSettings.SetMuted(false, save: false);
                        onMenu(); onHud();
                        menuToggle.Invoke(menu, null); // mute from menu
                        bool afterMenuMute = GameAudioSettings.Muted && Mathf.Approximately(AudioListener.volume, 0f)
                            && menuLbl.text == "ÂM THANH: TẮT" && hudLbl.text == "Tắt loa";

                        hudToggle.Invoke(hud, null); // unmute from hud
                        bool afterHudUnmute = !GameAudioSettings.Muted && Mathf.Approximately(AudioListener.volume, 1f)
                            && menuLbl.text == "ÂM THANH: BẬT" && hudLbl.text == "Loa: Bật";

                        Check("C4_MainMenuAndGameplayHudSync", afterMenuMute && afterHudUnmute,
                            $"afterMenuMute={afterMenuMute}, afterHudUnmute={afterHudUnmute}");
                    }
                    finally
                    {
                        GameAudioSettings.Changed -= onMenu;
                        GameAudioSettings.Changed -= onHud;
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(menuGo);
                    UnityEngine.Object.DestroyImmediate(hudGo);
                }

                // C5: AudioManager MusicVolume & crossfade multiplier safety
                var amGo = new GameObject("TestAudioManager");
                try
                {
                    var am = amGo.AddComponent<AudioManager>();
                    am.bgmVolume = 0.4f;
                    var bgmSrcField = typeof(AudioManager).GetField("_bgmSource", BindingFlags.Instance | BindingFlags.NonPublic);
                    var fadeField = typeof(AudioManager).GetField("_fadeMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);
                    var applyMethod = typeof(AudioManager).GetMethod("ApplyAudioSettings", BindingFlags.Instance | BindingFlags.NonPublic);
                    var src = amGo.AddComponent<AudioSource>();
                    bgmSrcField.SetValue(am, src);

                    GameAudioSettings.SetMusicVolume(0.5f, save: false);
                    applyMethod.Invoke(am, null);
                    float volNormal = src.volume; // 0.4 * 0.5 * 1.0 = 0.2

                    fadeField.SetValue(am, 0.5f);
                    GameAudioSettings.SetMusicVolume(0.25f, save: false);
                    applyMethod.Invoke(am, null);
                    float volMidFade = src.volume; // 0.4 * 0.25 * 0.5 = 0.05

                    bool c5 = Mathf.Abs(volNormal - 0.2f) < 0.001f && Mathf.Abs(volMidFade - 0.05f) < 0.001f;
                    Check("C5_AudioManagerMusicVolumeAndCrossfadeSafe", c5,
                        $"volNormal={volNormal:F3} (exp 0.200), volMidFade={volMidFade:F3} (exp 0.050)");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(amGo);
                }

                // C6: ParsePlayerStatsJson (full, new player 0 runs, missing fields)
                string fullJson = "{\"player_id\":\"p1\",\"nickname\":\"Hau\",\"total_runs\":10,\"wins\":7,\"total_playtime_s\":320.5,\"strokes_total\":100,\"strokes_correct\":85,\"accuracy\":0.85,\"zombies_killed\":42,\"best\":[{\"map\":1,\"stage\":2,\"level\":2,\"score\":1500,\"stars\":3}],\"symbols\":[{\"symbol_id\":\"circle\",\"correct\":9,\"wrong\":1,\"accuracy\":0.9},{\"symbol_id\":\"star\",\"correct\":2,\"wrong\":3,\"accuracy\":0.4}]}";
                var rFull = ApiClient.ParsePlayerStatsJson(fullJson);
                bool fullOk = rFull != null && rFull.total_runs == 10 && rFull.wins == 7 && rFull.has_accuracy
                    && Mathf.Abs(rFull.accuracy - 0.85f) < 0.001f && rFull.zombies_killed == 42
                    && rFull.best.Count == 1 && rFull.symbols.Count == 2 && Mathf.Abs(rFull.symbols[1].accuracy - 0.4f) < 0.001f;

                string emptyPlayerJson = "{\"player_id\":\"p2\",\"nickname\":null,\"total_runs\":0,\"wins\":0,\"total_playtime_s\":0.0,\"strokes_total\":0,\"strokes_correct\":0,\"accuracy\":null,\"zombies_killed\":0,\"best\":[],\"symbols\":[]}";
                var rNew = ApiClient.ParsePlayerStatsJson(emptyPlayerJson);
                bool newOk = rNew != null && rNew.total_runs == 0 && !rNew.has_accuracy && rNew.best.Count == 0 && rNew.symbols.Count == 0;

                var rMissing = ApiClient.ParsePlayerStatsJson("{\"player_id\":\"p3\"}");
                bool missOk = rMissing != null && rMissing.best != null && rMissing.symbols != null && !rMissing.has_accuracy;
                bool nullOk = ApiClient.ParsePlayerStatsJson("") == null;

                Check("C6_ParsePlayerStatsJsonFullAndEdgeCases", fullOk && newOk && missOk && nullOk,
                    $"full={fullOk}, newPlayer={newOk}, missingFields={missOk}, emptyNull={nullOk}");

                // C7: FetchPlayerStats returns null when PlayerId is empty
                var apiGo = new GameObject("TestApiClient");
                try
                {
                    var api = apiGo.AddComponent<ApiClient>();
                    typeof(ApiClient).GetProperty("PlayerId").SetValue(api, "");
                    bool callbackInvoked = false;
                    PlayerStatsResponse got = new PlayerStatsResponse();
                    api.FetchPlayerStats(r => { callbackInvoked = true; got = r; });
                    Check("C7_FetchPlayerStatsNullWhenNoPlayerId", callbackInvoked && got == null,
                        $"callbackInvoked={callbackInvoked}, resultIsNull={got == null}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(apiGo);
                }

                // C8: PlayerStatsPopup formatting, divide-by-zero safety, and row capping (4 best / 5 symbols)
                bool pctZero = PlayerStatsPopup.FormatPercent(0, 0) == "--";
                bool pctVal = PlayerStatsPopup.FormatPercent(224, 303) == "73.9%";
                string truncName = PlayerStatsPopup.FormatDisplaySymbolName("superlongsymbolname");
                bool nameOk = PlayerStatsPopup.FormatDisplaySymbolName("hexagon") == "Hexagon" && truncName.Length <= 12;

                var bestSrc = new System.Collections.Generic.List<LevelProgressEntry>();
                for (int i = 1; i <= 6; i++)
                    bestSrc.Add(new LevelProgressEntry { map = 1, stage = i, score = i * 500, stars = 2 });
                var top4 = PlayerStatsPopup.SelectTopBest(bestSrc, 4);
                bool bestOk = top4.Count == 4 && top4[0].score == 3000 && top4[3].score == 1500;

                var symSrc = new System.Collections.Generic.List<SymbolStatEntry>();
                for (int i = 0; i < 7; i++)
                    symSrc.Add(new SymbolStatEntry { symbol_id = $"sym{i}", correct = i, wrong = 10 - i });
                symSrc.Add(new SymbolStatEntry { symbol_id = "zero", correct = 0, wrong = 0 });
                var low5 = PlayerStatsPopup.SelectLowestSymbols(symSrc, 5);
                bool symOk = low5.Count == 5 && low5[0].symbol_id == "sym0" && low5[4].symbol_id == "sym4";

                Check("C8_PlayerStatsFormattingAndRowCaps", pctZero && pctVal && nameOk && bestOk && symOk,
                    $"pctZero={pctZero}, pctVal={pctVal}, nameOk={nameOk} ({truncName}), bestOk={bestOk}, symOk={symOk}");

                // C9: Cloud status state transitions (Connecting -> Online / Offline; saved PlayerId never causes false Offline)
                string sConn = MainMenuController.FormatCloudStatus(hasClient: true, healthChecked: false, isOnline: false, playerId: "12345678-abcd");
                string sOn = MainMenuController.FormatCloudStatus(hasClient: true, healthChecked: true, isOnline: true, playerId: "12345678-abcd");
                string sOff = MainMenuController.FormatCloudStatus(hasClient: true, healthChecked: true, isOnline: false, playerId: "12345678-abcd");
                var apiEvtGo = new GameObject("TestApiCloudEvt");
                bool evtFiredOnline = false, evtFiredOffline = false;
                try
                {
                    var apiEvt = apiEvtGo.AddComponent<ApiClient>();
                    apiEvt.OnOnlineStateChanged += online => { if (online) evtFiredOnline = true; else evtFiredOffline = true; };
                    bool initUnchecked = !apiEvt.HealthChecked && !apiEvt.IsOnline;
                    apiEvt.SetOnlineStateForTest(true, true);
                    apiEvt.SetOnlineStateForTest(false, true);
                    bool c9 = initUnchecked && sConn == "Cloud: Đang kết nối..."
                        && sOn == "Cloud Azure: Kết nối (12345678)"
                        && sOff == "Cloud: Chế độ Offline (lưu trên máy)"
                        && evtFiredOnline && evtFiredOffline;
                    Check("C9_CloudStatusStateTransitions", c9,
                        $"initUnchecked={initUnchecked}, conn=\"{sConn}\", on=\"{sOn}\", off=\"{sOff}\", evtOn={evtFiredOnline}, evtOff={evtFiredOffline}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(apiEvtGo);
                }
            }
            finally
            {
                if (hadMusic) PlayerPrefs.SetFloat(GameAudioSettings.KeyMusicVolume, prevMusic);
                else PlayerPrefs.DeleteKey(GameAudioSettings.KeyMusicVolume);
                if (hadSfx) PlayerPrefs.SetFloat(GameAudioSettings.KeySfxVolume, prevSfx);
                else PlayerPrefs.DeleteKey(GameAudioSettings.KeySfxVolume);
                if (hadMuted) PlayerPrefs.SetInt(GameAudioSettings.KeyMuted, prevMuted);
                else PlayerPrefs.DeleteKey(GameAudioSettings.KeyMuted);
                PlayerPrefs.Save();
                GameAudioSettings.ReloadFromPrefsForTest();
            }

            Debug.Log($"[AudioSettingsSelfTest] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
