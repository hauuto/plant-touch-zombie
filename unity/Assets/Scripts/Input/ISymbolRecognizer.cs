using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Input
{
    public struct RecognitionResult
    {
        public string symbolId;
        public float confidence;
        public bool isValid;
    }

    public interface ISymbolRecognizer
    {
        RecognitionResult Recognize(List<List<Vector2>> strokes, Texture2D binaryRaster);
    }
}
