using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlantTouchZombie.Gameplay
{
    // Created on the first slow. Repeated hits reuse the same flakes and mist.
    [DefaultExecutionOrder(60)]
    internal sealed class ZombieFrost : MonoBehaviour
    {
        const int Flakes = 8;
        const float Thaw = .3f;
        static Sprite snow, fog;
        readonly SpriteRenderer[] particles = new SpriteRenderer[Flakes + 5];
        readonly List<Renderer> ownerRenderers = new();
        SortingGroup effectsGroup;
        internal int RendererCount { get; private set; }
        internal int MaxOrder { get; private set; }
        ZombieController owner;
        float phase, remaining, size;

        internal static ZombieFrost Create(ZombieController target)
        {
            var fx = new GameObject("Frost").AddComponent<ZombieFrost>();
            fx.transform.SetParent(target.transform, false);
            fx.owner = target;
            fx.effectsGroup = fx.gameObject.AddComponent<SortingGroup>();
            fx.phase = target.TraceId * .137f;
            fx.size = target.IsBoss ? 1.55f : 1f;
            if (!snow) snow = MakeSprite(true);
            if (!fog) fog = MakeSprite(false);
            for (int i = 0; i < fx.particles.Length; i++)
            {
                var r = new GameObject(i < Flakes ? "Snow" : i < Flakes + 3 ? "Mist" : "Ice Glow").AddComponent<SpriteRenderer>();
                r.transform.SetParent(fx.transform, false);
                r.sprite = i < Flakes ? snow : fog;
                fx.particles[i] = r;
            }
            fx.RefreshSorting();
            return fx;
        }

        void RefreshSorting()
        {
            owner.GetComponentsInChildren(true, ownerRenderers);
            int maxOrder = int.MinValue;
            int groupOrder = int.MinValue;
            int highestLayerValue = int.MinValue;
            int layer = 0;
            int count = 0;
            foreach (var renderer in ownerRenderers)
            {
                if (!renderer || renderer.transform.IsChildOf(transform)) continue;
                count++;
                maxOrder = Mathf.Max(maxOrder, renderer.sortingOrder);
                int order = renderer.sortingOrder;
                int layerId = renderer.sortingLayerID;
                // A rig's internal orders are local to its SortingGroup. Keep the overlay in
                // the owner's lane instead of treating those orders as scene-wide orders.
                for (var parent = renderer.transform; parent && parent != owner.transform; parent = parent.parent)
                {
                    if (!parent.TryGetComponent<SortingGroup>(out var group) || !group.enabled) continue;
                    order = group.sortingOrder;
                    layerId = group.sortingLayerID;
                }
                int layerValue = SortingLayer.GetLayerValueFromID(layerId);
                if (layerValue > highestLayerValue)
                {
                    highestLayerValue = layerValue;
                    layer = layerId;
                    groupOrder = order;
                }
                else if (layerValue == highestLayerValue) groupOrder = Mathf.Max(groupOrder, order);
            }
            RendererCount = count;
            MaxOrder = count == 0 ? 0 : maxOrder;
            effectsGroup.sortingLayerID = layer;
            effectsGroup.sortingOrder = count == 0 ? 1 : groupOrder + 1;
            foreach (var particle in particles) particle.sortingOrder = MaxOrder + 1;
        }

        internal void Refresh()
        {
            remaining = Thaw;
            gameObject.SetActive(true);
        }

        internal Color Tick()
        {
            if (!owner.IsSlowed) remaining -= Time.deltaTime;
            if (remaining <= 0f)
            {
                gameObject.SetActive(false);
                return Color.white;
            }
            return Color.Lerp(Color.white, new Color(.25f, .76f, 1f), Mathf.SmoothStep(0, 1, remaining / Thaw));
        }

        void LateUpdate()
        {
            RefreshSorting();
            phase += Time.deltaTime;
            for (int i = 0; i < particles.Length; i++)
            {
                var r = particles[i];
                bool glow = i >= Flakes + 3;
                r.enabled = !owner.IsSubmerged || glow;
                if (!r.enabled) continue;
                if (glow)
                {
                    // Two low side glows leave the sign and the centre of the face clear.
                    r.transform.localPosition = new Vector3((i % 2 == 0 ? -.48f : .48f) * size, .42f * size);
                    r.transform.localScale = new Vector3(.55f, .85f, 1f) * size;
                    r.color = new Color(.24f, .75f, 1f, .36f * Mathf.Clamp01(remaining / Thaw));
                    continue;
                }
                bool flake = i < Flakes;
                float t = Mathf.Repeat(phase * (flake ? .74f : 1.1f) + i * .371f, 1f);
                float alpha = Mathf.Sin(Mathf.PI * t) * Mathf.Clamp01(remaining / Thaw);
                if (flake)
                {
                    // Keep the centre clear so flakes never cross the sign.
                    float x = (.51f + .12f * Mathf.Sin(t * 5 + i)) * (i % 2 == 0 ? -1 : 1);
                    r.transform.localPosition = new Vector3(x, 1.65f - 1.55f * t) * size;
                    r.transform.localRotation = Quaternion.Euler(0, 0, t * 110 + i * 30);
                    r.transform.localScale = Vector3.one * (.13f + .025f * (i % 3));
                    r.color = new Color(.82f, .98f, 1f, alpha);
                }
                else
                {
                    r.transform.localPosition = new Vector3(-.22f + .76f * t, .04f + .15f * t) * size;
                    r.transform.localScale = new Vector3(.85f, .3f, 1) * ((.8f + t * .6f) * size);
                    r.color = new Color(.52f, .91f, 1f, alpha * .61f);
                }
            }
        }

        static Sprite MakeSprite(bool flake)
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + .5f, y + .5f) / (n * .5f) - Vector2.one;
                float a = Mathf.Clamp01(1 - p.sqrMagnitude);
                if (flake)
                {
                    float angle = Mathf.Atan2(p.y, p.x);
                    float distance = Mathf.Abs(Mathf.Sin(3 * angle)) * p.magnitude;
                    a = Mathf.Clamp01((.33f - distance) * 8) * Mathf.Clamp01(a * 5);
                }
                else a *= a;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            tex.Apply(true, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, n, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
