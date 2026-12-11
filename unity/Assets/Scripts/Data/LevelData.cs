using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlantTouchZombie.Data
{
    [Serializable]
    public class WaveSpawnEntry
    {
        public ZombieData zombie;
        public int count = 1;
        public float interval = 1.6f;
    }

    [Serializable]
    public class WaveDefinition
    {
        public float delayBeforeWave = 2f;
        public bool isFinalWave = false;
        [Tooltip("PvZ-style flag wave: banner + short pause, then a dense burst. Final waves are always huge.")]
        public bool isHugeWave = false;
        public bool IsHuge => isHugeWave || isFinalWave;
        public List<WaveSpawnEntry> entries = new List<WaveSpawnEntry>();
    }

    [CreateAssetMenu(fileName = "LevelData", menuName = "PlantTouchZombie/Level Data")]
    public class LevelData : ScriptableObject
    {
        public int levelNumber = 1;
        public string levelTitle = "Level 1";
        public bool isNight = false;
        public PlantData plant;

        [Header("Sun Economy")]
        public int startingSun = 50;

        [Header("Symbol Generation")]
        [Tooltip("True = include symbols from previous levels up to this level.")]
        public bool cumulativeSymbols = true;
        [Range(0f, 0.85f)]
        [Tooltip("Chance to reuse an active zombie's symbol (useful for Level 3 Threepeater).")]
        public float duplicateSymbolBias = 0.15f;

        [Header("Waves")]
        public List<WaveDefinition> waves = new List<WaveDefinition>();
    }
}
