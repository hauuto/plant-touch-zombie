using System;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.Data;
using PvZSymbolZombies;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Adapts the imported visual kit to game IDs, lane scale, sorting and combat feedback.</summary>
    public sealed class ZombieFaceView : ZombieVisualView
    {
        // Canonical game IDs, deliberately independent of the recognizer's class index order.
        private static readonly string[] CanonicalIds =
        {
            "dash", "I", "circle", "wave", "V", "L", "heart", "triangle",
            "N", "lightning", "M", "square", "E", "star", "hexagon"
        };
        private static readonly int InkColor = Shader.PropertyToID("_InkColor");
        private static readonly int HidePassenger = Shader.PropertyToID("_HidePassenger");
        private static readonly int InkExpand = Shader.PropertyToID("_InkExpand");
        private static readonly int FaceEnlarge = Shader.PropertyToID("_FaceEnlarge");
        private static readonly int FaceWarp0 = Shader.PropertyToID("_FaceWarp0");
        private static readonly int FaceWarp1 = Shader.PropertyToID("_FaceWarp1");
        private float faceGrowth = 1.25f;
        private float lastFaceGrowth;

        public override SpriteRenderer Body { get; protected set; }
        public override string CurrentId { get; protected set; }
        public bool PassengerHidden { get; private set; }
        public override Vector2 QueueOffset { get; protected set; }
        public override float QueueScale { get; protected set; }
        public ZombieSymbol FaceSymbols { get; private set; }

        private Transform visual;
        private ZombieController controller;
        private Vector3 restPosition;
        private Vector3[] faceScales;
        private MaterialPropertyBlock properties;
        private bool walking;
        private bool dying;
        private float deathTime;
        private float phase;
        private int headSortOrder;
        private Vector4 headRect;
        private bool symbolsVisible = true;

        public override void Initialize(PlantTouchZombie.Data.ZombieData data, int sortingOrder)
        {
            // The cone's brim leaves the narrowest face, so it needs extra room.
            faceGrowth = data.zombieType == ZombieType.Conehead ? 1.4f : 1.25f;
            properties = new MaterialPropertyBlock();
            controller = GetComponent<ZombieController>();
            FaceSymbols = GetComponent<ZombieSymbol>();
            visual = transform.Find("Visual");
            if (FaceSymbols == null || visual == null)
                throw new InvalidOperationException("Face prefab requires ZombieSymbol and Visual: " + name);
            Body = visual.GetComponent<SpriteRenderer>();
            if (Body == null || Body.sprite == null)
                throw new InvalidOperationException("Face prefab has no body sprite: " + name);

            // The kit mover must never advance a gameplay zombie or loop it back into the lawn.
            var mover = GetComponent<ZombieMover>();
            if (mover != null)
            {
                mover.walking = false;
                mover.demoLoop = false;
                mover.proceduralSway = false;
                mover.enabled = false;
            }
            var group = GetComponent<SortingGroup>();
            if (group == null) group = gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;
            Body.sortingOrder = 0;

            // A type keeps the same size in every lane. Shrinking by available headroom
            // made ordinary zombies in the top lane look like Imps.
            float height = data.defaultSprite != null ? data.defaultSprite.bounds.size.y : 1.6f;
            height = Mathf.Min(height, 2.05f);
            visual.localScale = Vector3.one * (height / Body.sprite.bounds.size.y);
            restPosition = visual.localPosition;
            float top = transform.InverseTransformPoint(Body.bounds.max).y + 0.2f;
            float topLimit = (2.25f - transform.position.y) / Mathf.Max(0.01f, transform.lossyScale.y);
            QueueOffset = new Vector2(0f, Mathf.Min(top, topLimit));
            QueueScale = Mathf.Clamp(FaceSymbols.faces[0].canvasSize.x * visual.localScale.x * 0.7f, 0.16f, 0.3f);
            faceScales = new Vector3[FaceSymbols.faces.Length];
            ConfigureFaceGrowth();
            phase = UnityEngine.Random.value * Mathf.PI * 2f;
            headSortOrder = sortingOrder + 12;
            var mainFace = FaceSymbols.faces[0];
            Vector3 headCenter = Body.transform.InverseTransformPoint(mainFace.renderer.transform.parent.position);
            float radius = mainFace.canvasSize.x * Body.sprite.pixelsPerUnit / 1.66f;
            float x = headCenter.x * Body.sprite.pixelsPerUnit + Body.sprite.pivot.x;
            float y = headCenter.y * Body.sprite.pixelsPerUnit + Body.sprite.pivot.y;
            headRect = new Vector4(Mathf.Max(0f, (x - radius * 1.9f) / Body.sprite.texture.width),
                Mathf.Max(0f, (y - radius * 1.35f) / Body.sprite.texture.height),
                Mathf.Min(1f, (x + radius * 1.9f) / Body.sprite.texture.width),
                Mathf.Min(1f, (y + radius * 5.5f) / Body.sprite.texture.height));
        }

        private void ConfigureFaceGrowth()
        {
            var sprite = Body.sprite;
            Body.GetPropertyBlock(properties);
            for (int i = 0; i < FaceSymbols.faces.Length && i < 2; i++)
            {
                var slot = FaceSymbols.faces[i];
                Vector3 center = Body.transform.InverseTransformPoint(slot.renderer.transform.parent.position);
                // Kit canvases are 1.66 times the measured safe face radius.
                float radius = slot.canvasSize.x * sprite.pixelsPerUnit / 1.66f;
                properties.SetVector(i == 0 ? FaceWarp0 : FaceWarp1, new Vector4(
                    (center.x * sprite.pixelsPerUnit + sprite.pivot.x) / sprite.rect.width,
                    (center.y * sprite.pixelsPerUnit + sprite.pivot.y) / sprite.rect.height,
                    radius / sprite.rect.width, radius / sprite.rect.height));
            }
            properties.SetFloat(FaceEnlarge, faceGrowth);
            Body.SetPropertyBlock(properties);
            lastFaceGrowth = faceGrowth;
        }

        public override bool SetSymbol(string canonicalId)
        {
            int index = Array.IndexOf(CanonicalIds, canonicalId);
            CurrentId = canonicalId;
            if (index < 0 || dying)
            {
                HideSymbols();
                return false;
            }
            FaceSymbols.SetSymbol((SymbolId)index);
            for (int i = 0; i < FaceSymbols.faces.Length; i++)
            {
                var renderer = FaceSymbols.faces[i].renderer;
                renderer.enabled = symbolsVisible && !(PassengerHidden && i > 0);
                // Fill more of the existing blank face. Keep the secondary passenger
                // modest: it shares the boss target, whose main face is the readable one.
                float worldCanvas = Mathf.Min(renderer.bounds.size.x, renderer.bounds.size.y);
                float boost = i == 0 ? Mathf.Max(1.3f, 0.34f / Mathf.Max(0.001f, worldCanvas)) : 1.3f;
                renderer.transform.localScale *= boost;
                renderer.GetPropertyBlock(properties);
                properties.SetFloat(InkExpand, 1.5f);
                renderer.SetPropertyBlock(properties);
                faceScales[i] = renderer.transform.localScale;
            }
            return true;
        }

        public override void SetFeedback(bool windingUp, bool inDanger, float pop)
        {
            // Grow the blank face with the symbol's brief hit pulse, keeping its margin.
            float growth = faceGrowth * (1f + pop * 0.14f);
            if (Mathf.Abs(growth - lastFaceGrowth) > 0.001f)
            {
                Body.GetPropertyBlock(properties);
                properties.SetFloat(FaceEnlarge, growth);
                Body.SetPropertyBlock(properties);
                lastFaceGrowth = growth;
            }
            Color ink = windingUp ? new Color(0.85f, 0.03f, 0.02f)
                : inDanger ? new Color(0.55f, 0.02f, 0.02f) : Color.black;
            for (int i = 0; i < FaceSymbols.faces.Length; i++)
            {
                var renderer = FaceSymbols.faces[i].renderer;
                renderer.GetPropertyBlock(properties);
                properties.SetColor(InkColor, ink);
                renderer.SetPropertyBlock(properties);
                renderer.transform.localScale = faceScales[i] * (1f + pop * 0.14f);
            }
        }

        public override void SetWalking(bool value) => walking = value;

        public override void RemovePassenger()
        {
            if (FaceSymbols.faces.Length < 2 || PassengerHidden) return;
            PassengerHidden = true;
            for (int i = 1; i < FaceSymbols.faces.Length; i++) FaceSymbols.faces[i].renderer.enabled = false;
            // The Imp is baked into this PNG; the body shader removes its authored region as well.
            Body.GetPropertyBlock(properties);
            properties.SetFloat(HidePassenger, 1f);
            Body.SetPropertyBlock(properties);
        }

        public void HideSymbols()
        {
            foreach (var face in FaceSymbols.faces) face.renderer.enabled = false;
        }

        public override void SetSymbolVisibility(bool visible)
        {
            symbolsVisible = visible;
            for (int i = 0; i < FaceSymbols.faces.Length; i++)
                FaceSymbols.faces[i].renderer.enabled = visible && !dying && CurrentId != null && !(PassengerHidden && i > 0);
        }

        public override void DropHead()
        {
            var piece = FallingZombieHead.Create(Body, headRect, CurrentId, transform.position.y, headSortOrder);
            if (piece != null && FaceSymbols.faces[0].renderer.enabled)
                piece.Copy(FaceSymbols.faces[0].renderer, headSortOrder + 1);
        }

        public override void BeginPendingDeath()
        {
            Body.GetPropertyBlock(properties);
            properties.SetVector("_HeadRect", headRect);
            properties.SetFloat("_HeadMode", 2f);
            Body.SetPropertyBlock(properties);
            HideSymbols();
        }

        public override void PlayDeath()
        {
            BeginPendingDeath();
            HideSymbols();
            walking = false;
            dying = true;
            deathTime = Time.time;
        }

        public override bool SwapToUnarmoredBody()
        {
            if (Body == null) return false;
            Sprite unarmored = Resources.Load<Sprite>("ArmorDrops/Unarmored_BasicBody");
            if (unarmored == null) return false;
            float prevHeight = Body.sprite != null ? Body.sprite.bounds.size.y * visual.localScale.y : 1.6f;
            Body.sprite = unarmored;
            if (unarmored.bounds.size.y > 0.001f)
            {
                visual.localScale = Vector3.one * (prevHeight / unarmored.bounds.size.y);
            }
            return true;
        }

        private void LateUpdate()
        {
            if (visual == null) return;
            if (dying)
            {
                float u = Mathf.Clamp01((Time.time - deathTime) / 0.8f);
                visual.localPosition = restPosition;
                visual.localRotation = Quaternion.identity;
                var color = Body.color;
                color.a = 1f - u;
                Body.color = color;
                return;
            }
            if (walking)
                phase += Time.deltaTime * 9f * (controller != null ? controller.WalkAnimationRate : 1f);
            float sway = walking ? Mathf.Sin(phase) : 0f;
            visual.localPosition = restPosition + Vector3.up * Mathf.Abs(sway) * 0.025f;
            visual.localRotation = Quaternion.Euler(0f, 0f, sway * 1.5f);
        }
    }
}
