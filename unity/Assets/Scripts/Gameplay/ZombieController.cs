using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class ZombieController : MonoBehaviour
    {
        public ZombieData Data { get; private set; }
        public int LaneIndex { get; private set; }
        public int CurrentHp { get; private set; }
        public int TraceId { get; private set; }
        /// <summary>Front of the symbol chain: the stroke that hits this zombie.</summary>
        public SymbolEntry CurrentSymbol => _chain.Count > 0 ? _chain[0] : null;
        public bool IsAlive { get; private set; }
        public bool IsPendingDeath { get; private set; }
        public bool ArmorDropped { get; private set; }
        public event Action<ZombieController> OnArmorDropped;

        public static bool HasArmor(ZombieType type)
        {
            return type == ZombieType.Conehead
                || type == ZombieType.Buckethead
                || type == ZombieType.Football
                || type == ZombieType.ScreenDoor
                || type == ZombieType.Newspaper;
        }

        public static int GetArmorBreakHp(ZombieData data)
        {
            if (data == null || !HasArmor(data.zombieType)) return 0;
            // Base unarmored body has 2 HP; armor breaks once remaining HP drops to <= 2.
            return Mathf.Min(2, Mathf.Max(1, data.maxHp - 1));
        }

        public static string GetArmorResourcePath(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Conehead: return "ArmorDrops/Armor_Cone";
                case ZombieType.Buckethead: return "ArmorDrops/Armor_Bucket";
                case ZombieType.Football: return "ArmorDrops/Armor_Helmet";
                case ZombieType.ScreenDoor: return "ArmorDrops/Armor_ScreenDoor";
                case ZombieType.Newspaper: return "ArmorDrops/Armor_Newspaper";
                default: return null;
            }
        }
        public int PendingIncomingDamage { get; private set; }
        public bool HasLethalPendingDamage => IsAlive && PendingIncomingDamage >= CurrentHp;
        public void AddPendingDamage(int amount) { if (amount > 0) PendingIncomingDamage += amount; }
        public void ClearPendingDamage(int amount) { if (amount > 0) PendingIncomingDamage = Mathf.Max(0, PendingIncomingDamage - amount); }
        public bool IsSubmerged => _submergeCycle != null && _submergeCycle.IsSubmerged;
        public bool PastDefense => _laneLayout != null && transform.position.x < _laneLayout.plantX;
        public bool CombatClosed { get; private set; }
        public bool IsTargetable => IsAlive && !IsPendingDeath && !IsSubmerged && !PastDefense && !CombatClosed;
        public bool IsSlowed => _slowTimer > 0f;
        public bool IsEating { get; private set; }
        internal const float ShroomReachSeconds = .34f;
        internal const float ChompSeconds = .55f;
        internal float ShroomBiteTime { get; private set; }
        internal float ShroomTargetX { get; private set; }
        public float VisualWalkSpeed => CombatClosed ? 1.1f * HouseEntry.Pace : _baseWalkSpeed * EffectiveSpeedMultiplier * _slowMultiplier;
        public bool IsWindingUp => _windupTimer > 0f;
        public bool IsNewspaperBroken => _newspaperBroken;
        public bool IsBalloonPopped => _balloonPopped;
        public bool IsOnPogo => Data.hops && !_lostPogo;
        public float HopPhase => Mathf.Repeat(_hopClock / Mathf.Max(.1f, Data.hopAirTime), 1f);
        public bool IsBungeeDropping => _dropTimer > 0f;
        public ZombieMovementTerrain RuntimeMovementTerrain => _runtimeTerrain;
        public bool IsImmuneToSplashAndMultiTarget => Data != null && Data.zombieType == ZombieType.ScreenDoor;
        public bool IsBoss => Data != null && (
            (Data.smashPhases != null && Data.smashPhases.Length > 0)
            || Data.zombieType == ZombieType.Gargantuar
            || Data.zombieType == ZombieType.BossShroomGargantuar
            || Data.zombieType == ZombieType.BossShark
            || Data.zombieType == ZombieType.BossFogGargantuar
            || Data.zombieType == ZombieType.BossZomboss);
        public float EffectiveSpeedMultiplier
        {
            get
            {
                if (Data == null) return 1f;
                if (Data.zombieType == ZombieType.Newspaper && _newspaperBroken) return NewspaperRageSpeed;
                return Data.speedMultiplier;
            }
        }

        public const float NewspaperRageSpeed = 1.8f;
        public const float BungeeDropSeconds = 0.5f;
        public const float PoolWallClimbDuration = 1.2f;
        public const float PoolWallClimbHeight = 0.95f;

        private LaneLayout _laneLayout;
        private float _wallClimbTimer;
        private float _wallClimbDuration = PoolWallClimbDuration;

        public bool IsClimbingWall => _wallClimbTimer > 0f;

        public void AttachLaneLayout(LaneLayout layout)
        {
            _laneLayout = layout;
        }

        public void StartPoolWallClimb(float duration = PoolWallClimbDuration)
        {
            _wallClimbDuration = Mathf.Max(0.2f, duration);
            _wallClimbTimer = _wallClimbDuration;
            EvaluateWallClimb(0f, _laneY, out float wy, out float tilt);
            var p = transform.position;
            p.y = wy;
            transform.position = p;
            transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        /// <summary>
        /// Pure trajectory evaluator for Map 3 & 4 right-wall climb entry:
        /// t=0 starts at baseLaneY + PoolWallClimbHeight tilted forward (-14 deg);
        /// t=1 lands smoothly at exact baseLaneY with tilt=0 deg and a subtle touchdown bounce.
        /// </summary>
        public static void EvaluateWallClimb(float normalizedT, float baseLaneY, out float worldY, out float tiltDeg)
        {
            float u = Mathf.Clamp01(normalizedT);
            float inv = 1f - u;
            float dropOffset = inv * inv * PoolWallClimbHeight;
            float bounce = u >= 0.85f ? Mathf.Sin(Mathf.Clamp01((u - 0.85f) / 0.15f) * Mathf.PI) * 0.06f : 0f;
            worldY = baseLaneY + dropOffset + bounce;
            tiltDeg = -14f * inv;
        }
        public const int ZombossPhaseHp = 13;
        public const float ZombossPhaseTransitionStunSeconds = 2.0f;
        public const float ZombossImpDropIntervalSeconds = 8.0f;
        public const float ZombossIceballIntervalSeconds = 10.0f;
        public const float ZombossFreezeDurationSeconds = 4.0f;

        public int BossPhase { get; private set; } = 1;
        public bool IsBossTransitionStunned => _zombossTransitionStun > 0f;

        public string[] GetSymbolChainIds()
        {
            var ids = new string[_chain.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = _chain[i] != null ? _chain[i].id : null;
            return ids;
        }

        public Vector3 HitPoint => transform.position + new Vector3(0f, 0.65f * (Data != null ? Data.visualScale : 1f), 0f);

        public event Action<ZombieController> OnDied;
        public event Action<ZombieController> OnReachedLoseLine;
        public event Action<ZombieController> OnThrowImpsTriggered;
        public event Action<ZombieController> OnSurfaced;
        public event Action<ZombieController> OnBungeeLanded;
        public event Action<ZombieController> OnBombCartExploded;
        public event Action<ZombieController> OnBossSmashExecuted;
        public event Action<ZombieController, int> OnZombossIceball;
        public event Action<ZombieController, int> OnZombossBungeeImp;

        const int MaxBadges = 3;

        private SpriteRenderer _bodyRenderer;
        private Animator _animator;
        private ZombieVisualView _faceView;
        private bool _faceHasSymbol;
        private Transform _badgeRoot;
        private readonly SpriteRenderer[] _badgeBg = new SpriteRenderer[MaxBadges];
        private readonly SpriteRenderer[] _badgeIcon = new SpriteRenderer[MaxBadges];
        private TextMesh _countdownText;

        private readonly List<SymbolEntry> _chain = new List<SymbolEntry>();
        private Func<ZombieController, SymbolEntry> _symbolProvider;

        private float _baseWalkSpeed;
        public float WalkAnimationRate { get; private set; } = 1f;
        private float _loseLineX;
        private float _slowMultiplier = 1f;
        private float _slowTimer = 0f;
        private ZombieFrost _frost;
        private float _hitFlashTimer = 0f;
        private float _symbolPopTimer = 0f;
        private bool _hasThrownImps = false;
        private float _laneY;
        internal float GroundY => _laneY;
        private float _hopClock;

        // eating
        private float _chompTimer;
        private bool _lostPogo;
        private float _vaultTimer;
        private float _vaultFromX, _vaultToX;

        // special zombie runtime state
        private bool _newspaperBroken;
        private bool _balloonPopped;
        private ZombieMovementTerrain _runtimeTerrain;
        private LaneTerrain _laneTerrain = LaneTerrain.Land;
        private SubmergeCycle _submergeCycle;
        internal string LastBreathSymbol { get; private set; }
        public float BreathTimeLeft => _submergeCycle?.TimeLeft ?? 0;
        internal bool SurfacingAtPad => LanePad && IsInPool && transform.position.x <= LanePad.RightEdge + .20f;
        private float _dropTimer;
        private float _dropStartY;
        private bool _bungeeDroppedImp;
        private bool _externalSymbolHidden;

        // boss
        private int _nextPhase;
        private float _windupTimer;
        private float _stunTimer;
        private float _smashWindupOverride;
        private float _zombossTransitionStun;
        private float _zombossImpTimer;
        private float _zombossIceballTimer;

        public void SetSmashWindupOverride(float seconds)
        {
            _smashWindupOverride = seconds;
        }

        PoolLilyPad LanePad => _laneTerrain == LaneTerrain.Water && _laneLayout && Data &&
            (Data.zombieType == ZombieType.DuckyTube || Data.zombieType == ZombieType.Snorkel)
            ? _laneLayout.Pads[LaneIndex] : null;
        // Use the leading foot on approach. The pad meets the bank on its left side.
        internal bool OnLilyPad => LanePad && transform.position.x >= _laneLayout.poolLeftX &&
            transform.position.x <= LanePad.RightEdge + .08f;
        internal float PadWeight
        {
            get
            {
                var pad = LanePad;
                if (!pad) return 0;
                float x = transform.position.x;
                float bank = Mathf.InverseLerp(_laneLayout.poolLeftX, _laneLayout.poolLeftX + .23f, x);
                float rim = Mathf.InverseLerp(pad.RightEdge + .08f, pad.RightEdge - .05f, x);
                return Mathf.SmoothStep(0,1,Mathf.Min(bank,rim));
            }
        }
        internal float PadHeight => OnLilyPad ? PadWeight * (LanePad.transform.position.y - _laneLayout.GetLaneY(LaneIndex)) : 0;
        public bool IsInPool => _laneTerrain == LaneTerrain.Water && _laneLayout != null &&
            transform.position.x >= _laneLayout.poolLeftX && transform.position.x <= _laneLayout.poolRightX && !OnLilyPad;

        // Walking uses the feet. A fatal forward fall can reach the water before the feet do.
        internal bool FallsInPool => _laneTerrain == LaneTerrain.Water && _laneLayout &&
            (RuntimeMovementTerrain == ZombieMovementTerrain.Water || Data.zombieType == ZombieType.Balloon) &&
            transform.position.x >= _laneLayout.poolLeftX && !OnLilyPad &&
            transform.position.x <= _laneLayout.poolRightX + .56f * Data.visualScale;
        internal bool WaterImpact { get; private set; }
        internal float PoolLandingX => Data && Data.zombieType == ZombieType.BossShark && _laneLayout
            ? _laneLayout.SharkCenterX(transform.position.x, Data.visualScale)
            : Mathf.Clamp(transform.position.x,
            _laneLayout.poolLeftX + .26f, _laneLayout.poolRightX - .34f);

        public void SetLaneTerrain(LaneTerrain terrain, LaneLayout layout = null)
        {
            _laneTerrain = terrain;
            if (layout != null) AttachLaneLayout(layout);
            SyncSnorkelWater();
        }

        private void SyncSnorkelWater()
        {
            if (Data == null || Data.zombieType != ZombieType.Snorkel) return;
            bool canDive = IsInPool && !SurfacingAtPad;
            if (canDive == (_submergeCycle != null)) return;
            bool rising = IsSubmerged && (SurfacingAtPad || OnLilyPad);
            _submergeCycle = canDive ? new SubmergeCycle(SubmergeCycle.SnorkelSubmergeSeconds,
                SubmergeCycle.SnorkelSurfaceSeconds, startSubmerged:true) : null;
            if (rising)
            {
                ChangeBreathSymbol();
                OnSurfaced?.Invoke(this);
            }
            UpdateSymbolVisibility();
        }

        private void ChangeBreathSymbol()
        {
            // Replace the visible slot without counting a hit or consuming the queued symbols.
            if (_symbolProvider == null) return;
            SymbolEntry next = null;
            for (int i=0;i<16;i++)
            {
                var candidate = _symbolProvider(this);
                if (candidate == null) break;
                if (candidate.id == CurrentSymbol?.id) continue;
                next = candidate;
                if (candidate.id != LastBreathSymbol) break;
            }
            if (next == null) return;
            LastBreathSymbol = next.id;
            if (_chain.Count == 0) _chain.Add(next);
            else _chain[0] = next;
            RefreshBadges();
        }

        public void SetExternalSymbolHidden(bool hidden)
        {
            if (_externalSymbolHidden == hidden) return;
            _externalSymbolHidden = hidden;
            UpdateSymbolVisibility();
        }

        public bool IsSymbolVisible => IsTargetable && !_externalSymbolHidden;

        public void StartBungeeDrop(float dropHeight = 3.0f)
        {
            _dropTimer = BungeeDropSeconds;
            _dropStartY = _laneY + dropHeight;
            var p = transform.position;
            p.y = _dropStartY;
            transform.position = p;
        }

        public void StepSpecialTimersForTest(float dt)
        {
            if (!IsAlive) return;
            SyncSnorkelWater();
            if (_submergeCycle != null && (Data.zombieType != ZombieType.BossShark || !_laneLayout || IsInPool))
            {
                bool prevSub = _submergeCycle.IsSubmerged;
                _submergeCycle.Step(dt, out bool justSurfaced);
                if (prevSub != _submergeCycle.IsSubmerged)
                {
                    UpdateSymbolVisibility();
                }
                if (justSurfaced)
                {
                    if (Data.zombieType == ZombieType.Snorkel) ChangeBreathSymbol();
                    OnSurfaced?.Invoke(this);
                }
            }
            if (_dropTimer > 0f)
            {
                _dropTimer = Mathf.Max(0f, _dropTimer - dt);
                float u = 1f - (_dropTimer / BungeeDropSeconds);
                var p = transform.position;
                p.y = Mathf.Lerp(_dropStartY, _laneY, u);
                transform.position = p;
                if (_dropTimer <= 0f && !_bungeeDroppedImp)
                {
                    _bungeeDroppedImp = true;
                    OnBungeeLanded?.Invoke(this);
                }
            }
            if (Data != null && Data.zombieType == ZombieType.BossZomboss)
            {
                if (_zombossTransitionStun > 0f)
                {
                    _zombossTransitionStun = Mathf.Max(0f, _zombossTransitionStun - dt);
                }
                else
                {
                    _zombossImpTimer -= dt;
                    if (_zombossImpTimer <= 0f)
                    {
                        _zombossImpTimer += ZombossImpDropIntervalSeconds;
                        int impLane = UnityEngine.Random.Range(0, _laneLayout != null ? _laneLayout.ActiveLaneCount : LaneLayout.StandardLaneCount);
                        OnZombossBungeeImp?.Invoke(this, impLane);
                    }

                    _zombossIceballTimer -= dt;
                    if (_zombossIceballTimer <= 0f)
                    {
                        _zombossIceballTimer += ZombossIceballIntervalSeconds;
                        int freezeLane = UnityEngine.Random.Range(0, _laneLayout != null ? _laneLayout.ActiveLaneCount : LaneLayout.StandardLaneCount);
                        OnZombossIceball?.Invoke(this, freezeLane);
                    }
                }
            }
        }

        private void UpdateSymbolVisibility()
        {
            bool show = IsSymbolVisible;
            if (_badgeRoot != null) _badgeRoot.gameObject.SetActive(show);
            if (_faceView != null) _faceView.SetSymbolVisibility(show);
        }

        private static Sprite _circleBadgeSprite;

        public void Initialize(
            ZombieData data,
            int laneIndex,
            float baseWalkSpeed,
            float loseLineX,
            int sortingOrder,
            SymbolEntry initialSymbol,
            Func<ZombieController, SymbolEntry> symbolProvider = null)
        {
            Data = data;
            PendingIncomingDamage = 0;
            TraceId = GameplayTrace.NextId();
            LaneIndex = laneIndex;
            CurrentHp = data.maxHp;
            _baseWalkSpeed = baseWalkSpeed;
            _loseLineX = loseLineX;
            _symbolProvider = symbolProvider;
            IsAlive = true;
            CombatClosed = false;
            IsPendingDeath = false;
            ArmorDropped = false;
            _newspaperBroken = false;
            _balloonPopped = false;
            _bungeeDroppedImp = false;
            _dropTimer = 0f;
            _externalSymbolHidden = false;
            BossPhase = 1;
            _zombossTransitionStun = 0f;
            _zombossImpTimer = ZombossImpDropIntervalSeconds;
            _zombossIceballTimer = ZombossIceballIntervalSeconds;
            _runtimeTerrain = data != null ? data.movementTerrain : ZombieMovementTerrain.Land;
            _submergeCycle = null;
            LastBreathSymbol = null;
            SyncSnorkelWater();
            if (data != null && data.zombieType == ZombieType.BossShark)
            {
                _submergeCycle = new SubmergeCycle(SubmergeCycle.SharkSubmergeSeconds, SubmergeCycle.SharkSurfaceSeconds, startSubmerged: false);
            }
            _laneY = transform.position.y;
            _hopClock = UnityEngine.Random.Range(0f, 0.3f);

            transform.localScale = Vector3.one * data.visualScale;

            if (data.motionRig != null)
            {
                _faceView = gameObject.AddComponent<RigZombieView>();
                _faceView.Initialize(data, sortingOrder);
                _bodyRenderer = _faceView.Body;
            }
            else if (data.animatedVisualPrefab != null)
            {
                _faceView = gameObject.AddComponent<AnimatedZombieView>();
                _faceView.Initialize(data, sortingOrder);
                _bodyRenderer = _faceView.Body;
            }
            else if (data.bakedVisuals != null)
            {
                _faceView = gameObject.AddComponent<BakedZombieView>();
                _faceView.Initialize(data, sortingOrder);
                _bodyRenderer = _faceView.Body;
            }
            else if (data.faceVisualPrefab != null)
            {
                _faceView = gameObject.AddComponent<ZombieFaceView>();
                _faceView.Initialize(data, sortingOrder);
                _bodyRenderer = _faceView.Body;
            }
            else
            {
                _bodyRenderer = GetComponent<SpriteRenderer>();
                if (_bodyRenderer == null) _bodyRenderer = gameObject.AddComponent<SpriteRenderer>();
                _bodyRenderer.sprite = data.defaultSprite;
                _bodyRenderer.sortingOrder = sortingOrder;
                _animator = GetComponent<Animator>();
                if (_animator == null) _animator = gameObject.AddComponent<Animator>();
                _animator.runtimeAnimatorController = data.animatorController;
            }

            if (Application.isPlaying)
                ZombieGroundShadow.Attach(this, sortingOrder);
            BuildSymbolBadges(sortingOrder + 5);
            _chain.Clear();
            if (initialSymbol != null) _chain.Add(initialSymbol);
            RefillChain(Mathf.Max(1, data.symbolChainLength));
            GameplayTrace.Record(new GameplayTrace.Entry { kind = "zombie_spawn", after = GameplayTrace.Snapshot(this) });
        }

        // ---------------- symbol chain ----------------

        private void BuildSymbolBadges(int sortingOrder)
        {
            _badgeRoot = new GameObject("SymbolChain").transform;
            _badgeRoot.SetParent(transform, false);
            Vector2 offset = _faceView != null ? _faceView.QueueOffset : Data.symbolOffset;
            _badgeRoot.localPosition = new Vector3(offset.x, offset.y, 0f);

            for (int i = 0; i < MaxBadges; i++)
            {
                var badge = new GameObject("Badge" + i);
                badge.transform.SetParent(_badgeRoot, false);
                _badgeBg[i] = badge.AddComponent<SpriteRenderer>();
                _badgeBg[i].sprite = GetOrCreateCircleBadgeSprite();
                _badgeBg[i].sortingOrder = sortingOrder + (MaxBadges - i) * 2;

                var icon = new GameObject("Icon");
                icon.transform.SetParent(badge.transform, false);
                icon.transform.localScale = Vector3.one * 0.42f;
                _badgeIcon[i] = icon.AddComponent<SpriteRenderer>();
                _badgeIcon[i].sortingOrder = _badgeBg[i].sortingOrder + 1;
            }
        }

        private void RefillChain(int length)
        {
            if (_symbolProvider == null) { RefreshBadges(); return; }
            int target = Mathf.Clamp(Mathf.Min(length, CurrentHp), 1, MaxBadges);
            int guard = 0;
            while (_chain.Count < target && guard++ < 12)
            {
                var s = _symbolProvider(this);
                if (s == null) break;
                // avoid the same symbol twice in a row inside one chain
                if (_chain.Count > 0 && _chain[_chain.Count - 1] == s && guard < 8) continue;
                _chain.Add(s);
            }
            RefreshBadges();
        }

        private void RefreshBadges()
        {
            _symbolPopTimer = 0.22f;
            _faceHasSymbol = _faceView != null && _faceView.SetSymbol(CurrentSymbol != null ? CurrentSymbol.id : null);
            for (int i = 0; i < MaxBadges; i++)
            {
                // Show only the current symbol. Face prefabs render it themselves;
                // legacy sprites retain one fallback badge, with no queued previews.
                bool on = i == 0 && !_faceHasSymbol && i < _chain.Count && _chain[i] != null;
                _badgeBg[i].gameObject.SetActive(on);
                if (!on) continue;
                _badgeIcon[i].sprite = _chain[i].icon;
            }
            LayoutBadges(0.64f);
            UpdateSymbolVisibility();
        }

        private void LayoutBadges(float frontScale)
        {
            for (int i = 0; i < MaxBadges; i++)
            {
                if (_badgeBg[i] == null) continue;
                float sc = i == 0 ? frontScale : (_faceView != null ? _faceView.QueueScale : 0.44f);
                _badgeBg[i].transform.localScale = Vector3.one * sc;
                _badgeBg[i].transform.localPosition = i == 0 ? Vector3.zero : new Vector3(0.38f + (i - 1) * 0.42f, -0.06f, 0f);
                if (_faceHasSymbol && i > 0)
                    _badgeBg[i].transform.localPosition = new Vector3((i - 1 - (_chain.Count - 2) * 0.5f) * 0.42f, 0f, 0f);
                Color bg = IsWindingUp ? new Color(1f, 0.55f, 0.5f, 0.95f) : new Color(1f, 1f, 1f, i == 0 ? 0.92f : 0.7f);
                _badgeBg[i].color = bg;
                _badgeIcon[i].color = new Color(1f, 1f, 1f, i == 0 ? 1f : 0.75f);
            }
        }

        /// <summary>Subtle neutral pop pulse when player draws a symbol whose target already has lethal pending damage.</summary>
        public void TriggerNeutralPulse()
        {
            _symbolPopTimer = Mathf.Max(_symbolPopTimer, 0.18f);
        }

        public float SymbolPopTimer => _symbolPopTimer;

        /// <summary>Legacy API: replaces the whole chain with one symbol.</summary>
        public void SetSymbol(SymbolEntry symbol)
        {
            _chain.Clear();
            if (symbol != null) _chain.Add(symbol);
            RefreshBadges();
        }

        /// <summary>
        /// Deal damage. A non-null <paramref name="nextSymbolProvider"/> means the hit came from a drawn
        /// symbol: it pops the front of the chain (refilled when empty). Null = plain damage (auto
        /// peas, splash, bombs) that leaves the chain alone.
        /// </summary>
        public bool TakeDamageImmediate(int amount, Func<ZombieController, SymbolEntry> nextSymbolProvider, bool deferDeathUntilVisualHit)
        {
            if (!IsTargetable || amount <= 0) return false;

            if (deferDeathUntilVisualHit && CurrentHp - amount <= 0)
            {
                ShowImpact(amount, nextSymbolProvider != null);
                if (_faceView != null) _faceView.BeginPendingDeath();
                CurrentHp = 0;
                IsPendingDeath = true;
                _hitFlashTimer = 0.14f;
                _chain.Clear();
                RefreshBadges();
                if (_badgeRoot != null) _badgeRoot.gameObject.SetActive(false);
                if (_countdownText != null) _countdownText.gameObject.SetActive(false);
                return true;
            }

            return TakeDamage(amount, nextSymbolProvider);
        }

        public void CompletePendingDeath()
        {
            if (!IsAlive || !IsPendingDeath) return;
            Die();
        }

        public bool TakeDamage(int amount, Func<ZombieController, SymbolEntry> nextSymbolProvider)
        {
#if UNITY_EDITOR
            var before = GameplayTrace.Snapshot(this);
#endif
            bool killed = ApplyDamage(amount, nextSymbolProvider);
#if UNITY_EDITOR
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "damage_applied", damage = amount, before = before, after = GameplayTrace.Snapshot(this),
                source = nextSymbolProvider != null ? "drawn_symbol" : "plain_damage"
            });
#endif
            return killed;
        }

        private void ShowImpact(int amount, bool direct)
        {
            WaterImpact = IsInPool || (amount >= CurrentHp && FallsInPool);
            if (_faceView == null) return;
            _faceView.DropHead();
            // Legacy sprites bake the equipment into every pose. Keep the old head snapshot
            // but switch to the corresponding clean layers before detaching equipment.
            if (Data.damagedBody && (_faceView is BakedZombieView || _faceView is ZombieFaceView))
            {
                var oldBody = _faceView.Body;
                var group = oldBody.GetComponentInParent<UnityEngine.Rendering.SortingGroup>();
                int order = group ? group.sortingOrder : oldBody.sortingOrder;
                foreach (var layer in oldBody.GetComponentsInChildren<SpriteRenderer>(true))
                    layer.forceRenderingOff = true;
                if (_faceView is ZombieFaceView original)
                    foreach (var face in original.FaceSymbols.faces)
                        if (face.renderer) face.renderer.forceRenderingOff = true;
                _faceView = gameObject.AddComponent<RigZombieView>();
                _faceView.Initialize(Data,order);
                _bodyRenderer = _faceView.Body;
                _bodyRenderer.color = oldBody.color;
                _faceView.SetSymbol(CurrentSymbol?.id);
                _faceView.SetSymbolVisibility(IsSymbolVisible);
                _faceView.SetWalking(!IsEating);
            }
            if (Data.breakParts == null || Data.breakParts.Length == 0) return;
            if (!TryGetComponent<ZombieBreakParts>(out var effects))
                effects = gameObject.AddComponent<ZombieBreakParts>();
            effects.Apply(this, _faceView, amount, direct);
        }

        private bool ApplyDamage(int amount, Func<ZombieController, SymbolEntry> nextSymbolProvider)
        {
            if (!IsTargetable || amount <= 0) return false;

            // Snapshot the OLD face before HP, state or symbol changes. Plain splash
            // also drops one head; rejected/zero damage and pending deaths never do.
            ShowImpact(amount, nextSymbolProvider != null);

            // Special first-hit transitions (direct drawn strokes)
            if (nextSymbolProvider != null && Data != null)
            {
                if (Data.zombieType == ZombieType.Newspaper && !_newspaperBroken)
                {
                    _newspaperBroken = true;
                }
                else if (Data.zombieType == ZombieType.Balloon && !_balloonPopped)
                {
                    _balloonPopped = true;
                    _runtimeTerrain = (_laneTerrain == LaneTerrain.Water)
                        ? ZombieMovementTerrain.Water
                        : ZombieMovementTerrain.Land;
                }
            }

            CurrentHp -= amount;
            _hitFlashTimer = 0.14f;

            // L3: Armor drop when armor HP reaches 0 (CurrentHp <= GetArmorBreakHp).
            // Drops at most once, swaps Conehead/Buckethead/Football body to unarmored sprite while preserving symbol/speed/HP.
            if (!ArmorDropped && Data != null && HasArmor(Data.zombieType) && CurrentHp <= GetArmorBreakHp(Data))
            {
                ArmorDropped = true;
                // Articulated zombies already detach their own equipment at the damage thresholds.
                if (!(_faceView is RigZombieView))
                {
                    string resPath = GetArmorResourcePath(Data.zombieType);
                    Sprite armorSprite = !string.IsNullOrEmpty(resPath) ? Resources.Load<Sprite>(resPath) : null;
                    int baseSort = (_faceView != null && _faceView.Body != null) ? _faceView.Body.sortingOrder : ((LaneIndex + 1) * 20 + 2);
                    int armorSort = baseSort + 14;
                    if (armorSprite != null)
                    {
                        FallingArmorPiece.Spawn(armorSprite, transform.position + Vector3.up * 1.15f, armorSort);
                    }
                    if (CurrentHp > 0 && _faceView != null
                        && (Data.zombieType == ZombieType.Conehead || Data.zombieType == ZombieType.Buckethead || Data.zombieType == ZombieType.Football))
                    {
                        _faceView.SwapToUnarmoredBody();
                    }
                }
                OnArmorDropped?.Invoke(this);
            }

            if (CurrentHp <= 0)
            {
                Die();
                return true;
            }

            // Dr. Zomboss 2-phase transition (26 = 13 + 13): 2s immobile stun and reset smash phase for Phase 2
            if (Data != null && Data.zombieType == ZombieType.BossZomboss && BossPhase == 1 && CurrentHp <= ZombossPhaseHp)
            {
                BossPhase = 2;
                _zombossTransitionStun = ZombossPhaseTransitionStunSeconds;
                _nextPhase = 0;
                _windupTimer = 0f;
                if (_countdownText != null) _countdownText.gameObject.SetActive(false);
            }

            if (Data.canThrowImps && !_hasThrownImps && CurrentHp < Data.throwHpThreshold)
            {
                _hasThrownImps = true;
                if (_faceView != null) _faceView.RemovePassenger();
                if (_animator != null) _animator.SetTrigger("Throw");
                OnThrowImpsTriggered?.Invoke(this);
            }

            if (nextSymbolProvider != null)
            {
                _symbolProvider = nextSymbolProvider;
                if (_chain.Count > 0) _chain.RemoveAt(0);

                if (IsWindingUp && _chain.Count == 0) { Parry(); return false; }
                if (_chain.Count == 0) RefillChain(Data.symbolChainLength);
            }

            // trim queued symbols that the remaining HP can no longer absorb
            while (_chain.Count > Mathf.Max(1, CurrentHp) && !IsWindingUp) _chain.RemoveAt(_chain.Count - 1);

            TryStartSmashPhase();
            RefreshBadges();
            return false;
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (!IsAlive || CombatClosed || duration <= 0f) return;
            _slowMultiplier = Mathf.Min(_slowMultiplier, speedMultiplier);
            _slowTimer = duration;
            if (!_frost)
            {
                _frost = ZombieFrost.Create(this);
                Debug.Log($"[Frost] created lane={LaneIndex} view={_faceView?.GetType().Name ?? "Sprite"} renderers={_frost.RendererCount} maxOrder={_frost.MaxOrder}");
            }
            _frost.Refresh();
            if (_faceView is RigZombieView rig) rig.FrostTint = _frost.Tick();
        }

        private void ClearSlow()
        {
            _slowTimer = 0f;
            _slowMultiplier = 1f;
            if (!_frost) return;
            _frost.gameObject.SetActive(false);
            if (_bodyRenderer) _bodyRenderer.color = Color.white;
            if (_faceView is AnimatedZombieView animated) animated.Animation.FrostTint = Color.white;
            if (_faceView is RigZombieView rig) rig.FrostTint = Color.white;
        }

        private void Die()
        {
            ClearSlow();
            ActiveThrow = null;
            IsAlive = false;
            PendingIncomingDamage = 0;
            if (Data.hops)
            {
                transform.position = new Vector3(transform.position.x, _laneY, transform.position.z);
                transform.localScale = Vector3.one * Data.visualScale;
            }
            transform.localRotation = Quaternion.identity;
            if (_badgeRoot != null) _badgeRoot.gameObject.SetActive(false);
            if (_countdownText != null) _countdownText.gameObject.SetActive(false);
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.SetTrigger("Die");
            }
            if (_faceView != null) _faceView.PlayDeath();
            if (Data != null && Data.zombieType == ZombieType.BombCart)
            {
                OnBombCartExploded?.Invoke(this);
            }
            OnDied?.Invoke(this);
            if (Application.isPlaying) Destroy(gameObject, 2.2f);
        }

        // ---------------- boss smash phases ----------------

        private void TryStartSmashPhase()
        {
            if (Data.smashPhases == null || _nextPhase >= Data.smashPhases.Length || IsWindingUp || IsBossTransitionStunned) return;
            float hpFraction;
            if (Data.zombieType == ZombieType.BossZomboss)
            {
                float phaseHp = BossPhase == 1 ? (CurrentHp - ZombossPhaseHp) : CurrentHp;
                hpFraction = phaseHp / ZombossPhaseHp;
            }
            else
            {
                hpFraction = (float)CurrentHp / Data.maxHp;
            }
            if (hpFraction > Data.smashPhases[_nextPhase]) return;
            _nextPhase++;

            _windupTimer = _smashWindupOverride > 0f ? _smashWindupOverride : Data.smashWindupSeconds;
            _chain.Clear();
            int guard = 0;
            while (_chain.Count < 3 && guard++ < 20 && _symbolProvider != null)
            {
                var s = _symbolProvider(this);
                if (s != null && (_chain.Count == 0 || _chain[_chain.Count - 1] != s)) _chain.Add(s);
            }
            if (_animator != null) _animator.SetTrigger("Throw");
            if (_countdownText == null) BuildCountdown();
            _countdownText.gameObject.SetActive(true);
            if (JuiceManager.Instance != null)
                JuiceManager.Instance.SpawnFloatingPopup(HitPoint + Vector3.up * 1.2f, "VẼ NHANH ĐỂ ĐỠ!", new Color(1f, 0.35f, 0.25f), 52);
            RefreshBadges();
        }

        private void BuildCountdown()
        {
            var go = new GameObject("SmashCountdown");
            go.transform.SetParent(transform, false);
            Vector2 offset = _faceView != null ? _faceView.QueueOffset : Data.symbolOffset;
            float y = offset.y + 0.75f;
            if (_faceView != null)
            {
                float topLimit = (2.15f - transform.position.y) / Mathf.Max(0.01f, transform.lossyScale.y);
                if (y > topLimit) { y = topLimit; offset.x -= 0.8f; }
            }
            go.transform.localPosition = new Vector3(offset.x, y, 0f);
            _countdownText = go.AddComponent<TextMesh>();
            _countdownText.characterSize = 0.1f;
            _countdownText.fontSize = 64;
            _countdownText.anchor = TextAnchor.MiddleCenter;
            _countdownText.fontStyle = FontStyle.Bold;
            _countdownText.color = new Color(1f, 0.3f, 0.2f);
            go.GetComponent<MeshRenderer>().sortingOrder = 420;
        }

        private void Parry()
        {
            _windupTimer = 0f;
            _stunTimer = 1.6f;
            var pushed = transform.position + Vector3.right * 0.5f;
            if (Data.zombieType == ZombieType.BossShark && _laneLayout)
                pushed.x = Mathf.Min(pushed.x, _laneLayout.SharkCenterX(_laneLayout.poolRightX, Data.visualScale));
            transform.position = pushed;
            if (_countdownText != null) _countdownText.gameObject.SetActive(false);
            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.SpawnFloatingPopup(HitPoint + Vector3.up * 0.8f, "ĐỠ ĐƯỢC!", new Color(0.5f, 1f, 0.4f), 60);
                JuiceManager.Instance.Shake(0.1f);
            }
            RefillChain(Data.symbolChainLength);
        }

        internal GargantuarThrow ActiveThrow { get; private set; }

        private void Smash()
        {
            _windupTimer = 0f;
            if (_countdownText != null) _countdownText.gameObject.SetActive(false);
            var victim = SupportPlant.FindNearestAhead(LaneIndex, transform.position.x, 2.4f);
            if (victim != null) victim.Kill();
            else if (Data.zombieType == ZombieType.Gargantuar)
            {
                var target = SupportPlant.PickThrowTarget(gameObject);
                if (target) ActiveThrow = new GargantuarThrow(target);
            }
            else transform.position += Vector3.left;
            if (ActiveThrow == null && JuiceManager.Instance != null)
            {
                JuiceManager.Instance.Shake(0.14f);
                JuiceManager.Instance.SpawnFloatingPopup(transform.position + Vector3.up * 0.5f, "RẦM!", new Color(0.9f, 0.85f, 0.8f), 70);
            }
            if (Data.spawnSfx != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(Data.spawnSfx);
            OnBossSmashExecuted?.Invoke(this);
            _chain.Clear();
            RefillChain(Data.symbolChainLength);
        }

        // ---------------- update ----------------

        private void Update()
        {
            if (!IsAlive || CombatClosed) return;
            if (PastDefense && !IsPendingDeath) { CheckLoseLine(); return; }
            if (!IsEating) ShroomBiteTime = 0f;
            IsEating = false;
            if (_faceView != null) _faceView.SetWalking(false);

            if (_slowTimer > 0f)
            {
                _slowTimer -= Time.deltaTime;
                if (_slowTimer <= 0f) _slowMultiplier = 1f;
            }
            var frostTint = _frost && _frost.gameObject.activeSelf ? _frost.Tick() : Color.white;
            if (_faceView is AnimatedZombieView animated) animated.Animation.FrostTint = frostTint;
            if (_hitFlashTimer > 0f) _hitFlashTimer -= Time.deltaTime;

            if (_bodyRenderer != null)
            {
                if (_hitFlashTimer > 0f) _bodyRenderer.color = new Color(1f, 0.7f, 0.7f, 1f);
                else if (IsWindingUp) _bodyRenderer.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.5f), Mathf.PingPong(Time.time * 4f, 1f));
                else _bodyRenderer.color = frostTint;
            }

            if (_faceView is RigZombieView rig)
            {
                rig.FrostTint = frostTint;
                rig.UseCombatTint = _hitFlashTimer > 0f || IsWindingUp;
            }

            StepSpecialTimersForTest(Time.deltaTime);
            if (_dropTimer > 0f) return;
            // The Imp's controller sits at its landing spot while the rig draws the flight.
            if (_faceView is RigZombieView imp && imp.IsShroomImpAirborne) return;

            UpdateBadgeAnim();

            if (ActiveThrow != null)
            {
                if (IsPendingDeath || !ActiveThrow.Tick(Time.deltaTime)) ActiveThrow = null;
                return;
            }

            // boss windup / stun freeze movement
            if (IsWindingUp)
            {
                _windupTimer -= Time.deltaTime;
                if (_countdownText != null) _countdownText.text = Mathf.CeilToInt(_windupTimer).ToString();
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 30f) * 2f);
                if (_windupTimer <= 0f) Smash();
                return;
            }
            if (_stunTimer > 0f || _zombossTransitionStun > 0f) { if (_stunTimer > 0f) _stunTimer -= Time.deltaTime; transform.localRotation = Quaternion.Euler(0f, 0f, 6f); return; }

            float speed = _baseWalkSpeed * EffectiveSpeedMultiplier * _slowMultiplier;
            bool hopping = Data.hops && !_lostPogo;
            if (Data.hops && !hopping) speed = _baseWalkSpeed * Data.walkSpeedMultiplier * _slowMultiplier;
            WalkAnimationRate = speed / Mathf.Max(0.01f, _baseWalkSpeed);
            if (_animator != null) _animator.speed = WalkAnimationRate;

            // pogo vault in progress
            if (_vaultTimer > 0f)
            {
                _vaultTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(_vaultTimer / 0.7f);
                var vp = transform.position;
                vp.x = Mathf.Lerp(_vaultFromX, _vaultToX, u);
                vp.y = _laneY + Mathf.Sin(u * Mathf.PI) * 1.3f;
                transform.position = vp;
                if (_vaultTimer <= 0f) { _lostPogo = true; vp.y = _laneY; transform.position = vp; transform.localScale = Vector3.one * Data.visualScale; }
                CheckLoseLine();
                return;
            }

            // Support planting is disabled in the shipped scene. If enabled, blockers
            // can be bitten, but animator-based zombies keep walking in place without an Eat state.
            // Pending-death zombies no longer bite.
            var blocker = IsPendingDeath ? null : SupportPlant.FindBlocking(LaneIndex, transform.position.x);
            if (blocker != null)
            {
                if (hopping)
                {
                    // PvZ pogo: vaults over the first plant, then walks without the stick
                    _vaultTimer = 0.7f;
                    _vaultFromX = transform.position.x;
                    _vaultToX = blocker.transform.position.x - 0.55f;
                    return;
                }
                float biteTime = Time.deltaTime;
                if (Data.zombieType == ZombieType.BossShroomGargantuar)
                {
                    IsEating = true;
                    ShroomTargetX = transform.InverseTransformPoint(blocker.transform.position).x;
                    ShroomBiteTime += biteTime;
                    biteTime = Mathf.Min(biteTime, ShroomBiteTime - ShroomReachSeconds);
                    if (biteTime <= 0f) { _chompTimer = 0; return; }
                }
                blocker.TakeBite(Data.biteDps * biteTime, this);
                if (CombatClosed) return;
                IsEating = true;
                _chompTimer -= biteTime;
                if (_chompTimer <= 0f)
                {
                    _chompTimer = Data.zombieType == ZombieType.BossShroomGargantuar
                        ? _chompTimer + ChompSeconds : ChompSeconds;
                    blocker.PlayChomp();
                }
                transform.localRotation = _faceView is AnimatedZombieView || _faceView is RigZombieView ? Quaternion.identity
                    : Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 14f) * 4f);
                return;
            }
            transform.localRotation = Quaternion.identity;

            if (hopping) UpdateHop(speed);
            else
            {
                var pos = transform.position + Vector3.left * (speed * Time.deltaTime);
                if (_laneLayout != null && _laneLayout.ActiveMapIndex == 5)
                {
                    _laneY = _laneLayout.GetLaneFeetY(LaneIndex, pos.x);
                    pos.y = _laneY;
                }
                if (_wallClimbTimer > 0f)
                {
                    _wallClimbTimer = Mathf.Max(0f, _wallClimbTimer - Time.deltaTime);
                    float u = 1f - (_wallClimbTimer / Mathf.Max(0.01f, _wallClimbDuration));
                    EvaluateWallClimb(u, _laneY, out float wy, out float tilt);
                    pos.y = wy;
                    transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }
                transform.position = pos;
                SyncSnorkelWater();
                if (_faceView != null) _faceView.SetWalking(true);
            }
            CheckLoseLine();
        }

        public void CheckLoseLine()
        {
            if (!IsAlive || IsPendingDeath || CombatClosed) return;
            if (PastDefense || transform.position.x <= _loseLineX)
            {
                GameplayTrace.Record(new GameplayTrace.Entry { kind = "lose_line", before = GameplayTrace.Snapshot(this) });
                EndCombat(true);
                OnReachedLoseLine?.Invoke(this);
            }
        }

        internal void EndCombat(bool entering)
        {
            ClearSlow();
            ActiveThrow = null;
            CombatClosed = true;
            IsEating = false;
            PendingIncomingDamage = 0;
            UpdateSymbolVisibility();
            if (_countdownText) _countdownText.gameObject.SetActive(false);
            if (_faceView) _faceView.SetWalking(entering);
            if (!entering) return;
            _submergeCycle = null;
            _lostPogo = true;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * Data.visualScale;
        }

        internal float EntryProgress { get; private set; }
        internal void ApproachHouse(Vector3 point, float progress)
        {
            EntryProgress = progress;
            transform.position = point;
            _laneY = point.y;
        }

        private void UpdateBadgeAnim()
        {
            if (_faceView != null)
            {
                _symbolPopTimer = Mathf.Max(0f, _symbolPopTimer - Time.deltaTime);
                _faceView.SetFeedback(IsWindingUp, transform.position.x < _loseLineX + 2.6f, _symbolPopTimer / 0.22f);
            }
            if (_badgeBg[0] == null || !_badgeBg[0].gameObject.activeSelf) return;
            bool inDanger = transform.position.x < _loseLineX + 2.6f;
            float front = 0.64f;
            if (_symbolPopTimer > 0f)
            {
                _symbolPopTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_symbolPopTimer / 0.22f);
                front = Mathf.Lerp(0.88f, 0.64f, Ease.OutBack(t));
            }
            else if (inDanger || IsWindingUp)
            {
                front = 0.64f + Mathf.Sin(Time.time * 10f) * 0.06f;
            }
            _badgeBg[0].transform.localScale = Vector3.one * front;
            if (inDanger && !IsWindingUp && _symbolPopTimer <= 0f) _badgeBg[0].color = new Color(1f, 0.78f, 0.78f, 0.95f);
        }

        // PvZ pogo: bounces continuously (no resting on the ground), moving forward at a constant
        // pace; quick squash at each stick contact, slight stretch at the top of the bounce.
        private void UpdateHop(float speed)
        {
            float air = Mathf.Max(0.1f, Data.hopAirTime);
            float slowStretch = 1f / Mathf.Max(0.2f, _slowMultiplier);
            _hopClock += Time.deltaTime / slowStretch;
            float u = (_hopClock % air) / air;

            Vector3 pos = transform.position;
            pos.x -= speed * Time.deltaTime;
            pos.y = _laneY + 4f * Data.hopHeight * u * (1f - u);
            transform.position = pos;

            float s = Data.visualScale;
            float contact = Mathf.Max(0f, 1f - Mathf.Min(u, 1f - u) / 0.12f);
            float squash = contact * 0.12f - (1f - contact) * 0.03f;
            transform.localScale = new Vector3(s * (1f + squash), s * (1f - squash), 1f);
        }

        private static Sprite GetOrCreateCircleBadgeSprite()
        {
            if (_circleBadgeSprite != null) return _circleBadgeSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float outerR = size * 0.48f;
            float innerR = size * 0.42f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    if (d <= innerR) tex.SetPixel(x, y, Color.white);
                    else if (d <= outerR) tex.SetPixel(x, y, new Color(0.15f, 0.15f, 0.15f, 0.95f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            _circleBadgeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleBadgeSprite;
        }
    }
}
