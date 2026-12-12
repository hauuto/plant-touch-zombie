using System.Collections.Generic;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Maps ASCII class slugs from Khoi's 19-class DINOv2-small + LR model
    /// (15 zombie symbols + 4 lane-command digits 2..5) to canonical IDs matching ^[A-Za-z]{1,16}$.
    /// Digits are lane commands only and are NOT added to zombie symbol pools or shared/symbols.json.
    /// </summary>
    public static class SymbolSlugMapper
    {
        // ASCII class order stored in final19_dinov2s_lr.joblib (digits first)
        public static readonly string[] ModelClassSlugs = new string[]
        {
            "2", "3", "4", "5",
            "E", "I", "L", "M", "N", "V",
            "gach", "gon_song", "hexagon", "sam", "sao",
            "tam_giac", "tim", "tron", "vuong"
        };

        private static readonly Dictionary<string, string> SlugToId = new Dictionary<string, string>
        {
            // Lane-command digits (mapped to alphabetic IDs for backend ^[A-Za-z]{1,16}$ compatibility)
            { "2", "two" },
            { "3", "three" },
            { "4", "four" },
            { "5", "five" },
            // 15 zombie symbols
            { "gach", "dash" },
            { "I", "I" },
            { "tron", "circle" },
            { "gon_song", "wave" },
            { "V", "V" },
            { "L", "L" },
            { "tim", "heart" },
            { "tam_giac", "triangle" },
            { "N", "N" },
            { "sam", "lightning" },
            { "M", "M" },
            { "vuong", "square" },
            { "E", "E" },
            { "sao", "star" },
            { "hexagon", "hexagon" }
        };

        public static string ToCanonicalId(string modelSlug)
        {
            if (string.IsNullOrEmpty(modelSlug)) return null;
            return SlugToId.TryGetValue(modelSlug, out string id) ? id : modelSlug;
        }

        public static string FromModelClassIndex(int classIndex)
        {
            if (classIndex < 0 || classIndex >= ModelClassSlugs.Length) return null;
            return ToCanonicalId(ModelClassSlugs[classIndex]);
        }
    }
}
