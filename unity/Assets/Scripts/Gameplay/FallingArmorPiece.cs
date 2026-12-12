using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Lightweight falling armor visual (cone, bucket, helmet, screen door, newspaper):
    /// pops upward with gentle spin, falls under gravity, fades out over ~1.0s, then destroys itself.
    /// </summary>
    public sealed class FallingArmorPiece : MonoBehaviour
    {
        public const float LifetimeSeconds = 1.0f;

        private SpriteRenderer _sr;
        private Vector3 _velocity;
        private float _angularSpeed;
        private float _elapsed;

        public static FallingArmorPiece Spawn(Sprite sprite, Vector3 startPos, int sortingOrder, float scale = 0.85f)
        {
            var go = new GameObject("FallingArmorPiece");
            go.transform.position = startPos;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            var comp = go.AddComponent<FallingArmorPiece>();
            comp._sr = sr;
            comp._velocity = new Vector3(1.15f, 2.35f, 0f);
            comp._angularSpeed = -300f;
            comp._elapsed = 0f;
            return comp;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;
            _velocity.y -= 9.8f * dt;
            transform.position += _velocity * dt;
            transform.Rotate(0f, 0f, _angularSpeed * dt);

            if (_sr != null)
            {
                float alpha = 1f - Mathf.Clamp01((_elapsed - 0.35f) / (LifetimeSeconds - 0.35f));
                var c = _sr.color;
                c.a = alpha;
                _sr.color = c;
            }

            if (_elapsed >= LifetimeSeconds)
            {
                Destroy(gameObject);
            }
        }
    }
}
