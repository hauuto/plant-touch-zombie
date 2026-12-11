using System.Collections.Generic;
using PlantTouchZombie.Gameplay;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// AG-13 A2: Configures PvZ water art (LilyPad, splash frames, whitewater, plantshadow)
    /// and water SFX (plant_water, zombie_entering_water, zombiesplash), then wires them into
    /// Assets/Resources/PvZWaterAssets.asset without modifying any scene files.
    /// </summary>
    public static class Ag13WaterAssetSetup
    {
        private static readonly string[] WaterSprites =
        {
            "Assets/Art/Water/PvZ/LilyPad_body.png",
            "Assets/Art/Water/PvZ/splash1.png",
            "Assets/Art/Water/PvZ/splash2.png",
            "Assets/Art/Water/PvZ/splash3.png",
            "Assets/Art/Water/PvZ/splash4.png",
            "Assets/Art/Water/PvZ/splash5.png",
            "Assets/Art/Water/PvZ/splash6.png",
            "Assets/Art/Water/PvZ/splash_1.png",
            "Assets/Art/Water/PvZ/splash_2.png",
            "Assets/Art/Water/PvZ/splash_3.png",
            "Assets/Art/Water/PvZ/splash_4.png",
            "Assets/Art/Water/PvZ/whitewater.png",
            "Assets/Art/Water/PvZ/whitewater_shadow.png",
            "Assets/Art/Water/PvZ/plantshadow.png"
        };

        private static readonly string[] WaterSfx =
        {
            "Assets/Audio/SFX/plant_water.ogg",
            "Assets/Audio/SFX/zombie_entering_water.ogg",
            "Assets/Audio/SFX/zombiesplash.ogg"
        };

        [MenuItem("PlantTouchZombie/Wire AG-13 Water Art & SFX")]
        public static void Run()
        {
            foreach (var p in WaterSprites) ConfigureSprite(p);
            foreach (var s in WaterSfx) ConfigureSfx(s);

            AssetDatabase.Refresh();

            const string assetPath = "Assets/Resources/PvZWaterAssets.asset";
            var bundle = AssetDatabase.LoadAssetAtPath<PvZWaterAssets>(assetPath);
            if (bundle == null)
            {
                bundle = ScriptableObject.CreateInstance<PvZWaterAssets>();
                AssetDatabase.CreateAsset(bundle, assetPath);
            }

            bundle.lilyPad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Water/PvZ/LilyPad_body.png");
            bundle.plantShadow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Water/PvZ/plantshadow.png");
            bundle.whitewater = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Water/PvZ/whitewater.png");
            bundle.whitewaterShadow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Water/PvZ/whitewater_shadow.png");

            var splashes = new List<Sprite>();
            for (int i = 1; i <= 6; i++)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Water/PvZ/splash{i}.png");
                if (sp != null) splashes.Add(sp);
            }
            bundle.splashFrames = splashes.ToArray();

            bundle.plantWaterSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/plant_water.ogg");
            bundle.zombieEnteringWaterSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/zombie_entering_water.ogg");
            bundle.zombieSplashSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/zombiesplash.ogg");

            EditorUtility.SetDirty(bundle);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ag13WaterAssetSetup] Wired PvZWaterAssets.asset: lilyPad={(bundle.lilyPad != null)}, shadow={(bundle.plantShadow != null)}, splashFrames={bundle.splashFrames.Length}, sfx=({bundle.plantWaterSfx != null},{bundle.zombieEnteringWaterSfx != null},{bundle.zombieSplashSfx != null})");
        }

        private static void ConfigureSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsToUnits = 100f;
            importer.maxTextureSize = 512;
            importer.isReadable = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void ConfigureSfx(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;
            var sample = importer.defaultSampleSettings;
            sample.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = sample;
            importer.SaveAndReimport();
        }
    }
}
