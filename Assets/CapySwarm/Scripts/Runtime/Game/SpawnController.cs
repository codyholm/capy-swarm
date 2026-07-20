using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Thin pooled pickup factory. Scheduling, caps, replacement, and effects belong to their
    /// respective runtime owners; every acquisition declares its lifecycle source explicitly.
    /// </summary>
    public static class SpawnController
    {
        public static float GetFoodSpawnIntervalSeconds(float spawnRatePerSecond, float spawnRateMultiplier)
        {
            if (float.IsNaN(spawnRatePerSecond) || float.IsInfinity(spawnRatePerSecond) ||
                float.IsNaN(spawnRateMultiplier) || float.IsInfinity(spawnRateMultiplier))
            {
                return float.NaN;
            }

            float rate = spawnRatePerSecond * spawnRateMultiplier;
            if (float.IsInfinity(rate))
                return float.NaN;
            return rate <= 0f ? 0f : 1f / rate;
        }

        public static Pickup SpawnPickup(
            PickupPool pool,
            PickupType type,
            PickupSource source,
            Vector2 positionPx)
        {
            if (pool == null)
                return null;

            Pickup pickup = pool.Acquire(type, source, positionPx);
            pickup.transform.localScale = Vector3.one * GameConstants.PickupIconScale;

            // Preserve the existing Food proof until the unified lifecycle schema replaces it.
            if (type == PickupType.Food)
            {
                if (CapyTestLog.IsEnabled)
                    CapyTestLog.Spawn("food", count: 1, total: pool.ActiveCount(PickupType.Food));
                DemoReport.Inc("total_spawns");
            }

            return pickup;
        }
    }
}
