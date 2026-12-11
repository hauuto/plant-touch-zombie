using System;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float speed = 13f;

        private ZombieController _target;
        private PlantData _plantData;
        private Vector3 _lastTargetPos;
        private Action<Projectile, ZombieController, PlantData> _onImpact;
        private SpriteRenderer _sr;
        private Animator _animator;
        private bool _hasHit;

        public void Launch(
            PlantData plantData,
            ZombieController target,
            Action<Projectile, ZombieController, PlantData> onImpact)
        {
            _plantData = plantData;
            _target = target;
            _onImpact = onImpact;
            _lastTargetPos = target != null ? target.HitPoint : transform.position + Vector3.right * 5f;

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = plantData.projectileSprite;
            _sr.sortingOrder = 200;

            if (plantData.projectileAnimator != null)
            {
                _animator = GetComponent<Animator>();
                if (_animator == null) _animator = gameObject.AddComponent<Animator>();
                _animator.runtimeAnimatorController = plantData.projectileAnimator;
            }
        }

        private void Update()
        {
            if (_hasHit) return;

            if (_target != null && _target.IsAlive)
            {
                _lastTargetPos = _target.HitPoint;
            }

            Vector3 dir = _lastTargetPos - transform.position;
            float dist = dir.magnitude;
            float step = speed * Time.deltaTime;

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
            _onImpact?.Invoke(this, _target, _plantData);

            // Brief impact splat visual if configured
            if (_plantData != null && _plantData.impactSprite != null)
            {
                var splat = new GameObject("ImpactSplat");
                splat.transform.position = transform.position;
                var sr = splat.AddComponent<SpriteRenderer>();
                sr.sprite = _plantData.impactSprite;
                sr.sortingOrder = 210;
                Destroy(splat, 0.18f);
            }

            Destroy(gameObject);
        }
    }
}
