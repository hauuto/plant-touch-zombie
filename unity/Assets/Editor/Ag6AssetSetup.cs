using PlantTouchZombie.UI;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Configures TextureImporter settings for AG-6 imported art assets and wires them
    /// into Assets/Resources/PvZUiAssets.asset without modifying any scene files.
    /// </summary>
    public static class Ag6AssetSetup
    {
        public static void ConfigureAndWireUiAssets()
        {
            ConfigureSprite("Assets/Art/UI/Loading/LoadBar_dirt.png", 1024);
            ConfigureSprite("Assets/Art/UI/Loading/LoadBar_grass.png", 1024);

            // Part B UI sprites (configured when present)
            ConfigureSprite("Assets/Art/UI/SeedChooser_Background.png", 1024);
            ConfigureSprite("Assets/Art/UI/SeedPacket_NoSun.png", 512);
            ConfigureSprite("Assets/Art/UI/SeedChooser_Button2_Glow.png", 512);
            ConfigureSprite("Assets/Art/UI/SelectorScreen_Options1.png", 512);
            ConfigureSprite("Assets/Art/UI/SelectorScreen_Options2.png", 512);
            ConfigureSprite("Assets/Art/UI/Store_MainMenuButton.png", 512);
            ConfigureSprite("Assets/Art/UI/Store_MainMenuButtonHighlight.png", 512);

            // Part B backgrounds (configured when present)
            ConfigureSprite("Assets/Art/Backgrounds/background3.jpg", 2048);
            ConfigureSprite("Assets/Art/Backgrounds/background4.jpg", 2048);
            ConfigureSprite("Assets/Art/Backgrounds/map3_pool_day.jpg", 2048);
            ConfigureSprite("Assets/Art/Backgrounds/map4_pool_night.jpg", 2048);
            ConfigureSprite("Assets/Art/Backgrounds/pool.jpg", 1024);
            ConfigureSprite("Assets/Art/Backgrounds/pool_night.jpg", 1024);
            ConfigureSprite("Assets/Art/Backgrounds/fog.jpg", 2048);

            AssetDatabase.Refresh();

            const string uiPath = "Assets/Resources/PvZUiAssets.asset";
            var ui = AssetDatabase.LoadAssetAtPath<PvZUiAssets>(uiPath);
            if (ui != null)
            {
                AssignIfPresent(ref ui.loadBarDirt, "Assets/Art/UI/Loading/LoadBar_dirt.png");
                AssignIfPresent(ref ui.loadBarGrass, "Assets/Art/UI/Loading/LoadBar_grass.png");
                AssignIfPresent(ref ui.seedChooserBackground, "Assets/Art/UI/SeedChooser_Background.png");
                AssignIfPresent(ref ui.seedPacketNoSun, "Assets/Art/UI/SeedPacket_NoSun.png");
                AssignIfPresent(ref ui.seedChooserButton2, "Assets/Art/UI/SeedChooser_Button2.png");
                AssignIfPresent(ref ui.seedChooserButton2Glow, "Assets/Art/UI/SeedChooser_Button2_Glow.png");
                AssignIfPresent(ref ui.optionsButton, "Assets/Art/UI/SelectorScreen_Options1.png");
                AssignIfPresent(ref ui.optionsButtonHighlight, "Assets/Art/UI/SelectorScreen_Options2.png");
                AssignIfPresent(ref ui.storeMenuButton, "Assets/Art/UI/Store_MainMenuButton.png");
                AssignIfPresent(ref ui.storeMenuButtonHighlight, "Assets/Art/UI/Store_MainMenuButtonHighlight.png");
                AssignIfPresent(ref ui.challengeWindowHighlight, "Assets/Art/UI/Challenge_Window_Highlight.png");
                var numTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/SelectorScreen_LevelNumbers.png");
                if (numTex != null) ui.levelNumbersSheet = numTex;
                EditorUtility.SetDirty(ui);
                AssetDatabase.SaveAssets();
                Debug.Log("[Ag6AssetSetup] Wired AG-6 sprites into PvZUiAssets.asset");
            }
            else
            {
                Debug.LogWarning("[Ag6AssetSetup] PvZUiAssets.asset not found at " + uiPath);
            }

            WireAmbientAudioAssets();
        }

        private static void WireAmbientAudioAssets()
        {
            const string ambPath = "Assets/Resources/PvZAmbientAudioAssets.asset";
            var amb = AssetDatabase.LoadAssetAtPath<PlantTouchZombie.Gameplay.PvZAmbientAudioAssets>(ambPath);
            if (amb == null)
            {
                amb = ScriptableObject.CreateInstance<PlantTouchZombie.Gameplay.PvZAmbientAudioAssets>();
                AssetDatabase.CreateAsset(amb, ambPath);
            }

            string[] groanPaths =
            {
                "Assets/Audio/Ambient/groan.ogg",
                "Assets/Audio/Ambient/groan2.ogg",
                "Assets/Audio/Ambient/groan3.ogg",
                "Assets/Audio/Ambient/groan4.ogg",
                "Assets/Audio/Ambient/groan5.ogg",
                "Assets/Audio/Ambient/groan6.ogg",
                "Assets/Audio/Ambient/lowgroan.ogg",
                "Assets/Audio/Ambient/lowgroan2.ogg"
            };
            var clips = new System.Collections.Generic.List<AudioClip>();
            foreach (var gp in groanPaths)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(gp);
                if (c != null) clips.Add(c);
            }
            amb.zombieGroans = clips.ToArray();
            amb.rainLoop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambient/rain.ogg");
            amb.thunderSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambient/thunder.ogg");

            EditorUtility.SetDirty(amb);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ag6AssetSetup] Wired PvZAmbientAudioAssets.asset ({amb.zombieGroans.Length} groans, rain={(amb.rainLoop != null)}, thunder={(amb.thunderSfx != null)})");
        }

        private static void ConfigureSprite(string path, int maxTextureSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                changed = true;
            }
            if (importer.maxTextureSize != maxTextureSize)
            {
                importer.maxTextureSize = maxTextureSize;
                changed = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.textureCompression = TextureImporterCompression.Compressed;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void AssignIfPresent(ref Sprite field, string assetPath)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (s != null) field = s;
        }
    }
}
