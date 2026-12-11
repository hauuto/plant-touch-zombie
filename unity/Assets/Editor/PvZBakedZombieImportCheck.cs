using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.EditorTools
{
    /// <summary>Validate imported baked PNGs only. Does not open/save scenes or bind gameplay prefabs.</summary>
    public static class PvZBakedZombieImportCheck
    {
        private const string Root = "Assets/PvZBakedSymbols";
        [Serializable] private sealed class Manifest { public Item[] entries; }
        [Serializable] private sealed class Item
        {
            public string zombie, state, image;
            public int symbol_id, faces, width, height;
            public float ppu, pivot_x, pivot_y;
        }
        [Serializable] private sealed class Report
        {
            public bool passed;
            public string unityVersion, error = "";
            public int sprites, symbolSprites, hiddenSprites, types, states, visibleStates;
            public int referenceSymbolSprites, previewTextures;
            public bool gameplayBindingsChanged;
            public List<string> checkedPaths = new List<string>();
        }

        [MenuItem("Tools/PvZ Symbols/5. Validate Baked 18 Zombie Assets")]
        public static void Run()
        {
            var report = new Report { unityVersion = Application.unityVersion };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string text = File.ReadAllText(Root + "/Docs/Manifest.json");
                var manifest = JsonUtility.FromJson<Manifest>("{\"entries\":" + text + "}");
                Require(manifest != null && manifest.entries.Length == 377, "Manifest must contain 377 zombie images.");
                var types = new HashSet<string>();
                var states = new HashSet<string>();
                var visible = new Dictionary<string, HashSet<int>>();
                foreach (var item in manifest.entries)
                {
                    string path = item.image;
                    Require(path.StartsWith(Root + "/", StringComparison.Ordinal) && !path.Contains(".."), "Invalid sprite path.");
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    Require(importer != null && importer.textureType == TextureImporterType.Sprite
                        && importer.spriteImportMode == SpriteImportMode.Single, "Not a single sprite: " + path);
                    Require(!importer.mipmapEnabled && importer.npotScale == TextureImporterNPOTScale.None
                        && importer.alphaIsTransparency, "Incorrect texture settings: " + path);
                    Require(Mathf.Abs(importer.spritePixelsPerUnit - item.ppu) < 0.01f, "Pixels Per Unit changed: " + path);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    Require(sprite != null, "Sprite failed to import: " + path);
                    Require(Mathf.Abs(sprite.rect.width - item.width) < 0.5f && Mathf.Abs(sprite.rect.height - item.height) < 0.5f,
                        "Sprite source dimensions changed: " + path);
                    Vector2 pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                    Require(Mathf.Abs(pivot.x - item.pivot_x) < 0.0001f && Mathf.Abs(pivot.y - item.pivot_y) < 0.0001f,
                        "Sprite pivot changed: " + path);
                    Require(!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)), "Sprite has no GUID: " + path);
                    types.Add(item.zombie); states.Add(item.zombie + "/" + item.state);
                    if (item.faces == 0) report.hiddenSprites++;
                    else
                    {
                        Require(item.symbol_id >= 0 && item.symbol_id < 15, "Invalid symbol ID: " + path);
                        string key = item.zombie + "/" + item.state;
                        if (!visible.ContainsKey(key)) visible.Add(key, new HashSet<int>());
                        Require(visible[key].Add(item.symbol_id), "Duplicate state/symbol: " + path);
                        report.symbolSprites++;
                    }
                    report.sprites++;
                    report.checkedPaths.Add(path);
                    // Inspect full-resolution assets sequentially instead of retaining 377 textures.
                    ReleaseInBatch(sprite);
                }
                foreach (var group in visible) Require(group.Value.Count == 15, "Incomplete symbol set: " + group.Key);
                report.types = types.Count; report.states = states.Count; report.visibleStates = visible.Count;
                foreach (string path in Directory.GetFiles(Root + "/Docs/Symbols_Original_224", "*.png"))
                {
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path.Replace('\\', '/'));
                    Require(sprite != null && sprite.rect.width == 224f && sprite.rect.height == 224f, "Invalid reference symbol: " + path);
                    report.referenceSymbolSprites++;
                    ReleaseInBatch(sprite);
                }
                foreach (string path in Directory.GetFiles(Root + "/Docs/Previews", "*.jpg"))
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\', '/'));
                    Require(texture != null, "Preview failed to import: " + path);
                    report.previewTextures++;
                    if (Application.isBatchMode) Resources.UnloadAsset(texture);
                }
                Require(report.sprites == 377 && report.symbolSprites == 375 && report.hiddenSprites == 2
                    && report.types == 18 && report.states == 27 && report.visibleStates == 25
                    && report.referenceSymbolSprites == 15 && report.previewTextures == 25, "Incomplete asset package.");
                report.passed = true;
            }
            catch (Exception exception) { report.error = exception.ToString(); }
            string output = Environment.GetEnvironmentVariable("PTZ_BAKED_IMPORT_CHECK_OUTPUT")
                ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/baked-zombies/unity-import.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            if (!report.passed) throw new InvalidOperationException("Baked zombie asset import check failed: " + report.error);
            Debug.Log("Baked zombie assets validated: 377 sprites / 18 types / 27 states; PPU, pivot and alpha settings match manifest. " + output);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void ReleaseInBatch(Sprite sprite)
        {
            // Interactive validation must not unload a sprite used by an open scene.
            if (!Application.isBatchMode) return;
            var texture = sprite.texture;
            Resources.UnloadAsset(sprite);
            Resources.UnloadAsset(texture);
        }
    }
}
