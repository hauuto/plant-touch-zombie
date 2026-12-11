using System.Collections;
using PlantTouchZombie.Input;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Asynchronous scene loader with a code-built DontDestroyOnLoad loading overlay.
    /// Progress 0.0 -> 0.9 tracks AsyncOperation.progress (with allowSceneActivation = false),
    /// and 0.9 -> 1.0 waits for SentisSymbolRecognizer.IsReady in the target scene (if present).
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        private static SceneLoader _instance;
        private static bool _isLoading;

        private Canvas _canvas;
        private GameObject _rootPanel;
        private Image _fillImage;
        private Text _statusText;
        private Text _percentText;

        public static bool IsLoading => _isLoading;

        public static void LoadScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            EnsureInstance();
            if (_isLoading) return;
            _instance.StartCoroutine(_instance.LoadSceneRoutine(sceneName));
        }

        private static void EnsureInstance()
        {
            if (_instance != null) return;
            var go = new GameObject("SceneLoader");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SceneLoader>();
            _instance.BuildOverlay();
        }

        private void BuildOverlay()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 1000;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            gameObject.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var assets = PvZUiAssets.Instance;

            _rootPanel = new GameObject("LoadingOverlay", typeof(RectTransform), typeof(Image));
            _rootPanel.transform.SetParent(transform, false);
            var rootRt = (RectTransform)_rootPanel.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            var bgImg = _rootPanel.GetComponent<Image>();
            bgImg.color = new Color32(14, 28, 16, 255);

            // Title
            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(rootRt, false);
            var titleRt = (RectTransform)titleGo.transform;
            titleRt.anchorMin = new Vector2(0.15f, 0.58f);
            titleRt.anchorMax = new Vector2(0.85f, 0.74f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            var titleText = titleGo.GetComponent<Text>();
            titleText.font = font;
            titleText.text = "PLANT TOUCH ZOMBIE";
            PvZHudSkin.StyleText(titleText, 64, new Color32(255, 224, 92, 255), TextAnchor.MiddleCenter);

            // Progress bar container (matches LoadBar_dirt aspect ~321x53 -> 720x118)
            var barBgGo = new GameObject("LoadBarDirt", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(rootRt, false);
            var barBgRt = (RectTransform)barBgGo.transform;
            barBgRt.anchorMin = new Vector2(0.5f, 0.42f);
            barBgRt.anchorMax = new Vector2(0.5f, 0.42f);
            barBgRt.pivot = new Vector2(0.5f, 0.5f);
            barBgRt.sizeDelta = new Vector2(720f, 118f);
            var barBgImg = barBgGo.GetComponent<Image>();
            if (assets != null && assets.loadBarDirt != null)
            {
                barBgImg.sprite = assets.loadBarDirt;
                barBgImg.color = Color.white;
                barBgImg.preserveAspect = false;
            }
            else
            {
                barBgImg.color = new Color32(92, 62, 34, 255);
            }

            // Grass fill (matches LoadBar_grass ~314x33 on top of dirt bar)
            var fillGo = new GameObject("LoadBarGrass", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBgRt, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = new Vector2(0.02f, 0.36f);
            fillRt.anchorMax = new Vector2(0.98f, 0.96f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _fillImage = fillGo.GetComponent<Image>();
            if (assets != null && assets.loadBarGrass != null)
            {
                _fillImage.sprite = assets.loadBarGrass;
                _fillImage.color = Color.white;
            }
            else
            {
                _fillImage.color = new Color32(94, 206, 72, 255);
            }
            _fillImage.type = Image.Type.Filled;
            _fillImage.fillMethod = Image.FillMethod.Horizontal;
            _fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _fillImage.fillAmount = 0f;

            // Status text
            var statusGo = new GameObject("StatusText", typeof(RectTransform), typeof(Text));
            statusGo.transform.SetParent(rootRt, false);
            var statusRt = (RectTransform)statusGo.transform;
            statusRt.anchorMin = new Vector2(0.2f, 0.28f);
            statusRt.anchorMax = new Vector2(0.8f, 0.35f);
            statusRt.offsetMin = Vector2.zero;
            statusRt.offsetMax = Vector2.zero;
            _statusText = statusGo.GetComponent<Text>();
            _statusText.font = font;
            _statusText.text = "Đang tải màn chơi...";
            PvZHudSkin.StyleText(_statusText, 30, new Color32(236, 246, 224, 255), TextAnchor.MiddleCenter);

            // Percent text
            var pctGo = new GameObject("PercentText", typeof(RectTransform), typeof(Text));
            pctGo.transform.SetParent(barBgRt, false);
            var pctRt = (RectTransform)pctGo.transform;
            pctRt.anchorMin = Vector2.zero;
            pctRt.anchorMax = Vector2.one;
            pctRt.offsetMin = Vector2.zero;
            pctRt.offsetMax = Vector2.zero;
            _percentText = pctGo.GetComponent<Text>();
            _percentText.font = font;
            _percentText.text = "0%";
            PvZHudSkin.StyleText(_percentText, 28, Color.white, TextAnchor.MiddleCenter);

            _rootPanel.SetActive(false);
        }

        private void SetProgress(float value, string status)
        {
            float clamped = Mathf.Clamp01(value);
            if (_fillImage != null) _fillImage.fillAmount = clamped;
            if (_percentText != null) _percentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            if (_statusText != null && !string.IsNullOrEmpty(status)) _statusText.text = status;
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            _isLoading = true;
            Time.timeScale = 1f;
            if (_rootPanel != null) _rootPanel.SetActive(true);
            SetProgress(0f, "Đang tải màn chơi...");

            // Ensure overlay renders at least one frame before starting scene load
            yield return null;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                if (_rootPanel != null) _rootPanel.SetActive(false);
                _isLoading = false;
                yield break;
            }

            op.allowSceneActivation = false;

            while (op.progress < 0.9f)
            {
                float normalized = Mathf.Clamp01(op.progress / 0.9f) * 0.9f;
                SetProgress(normalized, "Đang tải màn chơi...");
                yield return null;
            }

            SetProgress(0.9f, "Đang khởi tạo...");
            yield return null;

            op.allowSceneActivation = true;
            while (!op.isDone)
            {
                yield return null;
            }

            // Wait one frame so Awake/Start run in the newly loaded scene
            yield return null;

            // Phase 0.9 -> 1.0: wait for SentisSymbolRecognizer.IsReady if present and active
            var recognizer = FindFirstObjectByType<SentisSymbolRecognizer>();
            if (recognizer != null && recognizer.isActiveAndEnabled)
            {
                while (recognizer != null && !recognizer.IsReady)
                {
                    float sub = Mathf.Clamp01(recognizer.LoadProgress);
                    SetProgress(0.9f + sub * 0.1f, "Đang nạp mô hình AI...");
                    yield return null;
                }
            }

            SetProgress(1f, "Sẵn sàng!");
            yield return null;

            if (_rootPanel != null) _rootPanel.SetActive(false);
            _isLoading = false;
        }
    }
}
