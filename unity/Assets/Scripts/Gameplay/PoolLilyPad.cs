using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    [DefaultExecutionOrder(-20)]
    public sealed class PoolLilyPad : MonoBehaviour
    {
        static Sprite softShadow, ripple;
        readonly SpriteRenderer[] rings = new SpriteRenderer[2];
        Vector3 anchor;
        Transform shadow;
        int lane;
        WaveSpawner spawner;
        float pressure;
        internal float Offset => Lift(lane) - pressure;
        internal float RightEdge { get; private set; }

        // Sample the same wave for the pad and its occupant, independent of update order.
        internal static float Lift(int row) => .019f * Mathf.Sin(Time.time * 2.4f + row * 1.7f);

        internal void Initialize(int row, int order, WaveSpawner waves)
        {
            lane = row;
            spawner = waves;
            anchor = transform.position;
            RightEdge = GetComponent<SpriteRenderer>().bounds.max.x;
            if (!softShadow)
            {
                var texture = JuiceManager.CreateSoftCircleTexture();
                softShadow = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * .5f, texture.width);
            }
            if (!ripple) ripple = MakeRipple();
            var shade = Layer("Water shadow", softShadow, order - 2);
            shade.color = new Color32(0, 50, 80, 173);
            shadow = shade.transform;
            shadow.localScale = new Vector3(1.31f, .91f, 1);
            for (int i = 0; i < rings.Length; i++)
                rings[i] = Layer("Ripple", ripple, order - 1);
            Update();
        }

        SpriteRenderer Layer(string label, Sprite sprite, int order)
        {
            var layer = new GameObject(label).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(transform, false);
            layer.sprite = sprite;
            layer.sortingOrder = order;
            return layer;
        }

        void Update()
        {
            float load = 0;
            if (spawner)
            {
                var zombies = spawner.ActiveZombies;
                for (int i = 0; i < zombies.Count; i++)
                {
                    var z = zombies[i];
                    if (!z || !z.IsAlive || z.LaneIndex != lane || !z.OnLilyPad) continue;
                    load = Mathf.Max(load, .055f * z.PadWeight);
                }
            }
            pressure = Mathf.MoveTowards(pressure, load, Time.deltaTime * (load > 0 ? .24f : .13f));
            transform.position = anchor + Vector3.up * Offset;
            shadow.position = anchor + new Vector3(.02f, -.085f);
            for (int i = 0; i < rings.Length; i++)
            {
                float t = Mathf.Repeat(Time.time * .38f + lane * .27f + i * .5f, 1f);
                var ring = rings[i];
                ring.transform.position = anchor + new Vector3(.01f, -.045f);
                ring.transform.localScale = new Vector3(.98f + .42f * t, .66f + .31f * t, 1);
                ring.color = new Color(.8f, .98f, 1f, .82f * Mathf.Sin(t * Mathf.PI));
            }
        }

        static Sprite MakeRipple()
        {
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + .5f, y + .5f) / (n * .5f) - Vector2.one;
                float angle = Mathf.Atan2(p.y, p.x);
                float radius = .948f + .012f * Mathf.Sin(5 * angle);
                float arc = Mathf.Clamp01(.64f + .67f * Mathf.Cos(4 * angle + .6f));
                float alpha = Mathf.Clamp01(1 - Mathf.Abs(p.magnitude - radius) * 25) * arc;
                texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * .5f, n, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
