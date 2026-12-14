using System;
using PlantTouchZombie.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Simple code-built audio settings modal shared by MainMenu and GameplayHUD.
    /// Styled to match GuidePaper / PvZHudSkin with no scene edits required.
    /// </summary>
    public sealed class AudioSettingsPopup : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(72, 39, 19, 255);
        private static readonly Color Cream = new Color32(255, 249, 218, 255);
        private static readonly Color TrackBg = new Color32(182, 149, 102, 255);
        private static readonly Color FillGreen = new Color32(76, 168, 56, 255);

        private GameObject _root;
        private Slider _musicSlider;
        private Slider _sfxSlider;
        private Text _musicPct;
        private Text _sfxPct;
        private Text _muteBtnLabel;
        private bool _pauseOnOpen;
        private float _previousTimeScale = 1f;
        private bool _isOpen;
        private bool _suppressSliderCallback;
        private Action _onClosed;

        public bool IsOpen => _isOpen && _root != null && _root.activeSelf;

        public static AudioSettingsPopup Create(Transform canvasRoot, Font font, bool pauseOnOpen, Action onClosed = null)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var dimGo = new GameObject("AudioSettingsOverlay", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(canvasRoot, false);
            var dimRt = (RectTransform)dimGo.transform;
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            var dimImg = dimGo.GetComponent<Image>();
            dimImg.color = new Color32(8, 23, 13, 175);
            dimImg.raycastTarget = true;

            var popup = dimGo.AddComponent<AudioSettingsPopup>();
            popup._root = dimGo;
            popup._pauseOnOpen = pauseOnOpen;
            popup._onClosed = onClosed;
            popup.BuildLayout(dimRt, font);
            dimGo.SetActive(false);
            return popup;
        }

        private void BuildLayout(RectTransform parent, Font font)
        {
            // Parchment card using GuidePaper styling
            var cardGo = new GameObject("SettingsCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(GuidePaper));
            cardGo.transform.SetParent(parent, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(820f, 540f);
            cardRt.anchoredPosition = Vector2.zero;

            // Wood header banner
            var headerGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(cardRt, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchorMin = headerRt.anchorMax = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(400f, 84f);
            headerRt.anchoredPosition = new Vector2(0f, -6f);
            var headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = PvZHudSkin.Wood();
            headerImg.type = Image.Type.Sliced;
            headerImg.raycastTarget = false;
            CreateLabel(headerRt, "Title", "CÀI ĐẶT", font, 40, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(360f, 70f), true);

            // Music slider row
            (_musicSlider, _musicPct) = CreateSliderRow(cardRt, "MusicRow", "Nhạc nền", 105f, font, v =>
            {
                if (_suppressSliderCallback) return;
                GameAudioSettings.SetMusicVolume(v, save: false);
            });

            // SFX slider row
            (_sfxSlider, _sfxPct) = CreateSliderRow(cardRt, "SfxRow", "Hiệu ứng", -5f, font, v =>
            {
                if (_suppressSliderCallback) return;
                GameAudioSettings.SetSfxVolume(v, save: false);
            });

            // Mute toggle button
            var muteBtn = CreateActionButton(cardRt, "SettingsMuteButton", "ÂM THANH: BẬT", new Vector2(0f, -112f), new Vector2(420f, 76f), font, false, () =>
            {
                GameAudioSettings.ToggleMute();
                if (!GameAudioSettings.Muted && AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            }, out _muteBtnLabel);
            muteBtn.name = "SettingsMuteButton";

            // Close button
            CreateActionButton(cardRt, "SettingsCloseButton", "ĐÓNG", new Vector2(0f, -205f), new Vector2(300f, 76f), font, true, Close, out _);
        }

        private (Slider slider, Text pctLabel) CreateSliderRow(
            RectTransform parent, string name, string labelText, float y, Font font, Action<float> onChanged)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(700f, 80f);
            rowRt.anchoredPosition = new Vector2(0f, y);

            CreateLabel(rowRt, "Label", labelText, font, 32, Ink, TextAnchor.MiddleLeft, new Vector2(-245f, 0f), new Vector2(200f, 64f), false);
            var pct = CreateLabel(rowRt, "Percent", "100%", font, 30, Ink, TextAnchor.MiddleRight, new Vector2(290f, 0f), new Vector2(110f, 64f), false);

            var sliderGo = new GameObject(name + "_Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(rowRt, false);
            var sliderRt = (RectTransform)sliderGo.transform;
            sliderRt.anchorMin = sliderRt.anchorMax = new Vector2(0.5f, 0.5f);
            sliderRt.sizeDelta = new Vector2(360f, 60f);
            sliderRt.anchoredPosition = new Vector2(40f, 0f);

            // Background track
            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderRt, false);
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.anchorMin = new Vector2(0f, 0.3f);
            bgRt.anchorMax = new Vector2(1f, 0.7f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = TrackBg;

            // Fill area
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderRt, false);
            var faRt = (RectTransform)fillArea.transform;
            faRt.anchorMin = new Vector2(0f, 0.3f);
            faRt.anchorMax = new Vector2(1f, 0.7f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(faRt, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = FillGreen;

            // Handle slide area
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderRt, false);
            var haRt = (RectTransform)handleArea.transform;
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(20f, 0f);
            haRt.offsetMax = new Vector2(-20f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(haRt, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.sizeDelta = new Vector2(44f, 48f);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = PvZHudSkin.Wood();
            handleImg.type = Image.Type.Sliced;

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(v => onChanged(v));

            // Save to PlayerPrefs when pointer is released
            sliderGo.AddComponent<SliderSaveOnRelease>();

            return (slider, pct);
        }

        private static Button CreateActionButton(
            RectTransform parent, string name, string text, Vector2 pos, Vector2 size,
            Font font, bool green, Action onClick, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = green ? PvZHudSkin.Green() : PvZHudSkin.Wood();
            img.type = Image.Type.Sliced;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            label = CreateLabel(rt, "Label", text, font, 32, Cream, TextAnchor.MiddleCenter, Vector2.zero, size - new Vector2(20f, 8f), true);
            return btn;
        }

        private static Text CreateLabel(
            RectTransform parent, string name, string content, Font font, int fontSize,
            Color color, TextAnchor align, Vector2 pos, Vector2 size, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = align;
            txt.text = content;
            txt.raycastTarget = false;
            if (outline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = new Color32(32, 40, 11, 225);
                ol.effectDistance = new Vector2(2f, -2f);
            }
            return txt;
        }

        public void Open()
        {
            if (_root == null || _isOpen) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _isOpen = true;
            if (_pauseOnOpen)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            GameAudioSettings.Changed -= RefreshUI;
            GameAudioSettings.Changed += RefreshUI;
            RefreshUI();
        }

        public void Close()
        {
            if (_root == null || !_isOpen) return;
            GameAudioSettings.Save();
            GameAudioSettings.Changed -= RefreshUI;
            _isOpen = false;
            _root.SetActive(false);
            if (_pauseOnOpen)
            {
                Time.timeScale = _previousTimeScale;
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayButtonClick();
            _onClosed?.Invoke();
        }

        private void OnDestroy()
        {
            GameAudioSettings.Changed -= RefreshUI;
            if (_isOpen && _pauseOnOpen)
            {
                Time.timeScale = _previousTimeScale;
                _isOpen = false;
            }
        }

        private void RefreshUI()
        {
            _suppressSliderCallback = true;
            if (_musicSlider != null) _musicSlider.value = GameAudioSettings.MusicVolume;
            if (_sfxSlider != null) _sfxSlider.value = GameAudioSettings.SfxVolume;
            _suppressSliderCallback = false;

            if (_musicPct != null) _musicPct.text = $"{Mathf.RoundToInt(GameAudioSettings.MusicVolume * 100f)}%";
            if (_sfxPct != null) _sfxPct.text = $"{Mathf.RoundToInt(GameAudioSettings.SfxVolume * 100f)}%";
            if (_muteBtnLabel != null)
                _muteBtnLabel.text = GameAudioSettings.Muted ? "ÂM THANH: TẮT" : "ÂM THANH: BẬT";
        }

        private sealed class SliderSaveOnRelease : MonoBehaviour, IPointerUpHandler
        {
            public void OnPointerUp(PointerEventData eventData)
            {
                GameAudioSettings.Save();
            }
        }
    }
}
