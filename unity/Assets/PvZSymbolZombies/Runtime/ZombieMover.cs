using UnityEngine;

namespace PvZSymbolZombies
{
    [DisallowMultipleComponent]
    public sealed class ZombieMover : MonoBehaviour
    {
        [Tooltip("Turn this on to move towards the plants (world left).")]
        public bool walking;
        [Min(0f)] public float baseSpeed = 0.6f;
        [Min(0f)] public float speedMultiplier = 1f;
        public Transform visualRoot;
        public bool proceduralSway = true;
        [Min(0f)] public float bobHeight = 0.035f;
        public float tiltDegrees = 1.5f;
        [Min(0f)] public float swayFrequency = 2f;
        [Tooltip("Demo-only short loop. Disable for actual gameplay.")]
        public bool demoLoop;
        [Min(0.1f)] public float demoDistance = 1.2f;

        private Vector3 spawnPosition;
        private Vector3 restLocalPosition;
        private Quaternion restLocalRotation;
        private bool hasRestPose;
        private bool wasSwaying;

        private void OnEnable()
        {
            spawnPosition = transform.position;
            if (visualRoot != null)
            {
                restLocalPosition = visualRoot.localPosition;
                restLocalRotation = visualRoot.localRotation;
                hasRestPose = true;
            }
        }

        private void Update()
        {
            if (walking)
            {
                transform.position += Vector3.left * (baseSpeed * speedMultiplier * Time.deltaTime);
                if (demoLoop && spawnPosition.x - transform.position.x > demoDistance)
                    transform.position = spawnPosition;
            }
            if (visualRoot == null || !hasRestPose) return;
            if (!proceduralSway)
            {
                if (wasSwaying) RestoreVisual();
                wasSwaying = false;
                return;
            }
            if (walking && proceduralSway)
            {
                wasSwaying = true;
                float phase = Time.time * swayFrequency * Mathf.PI * 2f;
                visualRoot.localPosition = restLocalPosition + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * bobHeight);
                visualRoot.localRotation = restLocalRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(phase) * tiltDegrees);
            }
            else if (wasSwaying)
            {
                RestoreVisual();
                wasSwaying = false;
            }
        }

        private void OnDisable() { RestoreVisual(); }

        private void RestoreVisual()
        {
            if (visualRoot == null || !hasRestPose) return;
            visualRoot.localPosition = restLocalPosition;
            visualRoot.localRotation = restLocalRotation;
        }
    }
}
