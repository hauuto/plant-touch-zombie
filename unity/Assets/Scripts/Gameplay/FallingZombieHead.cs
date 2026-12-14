using UnityEngine;
using PlantTouchZombie.AnimationSample;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>A detached visual snapshot. It owns no collider, HP, targeting or score.</summary>
    public sealed class FallingZombieHead : MonoBehaviour
    {
        DropMotion motion;
        bool cropped;
        bool water;
        public bool Resting => motion != null && motion.Resting;
        void OnDestroy() => motion?.Dispose();
        public string SymbolId { get; private set; }
        public bool Finished { get; private set; }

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
            piece.cropped = true;
            piece.groundY = groundY;
            var copy = piece.Copy(body, sortingOrder);
            var block = new MaterialPropertyBlock();
            copy.GetPropertyBlock(block);
            block.SetVector("_HeadRect", headRect);
            block.SetFloat("_HeadMode", 1f);
            copy.SetPropertyBlock(block);
            return piece;
        }

        float waterTravel = .48f;
        public static FallingZombieHead Snapshot(SpriteRenderer face, SpriteRenderer sign, string id, float floor, int order, bool water = false, float? landingX = null)
        {
            if (!Application.isPlaying || !face.enabled) return null;
            var piece = new GameObject("FallingHead_" + id).AddComponent<FallingZombieHead>();
            piece.SymbolId = id;
            piece.transform.position = face.transform.position;
            piece.groundY = floor;
            piece.water = water;
            if (landingX.HasValue) piece.waterTravel = landingX.Value - piece.transform.position.x;
            piece.Copy(face, order).color = face.color;
            if (sign.enabled && sign.sprite != null) piece.Copy(sign, order + 1);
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
            if (motion == null)
                motion = new DropMotion(transform,renderers,groundY,"head",water ? waterTravel : .68f,-126f,cropped,water);
            if (motion.Sample(age))
            {
                Finished = true;
                if (Application.isPlaying) Destroy(gameObject);
            }
        }

        private void Update() => Step(Time.deltaTime);
    }
}
