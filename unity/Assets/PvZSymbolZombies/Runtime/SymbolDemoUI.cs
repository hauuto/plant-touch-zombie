using UnityEngine;

namespace PvZSymbolZombies
{
    // OnGUI avoids dependencies on either the old or new Input System.
    public sealed class SymbolDemoUI : MonoBehaviour
    {
        public ZombieSymbol[] zombies = new ZombieSymbol[0];
        public Camera demoCamera;
        private int selected;
        private bool moving;

        private void Start()
        {
            if (demoCamera != null)
                demoCamera.orthographicSize = Mathf.Max(4.5f, 12f / demoCamera.aspect);
            ApplySelection();
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, Mathf.Min(Screen.width - 24f, 850f), 160f), GUI.skin.box);
            GUILayout.Label("7 zombies / 15 separate face symbols");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous", GUILayout.Height(30f))) { selected = (selected + 14) % 15; ApplySelection(); }
            if (GUILayout.Button("Next", GUILayout.Height(30f))) { selected = (selected + 1) % 15; ApplySelection(); }
            if (GUILayout.Button("Random for each zombie", GUILayout.Height(30f)))
                for (int i = 0; i < zombies.Length; i++) if (zombies[i] != null) zombies[i].SetRandomSymbol();
            GUILayout.EndHorizontal();
            if (zombies.Length > 0 && zombies[0] != null && zombies[0].library != null)
            {
                SymbolEntry entry = zombies[0].library.Find((SymbolId)selected);
                if (entry != null) GUILayout.Label("Selected: " + entry.displayName + " / Lv" + entry.level);
            }
            bool value = GUILayout.Toggle(moving, "Move left and sway (demo loops)");
            if (value != moving)
            {
                moving = value;
                for (int i = 0; i < zombies.Length; i++)
                {
                    if (zombies[i] == null) continue;
                    ZombieMover mover = zombies[i].GetComponent<ZombieMover>();
                    if (mover != null) mover.walking = moving;
                }
            }
            GUILayout.EndArea();
        }

        private void ApplySelection()
        {
            for (int i = 0; i < zombies.Length; i++)
                if (zombies[i] != null) zombies[i].SetSymbol((SymbolId)selected);
        }
    }
}
