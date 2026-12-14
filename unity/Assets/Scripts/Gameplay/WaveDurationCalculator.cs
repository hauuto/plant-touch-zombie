using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    public static class WaveDurationCalculator
    {
        public static float SpawnX(WaveSpawnEntry entry, LaneLayout layout)
        {
            float x = entry.spawnMode == SpawnMode.MidField || entry.zombie.zombieType == ZombieType.Bungee
                ? layout.GetColumnX(entry.spawnColumn) : layout.spawnX;
            return entry.zombie.zombieType == ZombieType.BossShark
                ? layout.SharkCenterX(x, entry.zombie.visualScale) : x;
        }

        // First expected arrival at the defense line, before combat or temporary slows.
        public static float Estimate(WaveDefinition wave, LaneLayout layout, float baseSpeed)
        {
            float offset = 0f;
            float earliest = float.PositiveInfinity;
            foreach (var entry in wave.entries)
            {
                if (!entry.zombie || entry.count <= 0) continue;
                float speed = baseSpeed * entry.zombie.speedMultiplier;
                if (speed > 0f)
                {
                    float distance = Mathf.Max(0f, SpawnX(entry, layout) - layout.plantX);
                    float drop = entry.zombie.zombieType == ZombieType.Bungee ? ZombieController.BungeeDropSeconds : 0f;
                    earliest = Mathf.Min(earliest, offset + drop + distance / speed);
                }
                // The spawner also waits after the last zombie of each group.
                offset += entry.count * Mathf.Max(0f, entry.interval);
            }
            return float.IsInfinity(earliest) ? Mathf.Max(1f, offset) : Mathf.Max(.1f, earliest);
        }
    }
}
