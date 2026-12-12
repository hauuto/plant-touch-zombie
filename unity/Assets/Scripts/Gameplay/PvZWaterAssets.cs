using System.Collections;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Resource bundle holding real PvZ water art (LilyPad, splash frames, plant shadow) and water SFX,
    /// placed at Assets/Resources/PvZWaterAssets.asset so runtime code needs no scene edits.
    /// </summary>
    [CreateAssetMenu(fileName = "PvZWaterAssets", menuName = "PlantTouchZombie/PvZ Water Assets")]
    public class PvZWaterAssets : ScriptableObject
    {
        public const string ResourcePath = "PvZWaterAssets";

        private static PvZWaterAssets _instance;
        public static PvZWaterAssets Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<PvZWaterAssets>(ResourcePath);
                return _instance;
            }
        }

        [Header("Sprites")]
        public Sprite lilyPad;
        public Sprite plantShadow;
        public Sprite whitewater;
        public Sprite whitewaterShadow;
        public Sprite[] splashFrames;

        [Header("Water SFX")]
        public AudioClip plantWaterSfx;
        public AudioClip zombieEnteringWaterSfx;
        public AudioClip zombieSplashSfx;
    }

    /// <summary>
    /// Short-lived animated splash sprite spawned when a zombie enters a water lane.
    /// </summary>
    public class WaterSplashEffect : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Sprite[] _frames;
        private float _frameDuration;

        public static void PlayEntry(Vector3 position, int sortingOrder)
        {
            Spawn(position, sortingOrder);
            var assets = PvZWaterAssets.Instance;
            if (assets == null || AudioManager.Instance == null) return;
            var clip = assets.zombieEnteringWaterSfx != null ? assets.zombieEnteringWaterSfx : assets.zombieSplashSfx;
            if (clip != null) AudioManager.Instance.PlaySfx(clip, 0.55f);
        }

        public static void Spawn(Vector3 position, int sortingOrder, float size = .65f)
        {
            if (!Application.isPlaying) return;
            var assets = PvZWaterAssets.Instance;
            if (assets == null || assets.splashFrames == null || assets.splashFrames.Length == 0) return;

            var go = new GameObject("WaterSplashVFX");
            go.transform.position = position;
            go.transform.localScale = new Vector3(size, size, 1f);
            var fx = go.AddComponent<WaterSplashEffect>();
            fx._sr = go.AddComponent<SpriteRenderer>();
            fx._sr.sortingOrder = sortingOrder;
            fx._frames = assets.splashFrames;
            fx._frameDuration = 0.06f;
            fx.StartCoroutine(fx.PlayRoutine());
        }

        private IEnumerator PlayRoutine()
        {
            for (int i = 0; i < _frames.Length; i++)
            {
                if (_frames[i] != null && _sr != null)
                {
                    _sr.sprite = _frames[i];
                }
                yield return new WaitForSeconds(_frameDuration);
            }
            Destroy(gameObject);
        }
    }
}
