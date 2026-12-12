using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PlantTouchZombie.Input;
#if UNITY_SENTIS
using Unity.InferenceEngine;
#endif

namespace PlantTouchZombie.EditorTools
{
    public static class AiRecognitionSetup
    {
        private const string ModelPath = "Assets/Models/symbol_dinov2s.onnx";
        private const string MetadataPath = "Assets/Models/symbol_dinov2s.meta.json";

        [Serializable] private sealed class Thresholds { public float prob_thr; public float dist_thr; }
        [Serializable] private sealed class Metadata { public Thresholds reject; public int min_ink_pixels; public string onnx_sha256; }
        [Serializable] private sealed class Binding
        {
            public string modelGuid;
            public long modelFileId;
            public string metadataGuid;
            public long metadataFileId;
        }

        [MenuItem("PlantTouchZombie/Prepare AI Recognition")]
        public static void Configure()
        {
            ConfigureScene();
        }

        public static bool ConfigureScene()
        {
#if UNITY_SENTIS
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before assigning the model.");
            if (!File.Exists(ModelPath)) throw new FileNotFoundException("Export the ONNX model before preparing AI recognition.", ModelPath);
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(MetadataPath, ImportAssetOptions.ForceSynchronousImport);
            var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
            var metadata = AssetDatabase.LoadAssetAtPath<TextAsset>(MetadataPath);
            if (model == null || metadata == null) throw new InvalidOperationException("ONNX or metadata failed to import.");
            var settings = JsonUtility.FromJson<Metadata>(metadata.text);
            if (settings == null || settings.reject == null) throw new InvalidOperationException("Model thresholds are missing.");
            if (!string.IsNullOrEmpty(settings.onnx_sha256))
            {
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(ModelPath))
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actual, settings.onnx_sha256, StringComparison.Ordinal))
                        throw new InvalidOperationException("ONNX file does not match its metadata hash. Install the matching model and metadata package.");
                }
            }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");
            var canvas = UnityEngine.Object.FindAnyObjectByType<TouchDrawCanvas>();
            var recognizer = canvas.GetComponent<SentisSymbolRecognizer>();
            canvas.recognizerMode = RecognizerMode.SentisOnDevice;
            canvas.sentisRecognizer = recognizer;
            canvas.multiStrokeGraceSeconds = 0.35f;
            recognizer.modelAsset = model;
            recognizer.modelMetadata = metadata;
            if (recognizer.useModelRejectionThresholds)
            {
                recognizer.probThreshold = settings.reject.prob_thr;
                recognizer.distThreshold = settings.reject.dist_thr;
                recognizer.minInkPixels = settings.min_ink_pixels > 0 ? settings.min_ink_pixels : 40;
            }
            recognizer.maxMsPerFrame = 2.5f;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(model, out string modelGuid, out long modelId);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(metadata, out string metadataGuid, out long metadataId);
            string output = Environment.GetEnvironmentVariable("PTZ_AI_CHECK_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.utmp/ai/unity"));
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "model-binding.json"), JsonUtility.ToJson(new Binding
            { modelGuid = modelGuid, modelFileId = modelId, metadataGuid = metadataGuid, metadataFileId = metadataId }, true));
            Debug.Log("AI recognition prepared: DINOv2-small, validated class metadata and multi-stroke input.");
            return true;
#else
            throw new InvalidOperationException("Enable UNITY_SENTIS for the current target before preparing recognition.");
#endif
        }
    }
}
