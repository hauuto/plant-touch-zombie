using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public enum SupportPlantKind { Hero, Sunflower, WallNut, Peashooter, CherryBomb }

    public class SupportPlantSpec
    {
        public SupportPlantKind kind;
        public string nameVi;
        public int cost;
        public float cooldown;
        public float maxHp; // in "bite-seconds" of a basic zombie
    }

    public static class SupportPlantCatalog
    {
        static readonly Dictionary<SupportPlantKind, SupportPlantSpec> Specs = new Dictionary<SupportPlantKind, SupportPlantSpec>
        {
            { SupportPlantKind.Hero,       new SupportPlantSpec { kind = SupportPlantKind.Hero,       nameVi = "Cây chính",   cost = 0,   cooldown = 0f,  maxHp = 12f } },
            { SupportPlantKind.Sunflower,  new SupportPlantSpec { kind = SupportPlantKind.Sunflower,  nameVi = "Hướng dương", cost = 50,  cooldown = 7.5f, maxHp = 4f } },
            { SupportPlantKind.Peashooter, new SupportPlantSpec { kind = SupportPlantKind.Peashooter, nameVi = "Đậu bắn",     cost = 100, cooldown = 7.5f, maxHp = 4f } },
            { SupportPlantKind.WallNut,    new SupportPlantSpec { kind = SupportPlantKind.WallNut,    nameVi = "Hạt dẻ",      cost = 50,  cooldown = 20f, maxHp = 40f } },
            { SupportPlantKind.CherryBomb, new SupportPlantSpec { kind = SupportPlantKind.CherryBomb, nameVi = "Bom anh đào", cost = 150, cooldown = 35f, maxHp = 999f } },
        };

        public static SupportPlantSpec Get(SupportPlantKind k) => Specs[k];

        /// <summary>Seed packets unlock as levels progress (PvZ adventure style).</summary>
        public static List<SupportPlantKind> ForLevel(int levelNumber)
        {
            var list = new List<SupportPlantKind> { SupportPlantKind.Sunflower, SupportPlantKind.Peashooter };
            if (levelNumber >= 2) list.Add(SupportPlantKind.WallNut);
            if (levelNumber >= 3) list.Add(SupportPlantKind.CherryBomb);
            return list;
        }
    }

    /// <summary>Shared services a lawn plant needs (kept tiny on purpose).</summary>
    public class PlantContext
    {
        public GameManager game;
        public LaneLayout layout;
        public PlantData peaData;
        public AudioClip explodeSfx;
        public AudioClip chompSfx;
        public AudioClip plantSfx;
    }

    /// <summary>
    /// A plant occupying a lawn cell. Zombies stop and eat it (zombies use <see cref="FindBlocking"/>).
    /// The hero plant is registered with kind Hero so it can be eaten too.
    /// </summary>
    public class SupportPlant : MonoBehaviour
    {
        static readonly List<SupportPlant> _all = new List<SupportPlant>();
        public static IReadOnlyList<SupportPlant> All => _all;

        public SupportPlantKind Kind { get; private set; }
        PlantController _hero;
        int _fixedLane;
        public int Lane => _hero ? _hero.CurrentLane : _fixedLane;
        // A moving hero reserves its destination but only blocks zombies on arrival.
        bool IsStandingIn(int lane) => Lane == lane && (!_hero || !_hero.IsSliding);
        public int Col { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public bool IsAlive { get; private set; }

        public event Action<SupportPlant> OnDied;

        PlantContext _ctx;
        SpriteRenderer _sr;
        Animator _anim;
        float _timer;
        float _phase;
        float _hurtFlash;
        float _stunnedUntil;
        int _sporeTicks;
        float _nextSporeTick;
        public bool IsPoisoned => _sporeTicks > 0;
        float _baseScale = 1f;
        float _pop = 0.2f;
        int _nutStage = -1;

        public void Init(SupportPlantKind kind, int lane, int col, int sortingOrder, PlantContext ctx)
        {
            Kind = kind; _fixedLane = lane; Col = col; _ctx = ctx;
            _hero = kind == SupportPlantKind.Hero ? GetComponent<PlantController>() : null;
            var spec = SupportPlantCatalog.Get(kind);
            MaxHp = Hp = spec.maxHp;
            IsAlive = true;
            _stunnedUntil = 0f;
            _phase = UnityEngine.Random.value * 6f;
            _all.Add(this);

            _sr = GetComponent<SpriteRenderer>();
            if (kind == SupportPlantKind.Hero) return; // visuals owned by PlantController

            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = sortingOrder;
            switch (kind)
            {
                case SupportPlantKind.Sunflower:
                    _sr.sprite = LawnArt.Sunflower; _baseScale = 0.82f; _timer = 6f; break;
                case SupportPlantKind.WallNut:
                    _sr.sprite = LawnArt.WallNut(0); _baseScale = 0.8f; _nutStage = 0; break;
                case SupportPlantKind.CherryBomb:
                    _sr.sprite = LawnArt.CherryBomb; _baseScale = 0.78f; _timer = 0.9f; break;
                case SupportPlantKind.Peashooter:
                    _baseScale = 0.95f; _timer = 1.2f;
                    if (ctx.peaData != null)
                    {
                        _sr.sprite = ctx.peaData.defaultSprite;
                        _anim = gameObject.AddComponent<Animator>();
                        _anim.runtimeAnimatorController = ctx.peaData.animatorController;
                    }
                    break;
            }
            var anim = LawnArt.AnimFor(kind);
            if (anim != null)
            {
                _anim = gameObject.AddComponent<Animator>();
                _anim.runtimeAnimatorController = anim;
            }
            transform.localScale = Vector3.one * _baseScale * _pop; // pop-in
        }

        void OnDestroy() => _all.Remove(this);

        public static bool IsCellFree(int lane, int col)
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i] != null && _all[i].IsAlive && _all[i].Lane == lane && _all[i].Col == col) return false;
            return true;
        }

        /// <summary>The plant a zombie at <paramref name="zombieX"/> in <paramref name="lane"/> is touching, if any.</summary>
        public static SupportPlant FindBlocking(int lane, float zombieX, float reach = 0.42f)
        {
            SupportPlant best = null; float bestX = float.MinValue;
            for (int i = 0; i < _all.Count; i++)
            {
                var p = _all[i];
                if (p == null || !p.IsAlive || !p.IsStandingIn(lane) || p.Kind == SupportPlantKind.CherryBomb) continue;
                float px = p.transform.position.x;
                if (px <= zombieX + 0.05f && zombieX - px <= reach && px > bestX) { best = p; bestX = px; }
            }
            return best;
        }

        public static SupportPlant FindNearestAhead(int lane, float zombieX, float maxDist)
        {
            SupportPlant best = null; float bestD = maxDist;
            for (int i = 0; i < _all.Count; i++)
            {
                var p = _all[i];
                if (p == null || !p.IsAlive || !p.IsStandingIn(lane)) continue;
                float d = zombieX - p.transform.position.x;
                if (d >= -0.1f && d <= bestD) { best = p; bestD = d; }
            }
            return best;
        }

        public static SupportPlant PickThrowTarget(GameObject source)
        {
            SupportPlant selected = null;
            int count = 0;
            foreach (var plant in _all)
            {
                if (!plant || !plant.isActiveAndEnabled || !plant.IsAlive ||
                    plant.Kind == SupportPlantKind.CherryBomb || plant.gameObject.scene != source.scene) continue;
                // Reservoir sampling gives each eligible plant the same probability.
                if (UnityEngine.Random.Range(0, ++count) == 0) selected = plant;
            }
            return selected;
        }

        public static void DestroyAll()
        {
            for (int i = _all.Count - 1; i >= 0; i--)
                if (_all[i] != null && _all[i].Kind != SupportPlantKind.Hero) Destroy(_all[i].gameObject);
            _all.RemoveAll(p => p == null || p.Kind != SupportPlantKind.Hero);
        }

        public ZombieController LastBiter { get; private set; }

        internal void ApplySporePoison()
        {
            if (!IsAlive || !_hero || !_hero.Data) return;
            var type = _hero.Data.plantType;
            if (type != PlantType.StraightShroom && type != PlantType.LobShroom) return;
            _sporeTicks = 3;
            _nextSporeTick = Time.time + 1f;
            _hero.SetSporeEffect(true);
        }

        void ClearSporePoison()
        {
            if (!IsPoisoned) return;
            _sporeTicks = 0;
            if (_hero) _hero.SetSporeEffect(false);
        }

        void OnDisable() => ClearSporePoison();

        public void TakeBite(float amount, ZombieController biter = null)
        {
            if (!IsAlive || Kind == SupportPlantKind.CherryBomb) return;
            LastBiter = biter;
            Hp -= amount;
            _hurtFlash = 0.12f;
            if (Hp <= 0f) Kill();
        }

        internal void TakeThrowHit(float damage, float duration)
        {
            if (!IsAlive || Kind == SupportPlantKind.CherryBomb) return;
            TakeBite(damage);
            if (!IsAlive) return;
            if (Kind == SupportPlantKind.Hero)
                _hero.Daze(duration);
            else
                _stunnedUntil = Mathf.Max(_stunnedUntil, Time.time + duration);
        }

        public void Kill()
        {
            if (!IsAlive) return;
            IsAlive = false;
            ClearSporePoison();
            OnDied?.Invoke(this);
            if (Kind == SupportPlantKind.Hero) return;
            StartCoroutine(Ease.Tween(0.25f, u =>
            {
                transform.localScale = new Vector3(_baseScale * (1f + u * 0.3f), _baseScale * (1f - u), 1f);
            }, Ease.OutCubic, unscaled: false));
            Destroy(gameObject, 0.26f);
        }

        void Update()
        {
            if (!IsAlive) return;
            if (IsPoisoned)
            {
                if (!_ctx.game || !_ctx.game.IsPlaying) ClearSporePoison();
                // Scaled time pauses with gameplay and keeps whole-second ticks across slow frames.
                while (IsPoisoned && Time.time >= _nextSporeTick)
                {
                    _nextSporeTick += 1f;
                    TakeBite(1f);
                    if (!IsAlive) { gameObject.SetActive(false); return; }
                    if (_sporeTicks == 1) ClearSporePoison();
                    else _sporeTicks--;
                }
            }

            if (_sr != null)
            {
                if (_hurtFlash > 0f) { _hurtFlash -= Time.deltaTime; _sr.color = new Color(1f, 0.6f, 0.6f); }
                else if (Kind != SupportPlantKind.Hero) _sr.color = Color.white;
            }
            if (Kind == SupportPlantKind.Hero) return;

            if (Time.time < _stunnedUntil)
            {
                if (_sr && _hurtFlash <= 0f) _sr.color = Color.gray;
                return;
            }

            // idle breathing + pop-in
            _phase += Time.deltaTime * 3.2f;
            float breath = Mathf.Sin(_phase) * 0.04f;
            _pop = Mathf.MoveTowards(_pop, 1f, Time.deltaTime * 5f);
            float s = _baseScale * (_pop < 1f ? Ease.OutBack(_pop) : 1f);
            transform.localScale = new Vector3(s * (1f + breath), s * (1f - breath), 1f);

            switch (Kind)
            {
                case SupportPlantKind.Sunflower: TickSunflower(); break;
                case SupportPlantKind.Peashooter: TickPeashooter(); break;
                case SupportPlantKind.CherryBomb: TickCherry(); break;
                case SupportPlantKind.WallNut: TickWallNut(); break;
            }
        }

        void TickSunflower()
        {
            _timer -= Time.deltaTime;
            if (_timer < 0.6f && _sr != null) _sr.color = Color.Lerp(Color.white, new Color(1f, 1f, 0.6f), Mathf.PingPong(Time.time * 6f, 1f));
            if (_timer <= 0f)
            {
                _timer = 16f;
                if (SunManager.Instance != null) SunManager.Instance.SpawnSun(transform.position + new Vector3(0f, 0.7f, 0f), true);
            }
        }

        void TickPeashooter()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f || _ctx == null || _ctx.game == null || _ctx.peaData == null) return;

            ZombieController target = null; float bestX = float.MaxValue;
            var zs = _ctx.game.waveSpawner.ActiveZombies;
            float maxX = _ctx.layout != null ? _ctx.layout.spawnX - 0.4f : 3.5f;
            for (int i = 0; i < zs.Count; i++)
            {
                var z = zs[i];
                if (z == null || !z.IsTargetable || z.LaneIndex != Lane) continue;
                float x = z.transform.position.x;
                if (x > transform.position.x - 0.1f && x < maxX && x < bestX) { bestX = x; target = z; }
            }
            if (target == null) { _timer = 0.2f; return; }

            _timer = 2.2f;
            if (_anim != null) _anim.SetTrigger("Shoot");
            Vector2 off = _ctx.peaData.muzzleOffsets != null && _ctx.peaData.muzzleOffsets.Length > 0 ? _ctx.peaData.muzzleOffsets[0] : new Vector2(0.2f, 0.47f);
            var projObj = new GameObject("Projectile_SupportPea");
            var p = transform.TransformPoint(off); p.z = 0f;
            projObj.transform.position = p;
            var proj = projObj.AddComponent<Projectile>();
            proj.Launch(_ctx.peaData, target, (pr, z, data) =>
            {
                if (z != null && z.IsTargetable) z.TakeDamage(1, null);
                if (JuiceManager.Instance != null)
                    JuiceManager.Instance.SpawnHitBurst(z != null ? z.HitPoint : pr.transform.position, new Color(0.55f, 0.95f, 0.28f), 4, JuiceManager.Instance.peaParticleSprite);
                if (data.impactSfx != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(data.impactSfx, 0.5f);
            });
        }

        void TickCherry()
        {
            _timer -= Time.deltaTime;
            float swell = 1f + (0.9f - Mathf.Max(0f, _timer)) * 0.45f;
            transform.localScale = Vector3.one * _baseScale * swell;
            if (_sr != null) _sr.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.3f), Mathf.PingPong(Time.time * 10f, 1f));
            if (_timer > 0f) return;

            Vector3 c = transform.position;
            if (_ctx != null && _ctx.game != null)
            {
                var zs = _ctx.game.waveSpawner.ActiveZombies;
                for (int i = zs.Count - 1; i >= 0; i--)
                {
                    var z = zs[i];
                    if (z == null || !z.IsAlive) continue;
                    if (Mathf.Abs(z.LaneIndex - Lane) <= 1 && Mathf.Abs(z.transform.position.x - c.x) <= 1.25f)
                        z.TakeDamage(30, null);
                }
            }
            if (JuiceManager.Instance != null)
            {
                JuiceManager.Instance.SpawnHitBurst(c + Vector3.up * 0.4f, new Color(1f, 0.45f, 0.1f), 5, JuiceManager.Instance.fireParticleSprite);
                JuiceManager.Instance.SpawnHitBurst(c + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.2f), 5, JuiceManager.Instance.fireParticleSprite);
                var ui = PlantTouchZombie.UI.PvZUiAssets.Instance;
                if (ui != null && ui.explosionPowie != null)
                {
                    var pow = new GameObject("CherryBomb_Powie");
                    pow.transform.position = c + Vector3.up * 0.45f;
                    pow.transform.localScale = Vector3.one * 1.45f;
                    var psr = pow.AddComponent<SpriteRenderer>();
                    psr.sprite = ui.explosionPowie;
                    psr.sortingOrder = 350;
                    Destroy(pow, 0.45f);
                }
                JuiceManager.Instance.SpawnFloatingPopup(c + Vector3.up * 0.4f, "BÙM!", new Color(1f, 0.5f, 0.1f), 70);
                JuiceManager.Instance.Shake(0.14f);
            }
            if (_ctx != null && _ctx.explodeSfx != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(_ctx.explodeSfx);
            IsAlive = false;
            OnDied?.Invoke(this);
            Destroy(gameObject);
        }

        void TickWallNut()
        {
            int stage = Hp > MaxHp * 0.66f ? 0 : (Hp > MaxHp * 0.33f ? 1 : 2);
            if (stage == _nutStage) return;
            _nutStage = stage;
            if (_anim != null) _anim.SetInteger("Stage", stage); // animated art: drive "Stage" int
            else if (_sr != null) _sr.sprite = LawnArt.WallNut(stage);
        }

        public void PlayChomp()
        {
            if (_ctx != null && _ctx.chompSfx != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(_ctx.chompSfx, 0.6f);
        }
    }
}
