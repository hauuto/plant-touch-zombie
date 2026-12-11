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
    }

    public interface ISymbolRecognizer
    {
        void Recognize(List<List<Vector2>> strokes, Texture2D raster, Action<RecognitionResult> onResult);
    }
}
