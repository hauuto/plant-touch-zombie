using System;
using UnityEngine;
using UnityEngine.Rendering;
using PlantTouchZombie.Data;
using PlantTouchZombie.AnimationSample;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Connects frame animation to combat without owning movement or damage.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class AnimatedZombieView : ZombieVisualView
    {
        private static readonly string[] Ids = {
            "dash", "I", "circle", "wave", "V", "L", "heart", "triangle",
            "N", "lightning", "M", "square", "E", "star", "hexagon"
        };
        public override string CurrentId { get; protected set; }
        public override SpriteRenderer Body { get; protected set; }
        public override Vector2 QueueOffset { get; protected set; }
        public override float QueueScale { get; protected set; }
        public BasicAnimationView Animation { get; private set; }
        private ZombieController zombie;
        private bool walking, dying;

        public override void Initialize(ZombieData data, int sortingOrder)
        {
            zombie = GetComponent<ZombieController>();
            Animation = Instantiate(data.animatedVisualPrefab, transform, false).GetComponent<BasicAnimationView>();
            if (Animation == null) throw new InvalidOperationException("Missing frame animation on " + data.name);
            var group = Animation.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = sortingOrder;
            // Global renderer orders also survive when the head is detached from the group.
            Animation.SetSortingOrder(sortingOrder);
            var bounds = Animation.BodyRenderer.bounds;
            foreach (var renderer in Animation.GetComponentsInChildren<SpriteRenderer>())
                bounds.Encapsulate(renderer.bounds);
            float height = data.defaultSprite != null ? Mathf.Min(data.defaultSprite.bounds.size.y, 2.05f) : 1.6f;
            Animation.transform.localScale *= height * Mathf.Abs(transform.lossyScale.y) / Mathf.Max(.01f, bounds.size.y);
            Animation.RandomizePhase();
            Body = Animation.BodyRenderer;
            QueueOffset = data.symbolOffset != ZombieData.DefaultSymbolOffset
                ? data.symbolOffset
                : new Vector2(0, 1.9f);
            QueueScale = .24f;
        }

        public override bool SetSymbol(string id)
        {
            CurrentId = id;
            int index = Array.IndexOf(Ids, id);
            if (index >= 0 && !dying) Animation.SetSymbol(index);
            return index >= 0 && !dying;
        }
        public override void SetSymbolVisibility(bool visible) => Animation.SetSymbolVisible(visible && !dying);
        public override void SetFeedback(bool windingUp, bool inDanger, float pop) { }
        public override void SetWalking(bool value) { walking = value; }
        public override void RemovePassenger() { }
        public override void DropHead()
        {
            if (dying) return;
            Animation.DetachHead();
            Animation.PlayHit();
        }
        public override void BeginPendingDeath() => PlayDeath();
        public override void PlayDeath()
        {
            if (dying) return;
            dying = true;
            Animation.PlayDeath(false);
        }
        private void Update()
        {
            if (dying || Animation == null) return;
            bool attacking = zombie != null && zombie.IsAlive && zombie.IsEating;
            Animation.SetAttacking(attacking);
            Animation.Paused = !walking && !attacking;
            float scale = Mathf.Max(.001f, Mathf.Abs(Animation.transform.lossyScale.x));
            Animation.SetPlaybackRate(attacking ? 1f
                : zombie != null ? zombie.VisualWalkSpeed / (Animation.ReferenceWalkSpeed * scale) : 1f);
        }
    }
}
