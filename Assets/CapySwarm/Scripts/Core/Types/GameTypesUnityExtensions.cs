using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Game;

namespace CapySwarm.Types
{
    /// <summary>
    /// Unity-side conveniences for the plain (engine-free) data types in this file/namespace.
    /// Colors are authored as hex strings on the data types themselves (see <see cref="ColorHex"/>);
    /// parsing happens here, at consumption time, rather than at data-construction time, so the
    /// plain types stay compilable without a UnityEngine reference.
    /// </summary>
    public static class GameTypesUnityExtensions
    {
        public static Vector2 GetPosition(this ObstacleConfig obstacle) => new Vector2(obstacle.X, obstacle.Y);

        public static Color GetBackgroundColor(this ArenaConfig arena) => arena.BackgroundColorHex == null ? default : ColorHex.Parse(arena.BackgroundColorHex);

        public static Color GetBackgroundColor(this ArenaConfigBase arena) => arena.BackgroundColorHex == null ? default : ColorHex.Parse(arena.BackgroundColorHex);

        public static Color GetColor(this CapySkin skin) => skin.ColorHex == null ? default : ColorHex.Parse(skin.ColorHex);

        public static Color GetColor(this RankInfo rank) => rank.ColorHex == null ? default : ColorHex.Parse(rank.ColorHex);
    }
}
