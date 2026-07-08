using System;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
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
            return GameRng.RangeInclusive(minInclusive, maxInclusive + 1);
        }

        public static float GetFoodSpawnIntervalSeconds(float spawnRatePerSecond, float spawnRateMultiplier)
        {
            float rate = spawnRatePerSecond * spawnRateMultiplier;
            return rate <= 0 ? float.PositiveInfinity : 1f / rate;
        }

        private static void ApplyPickupIconScale(Pickup pickup)
        {
            if (pickup == null) return;
            pickup.transform.localScale = Vector3.one * GameConstants.PickupIconScale;
        }

        /// <summary>Spawns a food pickup at the given position (GAMEPLAY PIXELS).</summary>
        public static Pickup SpawnFood(PickupPool pool, Vector2 position)
        {
            if (pool == null) return null;

            var food = pool.Acquire(PickupType.Food, position);
            ApplyPickupIconScale(food);
            return food;
        }

        /// <summary>Spawns a shield pickup at the given position (GAMEPLAY PIXELS).</summary>
        public static Pickup SpawnShield(PickupPool pool, Vector2 position)
        {
            if (pool == null) return null;

            var shield = pool.Acquire(PickupType.Shield, position);
            ApplyPickupIconScale(shield);
            return shield;
        }

        /// <summary>Spawns an energy pickup at the given position (GAMEPLAY PIXELS).</summary>
        public static Pickup SpawnEnergy(PickupPool pool, Vector2 position)
        {
            if (pool == null) return null;

            var energy = pool.Acquire(PickupType.Energy, position);
            ApplyPickupIconScale(energy);
            return energy;
        }

        public static Pickup SpawnCoinAt(PickupPool pool, Vector2 position, int maxCount, Func<int> getCount)
        {
            if (pool == null || getCount == null) return null;
            if (getCount() >= maxCount) return null;

            var coin = pool.Acquire(PickupType.Coin, position);
            ApplyPickupIconScale(coin);
            return coin;
        }
    }
}
