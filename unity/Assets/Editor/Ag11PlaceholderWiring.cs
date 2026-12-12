using PlantTouchZombie.Data;
using UnityEditor;
using UnityEngine;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// AG-11: Configures Sprite/Audio import settings for newly imported PvZ placeholder art & SFX
    /// and wires them into the 5 new PlantData ScriptableObjects without modifying any combat stats or scenes.
    /// </summary>
    public static class Ag11PlaceholderWiring
    {
        private const string RepeaterSpritePath = "Assets/Art/Plants/Repeater/PvZPlaceholder/Repeater_placeholder.png";
        private const string CabbageSpritePath = "Assets/Art/Plants/CabbagePult/PvZPlaceholder/CabbagePult_placeholder.png";
        private const string MelonSpritePath = "Assets/Art/Plants/MelonPult/PvZPlaceholder/MelonPult_placeholder.png";
        private const string StraightShroomSpritePath = "Assets/Art/Plants/StraightShroom/PvZPlaceholder/StraightShroom_placeholder.png";
        private const string LobShroomSpritePath = "Assets/Art/Plants/LobShroom/PvZPlaceholder/LobShroom_placeholder.png";
        private const string CabbageProjPath = "Assets/Art/Projectiles/PvZPlaceholder/Projectile_Cabbage.png";
        private const string MelonProjPath = "Assets/Art/Projectiles/PvZPlaceholder/Projectile_Melon.png";
        private const string SporeProjPath = "Assets/Art/Projectiles/PvZPlaceholder/Projectile_Spore.png";

        [MenuItem("PlantTouchZombie/Wire AG-11 Placeholder Art & SFX")]
        public static void Run()
        {
            // 1. Configure all 5 plant sprites with tiered sizes relative to Peashooter_Idle visible height (0.60 wu; 0.768 wu at 1.28 scale):
            //    StraightShroom (162px)->PPU 270 (1.00x), LobShroom (140px)->PPU 233 (1.00x),
            //    Repeater (120px)->PPU 182 (~1.10x), CabbagePult (142px)->PPU 163 (~1.45x), MelonPult (178px)->PPU 185 (~1.60x).
            ConfigureSprite(RepeaterSpritePath, new Vector2(0.5f, 0.08f), 182f);
            ConfigureSprite(CabbageSpritePath, new Vector2(0.5f, 0.08f), 163f);
            ConfigureSprite(MelonSpritePath, new Vector2(0.5f, 0.08f), 185f);
            ConfigureSprite(StraightShroomSpritePath, new Vector2(0.5f, 0.08f), 270f);
            ConfigureSprite(LobShroomSpritePath, new Vector2(0.5f, 0.08f), 233f);

            // 2. Configure projectile sprites: Sprite 2D Single, PPU 100, center pivot (0.5, 0.5), MaxSize 512, non-readable
            ConfigureSprite(CabbageProjPath, new Vector2(0.5f, 0.5f), 100f);
            ConfigureSprite(MelonProjPath, new Vector2(0.5f, 0.5f), 100f);
            ConfigureSprite(SporeProjPath, new Vector2(0.5f, 0.5f), 100f);

            // 3. Configure new short SFX audio clips: DecompressOnLoad
            ConfigureSfx("Assets/Audio/SFX/plant.ogg");
            ConfigureSfx("Assets/Audio/SFX/melonimpact.ogg");
            ConfigureSfx("Assets/Audio/SFX/puff.ogg");
            ConfigureSfx("Assets/Audio/SFX/fume.ogg");

            AssetDatabase.Refresh();

            // 4. Load sprites & SFX
            var repeaterSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RepeaterSpritePath);
            var cabbageSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CabbageSpritePath);
            var melonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MelonSpritePath);
            var straightShroomSprite = AssetDatabase.LoadAssetAtPath<Sprite>(StraightShroomSpritePath);
            var lobShroomSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LobShroomSpritePath);
            var cabbageProj = AssetDatabase.LoadAssetAtPath<Sprite>(CabbageProjPath);
            var melonProj = AssetDatabase.LoadAssetAtPath<Sprite>(MelonProjPath);
            var sporeProj = AssetDatabase.LoadAssetAtPath<Sprite>(SporeProjPath);

            var throwSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/throw.ogg");
            var splatSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/splat.ogg");
            var melonImpactSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/melonimpact.ogg");
            var puffSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/puff.ogg");
            var fumeSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/fume.ogg");

            // 5. Wire into PlantData ScriptableObjects (combat stats untouched)
            WirePlant("Assets/Data/Plants/Repeater.asset", repeaterSprite, clearPlantAnimator: true,
                projectileSprite: null, clearProjAnimator: false, shootSfx: null, impactSfx: null);

            // CabbagePult: wire supplied CabbagePult_placeholder.png + projectile + SFX
            WirePlant("Assets/Data/Plants/CabbagePult.asset", cabbageSprite, clearPlantAnimator: true,
                projectileSprite: cabbageProj, clearProjAnimator: true, shootSfx: throwSfx, impactSfx: splatSfx);

            WirePlant("Assets/Data/Plants/MelonPult.asset", melonSprite, clearPlantAnimator: true,
                projectileSprite: melonProj, clearProjAnimator: true, shootSfx: throwSfx, impactSfx: melonImpactSfx);

            WirePlant("Assets/Data/Plants/StraightShroom.asset", straightShroomSprite, clearPlantAnimator: true,
                projectileSprite: null, clearProjAnimator: false, shootSfx: fumeSfx, impactSfx: null);

            WirePlant("Assets/Data/Plants/LobShroom.asset", lobShroomSprite, clearPlantAnimator: true,
                projectileSprite: sporeProj, clearProjAnimator: true, shootSfx: puffSfx, impactSfx: splatSfx);

            AssetDatabase.SaveAssets();
            Debug.Log("[Ag11PlaceholderWiring] Completed import configuration and PlantData wiring.");
        }

        private static void ConfigureSprite(string path, Vector2 pivot, float pixelsPerUnit)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Ag11PlaceholderWiring] TextureImporter missing for " + path);
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsToUnits = pixelsPerUnit;
            importer.maxTextureSize = 512;
            importer.isReadable = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        private static void ConfigureSfx(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Ag11PlaceholderWiring] AudioImporter missing for " + path);
                return;
            }

            var sample = importer.defaultSampleSettings;
            sample.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = sample;
            importer.SaveAndReimport();
        }

        private static void WirePlant(
            string assetPath,
            Sprite defaultSprite,
            bool clearPlantAnimator,
            Sprite projectileSprite,
            bool clearProjAnimator,
            AudioClip shootSfx,
            AudioClip impactSfx)
        {
            var data = AssetDatabase.LoadAssetAtPath<PlantData>(assetPath);
            if (data == null)
            {
                Debug.LogError("[Ag11PlaceholderWiring] PlantData not found: " + assetPath);
                return;
            }

            if (defaultSprite != null) data.defaultSprite = defaultSprite;
            if (clearPlantAnimator) data.animatorController = null;
            if (projectileSprite != null) data.projectileSprite = projectileSprite;
            if (clearProjAnimator) data.projectileAnimator = null;
            if (shootSfx != null) data.shootSfx = shootSfx;
            if (impactSfx != null) data.impactSfx = impactSfx;

            EditorUtility.SetDirty(data);
            Debug.Log($"[Ag11PlaceholderWiring] Wired {data.name}: sprite={(data.defaultSprite != null ? data.defaultSprite.name : "null")}, proj={(data.projectileSprite != null ? data.projectileSprite.name : "null")}, shoot={(data.shootSfx != null ? data.shootSfx.name : "null")}, impact={(data.impactSfx != null ? data.impactSfx.name : "null")}");
        }
    }
}
