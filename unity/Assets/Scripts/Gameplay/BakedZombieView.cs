using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Selects authored type/state/symbol PNGs. Never overlays the legacy face-symbol layer.</summary>
    public sealed class BakedZombieView : ZombieVisualView
    {
        public override SpriteRenderer Body { get; protected set; }
        public override Vector2 QueueOffset { get; protected set; }
        public override float QueueScale { get; protected set; }
        public override string CurrentId { get; protected set; }
        public string StateName { get; private set; }
        private ZombieController controller;
        private BakedZombieVisuals visuals;
        private BakedZombieVisuals.State state;
        private Transform visual;
        private MaterialPropertyBlock block;
        private bool walking, dying, visible = true, headRemoved;
        private float deathTime, phase;
        private int headSortOrder;

        public override void Initialize(ZombieData data, int sortingOrder)
        {
            block = new MaterialPropertyBlock();
            controller = GetComponent<ZombieController>();
            visuals = data.bakedVisuals;
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            Body = visual.gameObject.AddComponent<SpriteRenderer>();
            Body.sharedMaterial = visuals.material;
            Body.sortingOrder = sortingOrder;
            headSortOrder = sortingOrder + 12;
            SyncState(true);
            float height = data.defaultSprite != null ? data.defaultSprite.bounds.size.y : 1.6f;
            height = Mathf.Min(height, 2.05f);
            visual.localScale = Vector3.one * (height / Body.sprite.bounds.size.y);
            QueueOffset = new Vector2(0f, height + 0.2f);
            QueueScale = 0.25f;
            phase = Random.value * Mathf.PI * 2f;
        }

        public static string SelectState(ZombieController zombie)
        {
            switch (zombie.Data.zombieType)
            {
                case ZombieType.Newspaper: return zombie.IsNewspaperBroken ? "angry" : "default";
                case ZombieType.Snorkel:
                case ZombieType.BossShark: return zombie.IsSubmerged ? "submerged" : "surface";
                case ZombieType.Balloon: return zombie.IsBalloonPopped ? "grounded" : "flying";
                case ZombieType.ScreenDoor: return zombie.CurrentHp >= 4 ? "intact" : zombie.CurrentHp >= 3 ? "damage1" : "damage2";
                case ZombieType.Bungee: return zombie.IsBungeeDropping ? "airborne" : "landed";
                case ZombieType.BossZomboss: return zombie.CurrentHp > 13 ? "intact" : zombie.CurrentHp > 6 ? "damage1" : "damage2";
                default: return "default";
            }
        }

        private void SyncState(bool force = false)
        {
            string selected = SelectState(controller);
            if (!force && StateName == selected) return;
            StateName = selected;
            state = visuals.Find(selected);
            int index = BakedZombieVisuals.SymbolIndex(CurrentId);
            Body.sprite = state.hiddenSprite != null ? state.hiddenSprite : state.symbols[Mathf.Max(0, index)];
            block.SetVector("_FaceWarp0", state.face0);
            block.SetVector("_FaceWarp1", state.face1);
            block.SetVector("_HeadRect", state.headRect);
            block.SetFloat("_HeadMode", headRemoved ? 2f : 0f);
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            block.SetFloat("_SymbolsHidden", visible && CurrentId != null && !dying && !headRemoved ? 0f : 1f);
            Body.SetPropertyBlock(block);
        }

        public override bool SetSymbol(string id)
        {
            CurrentId = id;
            SyncState(true);
            return BakedZombieVisuals.SymbolIndex(id) >= 0;
        }

        public override void SetSymbolVisibility(bool value)
        {
            visible = value;
            ApplyVisibility();
        }

        public override void SetFeedback(bool windingUp, bool inDanger, float pop)
        {
            // The PNG already contains the glyph. Enlarge the face and glyph together.
            block.SetFloat("_FaceEnlarge", 1.15f * (1f + pop * 0.08f));
            Body.SetPropertyBlock(block);
        }

        public override void SetWalking(bool value) => walking = value;
        public override void RemovePassenger()
        {
            block.SetFloat("_HidePassenger", 1f);
            Body.SetPropertyBlock(block);
        }

        public override void DropHead()
        {
            SyncState();
            if (state.hiddenSprite == null)
                FallingZombieHead.Create(Body, state.headRect, CurrentId, transform.position.y, headSortOrder);
        }

        public override void BeginPendingDeath()
        {
            headRemoved = true;
            block.SetFloat("_HeadMode", 2f);
            ApplyVisibility();
        }

        public override void PlayDeath()
        {
            BeginPendingDeath();
            dying = true;
            walking = false;
            deathTime = Time.time;
        }

        private void LateUpdate()
        {
            if (Body == null) return;
            if (dying)
            {
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                var color = Body.color;
                color.a = 1f - Mathf.Clamp01((Time.time - deathTime) / 0.8f);
                Body.color = color;
                return;
            }
            if (!headRemoved) SyncState();
            float sway = walking ? Mathf.Sin(Time.time * 9f + phase) : 0f;
            visual.localPosition = Vector3.up * Mathf.Abs(sway) * 0.025f;
            visual.localRotation = Quaternion.Euler(0f, 0f, sway * 1.5f);
        }
    }
}
