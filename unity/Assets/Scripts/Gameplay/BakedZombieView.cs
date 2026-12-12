using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>Selects authored type/state/symbol PNGs. Never overlays the legacy face-symbol layer.</summary>
    public sealed class BakedZombieView : ZombieVisualView
    {
        private static readonly int FaceEnlargeId = Shader.PropertyToID("_FaceEnlarge");
        private static readonly int InkColorId = Shader.PropertyToID("_InkColor");
        private static readonly int FaceTintStrengthId = Shader.PropertyToID("_FaceTintStrength");
        private static readonly Color WindupRedInk = new Color(0.85f, 0.03f, 0.02f, 1f);
        private static readonly Color DangerDarkRedInk = new Color(0.55f, 0.02f, 0.02f, 1f);

        public override SpriteRenderer Body { get; protected set; }
        public override Vector2 QueueOffset { get; protected set; }
        public override float QueueScale { get; protected set; }
        public override string CurrentId { get; protected set; }
        public string StateName { get; private set; }
        public bool LastWindingUp { get; private set; }
        public bool LastInDanger { get; private set; }
        public Color LastFeedbackInkColor { get; private set; } = Color.black;
        public float LastFeedbackTintStrength { get; private set; }
        public int FeedbackBlockApplyCount { get; private set; }

        private ZombieController controller;
        private BakedZombieVisuals visuals;
        private BakedZombieVisuals.State state;
        private Transform visual;
        private MaterialPropertyBlock block;
        private bool walking, dying, visible = true, headRemoved;
        private float deathTime, phase;
        private int headSortOrder;
        private float lastFaceEnlarge = -1f;
        private bool feedbackInitialized;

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
            float height = data.visualHeight > 0f
                ? data.visualHeight / Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y))
                : Mathf.Min(data.defaultSprite != null ? data.defaultSprite.bounds.size.y : 1.6f, 2.05f);
            visual.localScale = Vector3.one * (height / Body.sprite.bounds.size.y);
            QueueOffset = data.symbolOffset != ZombieData.DefaultSymbolOffset
                ? data.symbolOffset
                : new Vector2(0f, height + 0.2f);
            QueueScale = 0.25f;
            phase = Random.value * Mathf.PI * 2f + (controller != null ? controller.LaneIndex * 0.7f : 0f);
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
            float enlarge = 1.15f * (1f + pop * 0.08f);
            if (feedbackInitialized
                && Mathf.Abs(enlarge - lastFaceEnlarge) <= 0.001f
                && windingUp == LastWindingUp
                && inDanger == LastInDanger)
            {
                return;
            }

            feedbackInitialized = true;
            lastFaceEnlarge = enlarge;
            LastWindingUp = windingUp;
            LastInDanger = inDanger;
            LastFeedbackInkColor = windingUp ? WindupRedInk : (inDanger ? DangerDarkRedInk : Color.black);
            LastFeedbackTintStrength = (windingUp || inDanger) ? 1f : 0f;

            block.SetFloat(FaceEnlargeId, enlarge);
            block.SetColor(InkColorId, LastFeedbackInkColor);
            block.SetFloat(FaceTintStrengthId, LastFeedbackTintStrength);
            if (Body != null)
            {
                Body.SetPropertyBlock(block);
            }
            FeedbackBlockApplyCount++;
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
            if (walking)
                phase += Time.deltaTime * 9f * (controller != null ? controller.WalkAnimationRate : 1f);
            float sway = walking ? Mathf.Sin(phase) : 0f;
            float shift = walking ? Mathf.Cos(phase) * 0.02f : 0f;
            float lift = walking ? Mathf.Abs(sway) * 0.025f + Mathf.Sin(2f * phase) * 0.004f : 0f;
            visual.localPosition = new Vector3(shift, lift, 0f);
            visual.localRotation = Quaternion.Euler(0f, 0f, sway * 3.5f);
        }
    }
}
