using UnityEngine;

namespace CapySwarm.Config
{
    internal static class ColorHex
    {
        public static Color Parse(string hex)
        {
            string withHash = hex.StartsWith("#") ? hex : "#" + hex;
            return ColorUtility.TryParseHtmlString(withHash, out var color)
                ? color
                : Color.magenta; // Loud fallback: a malformed literal should stand out, not silently read as black.
        }
    }
}
