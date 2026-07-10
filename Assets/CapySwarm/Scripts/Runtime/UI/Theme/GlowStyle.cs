using System;
using UnityEngine;

namespace CapySwarm.UI
{
    [Serializable]
    public struct GlowStyle : IEquatable<GlowStyle>
    {
        public Color Fill;
        public Color BorderColor;
        public float BorderWidth;
        public float CornerRadius;
        public Color GlowColor;
        public float GlowSize;
        public Vector2 GlowOffset;

        public static readonly GlowStyle None = new GlowStyle
        {
            Fill = Color.clear,
            BorderColor = Color.clear,
            BorderWidth = 0f,
            CornerRadius = 0f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public bool Equals(GlowStyle other)
        {
            return Fill.Equals(other.Fill)
                && BorderColor.Equals(other.BorderColor)
                && BorderWidth.Equals(other.BorderWidth)
                && CornerRadius.Equals(other.CornerRadius)
                && GlowColor.Equals(other.GlowColor)
                && GlowSize.Equals(other.GlowSize)
                && GlowOffset.Equals(other.GlowOffset);
        }

        public override bool Equals(object obj) => obj is GlowStyle other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + Fill.GetHashCode();
                hash = hash * 31 + BorderColor.GetHashCode();
                hash = hash * 31 + BorderWidth.GetHashCode();
                hash = hash * 31 + CornerRadius.GetHashCode();
                hash = hash * 31 + GlowColor.GetHashCode();
                hash = hash * 31 + GlowSize.GetHashCode();
                hash = hash * 31 + GlowOffset.GetHashCode();
                return hash;
            }
        }

        /// <summary>
        /// Returns a copy with <see cref="BorderColor"/> and <see cref="GlowColor"/> re-tinted —
        /// the "runtime-tinted StyleBoxFlat" pattern mapping 04 §3 calls out (per-arena accent
        /// borders, bottom-nav active tab, etc.): most dynamic styling isn't a distinct static
        /// recipe, it's a base recipe with its accent color swapped at runtime.
        /// </summary>
        public GlowStyle WithAccent(Color borderColor, Color glowColor)
        {
            GlowStyle copy = this;
            copy.BorderColor = borderColor;
            copy.GlowColor = glowColor;
            return copy;
        }
    }
}
