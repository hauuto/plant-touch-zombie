using UnityEngine;

namespace PlantTouchZombie.Data
{
    public enum ProjectileStyle
    {
        Straight = 0,
        Lob = 1
    }

    public enum PlantType
    {
        Peashooter,
        SnowPea,
        Threepeater,
        FirePeashooter,
        Repeater,
        CabbagePult,
        MelonPult,
        StraightShroom,
        LobShroom
    }

    [CreateAssetMenu(fileName = "PlantData", menuName = "PlantTouchZombie/Plant Data")]
    public class PlantData : ScriptableObject
    {
        public PlantType plantType;
        public string displayNameVi;

        [Header("Combat")]
        public int damage = 1;
        public int maxMatchingTargets = 1;

        [Header("Projectile & Lane Rules")]
        public ProjectileStyle projectileStyle = ProjectileStyle.Straight;
        public float projectileFlightTime = 0f;
        public bool laneBound = false;
        public int adjacentLaneSplash = 0;

        public bool CanHitFlying => projectileStyle == ProjectileStyle.Straight;
        public bool CanHitWaterLane => projectileStyle == ProjectileStyle.Lob;

        [Header("Snow Pea Effect (On Kill)")]
        public bool slowNearestOnKill = false;
        [Range(0.1f, 1f)] public float slowSpeedMultiplier = 0.6f;
        public float slowDuration = 4f;

        [Header("Fire Peashooter Splash")]
        public int extraSplashTargets = 0;
        [Tooltip("Damage dealt to each splash target (kept lower than the main hit so splash never replaces drawing).")]
        public int splashDamage = 1;
        [Min(0f), Tooltip("Fire Peashooter blast radius in lawn tiles around the hit zombie.")]
        public float fireRadiusTiles = 1.5f;
        [Tooltip("Origin for other splash attacks. Fire always spreads from the impact.")]
        public bool splashNearHitTarget = true;

        [Header("Muzzle")]
        [Tooltip("Mouth positions in the plant's local sprite space (units, relative to the feet pivot). One per head; projectile i uses entry i % length.")]
        public Vector2[] muzzleOffsets = { new Vector2(0.19f, 0.47f) };

        [Header("Visuals & Audio")]
        public RuntimeAnimatorController animatorController;
        public bool animateVisualTransform;
        public Sprite defaultSprite;
        public Sprite projectileSprite;
        public RuntimeAnimatorController projectileAnimator;
        public Sprite impactSprite;
        public Color tintColor = Color.white;
        public AudioClip shootSfx;
        public AudioClip impactSfx;
        public AudioClip specialSfx;
    }
}
