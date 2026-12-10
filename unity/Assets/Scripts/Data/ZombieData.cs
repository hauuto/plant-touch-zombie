using UnityEngine;

namespace PlantTouchZombie.Data
{
    public enum ZombieType
    {
        Imp,
        Basic,
        Conehead,
        Pogo,
        Buckethead,
        Football,
        Gargantuar
    }

    [CreateAssetMenu(fileName = "ZombieData", menuName = "PlantTouchZombie/Zombie Data")]
    public class ZombieData : ScriptableObject
    {
        public ZombieType zombieType;
        public string displayNameVi;

        [Header("Stats (Baseline x1.0 = 20s per lane)")]
        public int maxHp = 1;
        public float speedMultiplier = 1f;
        public int scoreValue = 100;

        [Header("Movement Style")]
        [Tooltip("Pogo-style: travels in discrete hops (moves only while airborne) instead of walking.")]
        public bool hops = false;
        public float hopHeight = 0.55f;
        public float hopAirTime = 0.55f;
        public float hopGroundTime = 0.16f;

        [Header("Boss Special (Gargantuar)")]
        public bool canThrowImps = false;
        public int throwHpThreshold = 5;
        public int throwImpCount = 3;

        [Header("Visuals & Audio")]
        public RuntimeAnimatorController animatorController;
        public Sprite defaultSprite;
        public float visualScale = 1f;
        public Vector2 symbolOffset = new Vector2(0f, 1.45f);
        public AudioClip spawnSfx;
        public AudioClip deathSfx;
        public AudioClip specialSfx;
    }
}
