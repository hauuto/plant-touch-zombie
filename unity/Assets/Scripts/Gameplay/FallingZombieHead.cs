using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>A detached visual snapshot. It owns no collider, HP, targeting or score.</summary>
    public sealed class FallingZombieHead : MonoBehaviour
    {
        public const float Lifetime = 0.85f;
        public string SymbolId { get; private set; }
        public bool Finished { get; private set; }
        private Vector3 start;
        private float age, groundY;
        private readonly System.Collections.Generic.List<SpriteRenderer> renderers = new System.Collections.Generic.List<SpriteRenderer>();

        public static FallingZombieHead Create(SpriteRenderer body, Vector4 headRect, string symbolId, float groundY, int sortingOrder)
        {
            if (!Application.isPlaying || body == null || body.sprite == null) return null;
            var root = new GameObject("FallingHead_" + symbolId);
            var sprite = body.sprite;
            var uv = new Vector2((headRect.x + headRect.z) * 0.5f, (headRect.y + headRect.w) * 0.5f);
            Vector3 localCenter = new Vector3((uv.x * sprite.texture.width - sprite.pivot.x) / sprite.pixelsPerUnit,
                (uv.y * sprite.texture.height - sprite.pivot.y) / sprite.pixelsPerUnit, 0f);
            root.transform.position = body.transform.TransformPoint(localCenter);
            var piece = root.AddComponent<FallingZombieHead>();
            piece.SymbolId = symbolId;
            piece.start = root.transform.position;
            piece.groundY = groundY;
            var copy = piece.Copy(body, sortingOrder);
            var block = new MaterialPropertyBlock();
            copy.GetPropertyBlock(block);
            block.SetVector("_HeadRect", headRect);
            block.SetFloat("_HeadMode", 1f);
            copy.SetPropertyBlock(block);
            return piece;
        }

        public SpriteRenderer Copy(SpriteRenderer original, int sortingOrder)
        {
            var child = new GameObject(original.name + "_snapshot");
            child.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
            child.transform.localScale = original.transform.lossyScale;
            child.transform.SetParent(transform, true);
            var copy = child.AddComponent<SpriteRenderer>();
            copy.sprite = original.sprite;
            copy.sharedMaterial = original.sharedMaterial;
            copy.color = Color.white;
            copy.sortingLayerID = original.sortingLayerID;
            copy.sortingOrder = sortingOrder;
            var block = new MaterialPropertyBlock();
            original.GetPropertyBlock(block);
            copy.SetPropertyBlock(block);
            renderers.Add(copy);
            return copy;
        }

        public void Step(float dt)
        {
            if (Finished) return;
            age += Mathf.Max(0f, dt);
            float u = Mathf.Clamp01(age / Lifetime);
            // A small kick, then gravity takes the head down to its own lane.
            float y = Mathf.Max(groundY, start.y + 0.7f * age - 5.5f * age * age);
            transform.position = new Vector3(start.x + 0.55f * age, y, start.z);
            transform.rotation = Quaternion.Euler(0f, 0f, -210f * age);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, u));
            foreach (var renderer in renderers) renderer.color = new Color(1f, 1f, 1f, alpha);
            if (u >= 1f)
            {
                Finished = true;
                if (Application.isPlaying) Destroy(gameObject);
            }
        }

        private void Update() => Step(Time.deltaTime);
    }
}
