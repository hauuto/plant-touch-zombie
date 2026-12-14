using System;
using System.Globalization;

namespace PlantTouchZombie.Input
{
    internal static class RecognitionDiagnostics
    {
        internal static string Candidate(string slug, float probability)
            => SafeSlug(slug) + ":" + probability.ToString("0.000", CultureInfo.InvariantCulture);

        internal static string SafeSlug(string slug)
        {
            if (string.IsNullOrEmpty(slug) || slug.Length > 32) return "-";
            foreach (char c in slug)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z')
                    && !(c >= '0' && c <= '9') && c != '_') return "-";
            return slug;
        }

        internal static string TopThree(int count, Func<int, float> probability, Func<int, string> slug)
        {
            var ranked = new[] { -1, -1, -1 };
            for (int i = 0; i < count; i++)
            {
                float score = probability(i);
                if (float.IsNaN(score) || float.IsInfinity(score)) continue;
                for (int rank = 0; rank < ranked.Length; rank++)
                {
                    if (ranked[rank] >= 0 && score <= probability(ranked[rank])) continue;
                    for (int slot = ranked.Length - 1; slot > rank; slot--) ranked[slot] = ranked[slot - 1];
                    ranked[rank] = i;
                    break;
                }
            }
            var candidates = new string[Math.Min(3, count)];
            int used = 0;
            foreach (int i in ranked)
            {
                if (i < 0) break;
                candidates[used++] = Candidate(slug(i), probability(i));
            }
            return string.Join(",", candidates, 0, used);
        }
    }
}
