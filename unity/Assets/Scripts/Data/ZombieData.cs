using UnityEngine;

namespace PlantTouchZombie.Data
{
    public enum ZombieMovementTerrain
    {
        Land = 0,
        Water = 1,
        Flying = 2
    }

    public enum ZombieType
    {
        Imp,
        Basic,
        Conehead,
        Pogo,
        Buckethead,
        Football,
        Gargantuar,
        Newspaper,
        DuckyTube,
        Snorkel,
        Balloon,
        ScreenDoor,
        Bungee,
        BombCart,
        BossShroomGargantuar,
        BossShark,
        BossFogGargantuar,
        BossZomboss
    }

    [CreateAssetMenu(fileName = "ZombieData", menuName = "PlantTouchZombie/Zombie Data")]
    public class ZombieData : ScriptableObject
    {
        public static readonly Vector2 DefaultSymbolOffset = new Vector2(0f, 1.45f);

        public ZombieType zombieType;
        public string displayNameVi;

        [Header("Stats (Baseline x1.0 = 20s per lane)")]
        public int maxHp = 1;
        public float speedMultiplier = 1f;
        public int scoreValue = 100;

        [Header("Symbols & Eating")]
        [Tooltip("How many symbols are shown queued above the head; each correct stroke pops the front one.")]
        [Range(1, 3)] public int symbolChainLength = 1;
        [Tooltip("Plant HP (bite-seconds) eaten per second while chewing.")]
        public float biteDps = 1f;

        [Header("Boss Phases")]
        [Tooltip("At these HP fractions the boss winds up a smash: player must draw a 3-symbol chain in time.")]
        public float[] smashPhases = new float[0];
        public float smashWindupSeconds = 4.5f;

        [Header("Movement Style")]
        public ZombieMovementTerrain movementTerrain = ZombieMovementTerrain.Land;
        [Tooltip("Pogo-style: travels in discrete hops (moves only while airborne) instead of walking.")]
        public bool hops = false;
        [Tooltip("Baseline speed multiplier after losing the pogo stick.")]
        public float walkSpeedMultiplier = 1f;
        public float hopHeight = 0.55f;
        public float hopAirTime = 0.55f;
        public float hopGroundTime = 0.16f;

        [Header("Boss Special (Gargantuar)")]
        public bool canThrowImps = false;
        public int throwHpThreshold = 5;
        public int throwImpCount = 3;

        [Header("Visuals & Audio")]
        [Tooltip("Optional face-symbol prefab. Gameplay movement and combat remain owned by ZombieController.")]
        public GameObject faceVisualPrefab;
        [Tooltip("Optional frame animation with a detachable head. Takes precedence over static visuals.")]
        public GameObject animatedVisualPrefab;
        public ZombieMotionRig motionRig;

        [System.Serializable]
        public class BreakPart
        {
            public string effect, nodes, profile;
            public Vector2 pivot;
            public int lost; // Positive HP lost, -1 first direct hit, -2 death.
            public bool stateOnly;
            public Sprite fragment;
        }
        public BreakPart[] breakParts;
        public TextAsset dropMotions;
        public Sprite extraDebris;
        public ZombieMotionRig damagedBody;
        [Tooltip("Baked full-body symbol sprites and special-state art; takes precedence over the legacy prefab.")]
        public BakedZombieVisuals bakedVisuals;
        public RuntimeAnimatorController animatorController;
        public Sprite defaultSprite;
        public float visualScale = 1f;
        [Tooltip("Chiều cao hiển thị theo đơn vị thế giới. 0 = suy từ sprite.")]
        public float visualHeight = 0f;
        public Vector2 symbolOffset = DefaultSymbolOffset;
        public AudioClip spawnSfx;
        public AudioClip deathSfx;
        public AudioClip specialSfx;
    }
}
