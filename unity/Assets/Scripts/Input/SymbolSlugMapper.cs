using System.Collections.Generic;

namespace PlantTouchZombie.Input
{
    /// <summary>
    /// Maps Vietnamese ASCII slugs used by Khoi's ViT-B/16 model
    /// to canonical IDs in shared/symbols.json.
    /// </summary>
    public static class SymbolSlugMapper
    {
        // Alphabetical class order stored in final_vit_b16_lr.joblib (ImageFolder order)
        public static readonly string[] ModelClassSlugs = new string[]
        {
            "E", "I", "L", "M", "N", "V",
            "gach", "gon_song", "hexagon", "sam", "sao",
            "tam_giac", "tim", "tron", "vuong"
        };

        private static readonly Dictionary<string, string> SlugToId = new Dictionary<string, string>
        {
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
