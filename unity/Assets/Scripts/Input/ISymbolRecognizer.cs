using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    public struct RecognitionResult
    {
        public string symbolId;
        public float confidence;
        public bool isValid;
        public string rejectReason;
        public float oodDistance;
        public float inferenceMs;
        internal string diagnosticTopThree;
    }

    public interface ISymbolRecognizer
    {
        void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult);
    }
}
