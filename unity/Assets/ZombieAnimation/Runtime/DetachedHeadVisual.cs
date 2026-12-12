using UnityEngine;

namespace PlantTouchZombie.AnimationSample
{
    public sealed class DetachedHeadVisual : MonoBehaviour
    {
        public float groundY;
        public bool Resting => drop != null && drop.Resting;
        DropMotion drop;
        float elapsed;

        void Start()
        {
            var pieces = GetComponentsInChildren<SpriteRenderer>();
            drop = new DropMotion(transform,pieces,groundY,"head",.68f,-126f);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (drop.Sample(elapsed)) Destroy(gameObject);
        }

        void OnDestroy() => drop?.Dispose();
    }
}
