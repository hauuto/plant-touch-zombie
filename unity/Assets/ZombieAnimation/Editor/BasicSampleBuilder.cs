#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace PlantTouchZombie.AnimationSample.Editor
{
    public static class BasicSampleBuilder
    {
        const string Root = "Assets/ZombieAnimation";
        static readonly string[] Symbols = { "lv1-gach", "lv1-i", "lv1-tron", "lv1-gon-song", "lv2-v", "lv2-l", "lv2-tim", "lv3-tam-giac", "lv3-n", "lv3-sam", "lv4-m", "lv4-vuong", "lv4-e", "lv5-sao", "lv6-hexagon" };
        [MenuItem("Tools/Plant Touch Zombie/AN01-04/Rebuild Basic sample")]
        public static void Build()
        {
            Directory.CreateDirectory(Root + "/Prefabs"); Directory.CreateDirectory(Root + "/Scenes");
            foreach (string file in Directory.GetFiles(Root + "/Art", "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/'); var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                bool isBody = path.Contains("BodyWalk/") || path.Contains("BodyAttack/");
                bool collapse = path.Contains("/BodyCollapse/");
                settings.spritePivot = collapse ? new Vector2(260f / 416, 26f / 280)
                    : isBody ? new Vector2(212f / 412, 4f / 400)
                    : path.EndsWith("Static_Baseline.png") ? new Vector2(268f / 580, 52f / 640) : new Vector2(.5f, .5f);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spritePixelsPerUnit = path.Contains("/Symbols/") ? 224 : isBody || collapse || path.EndsWith("Static_Baseline.png") ? 96 : 192;
                importer.SetTextureSettings(settings); importer.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            var go = new GameObject("Basic_Animated_AN04"); var view = go.AddComponent<BasicAnimationView>();
            view.animationJson = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/BasicAnimation.json");
            view.headSprite = SpriteAt("Art/Basic/Head_Gray_Blank.png");
            view.walkBodies = Frames("Art/Basic/BodyWalk"); view.attackBodies = Frames("Art/Basic/BodyAttack");
            view.collapseBodies = Frames("Art/Basic/BodyCollapse");
            view.inkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/PvZSymbolZombies/Materials/BodyUnlit.mat");
            view.symbolSprites = Symbols.Select(s => SpriteAt("Art/Symbols/" + s + ".png")).ToArray();
            string prefabPath = Root + "/Prefabs/Basic_Animated_AN04.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath); UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("AN01-04 prefab rebuilt. Open Assets/ZombieAnimation/Scenes/Basic_AN04_Test.unity. Gameplay scenes were not edited.");
        }
        [MenuItem("Tools/Plant Touch Zombie/AN01-04/Create separate test scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Basic_Animated_AN04.prefab") == null) Build();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var demo = new GameObject("AN04_PreviewHarness").AddComponent<BasicAnimationDemo>();
            demo.samplePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Basic_Animated_AN04.prefab").GetComponent<BasicAnimationView>();
            demo.staticReference = SpriteAt("Art/Basic/Static_Baseline.png");
            string path = AssetDatabase.GenerateUniqueAssetPath(Root + "/Scenes/Basic_AN04_Test.unity");
            EditorSceneManager.SaveScene(scene, path); AssetDatabase.SaveAssets(); Selection.activeGameObject = demo.gameObject;
        }
        static Sprite SpriteAt(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + path);
        static Sprite[] Frames(string path) => Directory.GetFiles(Root + "/" + path, "*.png").OrderBy(p => p, StringComparer.Ordinal)
            .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'))).ToArray();
    }
}
#endif
