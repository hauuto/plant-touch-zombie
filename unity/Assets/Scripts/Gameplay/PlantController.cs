using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class PlantController : MonoBehaviour
    {
        public PlantData Data { get; private set; }
        public int CurrentLane { get; private set; }
        public bool IsSliding => _slideRemaining > 0f;
        public bool IsFrozen => _freezeRemaining > 0f;
        public bool CanShootNow => !IsSliding && !IsFrozen && !IsDazed;
        public float heroScale = 1.28f;
        /// <summary>
        /// Scale multiplier applied to tall catapult plants (MelonPult, CabbagePult) on Pool maps (Maps 3 & 4)
        /// where water lane spacing is 0.80 wu, keeping adjacent-lane vertical overlap <= 35% while strictly
        /// preserving size order: MelonPult > CabbagePult > Repeater > Peashooter.
        /// </summary>
        public const float PoolMapLargePlantScaleMultiplier = 0.78f;

        public static bool IsLargePlantType(PlantType type)
        {
            return type == PlantType.MelonPult || type == PlantType.CabbagePult;
        }

        public void SetMapScaleMultiplier(float multiplier)
        {
            heroScale = 1.28f * Mathf.Clamp(multiplier, 0.5f, 1.5f);
            transform.localScale = Vector3.one * heroScale;
        }
        public Vector3 MuzzlePosition => GetMuzzle(0);

        /// <summary>World position of head i's mouth; follows the plant's squash, sway and recoil.</summary>
        public Vector3 GetMuzzle(int index)
        {
            if (_cabbage != null) return _cabbage.PayloadPosition;
            Vector2 local = new Vector2(0.19f, 0.47f);
            if (Data != null && Data.muzzleOffsets != null && Data.muzzleOffsets.Length > 0)
                local = Data.muzzleOffsets[Mathf.Abs(index) % Data.muzzleOffsets.Length];
            var p = (_sr != null ? _sr.transform : transform).TransformPoint(local);
            p.z = 0f;
            return p;
        }

        public SpriteRenderer MainRenderer => _sr;
        private SpriteRenderer _sr;
        private Transform _visualPivot;
        private CabbageThrow _cabbage;
        private GameObject _animatedVisual;
        private Animator _animator;
        private float _idlePhase;
        private float _aimAngle;
        private float _recoilTimer;
        private Vector3 _recoilScale = Vector3.one;
        private float _dazeUntil;
        private bool IsDazed => Time.time < _dazeUntil;
        private float _slideRemaining;
        private float _slideDuration;
        private float _slideStartY;
        private float _slideTargetY;
        private float _freezeRemaining;
        private GameObject _shadowVisual;
        private bool _onWater;
        private float _waterY;
        internal LaneLayout Board { get; set; }
        float PadLift => Board && Board.Pads[CurrentLane] ? Board.Pads[CurrentLane].Offset : PoolLilyPad.Lift(CurrentLane);
        private GameObject _iceVisual;
        private SpriteRenderer[] _sporeSmoke;
        private static Sprite _sporePuff;
        private bool _poisoned;

        internal void SetSporeEffect(bool active)
        {
            _poisoned = active;
            if (active && _sporeSmoke == null)
            {
                if (!_sporePuff)
                {
                    var texture = JuiceManager.CreateSoftCircleTexture();
                    _sporePuff = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height),
                        Vector2.one * .5f, texture.width);
                }
                _sporeSmoke = new SpriteRenderer[12];
                for (int i = 0; i < _sporeSmoke.Length; i++)
                {
                    var puff = new GameObject("SporeSmoke").AddComponent<SpriteRenderer>();
                    puff.transform.SetParent(transform, false);
                    puff.sprite = _sporePuff;
                    _sporeSmoke[i] = puff;
                }
            }
            if (_sporeSmoke != null)
                foreach (var puff in _sporeSmoke) puff.enabled = active;
            if (active) AnimateSporeSmoke();
            else if (_sr && Data) _sr.color = Data.tintColor;
        }

        private void AnimateSporeSmoke()
        {
            for (int i = 0; i < _sporeSmoke.Length; i++)
            {
                var puff = _sporeSmoke[i];
                float u = Mathf.Repeat(Time.time * .92f + i * .38197f, 1f);
                float drift = Mathf.Sin(i * 2.4f + u * 3f);
                float x = (i % 2 == 0 ? -.25f : .25f) * (1f - .46f * u) + .10f * drift;
                puff.transform.localPosition = new Vector3(x, .19f + .72f * u, 0);
                puff.transform.localScale = Vector3.one * (.13f + .24f * u);
                puff.sortingOrder = _sr.sortingOrder + (i % 3 == 0 ? 1 : -1);
                var tint = i % 3 == 0 ? new Color(.82f,.39f,1f) : new Color(.54f,.12f,.85f);
                tint.a = Mathf.Sin(Mathf.PI * u) * .58f;
                puff.color = tint;
            }
        }
        private static Sprite _iceSprite;

        public void SetLane(int lane, bool onWaterLane)
        {
            CurrentLane = lane;
            _waterY = transform.position.y;
            UpdateSurface(onWaterLane);
        }

        /// <summary>
        /// Fits tall/asymmetric hero plants (e.g., MelonPult, LobShroom) strictly inside their own
        /// water lane Y band and pool left X bound on Maps 3 and 4 without disturbing smaller plants
        /// that already fit or moving the plant's logical transform off the lily pad.
        /// </summary>
        public void FitVisualToWaterLane(LaneLayout layout, int lane, bool onWaterLane)
        {
            if (_visualPivot == null) return;
            _visualPivot.localPosition = Vector3.zero;
            _visualPivot.localScale = Vector3.one;

            if (!onWaterLane || layout == null || (lane != 2 && lane != 3) || _sr == null || _sr.sprite == null)
                return;

            // Measure at clean baseline scale (no breathing squash/sway)
            Vector3 savedScale = transform.localScale;
            Quaternion savedRot = transform.localRotation;
            Vector3 savedPos = transform.position;
            transform.localScale = Vector3.one * heroScale;
            transform.localRotation = Quaternion.identity;
            transform.position = new Vector3(layout.plantX, layout.GetHeroY(lane, true), 0f);

            LaneLayout.GetWaterLaneBoundsY(lane, out float laneMinY, out float laneMaxY);
            const float margin = 0.03f;
            const float bobHeadroom = 0.045f; // PoolLilyPad.Lift amplitude 0.019 + breathing + sway
            float safeMinY = laneMinY + margin + bobHeadroom;
            float safeMaxY = laneMaxY - margin - bobHeadroom;
            float availH = Mathf.Max(0.2f, safeMaxY - safeMinY);

            float padCenterX = layout.plantX;
            float minLeftX = layout.poolLeftX + margin + 0.025f; // >= poolLeftX + 0.03 even with sway
            float maxHalfW = Mathf.Max(0.15f, padCenterX - minLeftX);
            float availW = maxHalfW * 2f;

            Bounds b = _sr.bounds;
            float breathPad = 1.06f;
            float scaleY = (b.size.y * breathPad > availH) ? (availH / (b.size.y * breathPad)) : 1f;
            float scaleX = (b.size.x * breathPad > availW) ? (availW / (b.size.x * breathPad)) : 1f;
            float fitScale = Mathf.Min(1f, Mathf.Min(scaleX, scaleY));

            _visualPivot.localScale = Vector3.one * fitScale;
            b = _sr.bounds;

            // Align visual center X to padCenterX (within <=0.05) and keep minX >= minLeftX
            float targetCenterX = padCenterX;
            float minAllowedCenterX = minLeftX + b.extents.x;
            if (targetCenterX < minAllowedCenterX)
                targetCenterX = Mathf.Min(padCenterX + 0.045f, minAllowedCenterX);
            float dx = targetCenterX - b.center.x;

            // Center vertically inside [safeMinY, safeMaxY] biased slightly toward bottom (+0.06) so top never clips
            float targetMinY = Mathf.Clamp(laneMinY + 0.06f, safeMinY, Mathf.Max(safeMinY, safeMaxY - b.size.y));
            float dy = targetMinY - b.min.y;

            float invScale = heroScale > 1e-4f ? 1f / heroScale : 1f;
            _visualPivot.localPosition = new Vector3(dx * invScale, dy * invScale, 0f);

            transform.localScale = savedScale;
            transform.localRotation = savedRot;
            transform.position = savedPos;
        }

        public void SlideToLane(int targetLane, float targetY, float duration, int sortingOrder, bool targetOnWaterLane)
        {
            CurrentLane = targetLane;
            if (_sr != null) _sr.sortingOrder = sortingOrder;
            _waterY = targetY;
            UpdateSurface(targetOnWaterLane);

            if (duration <= 0.001f)
            {
                _slideRemaining = 0f;
                var p = transform.position;
                p.y = targetY;
                transform.position = p;
                return;
            }

            _slideStartY = transform.position.y;
            _slideTargetY = targetY;
            _slideDuration = duration;
            _slideRemaining = duration;
        }

        public void ApplyFreeze(float duration)
        {
            _freezeRemaining = Mathf.Max(_freezeRemaining, duration);
            UpdateIceVisual(_freezeRemaining > 0f);
        }

        public void StepTimersForTest(float dt)
        {
            if (_slideRemaining > 0f)
            {
                _slideRemaining = Mathf.Max(0f, _slideRemaining - dt);
                float u = _slideDuration > 0f ? 1f - (_slideRemaining / _slideDuration) : 1f;
                var p = transform.position;
                p.y = Mathf.Lerp(_slideStartY, _slideTargetY + (_onWater ? PadLift : 0f), u);
                transform.position = p;
            }
            if (_freezeRemaining > 0f)
            {
                _freezeRemaining = Mathf.Max(0f, _freezeRemaining - dt);
                UpdateIceVisual(_freezeRemaining > 0f);
            }
        }

        private void UpdateSurface(bool water)
        {
            _onWater = water;
            var assets = PvZWaterAssets.Instance;
            if (assets == null || assets.plantShadow == null)
            {
                if (_shadowVisual != null) _shadowVisual.SetActive(false);
                return;
            }
            if (_shadowVisual == null)
            {
                _shadowVisual = new GameObject("PlantShadow");
                _shadowVisual.transform.SetParent(transform, false);
                var ssr = _shadowVisual.AddComponent<SpriteRenderer>();
                ssr.sprite = assets.plantShadow;
            }
            var shadow = _shadowVisual.GetComponent<SpriteRenderer>();
            shadow.sortingOrder = _sr != null ? _sr.sortingOrder - 2 : 18;
            shadow.color = new Color(1f, 1f, 1f, water ? .65f : .75f);
            _shadowVisual.transform.localPosition = new Vector3(water ? .1f : 0f, water ? -.05f : -.02f, 0);
            _shadowVisual.transform.localScale = water ? new Vector3(.66f, .44f, 1) : new Vector3(.72f, .72f, 1);
            _shadowVisual.SetActive(true);
        }

        private void UpdateIceVisual(bool show)
        {
            if (!show)
            {
                if (_iceVisual != null) _iceVisual.SetActive(false);
                return;
            }
            if (_iceVisual == null)
            {
                _iceVisual = new GameObject("IceBlock");
                _iceVisual.transform.SetParent(transform, false);
                _iceVisual.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                var isr = _iceVisual.AddComponent<SpriteRenderer>();
                isr.sprite = GetIceSprite();
                isr.sortingOrder = _sr != null ? _sr.sortingOrder + 2 : 25;
            }
            _iceVisual.SetActive(true);
        }

        private static Sprite GetIceSprite()
        {
            if (_iceSprite != null) return _iceSprite;
            var tex = new Texture2D(28, 28, TextureFormat.RGBA32, false);
            var px = new Color[28 * 28];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.55f, 0.88f, 1f, 0.55f);
            tex.SetPixels(px); tex.Apply();
            _iceSprite = Sprite.Create(tex, new Rect(0, 0, 28, 28), new Vector2(0.5f, 0.5f), 32f);
            return _iceSprite;
        }

        /// <summary>Wrong-stroke feedback: plant shudders and greys out while it can't shoot.</summary>
        public void Daze(float duration) { _dazeUntil = Mathf.Max(_dazeUntil, Time.time + duration); }

        public void Initialize(PlantData data, int sortingOrder)
        {
            Data = data;
            transform.localScale = Vector3.one * heroScale;

            // Keep clip-driven transforms and water-lane visual fitting independent of gameplay movement and sway.
            if (_visualPivot == null)
            {
                var pivotGo = new GameObject("VisualPivot");
                pivotGo.transform.SetParent(transform, false);
                _visualPivot = pivotGo.transform;
            }
            var visual = _visualPivot.gameObject;
            if (data.animateVisualTransform && data.animatorController != null)
            {
                if (_animatedVisual == null)
                {
                    _animatedVisual = new GameObject("AnimatedVisual");
                    _animatedVisual.transform.SetParent(_visualPivot, false);
                }
                else
                {
                    _animatedVisual.transform.SetParent(_visualPivot, false);
                }
                visual = _animatedVisual;
            }
            if (_animatedVisual != null) _animatedVisual.SetActive(visual == _animatedVisual);
            var rootRenderer = GetComponent<SpriteRenderer>();
            if (rootRenderer != null) rootRenderer.enabled = false;
            var pivotRenderer = _visualPivot.GetComponent<SpriteRenderer>();
            if (pivotRenderer != null) pivotRenderer.enabled = visual == _visualPivot.gameObject;
            _sr = visual.GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = visual.AddComponent<SpriteRenderer>();
            _sr.enabled = true;
            _sr.sprite = data.defaultSprite;
            _sr.color = data.tintColor;
            _sr.sortingOrder = sortingOrder;

            if (data.plantType == PlantType.CabbagePult && data.defaultSprite && data.projectileSprite)
            {
                _cabbage = gameObject.AddComponent<CabbageThrow>();
                _cabbage.Bind(_sr, data);
            }

            if (data.animatorController != null)
            {
                var rootAnimator = GetComponent<Animator>();
                if (rootAnimator != null && visual != gameObject) rootAnimator.runtimeAnimatorController = null;
                _animator = visual.GetComponent<Animator>();
                if (_animator == null) _animator = visual.AddComponent<Animator>();
                _animator.runtimeAnimatorController = data.animatorController;
                _animator.Rebind();
                _animator.Play("Idle", 0, 0f);
            }
            else
            {
                _animator = GetComponent<Animator>();
                if (_animator != null) _animator.runtimeAnimatorController = null;
            }
        }

        private void Update()
        {
            _idlePhase += Time.deltaTime * 3.6f;

            // Lively PvZ-style breathing squash & stretch + gentle idle sway
            float breath = Mathf.Sin(_idlePhase);
            float sx = 1f + breath * 0.045f;
            float sy = 1f - breath * 0.045f;
            float swayZ = Mathf.Sin(_idlePhase * 0.5f) * 3.2f;

            if (_recoilTimer > 0f)
            {
                _recoilTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(_recoilTimer / 0.22f);
                float eased = Ease.OutBack(u);
                _recoilScale = Vector3.LerpUnclamped(new Vector3(1.22f, 0.82f, 1f), Vector3.one, eased);
            }
            else
            {
                _recoilScale = Vector3.one;
            }

            _aimAngle = Mathf.Lerp(_aimAngle, 0f, Time.deltaTime * 6f);

            StepTimersForTest(Time.deltaTime);
            if (_onWater && !IsSliding)
            {
                var p = transform.position;
                p.y = _waterY + PadLift;
                transform.position = p;
            }

            float dazeWobble = 0f;
            if (IsDazed)
            {
                dazeWobble = Mathf.Sin(Time.time * 45f) * 7f * Mathf.Clamp01((_dazeUntil - Time.time) / 0.3f);
            }
            if (_sr != null && Data != null)
            {
                if (IsFrozen) _sr.color = Color.Lerp(Data.tintColor, new Color(0.5f, 0.85f, 1f, 1f), 0.65f);
                else _sr.color = IsDazed ? Color.Lerp(Data.tintColor, new Color(0.55f, 0.55f, 0.55f, 1f), 0.6f) : Data.tintColor;
                if (_poisoned)
                {
                    _sr.color *= new Color(.64f,.35f,.83f,1f);
                    AnimateSporeSmoke();
                }
            }

            transform.localScale = new Vector3(
                heroScale * sx * _recoilScale.x,
                heroScale * sy * _recoilScale.y,
                1f
            );
            transform.localRotation = Quaternion.Euler(0f, 0f, swayZ + _aimAngle + dazeWobble);
        }

        public void FireAtTargets(
            List<ZombieController> targets,
            Action<Projectile, ZombieController, PlantData> onProjectileImpact,
            int traceCastId = 0)
        {
            if (IsDazed || Data == null || targets == null || targets.Count == 0) return;
            if (!targets.Exists(z => z && z.IsTargetable)) return;
            if (_cabbage != null)
            {
                foreach (var target in targets)
                    if (target != null && target.IsTargetable) _cabbage.Enqueue(target, onProjectileImpact, traceCastId);
                return;
            }

            if (Data.plantType == PlantType.Repeater && Data.damage >= 2)
            {
                var target = targets.Find(z => z && z.IsTargetable);
                if (_animator && _animator.runtimeAnimatorController) _animator.Play("Shoot", 0, 0f);
                int first = Data.damage / 2;
                ShootPea(target, onProjectileImpact, traceCastId, first);
                StartCoroutine(SecondPea(target, onProjectileImpact, traceCastId, Data.damage - first));
                return;
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.ResetTrigger("Shoot");
                _animator.SetTrigger("Shoot");
            }

            // Aim tilt toward primary target + crisp recoil kick
            if (targets[0] != null)
            {
                Vector3 dir = targets[0].HitPoint - MuzzlePosition;
                _aimAngle = Mathf.Clamp(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg * 0.35f, -16f, 16f);
            }
            _recoilTimer = 0.22f;

            if (JuiceManager.Instance != null)
            {
                Color flashCol = Data.plantType == PlantType.SnowPea
                    ? new Color(0.55f, 0.92f, 1f, 0.95f)
                    : (Data.plantType == PlantType.FirePeashooter
                        ? new Color(1f, 0.58f, 0.15f, 0.95f)
                        : new Color(0.55f, 1f, 0.35f, 0.95f));
                JuiceManager.Instance.SpawnMuzzleFlash(MuzzlePosition, flashCol);
            }

            if (Data.shootSfx != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySfx(Data.shootSfx);
            }

            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || !target.IsTargetable) continue;

                var projObj = new GameObject("Projectile_" + Data.plantType);
                projObj.transform.position = GetMuzzle(i);
                var proj = projObj.AddComponent<Projectile>();
                proj.Launch(Data, target, onProjectileImpact, traceCastId);
            }
        }

        // The cast reserves the entire burst. Release the second half if the plant
        // disappears or the original target becomes unavailable before launch.
        private readonly List<(ZombieController target, int damage)> _queuedPeas = new();
        private IEnumerator SecondPea(ZombieController target, Action<Projectile, ZombieController, PlantData> impact,
            int cast, int damage)
        {
            _queuedPeas.Add((target, damage));
            yield return new WaitForSeconds(.15f);
            if (!_queuedPeas.Remove((target, damage)) || !target) yield break;
            if (!target.IsTargetable || !CanShootNow)
            {
                target.ClearPendingDamage(damage);
                yield break;
            }
            ShootPea(target, impact, cast, damage);
        }

        private void OnDisable()
        {
            foreach (var shot in _queuedPeas)
                if (shot.target) shot.target.ClearPendingDamage(shot.damage);
            _queuedPeas.Clear();
        }

        private void ShootPea(ZombieController target, Action<Projectile, ZombieController, PlantData> impact,
            int cast, int damage)
        {
            var muzzle = MuzzlePosition;
            if (JuiceManager.Instance) JuiceManager.Instance.SpawnMuzzleFlash(muzzle, new Color(.58f,1,.38f,.95f));
            if (AudioManager.Instance && Data.shootSfx) AudioManager.Instance.PlaySfx(Data.shootSfx);
            var pea = new GameObject("Projectile_Repeater").AddComponent<Projectile>();
            pea.transform.position = muzzle;
            pea.Launch(Data, target, impact, cast, damage);
        }
    }
}
