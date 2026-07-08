using System;

namespace CapySwarm.Game
{
    public static class GameRng
    {
        private static Random _fallback;

        private static Random Source => DemoRng.IsInitialized ? DemoRng.Shared : (_fallback ??= new Random());

        /// <summary>Returns a random float in [0.0, 1.0).</summary>
        public static float NextFloat() => (float)Source.NextDouble();

        /// <summary>Returns a random int in [min, maxExclusive).</summary>
        public static int Range(int min, int maxExclusive) => Source.Next(min, maxExclusive);

        public static int RangeInclusive(int min, int max) => Source.Next(min, max + 1);

        /// <summary>Returns a random float in [min, max).</summary>
        public static float RangeF(float min, float max) => min + (NextFloat() * (max - min));

        /// <summary>Returns true with probability p (0..1).</summary>
        public static bool Chance(float p) => NextFloat() < p;
    }
}
