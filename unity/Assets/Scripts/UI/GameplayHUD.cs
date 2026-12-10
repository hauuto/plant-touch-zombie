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
        public Text levelTitleText;
        public Text scoreText;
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

        private void OnEnable()
        {
            if (gameManager == null) return;
            gameManager.OnScoreChanged += UpdateScore;
            gameManager.OnProgressChanged += UpdateProgress;
            gameManager.OnFinalWave += ShowFinalWave;
            gameManager.OnVictory += ShowVictory;
            gameManager.OnGameOver += ShowGameOver;
        }

        private void OnDisable()
        {
            if (gameManager == null) return;
            gameManager.OnScoreChanged -= UpdateScore;
            gameManager.OnProgressChanged -= UpdateProgress;
            gameManager.OnFinalWave -= ShowFinalWave;
            gameManager.OnVictory -= ShowVictory;
            gameManager.OnGameOver -= ShowGameOver;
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
            }
        }

        private void HideAllPopups()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        private void UpdateScore(int score)
        {
            if (scoreText != null) scoreText.text = "Điểm: " + score;
            RefreshHeader();
        }

        private void UpdateProgress(float progress)
        {
            if (flagMeterFill != null) flagMeterFill.fillAmount = Mathf.Clamp01(progress);
        }

        private void ShowFinalWave()
        {
            if (finalWaveBanner != null) StartCoroutine(FinalWaveRoutine());
        }

        private IEnumerator FinalWaveRoutine()
        {
            finalWaveBanner.SetActive(true);
            yield return new WaitForSeconds(2.2f);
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
