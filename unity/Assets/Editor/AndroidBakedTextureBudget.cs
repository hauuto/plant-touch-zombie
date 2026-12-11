using System;
using UnityEditor;

namespace PlantTouchZombie.Editor
{
    /// <summary>
    /// Applies an Android-only texture budget (512px, ETC2 RGBA8, no mipmaps, non-readable)
    /// to Assets/PvZBakedSymbols/ ONLY when the environment variable PTZ_ANDROID_BUDGET=1 is set.
    /// When unset (default), does nothing so Vỹ's .meta files remain untouched in Git.
    /// After running an Android build with PTZ_ANDROID_BUDGET=1, run:
    ///   git restore unity/Assets/PvZBakedSymbols/
    /// </summary>
    public sealed class AndroidBakedTextureBudget : AssetPostprocessor
    {
        public const string EnvVarName = "PTZ_ANDROID_BUDGET";
        public const string TargetPrefix = "Assets/PvZBakedSymbols/";
        public const int BakedTextureMaxSize = 512;

        public static bool IsBudgetEnabled =>
            string.Equals(Environment.GetEnvironmentVariable(EnvVarName), "1", StringComparison.Ordinal);

        // Bump version whenever budget settings change so Unity re-imports affected textures.
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!IsBudgetEnabled)
            {
                return;
            }

            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith(TargetPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (assetImporter is not TextureImporter importer)
            {
                return;
            }

            // Configure Android platform override (note: Unity 6 persists this to .meta;
            // restore Assets/PvZBakedSymbols/ after Android build so .meta files stay clean in Git).
            var androidSettings = importer.GetPlatformTextureSettings("Android");
            androidSettings.name = "Android";
            androidSettings.overridden = true;
            androidSettings.maxTextureSize = BakedTextureMaxSize;
            androidSettings.format = TextureImporterFormat.ETC2_RGBA8;
            androidSettings.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(androidSettings);

            // Disable mipmaps and Read/Write only when the active build target is Android,
            // preserving filterMode and alphaIsTransparency as authored.
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                importer.mipmapEnabled = false;
                importer.isReadable = false;
            }
        }
    }
}
