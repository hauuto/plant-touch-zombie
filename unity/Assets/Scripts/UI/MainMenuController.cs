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
        private int _selectedMap = 1;
        private readonly List<Button> _mapButtons = new List<Button>();

        private void Start()
        {
            Time.timeScale = 1f;
            _selectedMap = Mathf.Clamp(GameSession.SelectedMapIndex, 1, MapProgress.MapCount);
            PvZMenuSkin.Apply(this);
            BuildMapSelectorBar();

            if (homePanel != null) homePanel.SetActive(true);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

            if (playButton != null) playButton.onClick.AddListener(OpenLevelSelect);
            if (backButton != null) backButton.onClick.AddListener(BackToHome);
            if (muteButton != null) muteButton.onClick.AddListener(ToggleMute);

            for (int i = 0; i < levelButtons.Count; i++)
            {
                int capturedStage = i + 1;
                if (levelButtons[i] != null)
                {
                    levelButtons[i].onClick.AddListener(() => LaunchStage(_selectedMap, capturedStage));
                }
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMenuBgm();
            }

            RefreshCloudAndLevels();
        }

        private void BuildMapSelectorBar()
        {
            if (levelSelectPanel == null || _mapButtons.Count > 0) return;

            Font font = cloudStatusText != null
                ? cloudStatusText.font
                : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var barGo = new GameObject("MapSelectorBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(levelSelectPanel.transform, false);
            var barRt = (RectTransform)barGo.transform;
            barRt.anchorMin = new Vector2(0.06f, 1f);
            barRt.anchorMax = new Vector2(0.94f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -172f);
            barRt.sizeDelta = new Vector2(0f, 74f);

            var layout = barGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            for (int m = 1; m <= MapProgress.MapCount; m++)
            {
                int capturedMap = m;
                var btnGo = new GameObject($"MapButton_{m}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(barRt, false);

                var img = btnGo.GetComponent<Image>();
                img.sprite = PvZHudSkin.Wood();
                img.type = Image.Type.Sliced;

                var btn = btnGo.GetComponent<Button>();
                var cb = btn.colors;
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f);
                cb.disabledColor = new Color(0.5f, 0.5f, 0.5f);
                btn.colors = cb;
                btn.gameObject.AddComponent<PressSquish>();

                var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                lblGo.transform.SetParent(btnGo.transform, false);
                var lblRt = (RectTransform)lblGo.transform;
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.offsetMin = new Vector2(8f, 4f);
                lblRt.offsetMax = new Vector2(-8f, -4f);

                var txt = lblGo.GetComponent<Text>();
                txt.font = font;
                txt.text = MapProgress.MapNames[m - 1];
                PvZHudSkin.StyleText(txt, 26, new Color32(255, 246, 214, 255), TextAnchor.MiddleCenter);

                btn.onClick.AddListener(() => SelectMap(capturedMap));
                _mapButtons.Add(btn);
            }
        }

        private void SelectMap(int mapIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _selectedMap = Mathf.Clamp(mapIndex, 1, MapProgress.MapCount);
            RefreshMapButtons();
            RefreshLevelCards();
        }

        private void RefreshMapButtons()
        {
            for (int i = 0; i < _mapButtons.Count; i++)
            {
                int m = i + 1;
                var btn = _mapButtons[i];
                if (btn == null) continue;
                bool unlocked = unlockAllForDemo || MapProgress.IsMapUnlocked(m);
                bool selected = (m == _selectedMap);
                btn.interactable = unlocked;

                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    if (selected) img.sprite = PvZHudSkin.Green();
                    else if (m == 2 || m == 4) img.sprite = PvZHudSkin.Stone();
                    else img.sprite = PvZHudSkin.Wood();
                    img.color = unlocked ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                }
            }
        }

        private void RefreshCloudAndLevels()
        {
            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.FetchProgress(_ =>
                {
                    UpdateCloudStatus();
                    RefreshMapButtons();
                    RefreshLevelCards();
                });
            }
            else
            {
                UpdateCloudStatus();
                RefreshMapButtons();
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
            bool isNightMap = (_selectedMap == 2 || _selectedMap == 4);
            var ui = PvZUiAssets.Instance;

            for (int i = 0; i < levelButtons.Count; i++)
            {
                int stageNum = i + 1;
                bool canPlay = unlockAllForDemo || MapProgress.IsStageUnlocked(_selectedMap, stageNum);
                if (levelButtons[i] != null) levelButtons[i].interactable = canPlay;

                if (i < levelScoreLabels.Count && levelScoreLabels[i] != null)
                {
                    int best = MapProgress.GetBestScore(_selectedMap, stageNum);
                    levelScoreLabels[i].text = canPlay
                        ? (best > 0 ? "Cao nhất: " + best : "Chưa chơi")
                        : "ĐÃ KHOÁ";
                }

                if (levelButtons[i] != null)
                {
                    var img = levelButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        if (isNightMap && ui != null && ui.challengeWindow != null)
                        {
                            img.sprite = ui.challengeWindow;
                        }
                        else
                        {
                            img.sprite = isNightMap ? PvZHudSkin.Stone() : PvZHudSkin.Wood();
                        }
                        img.color = canPlay ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                    }

                    var labelTr = levelButtons[i].transform.Find("Label");
                    if (labelTr != null)
                    {
                        var lbl = labelTr.GetComponent<Text>();
                        if (lbl != null)
                        {
                            lbl.text = stageNum == MapProgress.StagesPerMap
                                ? $"Màn {_selectedMap}-{stageNum}\nBOSS"
                                : $"Màn {_selectedMap}-{stageNum}";
                        }
                    }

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
            RefreshMapButtons();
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

        private void LaunchStage(int mapIndex, int stageIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            GameSession.SelectedMapIndex = Mathf.Clamp(mapIndex, 1, MapProgress.MapCount);
            GameSession.SelectedStageIndex = Mathf.Clamp(stageIndex, 1, MapProgress.StagesPerMap);
            GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(GameSession.SelectedMapIndex, GameSession.SelectedStageIndex) - 1;
            GameSession.HasExplicitSelection = true;
            SceneManager.LoadScene("Gameplay");
        }
    }
}
