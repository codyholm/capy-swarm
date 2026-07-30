using System;
using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.Game
{
    public enum AnimDirection
    {
        Down,
        Up,
        Left,
        Right,
    }

    /// <summary>One direction's looping walk cycle (ordered frames).</summary>
    [Serializable]
    public sealed class DirectionalWalk
    {
        public AnimDirection Direction;
        public Sprite[] Frames = Array.Empty<Sprite>();
    }

    [CreateAssetMenu(fileName = "CharacterAnimationSet", menuName = "CapySwarm/Character Animation Set")]
    public sealed class CharacterAnimationSet : ScriptableObject
    {
        [Tooltip("Walk playback speed (frames/sec), mirroring the authored SpriteFrames 'speed'. All " +
                 "walk animations share one fps; idle is a single non-looping frame.")]
        public float WalkFps = 12f;

        [Min(0f)]
        [Tooltip("Optional gameplay footprint in pixels. Positive values decouple formation and " +
                 "shadow sizing from transparent presentation padding; zero measures the sprite canvases.")]
        public float AuthoredFootprintPx;

        [Tooltip("Single idle frame (authored 'idle' animation, loop=false).")]
        public Sprite IdleFrame;

        [Tooltip("Per-direction walk cycles. Player=4 dirs; side-facing enemies=Left/Right only.")]
        public DirectionalWalk[] WalkAnimations = Array.Empty<DirectionalWalk>();

        /// <summary>Ordered frames for a direction, or an empty array if that direction is absent.</summary>
        public IReadOnlyList<Sprite> GetWalkFrames(AnimDirection dir)
        {
            if (WalkAnimations != null)
            {
                foreach (var walk in WalkAnimations)
                {
                    if (walk != null && walk.Direction == dir && walk.Frames != null)
                        return walk.Frames;
                }
            }
            return Array.Empty<Sprite>();
        }

        /// <summary>True if this character authored a walk cycle for the given direction.</summary>
        public bool HasDirection(AnimDirection dir) => GetWalkFrames(dir).Count > 0;

        /// <summary>
        /// Number of authored walk directions (player=4, side-facing enemy=2). Counts only directions
        /// that actually have frames, consistent with <see cref="HasDirection"/> — an empty/null slot
        /// in <see cref="WalkAnimations"/> is not an authored direction, so this can never diverge from
        /// what <see cref="GetWalkFrames"/> reports.
        /// </summary>
        public int DirectionCount
        {
            get
            {
                if (WalkAnimations == null)
                    return 0;
                int count = 0;
                foreach (var walk in WalkAnimations)
                {
                    if (walk?.Frames != null && walk.Frames.Length > 0)
                        count++;
                }
                return count;
            }
        }

        public IEnumerable<Sprite> EnumerateAllSprites()
        {
            if (WalkAnimations != null)
            {
                foreach (var walk in WalkAnimations)
                {
                    if (walk?.Frames == null)
                        continue;
                    foreach (var sprite in walk.Frames)
                    {
                        if (sprite != null)
                            yield return sprite;
                    }
                }
            }
            if (IdleFrame != null)
                yield return IdleFrame;
        }
    }
}
