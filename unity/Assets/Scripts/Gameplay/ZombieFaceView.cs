using System;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.Data;
using PvZSymbolZombies;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Adapts the imported visual kit to game IDs, lane scale, sorting and combat feedback.</summary>
    public sealed class ZombieFaceView : MonoBehaviour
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

        public SpriteRenderer Body { get; private set; }
        public string CurrentId { get; private set; }
        public bool PassengerHidden { get; private set; }
        public Vector2 QueueOffset { get; private set; }
        public float QueueScale { get; private set; }
        public ZombieSymbol FaceSymbols { get; private set; }

        private Transform visual;
        private Vector3 restPosition;
        private Vector3[] faceScales;
        private MaterialPropertyBlock properties;
        private bool walking;
        private bool dying;
        private float deathTime;
        private float phase;

        public void Initialize(PlantTouchZombie.Data.ZombieData data, int sortingOrder)
        {
            properties = new MaterialPropertyBlock();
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
            phase = UnityEngine.Random.value * Mathf.PI * 2f;
        }

        public bool SetSymbol(string canonicalId)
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
                renderer.enabled = !(PassengerHidden && i > 0);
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

        public void SetFeedback(bool windingUp, bool inDanger, float pop)
        {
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

        public void SetWalking(bool value) => walking = value;

        public void RemovePassenger()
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

        public void PlayDeath()
        {
            HideSymbols();
            walking = false;
            dying = true;
            deathTime = Time.time;
        }

        private void LateUpdate()
        {
            if (visual == null) return;
            if (dying)
            {
                float u = Mathf.Clamp01((Time.time - deathTime) / 0.8f);
                visual.localPosition = restPosition;
                visual.localRotation = Quaternion.Euler(0f, 0f, u * 75f);
                var color = Body.color;
                color.a = 1f - u;
                Body.color = color;
                return;
            }
            float sway = walking ? Mathf.Sin(Time.time * 9f + phase) : 0f;
            visual.localPosition = restPosition + Vector3.up * Mathf.Abs(sway) * 0.025f;
            visual.localRotation = Quaternion.Euler(0f, 0f, sway * 1.5f);
        }
    }
}
