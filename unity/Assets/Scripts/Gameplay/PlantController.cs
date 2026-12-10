using System;
using System.Collections.Generic;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public class PlantController : MonoBehaviour
    {
        public PlantData Data { get; private set; }
        public Vector3 MuzzlePosition => transform.position + new Vector3(0.45f, 0.52f, 0f);

        private SpriteRenderer _sr;
        private Animator _animator;

        public void Initialize(PlantData data, int sortingOrder)
        {
            Data = data;

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null) _sr = gameObject.AddComponent<SpriteRenderer>();
            _sr.sprite = data.defaultSprite;
            _sr.color = data.tintColor;
            _sr.sortingOrder = sortingOrder;

            _animator = GetComponent<Animator>();
            if (_animator == null) _animator = gameObject.AddComponent<Animator>();
            _animator.runtimeAnimatorController = data.animatorController;
        }

        public void FireAtTargets(
            List<ZombieController> targets,
            Action<Projectile, ZombieController, PlantData> onProjectileImpact)
        {
            if (Data == null || targets == null || targets.Count == 0) return;

            if (_animator != null)
            {
                _animator.SetTrigger("Shoot");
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
                projObj.transform.position = MuzzlePosition + new Vector3(0f, (i - (targets.Count - 1) * 0.5f) * 0.14f, 0f);
                var proj = projObj.AddComponent<Projectile>();
                proj.Launch(Data, target, onProjectileImpact);
            }
        }
    }
}
