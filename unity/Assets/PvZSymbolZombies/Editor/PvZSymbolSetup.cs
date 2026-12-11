using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PvZSymbolZombies;

namespace PvZSymbolZombiesEditor
{
    // All operations are confined to this kit; no project settings or packages are changed.
    public static class PvZSymbolSetup
    {
        private const string Root = "Assets/PvZSymbolZombies";
        private const string Generated = Root + "/Generated";
        private const string CatalogPath = Generated + "/SymbolLibrary.asset";

        [Serializable] private sealed class KitData
        {
            public ZombieData[] zombies;
            public GlyphData[] symbols;
        }
        [Serializable] private sealed class FaceData
        {
            public string name;
            public float x;
            public float y;
            public float canvasSize;
        }
        [Serializable] private sealed class ZombieData
        {
            public string key;
            public string sprite;
            public float pixelsPerUnit;
            public float pivotX;
            public float pivotY;
            public float speedMultiplier;
            public FaceData[] faces;
        }
        [Serializable] private sealed class GlyphData
        {
            public int id;
            public string displayName;
            public int level;
            public string sprite;
        }

        private static KitData ReadData()
        {
            TextAsset text = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/Layout.json");
            if (text == null) throw new InvalidOperationException("Import the complete PvZSymbolZombies folder first.");
            KitData data = JsonUtility.FromJson<KitData>(text.text);
            if (data == null || data.zombies == null || data.zombies.Length != 7 || data.symbols == null || data.symbols.Length != 15)
                throw new InvalidOperationException("Layout must contain exactly 7 zombies and 15 symbols.");
            return data;
        }

        private static void ImportSprite(string path, float ppu, Vector2 pivot, bool sourceHasAlpha)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing image: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.alphaIsTransparency = sourceHasAlpha;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Material MakeMaterial(string name, bool whiteToAlpha)
        {
            Shader shader = Shader.Find("PvZ Symbols/Unlit Sprite Ink");
            if (shader == null) throw new InvalidOperationException("FaceInk.shader is missing or has compilation errors.");
            string path = Root + "/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetFloat("_WhiteToAlpha", whiteToAlpha ? 1f : 0f);
            material.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Tools/PvZ Symbols/1. Setup or Repair Kit")]
        public static void Setup()
        {
            KitData data = ReadData();
            Directory.CreateDirectory(Generated + "/Prefabs");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            foreach (ZombieData z in data.zombies)
                ImportSprite(Root + "/" + z.sprite, z.pixelsPerUnit, new Vector2(z.pivotX, z.pivotY), true);
            foreach (GlyphData g in data.symbols)
                ImportSprite(Root + "/" + g.sprite, 100f, new Vector2(0.5f, 0.5f), false);

            Material bodyMaterial = MakeMaterial("BodyUnlit", false);
            Material inkMaterial = MakeMaterial("FaceInk", true);
            SymbolLibrary library = AssetDatabase.LoadAssetAtPath<SymbolLibrary>(CatalogPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SymbolLibrary>();
                AssetDatabase.CreateAsset(library, CatalogPath);
            }
            library.entries = new SymbolEntry[15];
            foreach (GlyphData g in data.symbols)
                library.entries[g.id] = new SymbolEntry
                {
                    id = (SymbolId)g.id, displayName = g.displayName, level = g.level,
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + g.sprite)
                };
            EditorUtility.SetDirty(library);

            foreach (ZombieData z in data.zombies)
            {
                GameObject root = new GameObject(z.key);
                try
                {
                    root.AddComponent<SortingGroup>();
                    GameObject visual = new GameObject("Visual");
                    visual.transform.SetParent(root.transform, false);
                    SpriteRenderer body = visual.AddComponent<SpriteRenderer>();
                    body.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/" + z.sprite);
                    if (body.sprite == null) throw new InvalidOperationException("Failed to import sprite " + z.sprite);
                    body.sharedMaterial = bodyMaterial;
                    body.sortingOrder = 0;

                    ZombieSymbol symbol = root.AddComponent<ZombieSymbol>();
                    symbol.library = library;
                    symbol.faces = new FaceSymbolSlot[z.faces.Length];
                    for (int i = 0; i < z.faces.Length; i++)
                    {
                        FaceData face = z.faces[i];
                        GameObject anchor = new GameObject(face.name);
                        anchor.transform.SetParent(visual.transform, false);
                        anchor.transform.localPosition = new Vector3(face.x, face.y, 0f);
                        GameObject ink = new GameObject(face.name + "_Symbol");
                        ink.transform.SetParent(anchor.transform, false);
                        SpriteRenderer renderer = ink.AddComponent<SpriteRenderer>();
                        renderer.sharedMaterial = inkMaterial;
                        renderer.sortingOrder = 10;
                        symbol.faces[i] = new FaceSymbolSlot
                        {
                            renderer = renderer,
                            canvasSize = Vector2.one * face.canvasSize
                        };
                    }
                    symbol.Refresh();
                    ZombieMover mover = root.AddComponent<ZombieMover>();
                    mover.visualRoot = visual.transform;
                    mover.walking = false;
                    mover.speedMultiplier = z.speedMultiplier;
                    if (PrefabUtility.SaveAsPrefabAsset(root, Generated + "/Prefabs/" + z.key + ".prefab") == null)
                        throw new InvalidOperationException("Failed to create prefab: " + z.key);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateKit();
        }

        [MenuItem("Tools/PvZ Symbols/2. Create and Open Demo Scene")]
        public static void CreateDemo()
        {
            CreateDemoScene();
        }

        public static bool CreateDemoScene()
        {
            // Respect unsaved work before creating a separate scene.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            Setup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6.8f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.18f, 0.21f, 1f);
            SymbolDemoUI ui = new GameObject("Demo Controls").AddComponent<SymbolDemoUI>();
            ui.demoCamera = camera;
            KitData data = ReadData();
            ui.zombies = new ZombieSymbol[data.zombies.Length];
            for (int i = 0; i < data.zombies.Length; i++)
            {
                string path = Generated + "/Prefabs/" + data.zombies[i].key + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.position = new Vector3(-9f + 3f * i, -2f, 0f);
                ui.zombies[i] = instance.GetComponent<ZombieSymbol>();
                ZombieMover mover = instance.GetComponent<ZombieMover>();
                mover.demoLoop = true;
                EditorUtility.SetDirty(instance);
            }
            string scenePath = AssetDatabase.GenerateUniqueAssetPath(Generated + "/SymbolsDemo.unity");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new InvalidOperationException("Could not save demo scene.");
            Debug.Log("Demo ready. Press Play, then use Next/Previous, Random, or Move left.");
            return true;
        }

        [MenuItem("Tools/PvZ Symbols/3. Validate Kit")]
        public static void ValidateKit()
        {
            KitData data = ReadData();
            SymbolLibrary library = AssetDatabase.LoadAssetAtPath<SymbolLibrary>(CatalogPath);
            if (library == null || library.entries == null || library.entries.Length != 15)
                throw new InvalidOperationException("Run Setup or Repair Kit first.");
            for (int i = 0; i < 15; i++)
            {
                SymbolEntry entry = library.Find((SymbolId)i);
                if (entry == null || entry.sprite == null) throw new InvalidOperationException("Missing symbol " + i);
            }
            foreach (ZombieData z in data.zombies)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/Prefabs/" + z.key + ".prefab");
                if (prefab == null) throw new InvalidOperationException("Missing prefab " + z.key);
                ZombieSymbol symbol = prefab.GetComponent<ZombieSymbol>();
                if (symbol == null || symbol.library != library || symbol.faces.Length != z.faces.Length)
                    throw new InvalidOperationException("Invalid face setup: " + z.key);
                foreach (FaceSymbolSlot face in symbol.faces)
                {
                    if (face == null || face.renderer == null || face.renderer.sprite == null || face.renderer.sharedMaterial == null)
                        throw new InvalidOperationException("Incomplete symbol slot: " + z.key);
                    if (face.renderer.sharedMaterial.GetFloat("_WhiteToAlpha") < 0.5f)
                        throw new InvalidOperationException("Symbol material does not remove white paper: " + z.key);
                }
            }
            Debug.Log("PvZ Symbols validation passed: 7 prefabs, 15 symbols, 8 face anchors. Press Play in the demo scene to check rendering.");
        }
    }
}
