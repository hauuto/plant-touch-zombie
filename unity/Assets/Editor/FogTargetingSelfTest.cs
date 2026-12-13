using System;
using System.Collections.Generic;
using System.Reflection;
using PlantTouchZombie.Data;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Batchmode self-test for AG-18 Task 2 (L2):
    /// Zombies hidden inside persistent Map 4 zone fog (4-4 / 4-6 right 40%) CANNOT be targeted or damaged
    /// by drawn symbols; zombies outside fog CAN be hit; when 2 zombies share a symbol (1 in fog, 1 outside),
    /// ONLY the outside zombie is targeted; exiting fog restores targetability; global boss hide still allows memory cast.
    /// Run via: -executeMethod PlantTouchZombie.Editor.FogTargetingSelfTest.Run
    /// </summary>
    public static class FogTargetingSelfTest
    {
        [MenuItem("PlantTouchZombie/Run Fog Targeting Self-Test")]
        public static void Run()
        {
            int pass = 0;
            int total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                string line = $"[{(ok ? "PASS" : "FAIL")}] {name}: {detail}";
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }

            var gmGo = new GameObject("TestFogTargetingGM");
            var gm = gmGo.AddComponent<GameManager>();
            var ws = gmGo.AddComponent<WaveSpawner>();
            var ll = gmGo.AddComponent<LaneLayout>();
            gm.waveSpawner = ws;
            gm.laneLayout = ll;

            var plantGo = new GameObject("TestHeroPlant");
            var pc = plantGo.AddComponent<PlantController>();
            var pea = AssetDatabase.LoadAssetAtPath<PlantData>("Assets/Data/Plants/Peashooter.asset");
            pc.Initialize(pea, 25);
            var m4s4 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Map4/M4S4.asset");

            var heroListField = typeof(GameManager).GetField("_heroPlants", BindingFlags.Instance | BindingFlags.NonPublic);
            ((List<PlantController>)heroListField.GetValue(gm)).Add(pc);
            typeof(GameManager).GetField("_currentLevel", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm, m4s4);
            typeof(GameManager).GetProperty("IsPlaying").SetValue(gm, true);

            var svField = typeof(GameManager).GetField("_symbolVisibility", BindingFlags.Instance | BindingFlags.NonPublic);
            var sv = (SymbolVisibility)svField.GetValue(gm);
            sv.Reset(fogEnabled: true, decorativeFog: true);

            var activeField = typeof(WaveSpawner).GetField("_activeZombies", BindingFlags.Instance | BindingFlags.NonPublic);
            var activeList = (List<ZombieController>)activeField.GetValue(ws);

            var zData = ScriptableObject.CreateInstance<ZombieData>();
            zData.zombieType = ZombieType.Basic;
            zData.maxHp = 2;
            zData.speedMultiplier = 1f;
            var sym = new SymbolEntry { id = "dash", labelVi = "Gạch ngang" };

            ZombieController MakeZombie(string n, float x)
            {
                var go = new GameObject(n);
                // Lane 1 is grass on M4S4 so Peashooter (Straight) can target visible zombies on it.
                go.transform.position = new Vector3(x, ll.GetLaneY(1), 0f);
                var z = go.AddComponent<ZombieController>();
                z.Initialize(zData, 1, 0.5f, ll.loseLineX, 40, sym, _ => sym);
                bool hidden = sv.ShouldHideSymbolAtX(x, ll.loseLineX, ll.spawnX);
                z.SetExternalSymbolHidden(hidden);
                activeList.Add(z);
                return z;
            }

            try
            {
                // C1: Zombie inside fog (x=+2.5 > visibleMaxX=+0.47) -> drawing its symbol does NOT hit it
                var zFog = MakeZombie("Z_InFog", 2.5f);
                int mistakesBefore = gm.Mistakes;
                gm.OnSymbolRecognized("dash");
                bool c1 = zFog.CurrentHp == 2 && zFog.PendingIncomingDamage == 0 && gm.Mistakes == mistakesBefore + 1;
                Check("C1_HiddenZombieInFogNotTargeted", c1,
                    $"hp={zFog.CurrentHp}, pending={zFog.PendingIncomingDamage}, mistakes={gm.Mistakes} (exp {mistakesBefore + 1})");

                // Clear stun and plant daze before next case
                typeof(GameManager).GetField("_stunUntil", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm, 0f);
                typeof(PlantController).GetField("_dazeUntil", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(pc, 0f);

                // C2: 2 zombies with same symbol (zFog inside fog, zVis outside fog at x=-1.0) -> ONLY zVis is targeted
                var zVis = MakeZombie("Z_OutsideFog", -1.0f);
                gm.OnSymbolRecognized("dash");
                bool c2 = zFog.PendingIncomingDamage == 0 && zVis.PendingIncomingDamage > 0;
                Check("C2_OnlyVisibleZombieTargetedWhenTwoShareSymbol", c2,
                    $"zFogPending={zFog.PendingIncomingDamage}, zVisPending={zVis.PendingIncomingDamage}");

                // C3: When zFog walks out of fog (x=-0.5 < +0.47), it immediately becomes targetable
                activeList.Remove(zVis);
                UnityEngine.Object.DestroyImmediate(zVis.gameObject);
                zFog.transform.position = new Vector3(-0.5f, ll.GetLaneY(2), 0f);
                zFog.SetExternalSymbolHidden(sv.ShouldHideSymbolAtX(-0.5f, ll.loseLineX, ll.spawnX));
                gm.OnSymbolRecognized("dash");
                bool c3 = zFog.IsSymbolVisible && zFog.PendingIncomingDamage > 0;
                Check("C3_ExitingFogRestoresTargetability", c3,
                    $"visible={zFog.IsSymbolVisible}, pending={zFog.PendingIncomingDamage}");

                // C4: Global temporary hide (boss/spores IsAllHidden) on a non-zone-fog stage still permits memory cast
                var zMem = MakeZombie("Z_GlobalHide", -1.5f);
                sv.Reset(fogEnabled: false, decorativeFog: false);
                sv.HideAllFor(2.5f, "spores");
                zMem.SetExternalSymbolHidden(true);
                activeList.Remove(zFog);
                UnityEngine.Object.DestroyImmediate(zFog.gameObject);
                gm.OnSymbolRecognized("dash");
                bool c4 = sv.IsAllHidden && zMem.PendingIncomingDamage > 0;
                Check("C4_GlobalBossHideStillAllowsMemoryCast", c4,
                    $"isAllHidden={sv.IsAllHidden}, pending={zMem.PendingIncomingDamage}");

                UnityEngine.Object.DestroyImmediate(zMem.gameObject);
            }
            finally
            {
                sv.Cleanup();
                UnityEngine.Object.DestroyImmediate(zData);
                UnityEngine.Object.DestroyImmediate(plantGo);
                UnityEngine.Object.DestroyImmediate(gmGo);
            }

            Debug.Log($"[FogTargetingSelfTest] SUMMARY: {pass}/{total} PASS");
            if (pass != total && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
