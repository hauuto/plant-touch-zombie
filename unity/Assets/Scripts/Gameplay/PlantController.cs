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
        public float heroScale = 1.28f;
        public Vector3 MuzzlePosition => GetMuzzle(0);

        /// <summary>World position of head i's mouth; follows the plant's squash, sway and recoil.</summary>
        public Vector3 GetMuzzle(int index)
        {
            Vector2 local = new Vector2(0.19f, 0.47f);
            if (Data != null && Data.muzzleOffsets != null && Data.muzzleOffsets.Length > 0)
                local = Data.muzzleOffsets[Mathf.Abs(index) % Data.muzzleOffsets.Length];
            var p = transform.TransformPoint(local);
            p.z = 0f;
            return p;
        }

        private SpriteRenderer _sr;
        private Animator _animator;
        private float _idlePhase;
        private float _aimAngle;
        private float _recoilTimer;
        private Vector3 _recoilScale = Vector3.one;
        private float _dazeTimer;

        /// <summary>Wrong-stroke feedback: plant shudders and greys out while it can't shoot.</summary>
        public void Daze(float duration) { _dazeTimer = Mathf.Max(_dazeTimer, duration); }

        public void Initialize(PlantData data, int sortingOrder)
        {
            Data = data;
            transform.localScale = Vector3.one * heroScale;

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = data.defaultSprite;
            _sr.color = data.tintColor;
            _sr.sortingOrder = sortingOrder;

            _animator = GetComponent<Animator>();
            if (_animator == null) _animator = gameObject.AddComponent<Animator>();
            _animator.runtimeAnimatorController = data.animatorController;
            _animator.Rebind();
            _animator.Play("Idle", 0, 0f);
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

            float dazeWobble = 0f;
            if (_dazeTimer > 0f)
            {
                _dazeTimer -= Time.deltaTime;
                dazeWobble = Mathf.Sin(Time.time * 45f) * 7f * Mathf.Clamp01(_dazeTimer / 0.3f);
            }
            if (_sr != null && Data != null)
                _sr.color = _dazeTimer > 0f ? Color.Lerp(Data.tintColor, new Color(0.55f, 0.55f, 0.55f, 1f), 0.6f) : Data.tintColor;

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
            if (Data == null || targets == null || targets.Count == 0) return;

            if (_animator != null)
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
                if (target == null || !target.IsAlive) continue;

                var projObj = new GameObject("Projectile_" + Data.plantType);
                projObj.transform.position = GetMuzzle(i);
                var proj = projObj.AddComponent<Projectile>();
                proj.Launch(Data, target, onProjectileImpact, traceCastId);
            }
        }
    }
}
