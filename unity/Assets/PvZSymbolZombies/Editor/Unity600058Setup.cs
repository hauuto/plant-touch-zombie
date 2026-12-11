using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PvZSymbolZombiesEditor
{
    public static class Unity600058Setup
    {
        public const string TargetEditor = "6000.5.8f1";
        private const string Root = "Assets/PvZSymbolZombies";

        [Serializable]
        private sealed class EditorPreparationReport
        {
            public string targetEditor;
            public string actualEditor;
            public string preparedAtUtc;
            public int nativeAssetCount;
            public bool nativeAssetsReserialized;
            public bool playModeStillRequiresManualCheck;
        }

        [MenuItem("Tools/PvZ Symbols/0. Prepare for Unity 6000.5.8f1")]
        public static void Prepare()
        {
            if (!string.Equals(Application.unityVersion, TargetEditor, StringComparison.Ordinal))
            {
                Debug.LogError("This setup targets Unity " + TargetEditor + ". Current editor: " +
                    Application.unityVersion + ". Open the project using the requested Editor version first.");
                return;
            }
            // This is an explicit menu action, never a domain-reload callback.
            // It respects cancellation of the native 'save current scene' prompt.
            if (!PvZSymbolSetup.CreateDemoScene()) return;

            List<string> nativePaths = new List<string>();
            string[] ids = AssetDatabase.FindAssets("", new[] { Root + "/Generated", Root + "/Materials" });
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                string extension = Path.GetExtension(path);
                if (extension == ".prefab" || extension == ".unity" || extension == ".asset" || extension == ".mat")
                    nativePaths.Add(path);
            }
            // Only this kit's assets are upgraded; project-wide settings are untouched.
            AssetDatabase.ForceReserializeAssets(nativePaths,
                ForceReserializeAssetsOptions.ReserializeAssetsAndMetadata);
            AssetDatabase.SaveAssets();
            PvZSymbolSetup.ValidateKit();

            EditorPreparationReport report = new EditorPreparationReport
            {
                targetEditor = TargetEditor,
                actualEditor = Application.unityVersion,
                preparedAtUtc = DateTime.UtcNow.ToString("O"),
                nativeAssetCount = nativePaths.Count,
                nativeAssetsReserialized = true,
                playModeStillRequiresManualCheck = true
            };
            string reportPath = Root + "/Generated/UnityEditorPreparation.json";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            AssetDatabase.ImportAsset(reportPath);
            Debug.Log("Prepared in Unity " + TargetEditor + ". Native prefab/scene data saved. " +
                "Press Play in the open demo scene to check symbols and movement.");
        }
    }
}
