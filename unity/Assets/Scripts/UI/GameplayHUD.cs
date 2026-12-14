using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.UI
{
    public class GameplayHUD : MonoBehaviour
    {
        [Header("Core References")]
        public GameManager gameManager;

        [Header("HUD Elements")]
        public Image activePlantIcon;
        public Text levelTitleText;
        [HideInInspector] public Text plantNameText; // created by PvZHudSkin
        public Text scoreText;
        public Text castFeedbackText;
        public Image flagMeterFill;
        public Button pauseButton;
        public Button muteButton;
        public Text muteButtonLabel;
        public GameObject finalWaveBanner;

        [Header("Popups")]
        public GameObject pausePanel;
        public Button resumeButton;
        public Button pauseRetryButton;
        public Button pauseMenuButton;

        public GameObject victoryPanel;
        public Text victoryScoreText;
        public Button nextLevelButton;
        public Button victoryMenuButton;

        public GameObject gameOverPanel;
        public Button retryButton;
        public Button gameOverMenuButton;

        private AudioSettingsPopup _settingsPopup;
        private Button _settingsButton;
        private bool _runReported;
        private int _displayedScore;
        private Coroutine _scoreTween;
        private Coroutine _feedbackRoutine;

        public Sprite meterHeadSprite;
        private FlagMeterView _meter;

        private void UpdateProgress(float progress)
        {
            _meter?.Render(gameManager.CurrentLevel, progress);
        }

        private Text _centerBanner;
        private Coroutine _bannerRoutine;
        private Coroutine _iconShake;

        private void OnEnable()
        {
            GameAudioSettings.Changed -= RefreshMuteLabel;
            GameAudioSettings.Changed += RefreshMuteLabel;
            RefreshMuteLabel();
            if (gameManager == null) return;
            gameManager.OnProgressChanged += UpdateProgress;
            UpdateProgress(gameManager.WaveProgress);
            gameManager.OnScoreChanged += UpdateScore;
            gameManager.OnFinalWave += ShowFinalWave;
            gameManager.OnVictory += ShowVictory;
            gameManager.OnGameOver += ShowGameOver;
            gameManager.OnSymbolCastFeedback += ShowCastFeedback;
            gameManager.OnRedundantLethalCastFeedback += ShowAlreadyHandledFeedback;
            gameManager.OnHugeWave += ShowHugeWave;
            gameManager.OnCountdownStep += ShowCountdown;
        }

        private void OnDisable()
        {
            GameAudioSettings.Changed -= RefreshMuteLabel;
            if (gameManager == null) return;
            gameManager.OnProgressChanged -= UpdateProgress;
            gameManager.OnScoreChanged -= UpdateScore;
            gameManager.OnFinalWave -= ShowFinalWave;
            gameManager.OnVictory -= ShowVictory;
            gameManager.OnGameOver -= ShowGameOver;
            gameManager.OnSymbolCastFeedback -= ShowCastFeedback;
            gameManager.OnRedundantLethalCastFeedback -= ShowAlreadyHandledFeedback;
            gameManager.OnHugeWave -= ShowHugeWave;
            gameManager.OnCountdownStep -= ShowCountdown;
        }

        private void Start()
        {
            _runReported = false;
            Time.timeScale = 1f;
            HideAllPopups();
            if (finalWaveBanner != null) finalWaveBanner.SetActive(false);

            if (pauseButton != null) pauseButton.onClick.AddListener(TogglePause);
            if (muteButton != null) muteButton.onClick.AddListener(ToggleMute);
            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (pauseRetryButton != null) pauseRetryButton.onClick.AddListener(RetryLevel);
            if (pauseMenuButton != null) pauseMenuButton.onClick.AddListener(GoToMenu);
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(GoToNextLevel);
            if (victoryMenuButton != null) victoryMenuButton.onClick.AddListener(GoToMenu);
            if (retryButton != null) retryButton.onClick.AddListener(RetryLevel);
            if (gameOverMenuButton != null) gameOverMenuButton.onClick.AddListener(GoToMenu);

            // PvZ has no on-screen score or text feedback: hide them.
            if (scoreText != null) scoreText.gameObject.SetActive(false);
            if (castFeedbackText != null) castFeedbackText.gameObject.SetActive(false);
            PvZHudSkin.Apply(this);
            BuildGameplaySettingsUi();
            GameAudioSettings.EnsureLoaded();
            RefreshMuteLabel();
            if (gameOverPanel)
            {
                var placeholder = gameOverPanel.transform.Find("ZombiesWon");
                if (placeholder) placeholder.gameObject.SetActive(false);
                var label = new GameObject("DefeatTitle", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(gameOverPanel.transform, false);
                var title = label.GetComponent<Text>();
                title.rectTransform.sizeDelta = new Vector2(1100, 280);
                title.rectTransform.anchoredPosition = Vector2.up * 36;
                title.font = HudFont;
                title.text = "BẠN ĐÃ THUA!\nZombie đã vào nhà";
                title.fontSize = 76;
                title.alignment = TextAnchor.MiddleCenter;
                title.color = new Color32(255, 226, 112, 255);
                title.raycastTarget = false;
                var edge = label.AddComponent<Outline>();
                edge.effectColor = new Color32(43, 19, 8, 255);
                edge.effectDistance = new Vector2(3, -3);
            }
            if (gameManager != null && gameManager.enablePlanting) SeedBankUI.Attach(this);
            BuildCenterBanner();
            if (flagMeterFill)
            {
                _meter = new FlagMeterView(flagMeterFill, meterHeadSprite);
                if (gameManager) UpdateProgress(gameManager.WaveProgress);
            }

            RefreshHeader();
        }

        public void RefreshHeader()
        {
            if (gameManager != null && gameManager.levels != null && gameManager.CurrentLevelIndex < gameManager.levels.Count)
            {
                var lv = gameManager.levels[gameManager.CurrentLevelIndex];
                var primaryPlant = lv != null ? lv.PrimaryPlant : null;
                if (levelTitleText != null && lv != null)
                {
                    int m = lv.mapIndex > 0 ? lv.mapIndex : 1;
                    int s = lv.stageIndex > 0 ? lv.stageIndex : lv.levelNumber;
                    levelTitleText.text = $"MÀN {m}-{s}";
                }
                if (activePlantIcon != null && primaryPlant != null) activePlantIcon.sprite = primaryPlant.defaultSprite;
                if (plantNameText != null && primaryPlant != null) plantNameText.text = primaryPlant.displayNameVi.ToUpperInvariant();
            }
        }

        private void HideAllPopups()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        private void UpdateScore(int targetScore)
        {
            if (targetScore == 0)
            {
                _runReported = false;
            }
            if (scoreText == null) return;
            if (targetScore == 0)
            {
                _displayedScore = 0;
                scoreText.text = "Điểm: 0";
                RefreshHeader();
                return;
            }
            if (_scoreTween != null) StopCoroutine(_scoreTween);
            int startVal = _displayedScore;
            _scoreTween = StartCoroutine(Ease.Tween(0.28f, u =>
            {
                _displayedScore = Mathf.RoundToInt(Mathf.Lerp(startVal, targetScore, u));
                scoreText.text = "Điểm: " + _displayedScore;
                float pop = Mathf.LerpUnclamped(1.22f, 1f, Ease.OutBack(u));
                scoreText.transform.localScale = Vector3.one * pop;
            }, Ease.OutCubic, unscaled: true));
            RefreshHeader();
        }

        private void ShowCastFeedback(string symbolId, bool matched)
        {
            // Wrong stroke: shake + red flash on the seed packet (the plant itself also wobbles/greys out).
            if (!matched && activePlantIcon != null)
            {
                if (_iconShake != null) StopCoroutine(_iconShake);
                _iconShake = StartCoroutine(ShakeIcon());
            }
            if (!matched && JuiceManager.Instance != null) JuiceManager.Instance.Shake(0.05f);
            return;
        }

        private void ShowAlreadyHandledFeedback(string symbolId)
        {
            if (castFeedbackText == null) return;
            if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);
            castFeedbackText.text = "Đã xử lý";
            castFeedbackText.color = new Color(0.86f, 0.94f, 1.0f, 1f);
            _feedbackRoutine = StartCoroutine(AlreadyHandledFeedbackRoutine());
        }

        private IEnumerator AlreadyHandledFeedbackRoutine()
        {
            castFeedbackText.gameObject.SetActive(true);
            yield return Ease.Tween(0.14f, u =>
            {
                castFeedbackText.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, u);
            }, Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(0.55f);
            castFeedbackText.gameObject.SetActive(false);
        }

        private IEnumerator ShakeIcon()
        {
            var rt = activePlantIcon.rectTransform;
            Vector2 basePos = rt.anchoredPosition;
            yield return Ease.Tween(0.35f, u =>
            {
                rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(u * 40f) * 9f * (1f - u), 0f);
                activePlantIcon.color = Color.Lerp(new Color(1f, 0.4f, 0.4f), Color.white, u);
            }, t => t, unscaled: true);
            rt.anchoredPosition = basePos;
            activePlantIcon.color = Color.white;
            _iconShake = null;
        }

        private void LegacyCastFeedbackText(string symbolId, bool matched)
        {
            if (castFeedbackText == null) return;
            if (_feedbackRoutine != null) StopCoroutine(_feedbackRoutine);

            string viName = symbolId;
            if (gameManager != null && gameManager.symbolDatabase != null)
            {
                var entry = gameManager.symbolDatabase.GetById(symbolId);
                if (entry != null && !string.IsNullOrEmpty(entry.labelVi)) viName = entry.labelVi;
            }

            if (matched)
            {
                string combo = gameManager != null && gameManager.ComboCount >= 2 ? $" · COMBO x{gameManager.ComboCount}!" : "";
                castFeedbackText.text = $"✓ {viName}{combo}";
                castFeedbackText.color = new Color(0.45f, 1f, 0.45f, 1f);
            }
            else
            {
                castFeedbackText.text = $"✗ {viName} (không có zombie khớp)";
                castFeedbackText.color = new Color(1f, 0.45f, 0.40f, 1f);
            }

            _feedbackRoutine = StartCoroutine(CastFeedbackRoutine());
        }

        private IEnumerator CastFeedbackRoutine()
        {
            castFeedbackText.gameObject.SetActive(true);
            yield return Ease.Tween(0.18f, u =>
            {
                castFeedbackText.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, u);
            }, Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(0.9f);
            castFeedbackText.gameObject.SetActive(false);
        }

        private void ShowFinalWave()
        {
            if (finalWaveBanner != null) StartCoroutine(FinalWaveRoutine());
        }

        private IEnumerator FinalWaveRoutine()
        {
            finalWaveBanner.SetActive(true);
            yield return Ease.Tween(0.35f, u =>
            {
                finalWaveBanner.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, u);
            }, Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Ease.Tween(0.2f, u =>
            {
                finalWaveBanner.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0f, u);
            }, Ease.OutCubic, unscaled: true);
            finalWaveBanner.SetActive(false);
        }

        private void ShowVictory(int finalScore)
        {
            HideAllPopups();
            int mapIdx = gameManager.CurrentMapIndex;
            int stageIdx = gameManager.CurrentStageIndex;
            int stars = gameManager.ComputeStars();
            MapProgress.RecordVictory(mapIdx, stageIdx, finalScore, stars);
            if (victoryScoreText != null)
            {
                string rating = stars == 3 ? "HOÀN HẢO!" : (stars == 2 ? "RẤT TỐT!" : "QUA MÀN");
                victoryScoreText.text = $"{rating}\nVẽ sai: {gameManager.Mistakes} lần";
            }
            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.SaveScore(mapIdx, stageIdx, finalScore, stars);
                if (!_runReported)
                {
                    _runReported = true;
                    ApiClient.Instance.ReportRun(gameManager.BuildRunReport(true, finalScore, stars));
                }
            }

            if (nextLevelButton != null)
            {
                nextLevelButton.gameObject.SetActive(gameManager.CurrentLevelIndex + 1 < gameManager.levels.Count);
            }

            if (victoryPanel != null) victoryPanel.SetActive(true);
        }

        private void LateUpdate()
        {
            if (!gameManager || !gameManager.EnteringHouse) return;
            if (_centerBanner) _centerBanner.gameObject.SetActive(false);
            if (finalWaveBanner) finalWaveBanner.SetActive(false);
        }

        private void ShowGameOver()
        {
            HideAllPopups();
            if (!_runReported && gameManager != null && ApiClient.Instance != null)
            {
                _runReported = true;
                ApiClient.Instance.ReportRun(gameManager.BuildRunReport(false, gameManager.Score, 0));
            }
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }

        private void TogglePause()
        {
            if (gameManager && !gameManager.IsPlaying) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (pausePanel == null) return;
            bool show = !pausePanel.activeSelf;
            pausePanel.SetActive(show);
            Time.timeScale = show ? 0f : 1f;
        }

        private void ResumeGame()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (pausePanel != null) pausePanel.SetActive(false);
            Time.timeScale = 1f;
        }

        private void BuildGameplaySettingsUi()
        {
            var rootCanvas = GetComponentInParent<Canvas>();
            Transform canvasRoot = rootCanvas != null ? rootCanvas.rootCanvas.transform : transform;
            if (_settingsPopup == null)
            {
                _settingsPopup = AudioSettingsPopup.Create(canvasRoot, HudFont, pauseOnOpen: true);
            }

            if (muteButton == null || _settingsButton != null) return;
            var muteRt = muteButton.GetComponent<RectTransform>();
            if (muteRt == null) return;

            float w = Mathf.Max(130f, muteRt.sizeDelta.x > 10f ? muteRt.sizeDelta.x : 150f);
            float h = Mathf.Max(56f, muteRt.sizeDelta.y > 10f ? muteRt.sizeDelta.y : 60f);

            var go = new GameObject("SettingsButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(muteRt.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = muteRt.anchorMin;
            rt.anchorMax = muteRt.anchorMax;
            rt.pivot = muteRt.pivot;
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(muteRt.anchoredPosition.x - w - 12f, muteRt.anchoredPosition.y);

            var img = go.GetComponent<Image>();
            img.sprite = PvZHudSkin.Wood();
            img.type = Image.Type.Sliced;

            _settingsButton = go.GetComponent<Button>();
            _settingsButton.targetGraphic = img;
            _settingsButton.onClick.AddListener(OpenSettings);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(rt, false);
            var lblRt = (RectTransform)lblGo.transform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(6f, 2f);
            lblRt.offsetMax = new Vector2(-6f, -2f);
            var txt = lblGo.GetComponent<Text>();
            txt.font = HudFont;
            txt.fontSize = muteButtonLabel != null ? muteButtonLabel.fontSize : 24;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color32(255, 249, 218, 255);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = "Cài đặt";
            txt.raycastTarget = false;
        }

        public void OpenSettings()
        {
            if (gameManager != null && gameManager.EnteringHouse) return;
            _settingsPopup?.Open();
        }

        private void RefreshMuteLabel()
        {
            if (muteButtonLabel != null)
                muteButtonLabel.text = GameAudioSettings.Muted ? "Tắt loa" : "Loa: Bật";
        }

        private void ToggleMute()
        {
            GameAudioSettings.ToggleMute();
        }

        private void RetryLevel()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _runReported = false;
            Time.timeScale = 1f;
            HideAllPopups();
            gameManager.StartLevel(gameManager.CurrentLevelIndex);
            RefreshHeader();
        }

        private void GoToNextLevel()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _runReported = false;
            Time.timeScale = 1f;
            HideAllPopups();
            int nextIdx = Mathf.Min(gameManager.CurrentLevelIndex + 1, gameManager.levels.Count - 1);
            if (nextIdx >= 0 && nextIdx < gameManager.levels.Count && gameManager.levels[nextIdx] != null)
            {
                var nextLv = gameManager.levels[nextIdx];
                GameSession.SelectedMapIndex = nextLv.mapIndex > 0 ? nextLv.mapIndex : 1;
                GameSession.SelectedStageIndex = nextLv.stageIndex > 0 ? nextLv.stageIndex : (nextIdx + 1);
            }
            else
            {
                GameSession.SelectedMapIndex = nextIdx / MapProgress.StagesPerMap + 1;
                GameSession.SelectedStageIndex = nextIdx % MapProgress.StagesPerMap + 1;
            }
            GameSession.SelectedLevelIndex = nextIdx;
            GameSession.HasExplicitSelection = true;
            gameManager.StartLevel(nextIdx);
            RefreshHeader();
        }

        private void GoToMenu()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (gameManager != null) gameManager.StopAmbientAudio();
            Time.timeScale = 1f;
            SceneLoader.LoadScene("MainMenu");
        }

        // ---------- PvZ-style runtime HUD pieces ----------

        private Font HudFont => levelTitleText != null ? levelTitleText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private void BuildCenterBanner()
        {
            if (_centerBanner != null) return;
            var canvas = GetComponentInParent<Canvas>();
            Transform root = canvas != null ? canvas.transform : transform;
            var go = new GameObject("PvZ_CenterBanner", typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.05f, 0.38f);
            rt.anchorMax = new Vector2(0.95f, 0.62f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _centerBanner = go.AddComponent<Text>();
            _centerBanner.font = HudFont;
            _centerBanner.fontStyle = FontStyle.Bold;
            _centerBanner.alignment = TextAnchor.MiddleCenter;
            _centerBanner.resizeTextForBestFit = true;
            _centerBanner.resizeTextMinSize = 20;
            _centerBanner.resizeTextMaxSize = 120;
            _centerBanner.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0.05f, 0.02f, 1f);
            outline.effectDistance = new Vector2(4f, -4f);
            go.AddComponent<Shadow>().effectDistance = new Vector2(0f, -6f);
            go.SetActive(false);
        }

        private void ShowCountdown(int step)
        {
            string[] words = { "SẴN SÀNG...", "CHUẨN BỊ...", "TRỒNG!" };
            Color c = step == 2 ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.93f, 0.35f);
            ShowBanner(words[Mathf.Clamp(step, 0, 2)], c, step == 2 ? 0.55f : 0.6f, step == 2 ? 1.35f : 1f);
        }

        private void ShowHugeWave(bool isFinal)
        {
            if (isFinal) return; // final wave uses the dedicated FinalWaveBanner
            ShowBanner("MỘT ĐỢT ZOMBIE LỚN\nĐANG TỚI!", new Color(0.95f, 0.15f, 0.1f), 2.2f, 1f);
        }

        private void ShowBanner(string text, Color color, float hold, float punch)
        {
            if (_centerBanner == null) return;
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(BannerRoutine(text, color, hold, punch));
        }

        private IEnumerator BannerRoutine(string text, Color color, float hold, float punch)
        {
            _centerBanner.text = text;
            _centerBanner.color = color;
            _centerBanner.gameObject.SetActive(true);
            var t = _centerBanner.transform;
            yield return Ease.Tween(0.22f, u => t.localScale = Vector3.one * Mathf.LerpUnclamped(1.8f * punch, 1f, u), Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(hold);
            yield return Ease.Tween(0.15f, u => _centerBanner.color = new Color(color.r, color.g, color.b, 1f - u), Ease.OutCubic, unscaled: true);
            _centerBanner.gameObject.SetActive(false);
            _bannerRoutine = null;
        }
    }
}
