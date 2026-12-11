using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PlantTouchZombie.Data;

namespace PlantTouchZombie.EditorTools
{
    public static class BakedZombieAssetBuilder
    {
        private const string Root = "Assets/Generated/BakedZombieVisuals";
        private static readonly string[] Types = { "Newspaper", "DuckyTube", "Snorkel", "Balloon", "ScreenDoor", "Bungee", "BombCart",
            "BossShroomGargantuar", "BossShark", "BossFogGargantuar", "BossZomboss" };
        private static readonly string[] Sources = { "08_newspaper", "09_duckytube", "10_snorkel", "11_balloon", "12_screendoor",
            "13_parachute", "14_minecart", "15_gargantuar_mushroom", "16_shark", "17_gargantuar_fog", "18_zomboss" };
        [Serializable] private sealed class Manifest { public Row[] entries; }
        [Serializable] private sealed class Row { public string zombie, state, image; public int symbol_id, faces; }
        [Serializable] private sealed class Regions { public Region[] entries; }
        [Serializable] private sealed class Region { public string zombie, state; public Vector4 headRect, face0, face1; }

        [MenuItem("Tools/PvZ Symbols/6. Bind New Zombies To Gameplay")]
        public static void Build()
        {
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var rows = JsonUtility.FromJson<Manifest>("{\"entries\":" + File.ReadAllText("Assets/PvZBakedSymbols/Docs/Manifest.json") + "}").entries;
            var regions = JsonUtility.FromJson<Regions>(File.ReadAllText("Assets/Data/BakedZombieFaceRegions.json")).entries;
            string materialPath = Root + "/BakedZombie.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = Shader.Find("PvZ Symbols/Unlit Sprite Ink");
                if (shader == null) throw new InvalidOperationException("Missing face sprite shader");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetFloat("_BakedSymbol", 1f);
            material.SetFloat("_FaceEnlarge", 1.15f);
            EditorUtility.SetDirty(material);
            for (int i = 0; i < Types.Length; i++)
            {
                string path = Root + "/" + Types[i] + ".asset";
                var visuals = AssetDatabase.LoadAssetAtPath<BakedZombieVisuals>(path);
                bool isNew = visuals == null;
                if (isNew) visuals = ScriptableObject.CreateInstance<BakedZombieVisuals>();
                visuals.material = material;
                visuals.states = rows.Where(r => r.zombie == Sources[i]).GroupBy(r => r.state).Select(group =>
                {
                    var region = regions.Single(r => r.zombie == Sources[i] && r.state == group.Key);
                    var state = new BakedZombieVisuals.State { name = group.Key, headRect = region.headRect, face0 = region.face0, face1 = region.face1 };
                    if (group.First().faces == 0) state.hiddenSprite = AssetDatabase.LoadAssetAtPath<Sprite>(group.Single().image);
                    else
                    {
                        state.symbols = new Sprite[15];
                        foreach (var row in group) state.symbols[row.symbol_id] = AssetDatabase.LoadAssetAtPath<Sprite>(row.image);
                        if (state.symbols.Any(s => s == null)) throw new InvalidOperationException("Missing baked sprite " + Sources[i] + "/" + group.Key);
                    }
                    return state;
                }).ToArray();
                if (isNew) AssetDatabase.CreateAsset(visuals, path);
                else EditorUtility.SetDirty(visuals);
                var data = AssetDatabase.LoadAssetAtPath<ZombieData>("Assets/Data/Zombies/" + Types[i] + ".asset");
                if (data == null) throw new InvalidOperationException("Missing zombie data " + Types[i]);
                data.bakedVisuals = visuals;
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Bound all 11 new zombie visuals to existing wave data (30 stages). Original 7 face prefabs retained.");
        }
    }
}
