using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Resource asset holding ambient audio clips (placed at Assets/Resources/PvZAmbientAudioAssets.asset).
    /// Allows runtime ambient audio without modifying scene files.
    /// </summary>
    [CreateAssetMenu(fileName = "PvZAmbientAudioAssets", menuName = "PlantTouchZombie/PvZ Ambient Audio Assets")]
    public class PvZAmbientAudioAssets : ScriptableObject
    {
        public const string ResourcePath = "PvZAmbientAudioAssets";

        private static PvZAmbientAudioAssets _instance;
        public static PvZAmbientAudioAssets Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<PvZAmbientAudioAssets>(ResourcePath);
                return _instance;
            }
        }

        [Header("Zombie Groans")]
        public AudioClip[] zombieGroans;

        [Header("Night Weather (Maps 2 & 4)")]
        public AudioClip rainLoop;
        public AudioClip thunderSfx;
    }
}
