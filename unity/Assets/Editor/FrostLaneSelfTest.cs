using System;
using System.Linq;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using PlantTouchZombie.UI;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    public static class FrostLaneSelfTest
    {
        [MenuItem("PlantTouchZombie/Tests/Frost and lane controls")]
        public static void Run()
        {
            for (int number = 1; number <= LaneLayout.MaxLaneCount; number++)
                Check(LaneCommandInput.TryParseLaneCommand(LaneSelectButtons.SymbolForButton(number), true, out var lane)
                    && lane == number - 1, "Lane button " + number);
            Check(!LaneSelectButtons.ShouldShow(false, true, false), "Hide outside mushroom stages");
            Check(!LaneSelectButtons.ShouldShow(true, true, true), "Hide while paused");
            Check(LaneSelectButtons.ShouldShow(true, true, false), "Show in a running mushroom stage");

            var data = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/Football.asset");
            Check(data && data.motionRig, "Football rig fixture");
            var root = new GameObject("Frost test");
            try
            {
                var zombie = root.AddComponent<ZombieController>();
                zombie.Initialize(data, 0, 1f, -100f, 20, null);
                var rig = root.GetComponent<RigZombieView>();
                Check(rig, "Rig view initialized");
                zombie.ApplySlow(.5f, 2f);
                Check(rig.FrostTint != Color.white, "Rig receives frost tint");
                var frost = root.transform.Find("Frost");
                Check(frost && frost.gameObject.activeSelf, "Frost effect created");
                var flakes = frost.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name == "Snow").ToArray();
                var rigMax = rig.Body.GetComponentsInChildren<Renderer>(true).Max(r => r.sortingOrder);
                Check(flakes.Length > 0 && flakes.All(r => r.sortingOrder > rigMax), "Snow renders above the rig");

                // Advance one controller update with both timers expired, without sleeping in Edit Mode.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var effect = frost.GetComponents<MonoBehaviour>().Single();
                var lateLayer = new GameObject("Late rig renderer").AddComponent<SpriteRenderer>();
                lateLayer.transform.SetParent(rig.Body.transform, false);
                lateLayer.sortingOrder = rigMax + 12;
                effect.GetType().GetMethod("LateUpdate", flags).Invoke(effect, null);
                Check(flakes.All(r => r.sortingOrder > lateLayer.sortingOrder), "Snow order updates when the rig gains a renderer");
                effect.GetType().GetField("remaining", flags).SetValue(effect, 0f);
                typeof(ZombieController).GetField("_slowTimer", flags).SetValue(zombie, 0f);
                typeof(ZombieController).GetMethod("Update", flags).Invoke(zombie, null);
                Check(rig.FrostTint == Color.white && !frost.gameObject.activeSelf, "Thaw restores white and hides frost");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
            Debug.Log("[FrostLaneSelfTest] PASS");
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException("[FrostLaneSelfTest] FAIL: " + description);
        }
    }
}
