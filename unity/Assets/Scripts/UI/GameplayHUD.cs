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
        private int _displayedScore;
        private Coroutine _scoreTween;
        private Coroutine _progressTween;
        private Coroutine _feedbackRoutine;

        private void OnEnable()
        {
            if (gameManager == null) return;
            gameManager.OnScoreChanged += UpdateScore;
            gameManager.OnProgressChanged += UpdateProgress;
            gameManager.OnFinalWave += ShowFinalWave;
            gameManager.OnVictory += ShowVictory;
            gameManager.OnGameOver += ShowGameOver;
            gameManager.OnSymbolCastFeedback += ShowCastFeedback;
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
        }

        private void Start()
        {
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

            RefreshHeader();
        }

        public void RefreshHeader()
        {
            if (gameManager != null && gameManager.levels != null && gameManager.CurrentLevelIndex < gameManager.levels.Count)
            {
                var lv = gameManager.levels[gameManager.CurrentLevelIndex];
                if (levelTitleText != null && lv != null) levelTitleText.text = lv.levelTitle;
                if (activePlantIcon != null && lv != null && lv.plant != null) activePlantIcon.sprite = lv.plant.defaultSprite;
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
            if (_progressTween != null) StopCoroutine(_progressTween);
            float startFill = flagMeterFill.fillAmount;
            _progressTween = StartCoroutine(Ease.Tween(0.32f, u =>
            {
                flagMeterFill.fillAmount = Mathf.Lerp(startFill, clamped, u);
            }, Ease.OutCubic, unscaled: false));
        }

        private void ShowCastFeedback(string symbolId, bool matched)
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
            if (victoryScoreText != null) victoryScoreText.text = "Điểm: " + finalScore;

            int levelNum = gameManager.CurrentLevelIndex + 1;
            int stars = finalScore >= 1000 ? 3 : (finalScore >= 500 ? 2 : 1);
            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.SaveScore(levelNum, finalScore, stars);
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
            Time.timeScale = 1f;
            HideAllPopups();
            gameManager.StartLevel(gameManager.CurrentLevelIndex);
            RefreshHeader();
        }

        private void GoToNextLevel()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            Time.timeScale = 1f;
            HideAllPopups();
            int nextIdx = Mathf.Min(gameManager.CurrentLevelIndex + 1, gameManager.levels.Count - 1);
            GameSession.SelectedLevelIndex = nextIdx;
            GameSession.HasExplicitSelection = true;
            gameManager.StartLevel(nextIdx);
            RefreshHeader();
        }

        private void GoToMenu()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }
    }
}
