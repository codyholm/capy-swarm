using System;

namespace CapySwarm.Game
{
    /// <summary>
    /// Static facade for all gameplay-affecting randomness. Delegates to
    /// <see cref="DemoRng"/>'s shared <see cref="System.Random"/> when
    /// <see cref="DemoRng.Initialize"/> has been called (deterministic demo/test runs); otherwise
    /// falls back to a lazily-created, unseeded <see cref="System.Random"/> so ordinary gameplay
    /// still has randomness outside of demo/test contexts.
    ///
    /// Never use UnityEngine.Random for gameplay-affecting randomness — it cannot reproduce
    /// System.Random sequences, which breaks determinism.
    /// </summary>
    public static class GameRng
    {
        private static Random _fallback;

        private static Random Source => DemoRng.IsInitialized ? DemoRng.Shared : (_fallback ??= new Random());

        /// <summary>
        /// The single DemoRng-aware seeded source every gameplay-affecting randomness site should
        /// consume when it has no caller-supplied <see cref="System.Random"/> of its own:
        /// <see cref="DemoRng.Shared"/> once <see cref="DemoRng.Initialize"/> has run, else the same
        /// lazily-created unseeded fallback <see cref="Range"/>/<see cref="NextFloat"/>/etc. already
        /// use. Exposes <see cref="Source"/> publicly so ability call sites (AbilityChoiceSystem,
        /// AbilityEffectContext, AbilityRerollService) stop each minting their own ad-hoc
        /// <c>new Random()</c> fallback and instead share this one instance.
        /// </summary>
        public static Random Shared => Source;

        /// <summary>Initializes the selected round RNG source before measured frame operations.</summary>
        public static void PrepareForRound()
        {
            _ = Source;
        }

        /// <summary>Returns a random float in [0.0, 1.0).</summary>
        public static float NextFloat() => (float)Source.NextDouble();

        /// <summary>Returns a random int in [min, maxExclusive).</summary>
        public static int Range(int min, int maxExclusive) => Source.Next(min, maxExclusive);

        /// <summary>
        /// Returns a random int in [min, max], inclusive on both ends. Use this when the domain's
        /// upper endpoint must be reachable; <see cref="Range"/> excludes its upper endpoint.
        /// </summary>
        public static int RangeInclusive(int min, int max) => Source.Next(min, max + 1);

        /// <summary>Returns a random float in [min, max).</summary>
        public static float RangeF(float min, float max) => min + (NextFloat() * (max - min));

        /// <summary>Returns true with probability p (0..1).</summary>
        public static bool Chance(float p) => NextFloat() < p;
    }
}
