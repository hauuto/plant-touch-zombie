using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlantTouchZombie.Data;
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

        private AudioSettingsPopup _settingsPopup;
        private PlayerStatsPopup _statsPopup;
        private Button _settingsButton;
        private Button _statsButton;
        private Coroutine _offlineRetryRoutine;
        private bool _progressFetchedWhileOnline;
        private int _selectedMap = 1;
        private readonly List<Button> _mapButtons = new List<Button>();
        private LevelCatalog _catalog;
        private LevelCatalog _selectedMapCatalog;
        private GameObject _plantPickerPanel;
        private Text _pickerTitleText;
        private Text _pickerStatsText;
        private Button _pickerStartButton;
        private RectTransform _pickerGridRoot;
        private GameObject _pickerStatsPanel;
        private int _pickerMap;
        private int _pickerStage;
        private PlantType _focusedPickerPlant;
        private readonly List<PlantType> _pickerSelected = new List<PlantType>();
        private readonly Dictionary<PlantType, Button> _pickerButtons = new Dictionary<PlantType, Button>();
        private readonly Dictionary<PlantType, GameObject> _pickerGlows = new Dictionary<PlantType, GameObject>();
        private readonly Dictionary<PlantType, GameObject> _pickerBadges = new Dictionary<PlantType, GameObject>();

        private void Start()
        {
            Time.timeScale = 1f;
            _selectedMap = Mathf.Clamp(GameSession.SelectedMapIndex, 1, MapProgress.MapCount);
            _catalog = Resources.Load<LevelCatalog>(LevelCatalog.ResourcePath);
            PvZMenuSkin.Apply(this);
            BuildMapSelectorBar();
            BuildPlantPickerPanel();
            BuildSettingsAndStatsUi();

            if (homePanel != null) homePanel.SetActive(true);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

            if (playButton != null) playButton.onClick.AddListener(OpenLevelSelect);
            if (backButton != null) backButton.onClick.AddListener(BackToHome);
            if (muteButton != null) muteButton.onClick.AddListener(ToggleMute);

            GameAudioSettings.EnsureLoaded();
            GameAudioSettings.Changed -= RefreshMuteLabel;
            GameAudioSettings.Changed += RefreshMuteLabel;
            RefreshMuteLabel();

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
                txt.text = _catalog != null && _catalog.maps.Count >= m
                    ? _catalog.maps[m - 1].displayName
                    : MapProgress.MapNames[m - 1];
                PvZHudSkin.StyleText(txt, 26, new Color32(255, 246, 214, 255), TextAnchor.MiddleCenter);

                btn.onClick.AddListener(() => SelectMap(capturedMap));
                _mapButtons.Add(btn);
            }
        }

        private void SelectMap(int mapIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            int selected = Mathf.Clamp(mapIndex, 1, MapProgress.MapCount);
            if (_selectedMapCatalog == null || selected != _selectedMap)
            {
                bool unloadPrevious = _selectedMapCatalog != null;
                _selectedMap = selected;
                _selectedMapCatalog = LevelCatalog.LoadMap(selected);
                if (unloadPrevious) Resources.UnloadUnusedAssets();
            }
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
            RefreshMapButtons();
            RefreshLevelCards();

            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.OnOnlineStateChanged -= HandleOnlineStateChanged;
                ApiClient.Instance.OnOnlineStateChanged += HandleOnlineStateChanged;
                UpdateCloudStatus();
                ApiClient.Instance.CheckHealthIfStale(10f);
                if (ApiClient.Instance.HealthChecked && ApiClient.Instance.IsOnline)
                {
                    FetchOnlineProgressOnce();
                }
                else if (ApiClient.Instance.HealthChecked && !ApiClient.Instance.IsOnline)
                {
                    StartOfflineRetryLoop();
                }
            }
            else
            {
                UpdateCloudStatus();
            }
        }

        private void HandleOnlineStateChanged(bool isOnline)
        {
            UpdateCloudStatus();
            if (isOnline)
            {
                StopOfflineRetryLoop();
                FetchOnlineProgressOnce();
            }
            else
            {
                StartOfflineRetryLoop();
            }
        }

        private void FetchOnlineProgressOnce()
        {
            if (_progressFetchedWhileOnline || ApiClient.Instance == null) return;
            _progressFetchedWhileOnline = true;
            ApiClient.Instance.FetchProgress(_ =>
            {
                RefreshMapButtons();
                RefreshLevelCards();
            });
        }

        private void StartOfflineRetryLoop()
        {
            if (_offlineRetryRoutine != null || !gameObject.activeInHierarchy) return;
            _offlineRetryRoutine = StartCoroutine(OfflineHealthRetryCoroutine());
        }

        private void StopOfflineRetryLoop()
        {
            if (_offlineRetryRoutine != null)
            {
                StopCoroutine(_offlineRetryRoutine);
                _offlineRetryRoutine = null;
            }
        }

        private System.Collections.IEnumerator OfflineHealthRetryCoroutine()
        {
            const int maxRetries = 5;
            for (int i = 0; i < maxRetries; i++)
            {
                yield return new WaitForSecondsRealtime(15f);
                if (ApiClient.Instance == null || ApiClient.Instance.IsOnline) break;
                ApiClient.Instance.CheckHealthIfStale(0f);
            }
            _offlineRetryRoutine = null;
        }

        public static string FormatCloudStatus(bool hasClient, bool healthChecked, bool isOnline, string playerId)
        {
            if (!hasClient) return "Cloud: Chế độ Offline (lưu trên máy)";
            if (!healthChecked) return "Cloud: Đang kết nối...";
            if (isOnline)
            {
                string shortId = !string.IsNullOrEmpty(playerId) && playerId.Length >= 8
                    ? playerId.Substring(0, 8)
                    : "OK";
                return "Cloud Azure: Kết nối (" + shortId + ")";
            }
            return "Cloud: Chế độ Offline (lưu trên máy)";
        }

        private void UpdateCloudStatus()
        {
            if (cloudStatusText == null) return;
            var api = ApiClient.Instance;
            cloudStatusText.text = FormatCloudStatus(api != null, api != null && api.HealthChecked, api != null && api.IsOnline, api != null ? api.PlayerId : null);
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
                        if (ui != null && ui.challengeWindow != null)
                        {
                            img.sprite = ui.challengeWindow;
                            img.type = Image.Type.Sliced;
                            Color baseTint = isNightMap
                                ? new Color(0.82f, 0.88f, 1f, 1f)
                                : Color.white;
                            img.color = canPlay ? baseTint : new Color(0.5f, 0.5f, 0.5f);
                        }
                        else
                        {
                            img.sprite = isNightMap ? PvZHudSkin.Stone() : PvZHudSkin.Wood();
                            img.color = canPlay ? Color.white : new Color(0.5f, 0.5f, 0.5f);
                        }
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
            if (_selectedMapCatalog == null) _selectedMapCatalog = LevelCatalog.LoadMap(_selectedMap);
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

        private void OnDestroy()
        {
            GameAudioSettings.Changed -= RefreshMuteLabel;
            StopOfflineRetryLoop();
            if (ApiClient.Instance != null)
            {
                ApiClient.Instance.OnOnlineStateChanged -= HandleOnlineStateChanged;
            }
        }

        private void BuildSettingsAndStatsUi()
        {
            Font font = cloudStatusText != null
                ? cloudStatusText.font
                : (muteLabel != null ? muteLabel.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

            Transform canvasRoot = homePanel != null ? homePanel.transform.parent : transform;
            if (_settingsPopup == null) _settingsPopup = AudioSettingsPopup.Create(canvasRoot, font, pauseOnOpen: false);
            if (_statsPopup == null) _statsPopup = PlayerStatsPopup.Create(canvasRoot, font);

            if (muteButton == null || _settingsButton != null) return;
            var muteRt = muteButton.GetComponent<RectTransform>();
            if (muteRt == null) return;

            Transform btnParent = muteRt.parent;
            float baseW = Mathf.Max(180f, muteRt.sizeDelta.x > 10f ? muteRt.sizeDelta.x : 380f);
            float baseH = Mathf.Max(64f, muteRt.sizeDelta.y > 10f ? muteRt.sizeDelta.y : 72f);
            float halfW = Mathf.Max(150f, (baseW - 14f) * 0.5f);
            float rowY = muteRt.anchoredPosition.y - baseH - 16f;
            float centerX = muteRt.anchoredPosition.x;

            _settingsButton = CreateMenuSecondaryButton(btnParent, "SettingsButton", "CÀI ĐẶT",
                muteRt.anchorMin, muteRt.anchorMax, muteRt.pivot,
                new Vector2(centerX - (halfW * 0.5f + 7f), rowY), new Vector2(halfW, baseH), font, OpenSettings);
            _statsButton = CreateMenuSecondaryButton(btnParent, "StatsButton", "THỐNG KÊ",
                muteRt.anchorMin, muteRt.anchorMax, muteRt.pivot,
                new Vector2(centerX + (halfW * 0.5f + 7f), rowY), new Vector2(halfW, baseH), font, OpenStats);
        }

        private static Button CreateMenuSecondaryButton(
            Transform parent, string name, string labelText,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size, Font font, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = PvZHudSkin.Wood();
            img.type = Image.Type.Sliced;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(rt, false);
            var lblRt = (RectTransform)lblGo.transform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(8f, 4f);
            lblRt.offsetMax = new Vector2(-8f, -4f);
            var txt = lblGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 28;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color32(255, 249, 218, 255);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = labelText;
            txt.raycastTarget = false;
            var ol = lblGo.AddComponent<Outline>();
            ol.effectColor = new Color32(32, 40, 11, 225);
            ol.effectDistance = new Vector2(2f, -2f);
            return btn;
        }

        public void OpenSettings() => _settingsPopup?.Open();
        public void OpenStats() => _statsPopup?.Open();

        private void RefreshMuteLabel()
        {
            if (muteLabel != null)
                muteLabel.text = GameAudioSettings.Muted ? "ÂM THANH: TẮT" : "ÂM THANH: BẬT";
        }

        private void ToggleMute()
        {
            GameAudioSettings.ToggleMute();
        }

        private void LaunchStage(int mapIndex, int stageIndex)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            int m = Mathf.Clamp(mapIndex, 1, MapProgress.MapCount);
            int s = Mathf.Clamp(stageIndex, 1, MapProgress.StagesPerMap);
            if (_selectedMapCatalog == null) _selectedMapCatalog = LevelCatalog.LoadMap(m);
            LevelData lv = _selectedMapCatalog != null ? _selectedMapCatalog.FindLevel(m, s) : null;
            if (PlantPickerRules.ShouldShowPicker(lv) && _plantPickerPanel != null)
            {
                OpenPlantPicker(m, s);
                return;
            }

            GameSession.ClearSelectedHeroPlants();
            StartGameplayScene(m, s);
        }

        private void StartGameplayScene(int mapIndex, int stageIndex)
        {
            GameSession.SelectedMapIndex = mapIndex;
            GameSession.SelectedStageIndex = stageIndex;
            GameSession.SelectedLevelIndex = MapProgress.ToFlatStage(mapIndex, stageIndex) - 1;
            GameSession.HasExplicitSelection = true;
            SceneLoader.LoadScene("Gameplay");
        }

        private void BuildPlantPickerPanel()
        {
            if (levelSelectPanel == null || _plantPickerPanel != null) return;
            Font font = cloudStatusText != null ? cloudStatusText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _plantPickerPanel = new GameObject("PlantPickerPanel", typeof(RectTransform), typeof(Image));
            _plantPickerPanel.transform.SetParent(levelSelectPanel.transform.parent, false);
            var panelRt = (RectTransform)_plantPickerPanel.transform;
            panelRt.anchorMin = Vector2.zero; panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero; panelRt.offsetMax = Vector2.zero;
            var dim = _plantPickerPanel.GetComponent<Image>();
            dim.color = new Color(0.02f, 0.05f, 0.02f, 0.40f);

            var boardGo = new GameObject("SeedChooserBoard", typeof(RectTransform), typeof(GuidePaper));
            boardGo.transform.SetParent(panelRt, false);
            var boardRt = (RectTransform)boardGo.transform;
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.sizeDelta = new Vector2(PlantPickerLayout.BoardWidth, PlantPickerLayout.BoardHeight);
            var titleBar = new GameObject("TitleBoard", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            titleBar.transform.SetParent(boardRt, false);
            titleBar.rectTransform.anchorMin = titleBar.rectTransform.anchorMax = new Vector2(.5f,1f);
            titleBar.rectTransform.sizeDelta = new Vector2(940f,100f);
            titleBar.sprite = GuidePaper.ButtonSkin(false);
            titleBar.type = Image.Type.Sliced;
            titleBar.raycastTarget = false;
            var titleTextGo = new GameObject("TitleText", typeof(RectTransform), typeof(Text));
            titleTextGo.transform.SetParent(titleBar.transform, false);
            var ttRt = (RectTransform)titleTextGo.transform;
            ttRt.sizeDelta = new Vector2(890f, 86f);
            _pickerTitleText = titleTextGo.GetComponent<Text>();
            _pickerTitleText.font = font;
            PvZHudSkin.StyleText(_pickerTitleText, 46, new Color32(255, 248, 212, 255), TextAnchor.MiddleCenter);

            // Content container (populated dynamically as either 2 labeled rows for pairs or 4-col grid for single picks)
            var contentGo = new GameObject("PickerContent", typeof(RectTransform));
            contentGo.transform.SetParent(boardRt, false);
            var contentRt = (RectTransform)contentGo.transform;
            contentRt.anchorMin = new Vector2(PlantPickerLayout.ContentAnchorMinX, PlantPickerLayout.ContentAnchorMinY);
            contentRt.anchorMax = new Vector2(PlantPickerLayout.ContentAnchorMaxX, PlantPickerLayout.ContentAnchorMaxY);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            _pickerGridRoot = contentRt;

            // Plant Picker detail stats strip (between action buttons and card grid)
            var statsGo = new GameObject("PlantStatsPanel", typeof(RectTransform), typeof(Image));
            _pickerStatsPanel = statsGo;
            statsGo.transform.SetParent(boardRt, false);
            var statsRt = (RectTransform)statsGo.transform;
            statsRt.anchorMin = new Vector2(PlantPickerLayout.StatsAnchorMinX, PlantPickerLayout.StatsAnchorMinY);
            statsRt.anchorMax = new Vector2(PlantPickerLayout.StatsAnchorMaxX, PlantPickerLayout.StatsAnchorMaxY);
            statsRt.offsetMin = Vector2.zero;
            statsRt.offsetMax = Vector2.zero;
            var statsBg = statsGo.GetComponent<Image>();
            statsBg.sprite = PvZHudSkin.Rounded("pickerDetails", 64, 14, 2,
                new Color32(255,244,203,255), new Color32(255,232,173,255), new Color32(190,140,74,255), 0f, false);
            statsBg.type = Image.Type.Sliced;
            statsBg.raycastTarget = false;

            var statsTxtGo = new GameObject("StatsText", typeof(RectTransform), typeof(Text));
            statsTxtGo.transform.SetParent(statsRt, false);
            var stRt = (RectTransform)statsTxtGo.transform;
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(18f, 8f);
            stRt.offsetMax = new Vector2(-18f, -8f);
            _pickerStatsText = statsTxtGo.GetComponent<Text>();
            _pickerStatsText.font = font;
            _pickerStatsText.fontSize = 32;
            _pickerStatsText.resizeTextForBestFit = true;
            _pickerStatsText.resizeTextMinSize = 15;
            _pickerStatsText.resizeTextMaxSize = 32;
            _pickerStatsText.alignment = TextAnchor.MiddleCenter;
            _pickerStatsText.color = new Color32(69, 37, 16, 255);
            _pickerStatsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _pickerStatsText.verticalOverflow = VerticalWrapMode.Truncate;
            _pickerStatsText.raycastTarget = false;

            _pickerStartButton = CreatePickerActionButton(boardRt, "StartPickedButton", "BẮT ĐẦU", new Vector2(218f, PlantPickerLayout.BottomButtonsY), font, ConfirmPlantPicker, true);
            CreatePickerActionButton(boardRt, "BackFromPickerButton", "QUAY LẠI", new Vector2(-218f, PlantPickerLayout.BottomButtonsY), font, ClosePlantPicker, false);

            _plantPickerPanel.SetActive(false);
        }

        private Button CreatePickerActionButton(RectTransform parent, string name, string label, Vector2 anchoredPos, Font font, UnityEngine.Events.UnityAction onClick, bool isPrimary)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = new Vector2(354f, PlantPickerLayout.BottomButtonsHeight);
            var btn = go.GetComponent<Button>();
            var img = go.GetComponent<Image>();
            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(rt, false);
            var lrt = (RectTransform)lblGo.transform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            var txt = lblGo.GetComponent<Text>();
            txt.font = font; txt.text = label;

            img.sprite = GuidePaper.ButtonSkin(isPrimary);
            img.type = Image.Type.Sliced;
            btn.targetGraphic = img;
            PvZHudSkin.StyleText(txt, 37, new Color32(255, 249, 218, 255), TextAnchor.MiddleCenter);
            go.AddComponent<PressSquish>();
            btn.onClick.AddListener(onClick);
            return btn;
        }

        private void OpenPlantPicker(int map, int stage)
        {
            _pickerMap = map;
            _pickerStage = stage;
            var rule = PlantPickerRules.GetRule(map, stage);
            if (rule == null) { StartGameplayScene(map, stage); return; }

            if (_pickerTitleText != null) _pickerTitleText.text = rule.promptVi;
            bool showStats = PlantPickerLayout.ShowStats(map, stage);
            _pickerStatsPanel.SetActive(showStats);
            _pickerGridRoot.anchorMin = new Vector2(PlantPickerLayout.ContentAnchorMinX,
                PlantPickerLayout.ContentBottom(showStats));

            _pickerSelected.Clear();
            var saved = MapProgress.LoadPickedPlants(map, stage);
            var savedData = ResolvePlantDatas(saved);
            if (PlantPickerRules.ValidateSelection(map, stage, savedData))
            {
                _pickerSelected.AddRange(saved);
            }
            else
            {
                _pickerSelected.AddRange(PlantPickerRules.GetDefaultSelection(map, stage));
            }

            for (int i = _pickerGridRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_pickerGridRoot.GetChild(i).gameObject);
            }
            _pickerButtons.Clear();
            _pickerGlows.Clear();
            _pickerBadges.Clear();

            Font font = cloudStatusText != null ? cloudStatusText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (rule.requireStraightAndLobPair)
            {
                // Two clearly separated labeled rows: "Đạn thẳng" and "Vòng cầu"
                var vGo = new GameObject("PairRows", typeof(RectTransform), typeof(VerticalLayoutGroup));
                vGo.transform.SetParent(_pickerGridRoot, false);
                var vRt = (RectTransform)vGo.transform;
                vRt.anchorMin = Vector2.zero; vRt.anchorMax = Vector2.one;
                vRt.offsetMin = Vector2.zero; vRt.offsetMax = Vector2.zero;
                var vlg = vGo.GetComponent<VerticalLayoutGroup>();
                vlg.spacing = PlantPickerLayout.PairHeaderToRowSpacing;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var straightList = new List<PlantType>();
                var lobList = new List<PlantType>();
                for (int i = 0; i < rule.candidates.Length; i++)
                {
                    PlantType pt = rule.candidates[i];
                    PlantData pd = _catalog != null ? _catalog.FindPlant(pt) : null;
                    if (pd != null && pd.projectileStyle == ProjectileStyle.Lob) lobList.Add(pt);
                    else straightList.Add(pt);
                }

                BuildPickerRow(vRt, "Đạn thẳng (chọn 1)", straightList, font);

                // Dedicated spacer between Row 1 and Row 2 so headers & cards never touch
                var spacerGo = new GameObject("RowGroupSpacer", typeof(RectTransform), typeof(LayoutElement));
                spacerGo.transform.SetParent(vRt, false);
                var spacerLe = spacerGo.GetComponent<LayoutElement>();
                float spacerH = Mathf.Max(0f, PlantPickerLayout.PairInterGroupGap - PlantPickerLayout.PairHeaderToRowSpacing);
                spacerLe.minHeight = spacerH;
                spacerLe.preferredHeight = spacerH;

                BuildPickerRow(vRt, "Vòng cầu (chọn 1)", lobList, font);
            }
            else
            {
                // Grid for 1-6 (3 plants) and 5-5 / 5-6 (8 plants)
                var gGo = new GameObject("SingleGrid", typeof(RectTransform), typeof(GridLayoutGroup));
                gGo.transform.SetParent(_pickerGridRoot, false);
                var gRt = (RectTransform)gGo.transform;
                gRt.anchorMin = Vector2.zero; gRt.anchorMax = Vector2.one;
                gRt.offsetMin = Vector2.zero; gRt.offsetMax = Vector2.zero;
                var grid = gGo.GetComponent<GridLayoutGroup>();
                grid.cellSize = PlantPickerLayout.GridCardSize(rule.candidates.Length);
                grid.spacing = new Vector2(PlantPickerLayout.GridSpacingX, PlantPickerLayout.GridSpacingY);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = rule.candidates.Length <= 3 ? 3 : 4;
                grid.childAlignment = TextAnchor.MiddleCenter;

                for (int i = 0; i < rule.candidates.Length; i++)
                {
                    CreateSeedPacketCard(gRt, rule.candidates[i], font, grid.cellSize);
                }
            }

            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
            _focusedPickerPlant = _pickerSelected.Count > 0 ? _pickerSelected[0] : rule.candidates[0];
            _plantPickerPanel.SetActive(true);
            RefreshPickerVisuals();
        }

        private void BuildPickerRow(RectTransform parent, string headerText, List<PlantType> plants, Font font)
        {
            var hdrGo = new GameObject("RowHeader_" + headerText, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            hdrGo.transform.SetParent(parent, false);
            var hdrLe = hdrGo.GetComponent<LayoutElement>();
            hdrLe.minHeight = PlantPickerLayout.PairHeaderHeight;
            hdrLe.preferredHeight = PlantPickerLayout.PairHeaderHeight;
            var hdrTxt = hdrGo.GetComponent<Text>();
            hdrTxt.font = font;
            hdrTxt.text = headerText;
            hdrTxt.fontSize = 26;
            hdrTxt.fontStyle = FontStyle.Bold;
            hdrTxt.alignment = TextAnchor.MiddleCenter;
            hdrTxt.color = new Color32(59, 57, 18, 255);
            hdrTxt.raycastTarget = false;

            var rowGo = new GameObject("RowCards_" + headerText, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLe = rowGo.GetComponent<LayoutElement>();
            rowLe.minHeight = PlantPickerLayout.PairRowHeight;
            rowLe.preferredHeight = PlantPickerLayout.PairRowHeight;
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = PlantPickerLayout.PairCardSpacingX;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            for (int i = 0; i < plants.Count; i++)
            {
                CreateSeedPacketCard((RectTransform)rowGo.transform, plants[i], font, new Vector2(PlantPickerLayout.PairCardWidth, PlantPickerLayout.PairCardHeight));
            }
        }

        private void CreateSeedPacketCard(RectTransform parent, PlantType pType, Font font, Vector2 cardSize)
        {
            PlantData pd = _catalog != null ? _catalog.FindPlant(pType) : null;
            string pName = pd != null && !string.IsNullOrEmpty(pd.displayNameVi) ? pd.displayNameVi : pType.ToString();

            var cardGo = new GameObject($"Pick_{pType}", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.sizeDelta = cardSize;
            cardRt.localScale = Vector3.one;

            var cardImg = cardGo.GetComponent<Image>();
            cardImg.sprite = PvZHudSkin.Rounded("pickerCard",96,21,5,new Color32(247,255,217,255),
                new Color32(222,234,171,255),new Color32(115,87,37,255),.12f,false);
            cardImg.type = Image.Type.Sliced;
            var shadow = cardGo.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(0,-6);
            shadow.effectColor = new Color32(80,52,13,72);
            var btn = cardGo.GetComponent<Button>();
            btn.targetGraphic = cardImg;
            // No PressSquish on seed cards: selected cards stay strictly at scale 1.0 and never overlap neighbors.

            // Inner glow highlight strictly inside the card rect (zero protrusion)
            var glowGo = new GameObject("SelectionGlow", typeof(RectTransform), typeof(Image));
            glowGo.transform.SetParent(cardRt, false);
            var glowRt = (RectTransform)glowGo.transform;
            glowRt.anchorMin = Vector2.zero; glowRt.anchorMax = Vector2.one;
            glowRt.offsetMin = Vector2.zero; glowRt.offsetMax = Vector2.zero;
            var glowImg = glowGo.GetComponent<Image>();
            glowImg.sprite = PvZHudSkin.Rounded("pickerChosen",96,21,8,new Color32(255,249,170,255),
                new Color32(255,202,74,255),new Color32(45,117,31,255),.15f,false);
            glowImg.type = Image.Type.Sliced;
            glowImg.raycastTarget = false;
            glowGo.SetActive(false);

            // Plant sprite (defaultSprite from PlantData)
            var iconGo = new GameObject("PlantSprite", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(cardRt, false);
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.anchorMin = new Vector2(0.12f, 0.26f);
            iconRt.anchorMax = new Vector2(0.88f, 0.82f);
            iconRt.offsetMin = Vector2.zero; iconRt.offsetMax = Vector2.zero;
            var iconImg = iconGo.GetComponent<Image>();
            if (pd != null && pd.defaultSprite != null)
            {
                iconImg.sprite = pd.defaultSprite;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = new Color(0.4f, 0.8f, 0.35f, 0.5f);
            }
            iconImg.raycastTarget = false;

            // Crisp Vietnamese plant name on the clean bottom cream strip (no sun icon, no muddy outline)
            var lblGo = new GameObject("PlantName", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(cardRt, false);
            var lrt = (RectTransform)lblGo.transform;
            lrt.anchorMin = new Vector2(0.05f, 0.04f);
            lrt.anchorMax = new Vector2(0.95f, 0.23f);
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            var txt = lblGo.GetComponent<Text>();
            txt.font = font;
            txt.fontStyle = FontStyle.Bold;
            txt.fontSize = Mathf.RoundToInt(cardSize.x * .125f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color32(34, 20, 8, 255);
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            txt.text = pName;

            // "Đã chọn" pill badge at top (visible when selected)
            var badgeGo = new GameObject("SelectedBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(cardRt, false);
            var badgeRt = (RectTransform)badgeGo.transform;
            badgeRt.anchorMin = new Vector2(0.08f, 0.835f);
            badgeRt.anchorMax = new Vector2(0.92f, 0.975f);
            badgeRt.offsetMin = Vector2.zero; badgeRt.offsetMax = Vector2.zero;
            var badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = GuidePaper.ButtonSkin(true);
            badgeImg.type = Image.Type.Sliced;
            badgeImg.raycastTarget = false;

            var badgeTxtGo = new GameObject("BadgeText", typeof(RectTransform), typeof(Text));
            badgeTxtGo.transform.SetParent(badgeRt, false);
            var btRt = (RectTransform)badgeTxtGo.transform;
            btRt.anchorMin = Vector2.zero; btRt.anchorMax = Vector2.one;
            btRt.offsetMin = Vector2.zero; btRt.offsetMax = Vector2.zero;
            var badgeTxt = badgeTxtGo.GetComponent<Text>();
            badgeTxt.font = font;
            badgeTxt.text = "Đã chọn";
            badgeTxt.fontSize = Mathf.RoundToInt(cardSize.x * .105f);
            badgeTxt.alignment = TextAnchor.MiddleCenter;
            badgeTxt.color = Color.white;
            badgeTxt.raycastTarget = false;
            badgeGo.SetActive(false);

            btn.onClick.AddListener(() => TogglePickedPlant(pType));
            _pickerButtons[pType] = btn;
            _pickerGlows[pType] = glowGo;
            _pickerBadges[pType] = badgeGo;
        }

        private void TogglePickedPlant(PlantType type)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            var rule = PlantPickerRules.GetRule(_pickerMap, _pickerStage);
            if (rule == null) return;

            if (rule.requireStraightAndLobPair)
            {
                PlantData clicked = _catalog != null ? _catalog.FindPlant(type) : null;
                ProjectileStyle clickedStyle = clicked != null ? clicked.projectileStyle : ProjectileStyle.Straight;
                // Replace any existing pick with the same projectile style so pair stays (1 Straight + 1 Lob)
                for (int i = _pickerSelected.Count - 1; i >= 0; i--)
                {
                    PlantData ex = _catalog != null ? _catalog.FindPlant(_pickerSelected[i]) : null;
                    if (ex != null && ex.projectileStyle == clickedStyle) _pickerSelected.RemoveAt(i);
                }
                _pickerSelected.Add(type);
            }
            else
            {
                _pickerSelected.Clear();
                _pickerSelected.Add(type);
            }
            _focusedPickerPlant = type;
            RefreshPickerVisuals();
        }

        private void RefreshPickerVisuals()
        {
            var selectedSet = new HashSet<PlantType>(_pickerSelected);
            foreach (var kv in _pickerButtons)
            {
                bool isSel = selectedSet.Contains(kv.Key);
                var img = kv.Value != null ? kv.Value.GetComponent<Image>() : null;
                if (img != null)
                {
                    img.color = isSel ? Color.white : new Color(.98f, .98f, .96f, 1f);
                }
                if (_pickerGlows.TryGetValue(kv.Key, out var glow) && glow != null)
                {
                    glow.SetActive(isSel);
                }
                if (_pickerBadges.TryGetValue(kv.Key, out var badge) && badge != null)
                {
                    badge.SetActive(isSel);
                }
            }
            if (_pickerStatsText != null && _pickerStatsPanel.activeSelf && _catalog != null)
            {
                PlantData focusedData = _catalog.FindPlant(_focusedPickerPlant);
                if (focusedData == null && _pickerSelected.Count > 0)
                {
                    focusedData = _catalog.FindPlant(_pickerSelected[0]);
                }
                _pickerStatsText.text = PlantStatsFormatter.FormatFullPanelText(focusedData);
            }
            if (_pickerStartButton != null)
            {
                _pickerStartButton.interactable = PlantPickerRules.ValidateSelection(_pickerMap, _pickerStage, ResolvePlantDatas(_pickerSelected));
            }
        }

        private List<PlantData> ResolvePlantDatas(List<PlantType> types)
        {
            var list = new List<PlantData>();
            if (_catalog == null || types == null) return list;
            for (int i = 0; i < types.Count; i++)
            {
                var pd = _catalog.FindPlant(types[i]);
                if (pd != null) list.Add(pd);
            }
            return list;
        }

        private void ConfirmPlantPicker()
        {
            if (!PlantPickerRules.ValidateSelection(_pickerMap, _pickerStage, ResolvePlantDatas(_pickerSelected))) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            MapProgress.SavePickedPlants(_pickerMap, _pickerStage, _pickerSelected);
            GameSession.SetSelectedHeroPlants(_pickerSelected);
            StartGameplayScene(_pickerMap, _pickerStage);
        }

        private void ClosePlantPicker()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            if (_plantPickerPanel != null) _plantPickerPanel.SetActive(false);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(true);
        }
    }
}
