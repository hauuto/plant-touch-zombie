using UnityEngine;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Central asset bundle holding real PvZ UI sprites (placed at Assets/Resources/PvZUiAssets.asset).
    /// Skins fall back cleanly to procedural sprites if any field is left empty.
    /// </summary>
    [CreateAssetMenu(fileName = "PvZUiAssets", menuName = "PlantTouchZombie/PvZ UI Assets")]
    public class PvZUiAssets : ScriptableObject
    {
        private static PvZUiAssets _instance;
        public static PvZUiAssets Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<PvZUiAssets>("PvZUiAssets");
                return _instance;
            }
        }

        [Header("HUD & Dialogs")]
        public Sprite woodBoard;
        public Sprite stoneDialog;
        public Sprite victoryBack;
        public Sprite seedPacket;
        public Sprite greenButton;
        public Sprite stoneButton;

        [Header("Flag Meter")]
        public Sprite flagMeterEmpty;
        public Sprite flagMeterFull;
        public Sprite flagHead;
        public Sprite flagPole;
        public Sprite flagCloth;

        [Header("Menu & Level Select")]
        public Sprite tombstone;
        public Sprite challengeWindow;
        public Sprite lockIcon;

        [Header("Lawn Art Fallbacks (for MainMenu decor)")]
        public Sprite sun;
        public Sprite sunflower;
        public Sprite wallNut;
        public Sprite cherryBomb;

        [Header("VFX")]
        public Sprite explosionPowie;

        [Header("Loading Screen")]
        public Sprite loadBarDirt;
        public Sprite loadBarGrass;

        [Header("Plant Picker & Menu Art (AG-6)")]
        public Sprite seedChooserBackground;
        public Sprite seedPacketNoSun;
        public Sprite seedChooserButton2;
        public Sprite seedChooserButton2Glow;
        public Sprite optionsButton;
        public Sprite optionsButtonHighlight;
        public Sprite storeMenuButton;
        public Sprite storeMenuButtonHighlight;
        public Sprite challengeWindowHighlight;
        public Texture2D levelNumbersSheet;
    }
}
