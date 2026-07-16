namespace CapySwarm.Game
{
    /// <summary>
    /// Tracks enemy activation protection using an injected simulation-time delta.
    /// </summary>
    public sealed class EnemyActivationProtection
    {
        private const float FloatRoundingToleranceSeconds = 1e-8f;

        public float RemainingSeconds { get; private set; }

        public bool IsProtected => RemainingSeconds > 0f;

        public void Activate()
        {
            RemainingSeconds = GameConstants.EnemyActivationProtectionSeconds;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
                return;

            RemainingSeconds = dt >= RemainingSeconds
                ? 0f
                : RemainingSeconds - dt;

            // Partitioned deltas can leave a sub-ULP residue at the nominal boundary.
            if (RemainingSeconds > 0f && RemainingSeconds <= FloatRoundingToleranceSeconds)
                RemainingSeconds = 0f;
        }

        public void Reset()
        {
            RemainingSeconds = 0f;
        }
    }
}
