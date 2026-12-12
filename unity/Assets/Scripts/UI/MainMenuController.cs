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

        private bool _isMuted;
        private int _selectedMap = 1;
        private readonly List<Button> _mapButtons = new List<Button>();
        private LevelCatalog _catalog;
        private LevelCatalog _selectedMapCatalog;
        private GameObject _plantPickerPanel;
        private Text _pickerTitleText;
        private Text _pickerStatsText;
        private Button _pickerStartButton;
        private Transform _pickerGridRoot;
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

        private void ToggleMute()
        {
            _isMuted = !_isMuted;
            AudioListener.volume = _isMuted ? 0f : 1f;
            if (muteLabel != null) muteLabel.text = _isMuted ? "ÂM THANH: TẮT" : "ÂM THANH: BẬT";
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
            var ui = PvZUiAssets.Instance;

            _plantPickerPanel = new GameObject("PlantPickerPanel", typeof(RectTransform), typeof(Image));
            _plantPickerPanel.transform.SetParent(levelSelectPanel.transform.parent, false);
            var panelRt = (RectTransform)_plantPickerPanel.transform;
            panelRt.anchorMin = Vector2.zero; panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero; panelRt.offsetMax = Vector2.zero;
            var dim = _plantPickerPanel.GetComponent<Image>();
            dim.color = new Color(0.02f, 0.05f, 0.02f, 0.78f);

            // Centered SeedChooser board (aspect ~1.11, close to SeedChooser_Background 465x513 = 0.91 -> no distortion)
            var boardGo = new GameObject("SeedChooserBoard", typeof(RectTransform), typeof(Image));
            boardGo.transform.SetParent(panelRt, false);
            var boardRt = (RectTransform)boardGo.transform;
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.sizeDelta = new Vector2(PlantPickerLayout.BoardWidth, PlantPickerLayout.BoardHeight);
            var boardImg = boardGo.GetComponent<Image>();
            if (ui != null && ui.seedChooserBackground != null)
            {
                boardImg.sprite = ui.seedChooserBackground;
                boardImg.type = Image.Type.Simple;
                boardImg.color = Color.white;
            }
            else
            {
                boardImg.sprite = PvZHudSkin.Wood();
                boardImg.type = Image.Type.Sliced;
            }

            // Title bar at top of board
            var titleTextGo = new GameObject("TitleText", typeof(RectTransform), typeof(Text));
            titleTextGo.transform.SetParent(boardRt, false);
            var ttRt = (RectTransform)titleTextGo.transform;
            ttRt.anchorMin = new Vector2(0.05f, 1f);
            ttRt.anchorMax = new Vector2(0.95f, 1f);
            ttRt.pivot = new Vector2(0.5f, 1f);
            ttRt.anchoredPosition = new Vector2(0f, -18f);
            ttRt.sizeDelta = new Vector2(0f, 76f);
            _pickerTitleText = titleTextGo.GetComponent<Text>();
            _pickerTitleText.font = font;
            PvZHudSkin.StyleText(_pickerTitleText, 34, new Color32(255, 224, 96, 255), TextAnchor.MiddleCenter);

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
            statsGo.transform.SetParent(boardRt, false);
            var statsRt = (RectTransform)statsGo.transform;
            statsRt.anchorMin = new Vector2(PlantPickerLayout.StatsAnchorMinX, PlantPickerLayout.StatsAnchorMinY);
            statsRt.anchorMax = new Vector2(PlantPickerLayout.StatsAnchorMaxX, PlantPickerLayout.StatsAnchorMaxY);
            statsRt.offsetMin = Vector2.zero;
            statsRt.offsetMax = Vector2.zero;
            var statsBg = statsGo.GetComponent<Image>();
            statsBg.color = new Color(0.11f, 0.07f, 0.04f, 0.86f);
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
            _pickerStatsText.fontSize = 21;
            _pickerStatsText.resizeTextForBestFit = true;
            _pickerStatsText.resizeTextMinSize = 15;
            _pickerStatsText.resizeTextMaxSize = 22;
            _pickerStatsText.alignment = TextAnchor.MiddleLeft;
            _pickerStatsText.color = new Color32(255, 246, 214, 255);
            _pickerStatsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _pickerStatsText.verticalOverflow = VerticalWrapMode.Truncate;
            _pickerStatsText.raycastTarget = false;

            _pickerStartButton = CreatePickerActionButton(boardRt, "StartPickedButton", "BẮT ĐẦU", new Vector2(180f, PlantPickerLayout.BottomButtonsY), font, ConfirmPlantPicker, true);
            CreatePickerActionButton(boardRt, "BackFromPickerButton", "QUAY LẠI", new Vector2(-180f, PlantPickerLayout.BottomButtonsY), font, ClosePlantPicker, false);

            _plantPickerPanel.SetActive(false);
        }

        private Button CreatePickerActionButton(RectTransform parent, string name, string label, Vector2 anchoredPos, Font font, UnityEngine.Events.UnityAction onClick, bool isPrimary)
        {
            var ui = PvZUiAssets.Instance;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = new Vector2(300f, 78f);
            var btn = go.GetComponent<Button>();
            var img = go.GetComponent<Image>();
            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(rt, false);
            var lrt = (RectTransform)lblGo.transform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            var txt = lblGo.GetComponent<Text>();
            txt.font = font; txt.text = label;

            if (isPrimary && ui != null && ui.seedChooserButton2 != null)
            {
                img.sprite = ui.seedChooserButton2;
                img.type = Image.Type.Simple;
                img.color = Color.white;
                PvZHudSkin.StyleText(txt, 32, new Color32(255, 236, 128, 255), TextAnchor.MiddleCenter);
                btn.gameObject.AddComponent<PressSquish>();
            }
            else
            {
                PvZHudSkin.StyleAnyButton(btn, 32);
            }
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
                grid.cellSize = new Vector2(PlantPickerLayout.GridCardWidth, PlantPickerLayout.GridCardHeight);
                grid.spacing = new Vector2(PlantPickerLayout.GridSpacingX, PlantPickerLayout.GridSpacingY);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = rule.candidates.Length <= 3 ? 3 : 4;
                grid.childAlignment = TextAnchor.MiddleCenter;

                for (int i = 0; i < rule.candidates.Length; i++)
                {
                    CreateSeedPacketCard(gRt, rule.candidates[i], font, new Vector2(PlantPickerLayout.GridCardWidth, PlantPickerLayout.GridCardHeight));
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
            PvZHudSkin.StyleText(hdrTxt, 28, new Color32(255, 232, 128, 255), TextAnchor.MiddleCenter);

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
            var ui = PvZUiAssets.Instance;
            PlantData pd = _catalog != null ? _catalog.FindPlant(pType) : null;
            string pName = pd != null && !string.IsNullOrEmpty(pd.displayNameVi) ? pd.displayNameVi : pType.ToString();

            var cardGo = new GameObject($"Pick_{pType}", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.sizeDelta = cardSize;
            cardRt.localScale = Vector3.one;

            var cardImg = cardGo.GetComponent<Image>();
            Sprite packetSprite = ui != null && ui.seedPacketNoSun != null ? ui.seedPacketNoSun : (ui != null ? ui.seedPacket : null);
            if (packetSprite != null)
            {
                cardImg.sprite = packetSprite;
                cardImg.type = Image.Type.Simple;
                cardImg.color = Color.white;
            }
            else
            {
                cardImg.sprite = PvZHudSkin.Wood();
                cardImg.type = Image.Type.Sliced;
            }

            var btn = cardGo.GetComponent<Button>();
            // No PressSquish on seed cards: selected cards stay strictly at scale 1.0 and never overlap neighbors.

            // Inner glow highlight strictly inside the card rect (zero protrusion)
            var glowGo = new GameObject("SelectionGlow", typeof(RectTransform), typeof(Image));
            glowGo.transform.SetParent(cardRt, false);
            var glowRt = (RectTransform)glowGo.transform;
            glowRt.anchorMin = Vector2.zero; glowRt.anchorMax = Vector2.one;
            glowRt.offsetMin = Vector2.zero; glowRt.offsetMax = Vector2.zero;
            var glowImg = glowGo.GetComponent<Image>();
            if (ui != null && ui.seedChooserButton2Glow != null)
            {
                glowImg.sprite = ui.seedChooserButton2Glow;
                glowImg.type = Image.Type.Simple;
                glowImg.color = new Color(1f, 0.96f, 0.55f, 0.65f);
            }
            else
            {
                glowImg.color = new Color(1f, 0.9f, 0.25f, 0.30f);
            }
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
            txt.fontSize = 23;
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
            badgeRt.anchorMin = new Vector2(0.08f, 0.84f);
            badgeRt.anchorMax = new Vector2(0.92f, 0.99f);
            badgeRt.offsetMin = Vector2.zero; badgeRt.offsetMax = Vector2.zero;
            var badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.sprite = PvZHudSkin.Green();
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
            PvZHudSkin.StyleText(badgeTxt, 18, Color.white, TextAnchor.MiddleCenter);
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
                    img.color = isSel ? Color.white : new Color(0.78f, 0.78f, 0.78f, 1f);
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
            if (_pickerStatsText != null && _catalog != null)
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
