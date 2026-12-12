using System.Collections.Generic;
using PlantTouchZombie.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PlantTouchZombie.UI
{
    internal sealed class FlagMeterView
    {
        private readonly Image _fill;
        private readonly RectTransform _head;
        private readonly List<(float at, RectTransform icon)> _flags = new List<(float, RectTransform)>();
        private LevelData _level;

        public FlagMeterView(Image fill, Sprite head)
        {
            _fill = fill;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;
            var root = fill.rectTransform;
            if (root.parent.TryGetComponent<Image>(out var frame)) frame.raycastTarget = false;
            var art = PvZUiAssets.Instance;
            if (!head && art) head = art.flagHead;
            if (head) _head = AddSprite(root, "PvZ_MeterHead", head, 1f, 54f);
        }

        public void Render(LevelData level, float progress)
        {
            if (_level != level)
            {
                _level = level;
                foreach (var flag in _flags)
                {
                    flag.icon.gameObject.SetActive(false);
                    flag.icon.SetParent(null, false);
                    Object.Destroy(flag.icon.gameObject);
                }
                _flags.Clear();
                var art = PvZUiAssets.Instance;
                if (level && art)
                {
                    for (int i = 0; i < level.waves.Count; i++)
                        if (level.waves[i].IsHuge) AddFlag(_fill.rectTransform, (float)i / level.waves.Count, art);
                }
                if (_head) _head.SetAsLastSibling();
            }

            _fill.fillAmount = progress;
            if (_head)
            {
                _head.anchorMin = _head.anchorMax = new Vector2(1f - progress, .5f);
                _head.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(progress * 100f) * 6f);
            }
            foreach (var flag in _flags)
                flag.icon.anchoredPosition = new Vector2(0f, progress >= flag.at ? 16f : 6f);
        }

        private void AddFlag(RectTransform root, float at, PvZUiAssets art)
        {
            if (!art.flagPole || !art.flagCloth) return;
            var flag = new GameObject("PvZ_Flag", typeof(RectTransform)).GetComponent<RectTransform>();
            flag.SetParent(root, false);
            flag.anchorMin = flag.anchorMax = new Vector2(1f - at, 0.5f);
            flag.sizeDelta = new Vector2(44f, 44f);
            _flags.Add((at, flag));
            AddSprite(flag, "Pole", art.flagPole, 0.5f, 44f);
            AddSprite(flag, "Cloth", art.flagCloth, 0.5f, 44f);
        }

        private static RectTransform AddSprite(RectTransform parent, string name, Sprite sprite, float x, float size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(x, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return rect;
        }
    }
}
