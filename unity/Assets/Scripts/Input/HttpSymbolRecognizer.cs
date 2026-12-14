using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Sends the 224x224 black-on-white rasterized PNG to ml/best_vit_b16_lr/web_app.py
    /// (or FastAPI /predict endpoint) and parses the ViT-B/16 + kNN OOD response.
    /// </summary>
    public class HttpSymbolRecognizer : MonoBehaviour, ISymbolRecognizer
    {
        [Tooltip("URL of web_app.py or backend /predict endpoint (e.g. http://127.0.0.1:18100/predict).")]
        public string predictUrl = "http://127.0.0.1:18100/predict";
        public int timeoutSeconds = 5;

        [Serializable]
        private class TopEntry
        {
            public string cls;
            public string name;
            public string level;
            public float prob;
        }

        [Serializable]
        private class PredictResponse
        {
            public TopEntry[] top;
            public bool rejected;
            public string reason;
            public float dist;
            public int ink;
        }

        public void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult)
        {
            if (raster == null)
            {
                onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Null raster" });
                return;
            }

            byte[] pngBytes = raster.EncodeToPNG();
            StartCoroutine(PostPredictCoroutine(pngBytes, onResult));
        }

        private IEnumerator PostPredictCoroutine(byte[] pngBytes, Action<RecognitionResult> onResult)
        {
            using (var req = new UnityWebRequest(predictUrl, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(pngBytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "image/png");
                req.timeout = timeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[HttpSymbolRecognizer] Request failed: " + req.error);
                    onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = req.error });
                    yield break;
                }

                try
                {
                    var resp = JsonUtility.FromJson<PredictResponse>(req.downloadHandler.text);
                    if (resp == null || resp.top == null || resp.top.Length == 0)
                    {
                        onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = "Empty response" });
                        yield break;
                    }

                    string diagnostics = Debug.isDebugBuild
                        ? RecognitionDiagnostics.TopThree(resp.top.Length, i => resp.top[i]?.prob ?? float.NaN, i => resp.top[i]?.cls)
                        : null;
                    if (resp.rejected)
                    {
                        onResult?.Invoke(new RecognitionResult
                        {
                            symbolId = SymbolSlugMapper.ToCanonicalId(resp.top[0].cls),
                            confidence = resp.top[0].prob,
                            diagnosticTopThree = diagnostics,
                            isValid = false,
                            rejectReason = resp.reason
                        });
                        yield break;
                    }

                    onResult?.Invoke(new RecognitionResult
                    {
                        symbolId = SymbolSlugMapper.ToCanonicalId(resp.top[0].cls),
                        confidence = resp.top[0].prob,
                        diagnosticTopThree = diagnostics,
                        isValid = true
                    });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[HttpSymbolRecognizer] JSON parse error: " + ex.Message);
                    onResult?.Invoke(new RecognitionResult { isValid = false, rejectReason = ex.Message });
                }
            }
        }
    }
}
