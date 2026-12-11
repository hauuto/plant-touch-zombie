using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Sprites/animators for sun and lawn plants. Assign real art on the GameManager
    /// ("Lawn Plant Art"); anything left empty falls back to the code-drawn placeholder.
    /// </summary>
    public static class LawnArt
    {
        public static Sprite sun, sunflower, cherryBomb;
        public static Sprite[] wallNut;
        public static RuntimeAnimatorController sunflowerAnim, wallNutAnim, cherryBombAnim;

        public static Sprite Sun => sun != null ? sun : ProceduralArt.Sun();
        public static Sprite Sunflower => sunflower != null ? sunflower : ProceduralArt.Sunflower();
        public static Sprite CherryBomb => cherryBomb != null ? cherryBomb : ProceduralArt.CherryBomb();

        public static Sprite WallNut(int stage)
        {
            if (wallNut != null && wallNut.Length > 0)
            {
                var s = wallNut[Mathf.Clamp(stage, 0, wallNut.Length - 1)];
                if (s != null) return s;
            }
            return ProceduralArt.WallNut(stage);
        }

        public static RuntimeAnimatorController AnimFor(SupportPlantKind k)
        {
            switch (k)
            {
                case SupportPlantKind.Sunflower: return sunflowerAnim;
                case SupportPlantKind.WallNut: return wallNutAnim;
                case SupportPlantKind.CherryBomb: return cherryBombAnim;
            }
            return null;
        }
    }
}
