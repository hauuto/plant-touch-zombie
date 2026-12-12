using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.Gameplay
{
    public abstract class ZombieVisualView : MonoBehaviour
    {
        public abstract string CurrentId { get; protected set; }
        public abstract SpriteRenderer Body { get; protected set; }
        public abstract Vector2 QueueOffset { get; protected set; }
        public abstract float QueueScale { get; protected set; }
        public abstract void Initialize(ZombieData data, int sortingOrder);
        public abstract bool SetSymbol(string id);
        public abstract void SetSymbolVisibility(bool visible);
        public abstract void SetFeedback(bool windingUp, bool inDanger, float pop);
        public abstract void SetWalking(bool value);
        public abstract void RemovePassenger();
        public abstract void DropHead();
        public abstract void BeginPendingDeath();
        public abstract void PlayDeath();
        public virtual bool SwapToUnarmoredBody() => false;
    }
}
