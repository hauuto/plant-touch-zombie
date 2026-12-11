using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.Network;

namespace PlantTouchZombie.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Panels")]
        public GameObject homePanel;
        public GameObject levelSelectPanel;

        [Header("Home Buttons")]
        public Button playButton;
        public Button muteButton;
        public Text muteLabel;
        public Text cloudStatusText;

        [Header("Level Select")]
        public Button backButton;
        public List<Button> levelButtons = new List<Button>();
        public List<Text> levelScoreLabels = new List<Text>();

        [Tooltip("Enable to allow jumping to any level during demo/grading.")]
        public bool unlockAllForDemo = true;

        [Header("Menu Decorations (PvZ-style lawn scene)")]
        public Sprite[] decorZombies;
        public Sprite[] decorPlants;

        private bool _isMuted;

        private void Start()
        {
            Time.timeScale = 1f;
            PvZMenuSkin.Apply(this);
            if (homePanel != null) homePanel.SetActive(true);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

            if (playButton != null) playButton.onClick.AddListener(OpenLevelSelect);
            if (backButton != null) backButton.onClick.AddListener(BackToHome);
            if (muteButton != null) muteButton.onClick.AddListener(ToggleMute);

            for (int i = 0; i < levelButtons.Count; i++)
            {
                int capturedIndex = i;
                if (levelButtons[i] != null)
                {
                    levelButtons[i].onClick.AddListener(() => LaunchLevel(capturedIndex));
                }
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMenuBgm();
            }

            RefreshCloudAndLevels();
        }

        private void RefreshCloudAndLevels()
        {
            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.FetchProgress(_ =>
                {
                    UpdateCloudStatus();
                    RefreshLevelCards();
                });
            }
            else
            {
                UpdateCloudStatus();
                RefreshLevelCards();
            }
        }

        private void UpdateCloudStatus()
        {
            if (cloudStatusText == null) return;
            if (ApiClient.Instance != null && ApiClient.Instance.IsOnline)
            {
                string shortId = !string.IsNullOrEmpty(ApiClient.Instance.PlayerId) && ApiClient.Instance.PlayerId.Length >= 8
                    ? ApiClient.Instance.PlayerId.Substring(0, 8)
                    : "OK";
                cloudStatusText.text = "Cloud Azure: Kết nối (" + shortId + ")";
            }
            else
            {
                cloudStatusText.text = "Cloud: Chế độ Offline (lưu trên máy)";
            }
        }

        private void RefreshLevelCards()
        {
            int unlocked = ApiClient.Instance != null ? ApiClient.Instance.GetLocalUnlockedLevel() : 1;
            for (int i = 0; i < levelButtons.Count; i++)
            {
                int levelNum = i + 1;
                bool canPlay = unlockAllForDemo || levelNum <= unlocked;
                if (levelButtons[i] != null) levelButtons[i].interactable = canPlay;

                if (i < levelScoreLabels.Count && levelScoreLabels[i] != null)
                {
                    int best = ApiClient.Instance != null ? ApiClient.Instance.GetLocalBestScore(levelNum) : 0;
                    levelScoreLabels[i].text = canPlay
                        ? (best > 0 ? "Cao nhất: " + best : "Chưa chơi")
                        : "ĐÃ KHOÁ";
                }
                if (levelButtons[i] != null)
                {
                    var img = levelButtons[i].GetComponent<Image>();
                    if (img != null) img.color = canPlay ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                    var lk = levelButtons[i].transform.Find("LockIcon");
                    if (lk != null) lk.gameObject.SetActive(!canPlay);
                }
            }
        }

        private void OpenLevelSelect()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (homePanel != null) homePanel.SetActive(false);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(true);
            RefreshLevelCards();
        }

        private void BackToHome()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
            if (homePanel != null) homePanel.SetActive(true);
        }

        private void ToggleMute()
        {
            _isMuted = !_isMuted;
            AudioListener.volume = _isMuted ? 0f : 1f;
            if (muteLabel != null) muteLabel.text = _isMuted ? "ÂM THANH: TẮT" : "ÂM THANH: BẬT";
        }

        private void LaunchLevel(int levelIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            GameSession.SelectedLevelIndex = levelIndex;
            GameSession.HasExplicitSelection = true;
            SceneManager.LoadScene("Gameplay");
        }
    }
}
