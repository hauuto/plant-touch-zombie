using UnityEngine;
namespace PlantTouchZombie.AnimationSample
{
    // Isolated AN-01..04 harness. This class alone moves preview actors on lanes.
    public sealed class BasicAnimationDemo : MonoBehaviour
    {
        public BasicAnimationView samplePrefab;
        public Sprite staticReference;
        public bool autoSequence = true;
        BasicAnimationView[] actors;
        Transform[] staticActors;
        float clock; int lastStep = -1;
        string status = "Walk";
        const float Scale = 0.48f;
        void Start()
        {
            if (samplePrefab == null) { Debug.LogError("Assign the sample prefab", this); enabled = false; return; }
            if (Camera.main == null)
            {
                var go = new GameObject("Preview Camera"); go.tag = "MainCamera";
                var cam = go.AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = 4.1f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.12f, .18f, .14f);
                cam.transform.position = new Vector3(0, 0, -10);
            }
            actors = new BasicAnimationView[5]; staticActors = new Transform[5];
            for (int i = 0; i < actors.Length; i++)
            {
                float y = 2.1f - i * 1.22f;
                var view = Instantiate(samplePrefab, new Vector3(3, y, 0), Quaternion.identity);
                view.transform.localScale = Vector3.one * Scale;
                view.SetSymbol(i * 3); view.SetSortingOrder(20 + i * 10); actors[i] = view;
                var oldView = Instantiate(samplePrefab, new Vector3(-3, y, 0), Quaternion.identity);
                oldView.name = "StaticBaseline_Lane" + (i + 1);
                oldView.transform.localScale = Vector3.one * Scale;
                oldView.SetSymbol(i * 3); oldView.SetSortingOrder(20 + i * 10);
                oldView.enabled = false; staticActors[i] = oldView.transform;
                var line = new GameObject("Ground_Lane" + (i + 1)).AddComponent<LineRenderer>();
                line.useWorldSpace = true; line.positionCount = 2; line.SetPosition(0, new Vector3(-6, y, .5f));
                line.SetPosition(1, new Vector3(6, y, .5f)); line.startWidth = line.endWidth = .016f;
                line.material = new Material(Shader.Find("Sprites/Default"));
                line.startColor = line.endColor = new Color(.3f,.4f,.3f); line.sortingOrder = 0;
            }
        }
        void Update()
        {
            if (actors == null) return;
            clock += Time.deltaTime;
            if (autoSequence)
            {
                if (clock >= 15) Restart();
                int step = clock < 5 ? 0 : clock < 7 ? 1 : clock < 9 ? 2 : clock < 11 ? 3 : clock < 12 ? 4 : 5;
                if (step != lastStep)
                {
                    lastStep = step;
                    if (step == 0) Walk();
                    if (step == 1) Slow();
                    if (step == 2) Attack();
                    if (step == 3) HitAndDrop();
                    if (step == 4) Walk();
                    if (step == 5) Death();
                }
            }
            for (int i = 0; i < actors.Length; i++)
            {
                var a = actors[i];
                if (!a.IsDead && !a.IsAttacking)
                {
                    float dx = a.ReferenceWalkSpeed * Scale * a.PlaybackRate * Time.deltaTime;
                    a.transform.position += Vector3.left * dx;
                    staticActors[i].position += Vector3.left * dx;
                }
            }
        }
        void Walk() { status = "Walk"; foreach (var a in actors) { a.SetAttacking(false); a.SetPlaybackRate(1); } }
        void Slow() { status = "Walk x0.5"; foreach (var a in actors) { a.SetAttacking(false); a.SetPlaybackRate(.5f); } }
        void Attack() { status = "Attack (visual only)"; foreach (var a in actors) { a.SetPlaybackRate(1); a.SetAttacking(true); } }
        void HitAndDrop()
        { status = "Hit + old head drops + new sign"; foreach (var a in actors) a.DropHeadWhileAlive((a.SymbolIndex + 1) % 15); }
        void Death() { status = "Death: head drops, body collapses"; foreach (var a in actors) a.PlayDeath(); }
        void Restart()
        {
            clock = 0; lastStep = -1;
            foreach (var h in FindObjectsByType<DetachedHeadVisual>(FindObjectsSortMode.None)) Destroy(h.gameObject);
            for (int i = 0; i < actors.Length; i++)
            { actors[i].ResetPreview(i * 3); actors[i].transform.position = new Vector3(3, 2.1f - i * 1.22f, 0); staticActors[i].position = new Vector3(-3, 2.1f - i * 1.22f, 0); staticActors[i].GetComponent<BasicAnimationView>().SetSymbol(i * 3); }
        }
        void OnGUI()
        {
            if (actors == null) return;
            GUI.Label(new Rect(15, 8, 1100, 28), "AN-01..04 | Basic | LEFT: static baseline | RIGHT: animated | " + status);
            GUI.Label(new Rect(15, 34, 1100, 24), "Isolated test scene; not the project's real Gameplay. No HP, damage, score or WaveSpawner integration.");
            GUILayout.BeginArea(new Rect(15, Screen.height - 100, Screen.width - 30, 90));
            GUILayout.BeginHorizontal();
            autoSequence = GUILayout.Toggle(autoSequence, "Auto 15s");
            if (GUILayout.Button("Walk")) { autoSequence = false; Walk(); }
            if (GUILayout.Button("Attack")) { autoSequence = false; Attack(); }
            if (GUILayout.Button("Hit only")) { autoSequence = false; foreach (var a in actors) a.PlayHit(); }
            if (GUILayout.Button("Head drop (alive)")) { autoSequence = false; HitAndDrop(); }
            if (GUILayout.Button("Death")) { autoSequence = false; Death(); }
            if (GUILayout.Button("Slow x0.5")) { autoSequence = false; Slow(); }
            if (GUILayout.Button("Reset")) Restart();
            GUILayout.EndHorizontal(); GUILayout.BeginHorizontal();
            for (int i = 0; i < 15; i++)
            { int chosen = i; if (GUILayout.Button((i + 1).ToString())) { foreach (var a in actors) a.SetSymbol(chosen); foreach (var old in staticActors) old.GetComponent<BasicAnimationView>().SetSymbol(chosen); } }
            GUILayout.EndHorizontal(); GUILayout.EndArea();
        }
    }
}
