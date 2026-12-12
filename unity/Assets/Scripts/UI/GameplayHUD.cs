using System.Collections;
using System.Collections.Generic;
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

        private bool _isMuted;
        private bool _runReported;
        private int _displayedScore;
        private Coroutine _scoreTween;
        private Coroutine _progressTween;
        private Coroutine _feedbackRoutine;

        [Header("PvZ Meter / Banners (built at runtime if empty)")]
        [Tooltip("Head icon that rides the flag meter. Falls back to the first zombie of the level.")]
        public Sprite meterHeadSprite;

        private RectTransform _meterHead;
        private readonly List<RectTransform> _flags = new List<RectTransform>();
        private readonly List<float> _flagAt = new List<float>();
        private Text _centerBanner;
        private Coroutine _bannerRoutine;
        private Coroutine _iconShake;

        private void OnEnable()
        {
            if (gameManager == null) return;
            gameManager.OnScoreChanged += UpdateScore;
            gameManager.OnProgressChanged += UpdateProgress;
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
            if (gameManager == null) return;
            gameManager.OnScoreChanged -= UpdateScore;
            gameManager.OnProgressChanged -= UpdateProgress;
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
            if (gameManager != null && gameManager.enablePlanting) SeedBankUI.Attach(this);
            BuildCenterBanner();
            BuildMeterHead();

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

        private void UpdateProgress(float targetProgress)
        {
            if (flagMeterFill == null) return;
            float clamped = Mathf.Clamp01(targetProgress);
            if (clamped <= 0f) RebuildFlags();
            if (_progressTween != null) StopCoroutine(_progressTween);
            float startFill = flagMeterFill.fillAmount;
            _progressTween = StartCoroutine(Ease.Tween(0.32f, u =>
            {
                flagMeterFill.fillAmount = Mathf.Lerp(startFill, clamped, u);
                UpdateMeterDecor(flagMeterFill.fillAmount);
            }, Ease.OutCubic, unscaled: false));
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

        private void ToggleMute()
        {
            _isMuted = !_isMuted;
            AudioListener.volume = _isMuted ? 0f : 1f;
            if (muteButtonLabel != null) muteButtonLabel.text = _isMuted ? "Tắt loa" : "Loa: Bật";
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

        private Sprite ResolveHeadSprite()
        {
            if (meterHeadSprite != null) return meterHeadSprite;
            var ui = PvZUiAssets.Instance;
            if (ui != null && ui.flagHead != null) return ui.flagHead;
            if (gameManager == null || gameManager.levels.Count == 0) return null;
            var lv = gameManager.levels[Mathf.Clamp(gameManager.CurrentLevelIndex, 0, gameManager.levels.Count - 1)];
            foreach (var w in lv.waves)
                foreach (var e in w.entries)
                    if (e.zombie != null && e.zombie.defaultSprite != null) return e.zombie.defaultSprite;
            return null;
        }

        private void BuildMeterHead()
        {
            if (flagMeterFill == null || _meterHead != null) return;
            var go = new GameObject("PvZ_MeterHead", typeof(RectTransform));
            go.transform.SetParent(flagMeterFill.transform, false);
            _meterHead = (RectTransform)go.transform;
            _meterHead.anchorMin = _meterHead.anchorMax = new Vector2(1f, 0.5f);
            _meterHead.sizeDelta = new Vector2(54f, 54f);
            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = ResolveHeadSprite();
            img.enabled = img.sprite != null;
        }

        private void RebuildFlags()
        {
            foreach (var f in _flags) if (f != null) Destroy(f.gameObject);
            _flags.Clear();
            _flagAt.Clear();
            if (_meterHead != null)
            {
                var img = _meterHead.GetComponent<Image>();
                img.sprite = ResolveHeadSprite();
                img.enabled = img.sprite != null;
            }
            if (flagMeterFill == null || gameManager == null || gameManager.waveSpawner == null) return;

            var ui = PvZUiAssets.Instance;
            var positions = gameManager.waveSpawner.FlagPositions;
            for (int i = 0; i < positions.Count; i++)
            {
                // Meter fills right-to-left (PvZ): flags sit at 1 - progress.
                float x = 1f - positions[i];
                var flag = new GameObject("PvZ_Flag", typeof(RectTransform));
                flag.transform.SetParent(flagMeterFill.transform, false);
                var rt = (RectTransform)flag.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(x, 0.5f);
                rt.sizeDelta = new Vector2(44f, 44f);
                rt.anchoredPosition = new Vector2(0f, 8f);

                if (ui != null && ui.flagPole != null && ui.flagCloth != null)
                {
                    var pole = new GameObject("Pole", typeof(RectTransform)).GetComponent<RectTransform>();
                    pole.SetParent(rt, false);
                    pole.anchorMin = Vector2.zero; pole.anchorMax = Vector2.one;
                    pole.offsetMin = pole.offsetMax = Vector2.zero;
                    var pi = pole.gameObject.AddComponent<Image>();
                    pi.sprite = ui.flagPole; pi.preserveAspect = true; pi.raycastTarget = false;

                    var cloth = new GameObject("Cloth", typeof(RectTransform)).GetComponent<RectTransform>();
                    cloth.SetParent(rt, false);
                    cloth.anchorMin = Vector2.zero; cloth.anchorMax = Vector2.one;
                    cloth.offsetMin = cloth.offsetMax = Vector2.zero;
                    var ci = cloth.gameObject.AddComponent<Image>();
                    ci.sprite = ui.flagCloth; ci.preserveAspect = true; ci.raycastTarget = false;
                }
                else
                {
                    var pole = new GameObject("Pole", typeof(RectTransform)).GetComponent<RectTransform>();
                    pole.SetParent(rt, false);
                    pole.anchorMin = new Vector2(0f, 0f); pole.anchorMax = new Vector2(0f, 1f);
                    pole.pivot = new Vector2(0f, 0.5f);
                    pole.sizeDelta = new Vector2(3f, 0f);
                    var pi = pole.gameObject.AddComponent<Image>(); pi.color = new Color(0.35f, 0.22f, 0.1f); pi.raycastTarget = false;

                    var cloth = new GameObject("Cloth", typeof(RectTransform)).GetComponent<RectTransform>();
                    cloth.SetParent(rt, false);
                    cloth.anchorMin = new Vector2(0f, 0.55f); cloth.anchorMax = new Vector2(1f, 1f);
                    cloth.offsetMin = new Vector2(3f, 0f); cloth.offsetMax = Vector2.zero;
                    var ci = cloth.gameObject.AddComponent<Image>(); ci.color = new Color(0.85f, 0.12f, 0.1f); ci.raycastTarget = false;
                }

                _flags.Add(rt);
                _flagAt.Add(positions[i]);
            }
            if (_meterHead != null) _meterHead.SetAsLastSibling();
            UpdateMeterDecor(0f);
        }

        private void UpdateMeterDecor(float fill)
        {
            if (_meterHead != null)
            {
                _meterHead.anchorMin = _meterHead.anchorMax = new Vector2(1f - fill, 0.5f);
                _meterHead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 6f) * 6f);
            }
            for (int i = 0; i < _flags.Count; i++)
            {
                if (_flags[i] == null) continue;
                bool reached = fill + 0.001f >= _flagAt[i];
                // Raised flag once the zombie head reaches it.
                _flags[i].anchoredPosition = new Vector2(0f, reached ? 16f : 6f);
            }
        }
    }
}
