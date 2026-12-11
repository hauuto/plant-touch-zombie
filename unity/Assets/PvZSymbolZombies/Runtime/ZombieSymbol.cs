using System;
using UnityEngine;

namespace PvZSymbolZombies
{
    [Serializable]
    public sealed class FaceSymbolSlot
    {
        public SpriteRenderer renderer;
        [Tooltip("Maximum size of the entire symbol canvas, in local world units.")]
        public Vector2 canvasSize = Vector2.one;
    }

    [DisallowMultipleComponent]
    public sealed class ZombieSymbol : MonoBehaviour
    {
        public SymbolLibrary library;
        public SymbolId selectedSymbol = SymbolId.Dash;
        public FaceSymbolSlot[] faces = new FaceSymbolSlot[0];

        public SymbolId CurrentSymbol { get { return selectedSymbol; } }

        private void OnEnable() { Refresh(); }

        // Use this method whenever gameplay changes the zombie's symbol.
        public void SetSymbol(SymbolId id)
        {
            if (library == null || library.Find(id) == null)
            {
                Debug.LogWarning("Symbol is missing from the assigned library: " + id, this);
                return;
            }
            selectedSymbol = id;
            Refresh();
        }

        public void SetRandomSymbol()
        {
            if (library == null || library.entries == null) return;
            int count = library.entries.Length;
            if (count > 0) SetSymbol(library.entries[UnityEngine.Random.Range(0, count)].id);
        }

        [ContextMenu("Refresh Face Symbols")]
        public void Refresh()
        {
            if (library == null || faces == null) return;
            SymbolEntry entry = library.Find(selectedSymbol);
            if (entry == null || entry.sprite == null) return;
            Vector2 size = entry.sprite.bounds.size;
            if (size.x <= 0f || size.y <= 0f) return;
            for (int i = 0; i < faces.Length; i++)
            {
                FaceSymbolSlot slot = faces[i];
                if (slot == null || slot.renderer == null) continue;
                slot.renderer.sprite = entry.sprite;
                float fit = Mathf.Min(slot.canvasSize.x / size.x, slot.canvasSize.y / size.y);
                slot.renderer.transform.localScale = Vector3.one * Mathf.Max(0.001f, fit);
            }
        }
    }
}
