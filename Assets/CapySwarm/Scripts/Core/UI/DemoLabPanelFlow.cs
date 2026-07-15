using System;
using System.Text;

namespace CapySwarm.UI
{
    public static class DemoLabPanelFlow
    {
        public static int ClampTier(int requestedTier, int maxTier)
            => Math.Clamp(requestedTier, 1, Math.Max(1, maxTier));

        public static int ClampCount(int requestedCount, int maxCount)
            => Math.Clamp(requestedCount, 1, Math.Max(1, maxCount));

        /// <summary>Wrap-around "next" index into a list of <paramref name="count"/> items (0 if empty).</summary>
        public static int NextIndex(int current, int count)
        {
            if (count <= 0)
                return 0;

            int wrapped = (current + 1) % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }

        /// <summary>Wrap-around "previous" index into a list of <paramref name="count"/> items (0 if empty).</summary>
        public static int PrevIndex(int current, int count)
        {
            if (count <= 0)
                return 0;

            int wrapped = (current - 1) % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }

        public static string ToDisplayName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return raw ?? string.Empty;

            var builder = new StringBuilder(raw.Length + 4);
            builder.Append(raw[0]);

            for (int i = 1; i < raw.Length; i++)
            {
                char current = raw[i];
                if (char.IsUpper(current) && !char.IsUpper(raw[i - 1]))
                    builder.Append(' ');

                builder.Append(current);
            }

            return builder.ToString();
        }
    }
}
