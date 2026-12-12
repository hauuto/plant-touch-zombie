using System.Collections.Generic;
using System.Text;
using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.UI
{
    /// <summary>
    /// Formats Vietnamese combat stats and a 1-line description directly from PlantData
    /// (zero hardcoded duplicate stat numbers) for the Plant Picker detail strip.
    /// </summary>
    public static class PlantStatsFormatter
    {
        public static string FormatStatsLine(PlantData data)
        {
            if (data == null) return string.Empty;

            var sb = new StringBuilder();
            sb.Append("Sát thương: ").Append(data.damage);
            sb.Append(" | Đạn: ").Append(data.projectileStyle == ProjectileStyle.Lob ? "Vòng cung" : "Thẳng");

            if (data.maxMatchingTargets > 1)
            {
                sb.Append(" | Mục tiêu: ").Append(data.maxMatchingTargets);
            }

            var effects = new List<string>();
            if (data.slowNearestOnKill)
            {
                int slowPct = Mathf.RoundToInt((1f - data.slowSpeedMultiplier) * 100f);
                effects.Add($"Làm chậm {slowPct}% ({data.slowDuration:0.#}s)");
            }
            if (data.extraSplashTargets > 0)
            {
                string prefix = data.plantType == PlantType.FirePeashooter ? "Đạn lửa lan" : "Lan";
                effects.Add($"{prefix} +{data.extraSplashTargets} mục tiêu ({data.splashDamage} ST)");
            }
            if (data.adjacentLaneSplash > 0)
            {
                effects.Add($"Lan 2 làn kề ({data.adjacentLaneSplash} ST)");
            }

            if (effects.Count > 0)
            {
                sb.Append(" | Hiệu ứng: ").Append(string.Join(", ", effects));
            }

            sb.Append(data.laneBound
                ? " | Bám làn: Có (vẽ I, 2-5 để đổi làn)"
                : " | Bám làn: Không");

            return sb.ToString();
        }

        public static string FormatShortDescription(PlantData data)
        {
            if (data == null) return string.Empty;

            if (data.laneBound && data.projectileStyle == ProjectileStyle.Lob)
            {
                return "Bắn bào tử vòng cung cùng làn và lan 2 làn kề; vẽ I hoặc 2-5 để chuyển làn.";
            }
            if (data.laneBound)
            {
                return "Bắn thẳng sát thương cao trên làn đang đứng; vẽ I hoặc 2-5 để chuyển làn.";
            }
            if (data.projectileStyle == ProjectileStyle.Lob && data.extraSplashTargets > 0)
            {
                return "Ném cầu qua vật cản, trúng cả làn nước và gây sát thương lan quanh mục tiêu.";
            }
            if (data.projectileStyle == ProjectileStyle.Lob)
            {
                return "Ném đạn vòng cung xuyên qua lá chắn và đánh trúng zombie dưới nước.";
            }
            if (data.slowNearestOnKill)
            {
                return "Bắn thẳng hạ mục tiêu và làm chậm zombie gần nhất để kéo giãn đội hình.";
            }
            if (data.maxMatchingTargets > 1)
            {
                return "Bắn cùng lúc nhiều zombie trùng ký hiệu trên sân, rất mạnh khi đông quân.";
            }
            if (data.extraSplashTargets > 0)
            {
                return "Đạn lửa bắn thẳng gây sát thương chính và lan sang các zombie đứng gần.";
            }
            if (data.damage >= 2)
            {
                return "Bắn thẳng sát thương cao, hạ nhanh zombie giáp dày và mục tiêu trên không.";
            }
            return "Bắn thẳng linh hoạt mọi làn, trúng cả zombie bay trên không.";
        }

        public static string FormatFullPanelText(PlantData data)
        {
            if (data == null) return string.Empty;
            string name = !string.IsNullOrEmpty(data.displayNameVi) ? data.displayNameVi : data.plantType.ToString();
            return $"{name} — {FormatStatsLine(data)}\n{FormatShortDescription(data)}";
        }
    }
}
