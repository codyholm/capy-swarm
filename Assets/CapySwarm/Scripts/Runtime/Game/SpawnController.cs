using System;

namespace CapySwarm.Game
{
    /// <summary>
    /// Owns pickup spawn timers and decides when a spawn should occur.
    /// Pure scheduling; the caller performs actual spawning.
    ///
    /// Spawning is intentionally split: this class owns scheduling while callers instantiate
    /// prefabs under their runtime containers and apply the resulting positions.
    /// </summary>
    public sealed class SpawnController
    {
        private float _foodSpawnTimer;
        private float _shieldSpawnTimer;
        private float _energySpawnTimer;
        private float _coinSpawnTimer;

        public void ResetForNewRound()
        {
            _foodSpawnTimer = 0;
            _shieldSpawnTimer = 0;
            _energySpawnTimer = 0;
            _coinSpawnTimer = 0;
        }

        public void ResetCoinTimer()
        {
            _coinSpawnTimer = 0;
        }

        public bool TryConsumeFoodSpawn(float dt, float intervalSeconds, int currentCount, int maxCount)
        {
            _foodSpawnTimer += dt;

            if (_foodSpawnTimer >= intervalSeconds && currentCount < maxCount)
            {
                _foodSpawnTimer = 0;
                return true;
            }

            return false;
        }

        public bool TryConsumeCoinSpawn(float dt, float intervalSeconds, int currentCount, int maxCount)
        {
            _coinSpawnTimer += dt;

            if (_coinSpawnTimer >= intervalSeconds && currentCount < maxCount)
            {
                _coinSpawnTimer = 0;
                return true;
            }

            return false;
        }

        public bool TryConsumeShieldSpawn(float dt, float intervalSeconds, int currentCount, int maxCount)
        {
            _shieldSpawnTimer += dt;

            if (_shieldSpawnTimer >= intervalSeconds && currentCount < maxCount)
            {
                _shieldSpawnTimer = 0;
                return true;
            }

            return false;
        }

        public bool TryConsumeEnergySpawn(float dt, Func<float> getIntervalSeconds, int currentCount, int maxCount)
        {
            _energySpawnTimer += dt;

            float intervalSeconds = getIntervalSeconds();
            if (_energySpawnTimer >= intervalSeconds && currentCount < maxCount)
            {
                _energySpawnTimer = 0;
                return true;
            }

            return false;
        }

        public static int GetRandomCoinSpawnAmount(int minInclusive, int maxInclusive)
        {
            return GameRng.Range(minInclusive, maxInclusive + 1);
        }

        public static float GetFoodSpawnIntervalSeconds(float spawnRatePerSecond, float spawnRateMultiplier)
        {
            float rate = spawnRatePerSecond * spawnRateMultiplier;
            return rate <= 0 ? float.PositiveInfinity : 1f / rate;
        }

        //     (pickup.transform.localScale *= GameConstants.PickupIconScale).
        //     food-variant icon lookup (variant index via GameRng, decision D2) + Appear() on the
        //     pooled visual child.
        //     gated by maxCount (no-op past the cap).
    }
}
