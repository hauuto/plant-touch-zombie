using PlantTouchZombie.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    public sealed class LaneSelectButtons : MonoBehaviour
    {
        private readonly RectTransform[] buttons = new RectTransform[LaneLayout.MaxLaneCount];
        private readonly Text[] labels = new Text[LaneLayout.MaxLaneCount];
        private GameManager game;
        private GameObject surface;

        public static void Attach(GameManager owner)
        {
            var controls = owner.gameObject.AddComponent<LaneSelectButtons>();
            controls.game = owner;
        }

        public static bool ShouldShow(bool mushroomStage, bool playing, bool paused)
            => mushroomStage && playing && !paused;

        public static string SymbolForButton(int number)
        {
            foreach (var command in LaneCommandInput.SlugToLaneIndex)
                if (command.Value == number - 1) return command.Key;
            return null;
        }

        private bool CanSelect()
        {
            return game && game.laneLayout && game.CurrentLevel
                && ShouldShow(game.CurrentLevel.IsMushroomStage, game.IsPlaying, Time.timeScale <= 0f);
        }

        private void Build()
        {
            surface = new GameObject("Lane selection", typeof(Canvas), typeof(GraphicRaycaster));
            var canvas = surface.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1; // Gameplay HUD and modal overlays remain above the lane controls.
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = 0; i < buttons.Length; i++)
            {
                int number = i + 1;
                var node = new GameObject("Lane " + number, typeof(RectTransform), typeof(Image), typeof(Button));
                node.transform.SetParent(surface.transform, false);
                var image = node.GetComponent<Image>();
                image.color = new Color(.13f, .28f, .22f, .95f);
                var button = node.GetComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() =>
                {
                    if (CanSelect()) game.OnSymbolRecognized(SymbolForButton(number));
                });
                buttons[i] = (RectTransform)node.transform;

                var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(node.transform, false);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                label.font = font;
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = new Color(.95f, 1f, .83f);
                label.raycastTarget = false;
                label.text = number.ToString();
                labels[i] = label;
            }
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (!CanSelect() || !camera || Screen.width == 0 || Screen.height == 0)
            {
                if (surface) surface.SetActive(false);
                return;
            }

            if (!surface) Build();
            surface.SetActive(true);
            var safe = Screen.safeArea;
            var layout = game.laneLayout;
            float dp = Screen.dpi > 0f ? Screen.dpi / 160f : 1f;
            float size = Mathf.Min(Mathf.Max(48f * dp, 0.045f * Screen.height), 0.10f * Screen.height);
            float half = size * .5f;
            float left = safe.xMin + half + 4f * dp;
            float top = safe.yMax - half;
            float bottom = safe.yMin + half;
            float spacing;
            int count = layout.ActiveLaneCount;
            spacing = Mathf.Min(size + 2f * dp, Mathf.Max(0f, (top - bottom) / (count - 1)));
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].gameObject.activeSelf != (i < count)) buttons[i].gameObject.SetActive(i < count);
            float nextTop = top;
            for (int lane = 0; lane < count; lane++)
            {
                var point = camera.WorldToScreenPoint(new Vector3(layout.loseLineX, layout.GetLaneY(lane) + .35f, 0f));
                float y = Mathf.Clamp(point.y, bottom + (count - 1 - lane) * spacing, nextTop);
                nextTop = y - spacing;
                buttons[lane].anchorMin = buttons[lane].anchorMax = new Vector2(left / Screen.width, y / Screen.height);
                buttons[lane].anchoredPosition = Vector2.zero;
                buttons[lane].sizeDelta = new Vector2(size, Mathf.Min(size, spacing));
                labels[lane].fontSize = Mathf.RoundToInt(size * .53f);
            }
        }

        private void OnDisable()
        {
            if (surface) surface.SetActive(false);
        }

        private void OnDestroy()
        {
            if (surface) Destroy(surface);
        }
    }
}
