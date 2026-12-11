using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    /// <summary>
    /// Pure wave-gating and defeat-progress rules for WaveSpawner.
    /// Kept free of scene dependencies so batchmode self-tests can verify all edge cases directly.
    /// </summary>
    public static class WaveGate
    {
        /// <summary>Normal waves release once remaining alive HP falls strictly below this fraction of previous wave HP.</summary>
        public const float NormalHpThresholdRatio = 0.20f;

        /// <summary>Maximum extra wait beyond delayBeforeWave for normal waves before forcing release.</summary>
        public const float NormalHardCapBonusSeconds = 8f;

        /// <summary>Maximum extra wait beyond delayBeforeWave for huge/flag waves before forcing release.</summary>
        public const float HugeWaveHardCapBonusSeconds = 12f;

        public static float ComputeHardCap(float minDelay, bool isHugeWave)
        {
            float baseDelay = Mathf.Max(0f, minDelay);
            return baseDelay + (isHugeWave ? HugeWaveHardCapBonusSeconds : NormalHardCapBonusSeconds);
        }

        /// <summary>
        /// Decides whether the next wave should be released now.
        /// First wave and boss waves are not gated beyond minDelay.
        /// </summary>
        public static bool ShouldRelease(
            int aliveHp,
            int previousWaveTotalHp,
            float elapsedSinceLastWave,
            float minDelay,
            float hardCap,
            bool isHugeWave,
            int aliveCount,
            bool isFirstWave = false,
            bool isBossWave = false)
        {
            float clampedMin = Mathf.Max(0f, minDelay);
            if (elapsedSinceLastWave < clampedMin)
            {
                return false;
            }

            if (isFirstWave || isBossWave)
            {
                return true;
            }

            float effectiveHardCap = Mathf.Max(clampedMin, hardCap);
            if (elapsedSinceLastWave >= effectiveHardCap)
            {
                return true;
            }

            if (isHugeWave)
            {
                return aliveCount <= 0;
            }

            if (aliveCount <= 0 || aliveHp <= 0)
            {
                return true;
            }

            if (previousWaveTotalHp <= 0)
            {
                return false;
            }

            return aliveHp + 1e-6 < previousWaveTotalHp * (double)NormalHpThresholdRatio;
        }

        /// <summary>
        /// Monotonic, clamped [0, 1] progress based on ZombiesDefeated / TotalZombiesPlanned.
        /// Prevents backward jumps when bosses/bungees dynamically increment TotalZombiesPlanned.
        /// </summary>
        public static float ComputeMonotonicProgress(int zombiesDefeated, int totalZombiesPlanned, float previousProgress)
        {
            if (totalZombiesPlanned <= 0)
            {
                return Mathf.Clamp01(previousProgress);
            }

            float raw = Mathf.Clamp01((float)Mathf.Max(0, zombiesDefeated) / totalZombiesPlanned);
            return Mathf.Clamp01(Mathf.Max(previousProgress, raw));
        }
    }
}
