using System.Collections.Generic;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Maps ASCII class slugs from the 15-, 19-, or 20-class DINOv2-small + LR model
    /// (15 zombie symbols + optional lane-command digits 2..5 or 2..6) to canonical IDs matching ^[A-Za-z]{1,16}$.
    /// Digits are lane commands only and are NOT added to zombie symbol pools or shared/symbols.json.
    /// </summary>
    public static class SymbolSlugMapper
    {
        // ASCII class order stored in final20_dinov2s_lr.joblib (digits 2..6 first)
        public static readonly string[] ModelClassSlugs20 = new string[]
        {
            "2", "3", "4", "5", "6",
            "E", "I", "L", "M", "N", "V",
            "gach", "gon_song", "hexagon", "sam", "sao",
            "tam_giac", "tim", "tron", "vuong"
        };

        // ASCII class order stored in final19_dinov2s_lr.joblib (digits 2..5 first)
        public static readonly string[] ModelClassSlugs = new string[]
        {
            "2", "3", "4", "5",
            "E", "I", "L", "M", "N", "V",
            "gach", "gon_song", "hexagon", "sam", "sao",
            "tam_giac", "tim", "tron", "vuong"
        };

        public static readonly string[] ModelClassSlugs19 = ModelClassSlugs;

        public static readonly string[] LegacyModelClassSlugs = new string[]
        {
            "E", "I", "L", "M", "N", "V",
            "gach", "gon_song", "hexagon", "sam", "sao", "tam_giac", "tim", "tron", "vuong"
        };

        public static bool IsSupportedClassOrder(IReadOnlyList<string> classes)
        {
            if (classes == null) return false;
            var expected = classes.Count == ModelClassSlugs20.Length ? ModelClassSlugs20
                : classes.Count == ModelClassSlugs19.Length ? ModelClassSlugs19
                : classes.Count == LegacyModelClassSlugs.Length ? LegacyModelClassSlugs : null;
            if (expected == null) return false;
            for (int i = 0; i < expected.Length; i++)
                if (!string.Equals(classes[i], expected[i], System.StringComparison.Ordinal)) return false;
            return true;
        }

        private static readonly Dictionary<string, string> SlugToId = new Dictionary<string, string>
        {
            // Lane-command digits (mapped to alphabetic IDs for backend ^[A-Za-z]{1,16}$ compatibility)
            { "2", "two" },
            { "3", "three" },
            { "4", "four" },
            { "5", "five" },
            { "6", "six" },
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
            return FromModelClassIndex(classIndex, ModelClassSlugs);
        }

        public static string FromModelClassIndex(int classIndex, IReadOnlyList<string> classes)
        {
            if (classes == null || classIndex < 0 || classIndex >= classes.Count) return null;
            return ToCanonicalId(classes[classIndex]);
        }
    }
}
