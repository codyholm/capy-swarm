using System;
using System.Collections.Generic;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    public readonly struct PickupStreamDefinition
    {
        public PickupStreamId Id { get; }
        public PickupType MemberType { get; }
        public PickupSource MemberSource { get; }
        public bool Enabled { get; }
        public int Cap { get; }
        public float CadenceSeconds { get; }
        public int RequestCount { get; }
        public float MinimumAgeSeconds { get; }
        public float ProtectedRangePx { get; }

        public PickupStreamDefinition(
            PickupStreamId id,
            PickupType memberType,
            PickupSource memberSource,
            bool enabled,
            int cap,
            float cadenceSeconds,
            int requestCount,
            float minimumAgeSeconds,
            float protectedRangePx)
        {
            if (!Enum.IsDefined(typeof(PickupStreamId), id))
                throw new ArgumentOutOfRangeException(nameof(id));
            if (!Enum.IsDefined(typeof(PickupType), memberType))
                throw new ArgumentOutOfRangeException(nameof(memberType));
            if (!Enum.IsDefined(typeof(PickupSource), memberSource))
                throw new ArgumentOutOfRangeException(nameof(memberSource));
            if (cap < 0)
                throw new ArgumentOutOfRangeException(nameof(cap));
            if (!IsFinite(cadenceSeconds))
                throw new ArgumentOutOfRangeException(nameof(cadenceSeconds));
            if (requestCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(requestCount));
            if (!IsFinite(minimumAgeSeconds) || minimumAgeSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(minimumAgeSeconds));
            if (!IsFinite(protectedRangePx) || protectedRangePx < 0f)
                throw new ArgumentOutOfRangeException(nameof(protectedRangePx));

            Id = id;
            MemberType = memberType;
            MemberSource = memberSource;
            Enabled = enabled;
            Cap = cap;
            CadenceSeconds = cadenceSeconds;
            RequestCount = requestCount;
            MinimumAgeSeconds = minimumAgeSeconds;
            ProtectedRangePx = protectedRangePx;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public sealed class PickupStreamScheduler
    {
        private const int StreamCount = 4;

        private readonly double[] _elapsedSeconds = new double[StreamCount];
        private readonly int[] _pending = new int[StreamCount];

        public bool TryBeginOpportunity(
            PickupStreamDefinition definition,
            float dt,
            out int quantity)
        {
            quantity = 0;
            if (!definition.Enabled || definition.CadenceSeconds <= 0f)
                return false;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                throw new ArgumentOutOfRangeException(nameof(dt));

            int index = GetIndex(definition.Id);
            double elapsed = _elapsedSeconds[index] + dt;
            if (elapsed < definition.CadenceSeconds)
            {
                _elapsedSeconds[index] = elapsed;
                return false;
            }

            _elapsedSeconds[index] = elapsed % definition.CadenceSeconds;
            if (_pending[index] < definition.RequestCount)
                _pending[index] = definition.RequestCount;

            quantity = _pending[index];
            return true;
        }

        public void ResolveUnits(PickupStreamId stream, int count)
        {
            int index = GetIndex(stream);
            if (count < 0 || count > _pending[index])
                throw new ArgumentOutOfRangeException(nameof(count));

            _pending[index] -= count;
        }

        public int GetPending(PickupStreamId stream)
        {
            return _pending[GetIndex(stream)];
        }

        public void Reset()
        {
            Array.Clear(_elapsedSeconds, 0, _elapsedSeconds.Length);
            Array.Clear(_pending, 0, _pending.Length);
        }

        private static int GetIndex(PickupStreamId stream)
        {
            int index = (int)stream;
            if ((uint)index >= StreamCount)
                throw new ArgumentOutOfRangeException(nameof(stream));

            return index;
        }
    }

    public readonly struct PickupReplacementCandidate
    {
        public int ActiveIndex { get; }
        public PickupType Type { get; }
        public PickupSource Source { get; }
        public float AgeSeconds { get; }
        public float PositionX { get; }
        public float PositionY { get; }

        public PickupReplacementCandidate(
            int activeIndex,
            PickupType type,
            PickupSource source,
            float ageSeconds,
            float positionX,
            float positionY)
        {
            ActiveIndex = activeIndex;
            Type = type;
            Source = source;
            AgeSeconds = ageSeconds;
            PositionX = positionX;
            PositionY = positionY;
        }
    }

    public static class PickupReplacementPolicy
    {
        public static int SelectFarthestEligible(
            IReadOnlyList<PickupReplacementCandidate> candidates,
            PickupStreamDefinition definition,
            float playerX,
            float playerY,
            int maxResults,
            int[] resultIndices)
        {
            if (candidates == null)
                throw new ArgumentNullException(nameof(candidates));
            if (resultIndices == null)
                throw new ArgumentNullException(nameof(resultIndices));
            if (maxResults < 0 || maxResults > resultIndices.Length)
                throw new ArgumentOutOfRangeException(nameof(maxResults));
            if (maxResults == 0)
                return 0;

            float protectedDistanceSquared = definition.ProtectedRangePx * definition.ProtectedRangePx;
            int selectedCount = 0;

            for (int candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
            {
                PickupReplacementCandidate candidate = candidates[candidateIndex];
                if (candidate.Type != definition.MemberType ||
                    candidate.Source != definition.MemberSource ||
                    candidate.AgeSeconds < definition.MinimumAgeSeconds)
                {
                    continue;
                }

                float distanceSquared = DistanceSquared(candidate, playerX, playerY);
                if (distanceSquared <= protectedDistanceSquared)
                    continue;

                int insertionIndex = selectedCount;
                for (int selectedIndex = 0; selectedIndex < selectedCount; selectedIndex++)
                {
                    float selectedDistanceSquared = DistanceSquared(
                        candidates[resultIndices[selectedIndex]], playerX, playerY);
                    if (distanceSquared > selectedDistanceSquared)
                    {
                        insertionIndex = selectedIndex;
                        break;
                    }
                }

                if (insertionIndex >= maxResults)
                    continue;

                int newCount = Math.Min(selectedCount + 1, maxResults);
                for (int shiftIndex = newCount - 1; shiftIndex > insertionIndex; shiftIndex--)
                    resultIndices[shiftIndex] = resultIndices[shiftIndex - 1];

                resultIndices[insertionIndex] = candidateIndex;
                selectedCount = newCount;
            }

            return selectedCount;
        }

        private static float DistanceSquared(
            PickupReplacementCandidate candidate,
            float playerX,
            float playerY)
        {
            float dx = candidate.PositionX - playerX;
            float dy = candidate.PositionY - playerY;
            return (dx * dx) + (dy * dy);
        }
    }
}
