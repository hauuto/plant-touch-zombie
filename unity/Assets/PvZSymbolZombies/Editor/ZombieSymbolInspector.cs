using UnityEditor;
using UnityEngine;
using PvZSymbolZombies;

namespace PvZSymbolZombiesEditor
{
    // Preview edits from the Inspector on the Editor's GUI thread.
    // Runtime code uses SetSymbol; no Transform/Sprite operations in OnValidate.
    [CustomEditor(typeof(ZombieSymbol)), CanEditMultipleObjects]
    public sealed class ZombieSymbolInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            if (!DrawDefaultInspector()) return;
            foreach (Object item in targets)
            {
                ZombieSymbol zombie = item as ZombieSymbol;
                if (zombie == null || zombie.faces == null) continue;
                foreach (FaceSymbolSlot face in zombie.faces)
                {
                    if (face == null || face.renderer == null) continue;
                    Undo.RecordObject(face.renderer, "Change face symbol");
                    Undo.RecordObject(face.renderer.transform, "Fit face symbol");
                }
                zombie.Refresh();
                foreach (FaceSymbolSlot face in zombie.faces)
                {
                    if (face == null || face.renderer == null) continue;
                    EditorUtility.SetDirty(face.renderer);
                    EditorUtility.SetDirty(face.renderer.transform);
                    if (PrefabUtility.IsPartOfPrefabInstance(face.renderer))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(face.renderer);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(face.renderer.transform);
                    }
                }
            }
        }
    }
}
