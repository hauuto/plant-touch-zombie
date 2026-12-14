using System;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float speed = 13f;
        [SerializeField] private float lobArcHeight = 2.2f;

        private ZombieController _target;
        private PlantData _plantData;
        private Vector3 _startPos;
        private Vector3 _lastTargetPos;
        private Action<Projectile, ZombieController, PlantData> _onImpact;
        private SpriteRenderer _sr;
        private Animator _animator;
        private bool _hasHit;
        private bool _isLob;
        private float _flightTime;
        private float _elapsed;
        private float _launchAngle;

        public int TraceCastId { get; private set; }
        public int TraceId { get; private set; }
        public bool IsLob => _isLob;
        public bool HasHit => _hasHit;
        public int Damage { get; private set; }

        public void Launch(
            PlantData plantData,
            ZombieController target,
            Action<Projectile, ZombieController, PlantData> onImpact,
            int traceCastId = 0, int? damage = null)
        {
            Damage = damage ?? (plantData ? plantData.damage : 0);
            TraceCastId = traceCastId;
            TraceId = GameplayTrace.NextId();
            _plantData = plantData;
            _target = target;
            _onImpact = onImpact;
            _startPos = transform.position;
            _launchAngle = transform.eulerAngles.z;
            _lastTargetPos = target != null ? target.HitPoint : transform.position + Vector3.right * 5f;
            _isLob = plantData != null && plantData.projectileStyle == ProjectileStyle.Lob;
            _flightTime = _isLob ? Mathf.Max(0.15f, plantData.projectileFlightTime) : 0f;
            _elapsed = 0f;
            _hasHit = false;

            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "projectile_launch", castId = TraceCastId, projectileId = TraceId,
                damage = Damage,
                source = plantData != null ? plantData.plantType.ToString() : "None",
                before = GameplayTrace.Snapshot(target)
            });

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            if (plantData != null) _sr.sprite = plantData.projectileSprite;
            _sr.sortingOrder = 200;

            if (plantData != null && plantData.projectileAnimator != null)
            {
                _animator = GetComponent<Animator>();
                if (_animator == null) _animator = gameObject.AddComponent<Animator>();
                _animator.runtimeAnimatorController = plantData.projectileAnimator;
            }
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }

        public void Step(float deltaTime)
        {
            if (_hasHit) return;
            if (_target && !_target.IsPendingDeath && (_target.PastDefense || _target.CombatClosed))
            {
                _hasHit = true;
                _target.ClearPendingDamage(Damage);
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }

            if (_target != null && _target.IsAlive)
            {
                _lastTargetPos = _target.HitPoint;
            }

            if (_isLob)
            {
                _elapsed += Mathf.Max(0f, deltaTime);
                float u = Mathf.Clamp01(_elapsed / _flightTime);
                Vector3 pos = Vector3.Lerp(_startPos, _lastTargetPos, u);
                if (_plantData.plantType == PlantType.CabbagePult)
                {
                    float height = Mathf.Clamp(Vector2.Distance(_startPos,_lastTargetPos) * .34f, 1.25f, lobArcHeight);
                    pos.y += 4f * height * u * (1f-u);
                }
                else pos.y += Mathf.Sin(u * Mathf.PI) * lobArcHeight;
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, 0f, _launchAngle - u * 360f);

                if (u >= 1f)
                {
                    transform.position = _lastTargetPos;
                    Hit();
                }
                return;
            }

            Vector3 dir = _lastTargetPos - transform.position;
            float dist = dir.magnitude;
            float step = speed * deltaTime;

            if (dist <= step + 0.05f)
            {
                transform.position = _lastTargetPos;
                Hit();
                return;
            }

            Vector3 moveDir = dir / dist;
            transform.position += moveDir * step;

            float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void Hit()
        {
            _hasHit = true;
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "projectile_hit", castId = TraceCastId, projectileId = TraceId,
                before = GameplayTrace.Snapshot(_target)
            });
            _onImpact?.Invoke(this, _target, _plantData);
            GameplayTrace.Record(new GameplayTrace.Entry
            {
                kind = "projectile_resolved", castId = TraceCastId, projectileId = TraceId,
                after = GameplayTrace.Snapshot(_target)
            });

            // Brief impact splat visual if configured
            if (_plantData != null && _plantData.impactSprite != null && Application.isPlaying)
            {
                var splat = new GameObject("ImpactSplat");
                splat.transform.position = transform.position;
                var sr = splat.AddComponent<SpriteRenderer>();
                sr.sprite = _plantData.impactSprite;
                sr.sortingOrder = 210;
                Destroy(splat, 0.18f);
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
        }
    }
}
