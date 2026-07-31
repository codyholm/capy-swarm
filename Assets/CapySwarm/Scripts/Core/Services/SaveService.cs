using System;
using System.Collections.Generic;
using System.Globalization;
using CapySwarm.Config;
using CapySwarm.Types;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CapySwarm.Services
{
    /// <summary>
    /// Serializes persistent game state as versioned JSON and restores it with defensive field
    /// readers, invariant normalization, and corrupt-file backup behavior.
    /// </summary>
    public static class SaveService
    {
        private static readonly Action<string> NoOpErrorAction = _ => { };
        private static Action<string> _errorAction;

        internal const int CurrentSaveVersion = 1;

        internal static bool HasRuntimeDefault => _errorAction != null;

        internal static Action<string> ErrorAction
        {
            get => _errorAction ?? NoOpErrorAction;
            set => _errorAction = value;
        }

        internal static void ConfigureRuntimeDefault(Action<string> error)
        {
            if (_errorAction == null)
                _errorAction = error;
        }

        internal static void ResetDelegates() => _errorAction = null;

        private const string JsonKeySaveVersion = "saveVersion";
        private const string JsonKeyCoins = "coins";
        private const string JsonKeyBestScore = "bestScore";
        private const string JsonKeySelectedSkinId = "selectedSkinId";
        private const string JsonKeyUnlockedSkinIds = "unlockedSkinIds";
        private const string JsonKeyUnlockedArenaIds = "unlockedArenaIds";
        private const string JsonKeyArenaHighScores = "arenaHighScores";
        private const string JsonKeyArcadeBestScores = "arcadeBestScores";
        private const string JsonKeyEndlessBestScores = "endlessBestScores";
        private const string JsonKeyMusicEnabled = "musicEnabled";
        private const string JsonKeySoundEnabled = "soundEnabled";
        private const string JsonKeyHapticsEnabled = "hapticsEnabled";
        private const string JsonKeyJoystickSize = "joystickSize";
        private const string JsonKeyJoystickMode = "joystickMode";
        private const string JsonKeyHighContrastMode = "highContrastMode";
        private const string JsonKeyReducedMotionMode = "reducedMotionMode";
        private const string JsonKeyHasSeenInGameOnboarding = "hasSeenInGameOnboarding";

        // ==================== PUBLIC API ====================

        /// <summary>
        /// Load persistent game state from disk. Never throws: a missing file returns fresh
        /// defaults; a corrupted or unparseable file (including one that throws for any reason
        /// while being interpreted — malformed JSON, an unexpected shape, an out-of-range number a
        /// reader can't recover from, ...) is copied to a `.bak` and fresh defaults are returned; a
        /// file from an unknown future <c>saveVersion</c> is likewise backed up and discarded.
        /// Every successful parse runs the same invariant normalization (defensive field readers,
        /// NormalizeBestScores, SnapJoystickSize, ReconcileSkins) regardless of version.
        /// </summary>
        public static GamePersistentState Load()
        {
            string path = SavePathProvider.SaveFilePath;

            if (path == null)
            {
                return CreateDefaultState();
            }

            if (!System.IO.File.Exists(path))
            {
                return CreateDefaultState();
            }

            string json;
            try
            {
                json = System.IO.File.ReadAllText(path);
            }
            catch (Exception)
            {
                // Defensive: an unreadable file (permissions, IO error) should never brick startup.
                return CreateDefaultState();
            }

            // The version check and LoadFromDict run INSIDE this try/catch (not after it) so
            // any throw while interpreting an already-parsed JObject — not just a JSON syntax
            // error — is treated identically to a corrupted save: back it up, fall back to fresh
            // defaults, never let an exception escape Load().
            try
            {
                var parsed = JToken.Parse(json);
                var dict = parsed as JObject;
                if (dict == null)
                {
                    // Valid JSON but not an object (e.g. a bare array) — treat as corrupted.
                    BackupCorruptFile(path);
                    return CreateDefaultState();
                }

                int version = ReadInt(dict, JsonKeySaveVersion, CurrentSaveVersion);
                if (version > CurrentSaveVersion)
                {
                    BackupCorruptFile(path);
                    return CreateDefaultState();
                }

                return LoadFromDict(dict);
            }
            catch (Exception)
            {
                BackupCorruptFile(path);
                return CreateDefaultState();
            }
        }

        public static void Save(GamePersistentState state)
        {
            if (state == null) return;

            try
            {
                string directory = SavePathProvider.Directory;
                if (directory == null) return;

                System.IO.Directory.CreateDirectory(directory);

                var dict = BuildSaveDict(state);
                string json = dict.ToString(Formatting.Indented);

                string targetPath = SavePathProvider.SaveFilePath;
                string tmpPath = SavePathProvider.TempFilePath;

                WriteFileDurable(tmpPath, json);

                // Collapsing this to the 3-arg File.Move(src, dst, overwrite: true)
                // overload (.NET Standard 2.1+) does NOT compile here (CS1501, confirmed via a
                // real gate run): this project's apiCompatibilityLevel is 6 (.NET Standard 2.0),
                // which doesn't expose that overload. Kept the explicit two-branch form.
                if (System.IO.File.Exists(targetPath))
                {
                    System.IO.File.Replace(tmpPath, targetPath, destinationBackupFileName: null);
                }
                else
                {
                    System.IO.File.Move(tmpPath, targetPath);
                }
            }
            catch (Exception ex)
            {
                ErrorAction($"SaveService.Save failed: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // ==================== BUILD / PARSE ====================

        internal static JObject BuildSaveDict(GamePersistentState state)
        {
            return new JObject
            {
                [JsonKeySaveVersion] = CurrentSaveVersion,
                [JsonKeyCoins] = state.Coins,
                [JsonKeyBestScore] = state.BestScore,
                [JsonKeySelectedSkinId] = state.SelectedSkinId,
                [JsonKeyUnlockedSkinIds] = new JArray(GetUnlockedSkinIds(state.Skins)),
                [JsonKeyUnlockedArenaIds] = new JArray(ConvertArenaIdsToStrings(state.UnlockedArenaIds)),
                [JsonKeyArenaHighScores] = ConvertArenaHighScoresToDict(state.ArenaHighScores),
                [JsonKeyArcadeBestScores] = ConvertArenaBestScoresToDict(state.ArcadeBestScores),
                [JsonKeyEndlessBestScores] = ConvertArenaBestScoresToDict(state.EndlessBestScores),
                [JsonKeyMusicEnabled] = state.MusicEnabled,
                [JsonKeySoundEnabled] = state.SoundEnabled,
                [JsonKeyHapticsEnabled] = state.HapticsEnabled,
                [JsonKeyJoystickSize] = state.JoystickSize,
                [JsonKeyJoystickMode] = state.JoystickMode,
                [JsonKeyHighContrastMode] = state.HighContrastMode,
                [JsonKeyReducedMotionMode] = state.ReducedMotionMode,
                [JsonKeyHasSeenInGameOnboarding] = state.HasSeenInGameOnboarding
            };
        }

        internal static GamePersistentState LoadFromDict(JObject dict)
        {
            var state = new GamePersistentState
            {
                Coins = ReadInt(dict, JsonKeyCoins, defaultValue: 0),
                BestScore = ReadInt(dict, JsonKeyBestScore, defaultValue: 0),
                SelectedSkinId = ReadString(dict, JsonKeySelectedSkinId, defaultValue: "default"),
                Skins = SaveLogic.ReconcileSkins(ReadStringArray(dict, JsonKeyUnlockedSkinIds)),
                UnlockedArenaIds = ParseUnlockedArenas(ReadStringArray(dict, JsonKeyUnlockedArenaIds)),
                ArenaHighScores = ParseArenaHighScores(dict[JsonKeyArenaHighScores]),
                ArcadeBestScores = ParseArenaBestScores(dict[JsonKeyArcadeBestScores]),
                EndlessBestScores = ParseArenaBestScores(dict[JsonKeyEndlessBestScores]),
                MusicEnabled = ReadBool(dict, JsonKeyMusicEnabled, defaultValue: true),
                SoundEnabled = ReadBool(dict, JsonKeySoundEnabled, defaultValue: true),
                HapticsEnabled = ReadBool(dict, JsonKeyHapticsEnabled, defaultValue: true),
                JoystickSize = ReadFloat(dict, JsonKeyJoystickSize, defaultValue: 1.0f),
                JoystickMode = ReadInt(dict, JsonKeyJoystickMode, defaultValue: 1), // 0=Fixed, 1=Dynamic
                HighContrastMode = ReadBool(dict, JsonKeyHighContrastMode, defaultValue: false),
                ReducedMotionMode = ReadBool(dict, JsonKeyReducedMotionMode, defaultValue: false),
                HasSeenInGameOnboarding = ReadBool(dict, JsonKeyHasSeenInGameOnboarding, defaultValue: false)
            };

            // Invariant normalization, kept on every load regardless of version: joystick
            // snap + best-score sort/clamp/recompute. ReconcileSkins already ran above.
            state.JoystickSize = SaveLogic.SnapJoystickSize(state.JoystickSize);
            // Any joystickMode outside {0,1} (the retired third mode value, or a corrupted/future
            // value) normalizes to Dynamic, same invariant treatment as JoystickSize above.
            state.JoystickMode = SaveLogic.NormalizeJoystickMode(state.JoystickMode);
            SaveLogic.NormalizeBestScores(state);

            state.SelectedSkinId = SaveLogic.ReconcileSelectedSkin(state.SelectedSkinId, state.Skins);

            return state;
        }

        // ==================== PRIVATE HELPERS ====================

        private static GamePersistentState CreateDefaultState()
        {
            return new GamePersistentState
            {
                // Reuse ReconcileSkins with no unlocked ids rather than a raw shallow copy of
                // Skins.DefaultSkins: it deep-copies each CapySkin (so the default roster's shared
                // static instances are never mutated by a later purchase) and already encodes the
                // "default is always unlocked, everything else locked" rule fresh state needs.
                Skins = SaveLogic.ReconcileSkins(Array.Empty<string>())
            };
        }

        private static void BackupCorruptFile(string path)
        {
            try
            {
                System.IO.File.Copy(path, SavePathProvider.BackupFilePath, overwrite: true);
            }
            catch (Exception)
            {
                // Best-effort backup; a failure here must never block falling back to defaults.
            }
        }

        /// <summary>
        /// Writes <paramref name="contents"/> to <paramref name="path"/> and forces the bytes
        /// to physical disk (<see cref="System.IO.FileStream.Flush(bool)"/> with
        /// <c>flushToDisk: true</c>) before returning — a durability barrier so the subsequent
        /// atomic rename can't surface an empty/truncated file if the process is killed right after
        /// the write syscall returns but before the OS has actually persisted the data.
        /// </summary>
        private static void WriteFileDurable(string path, string contents)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(contents);
            using (var stream = new System.IO.FileStream(
                path, System.IO.FileMode.Create, System.IO.FileAccess.Write, System.IO.FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
        }


        internal static bool ReadBool(JObject dict, string key, bool defaultValue)
        {
            if (dict == null || !dict.TryGetValue(key, out var token) || token.Type == JTokenType.Null)
                return defaultValue;

            switch (token.Type)
            {
                case JTokenType.Boolean: return token.Value<bool>();
                case JTokenType.Integer:
                case JTokenType.Float:
                    return TryReadNumeric(token, out double numeric) ? Math.Abs(numeric) > 0.0001 : defaultValue;
                case JTokenType.String:
                    return bool.TryParse(token.Value<string>(), out bool parsed) ? parsed : defaultValue;
                default: return defaultValue;
            }
        }

        internal static float ReadFloat(JObject dict, string key, float defaultValue)
        {
            if (dict == null || !dict.TryGetValue(key, out var token) || token.Type == JTokenType.Null)
                return defaultValue;

            switch (token.Type)
            {
                case JTokenType.Float:
                case JTokenType.Integer:
                    return TryReadNumeric(token, out double numeric) ? ClampToFloat(numeric) : defaultValue;
                case JTokenType.String:
                    return float.TryParse(token.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                        ? parsed
                        : defaultValue;
                default: return defaultValue;
            }
        }

        internal static int ReadInt(JObject dict, string key, int defaultValue)
        {
            if (dict == null || !dict.TryGetValue(key, out var token) || token.Type == JTokenType.Null)
                return defaultValue;

            switch (token.Type)
            {
                case JTokenType.Integer:
                case JTokenType.Float:
                    return TryReadNumeric(token, out double numeric) ? ClampToInt(numeric) : defaultValue;
                case JTokenType.String:
                    return int.TryParse(token.Value<string>(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                        ? parsed
                        : defaultValue;
                default: return defaultValue;
            }
        }

        internal static string ReadString(JObject dict, string key, string defaultValue)
        {
            if (dict == null || !dict.TryGetValue(key, out var token) || token.Type == JTokenType.Null)
                return defaultValue;

            return token.Type == JTokenType.String ? token.Value<string>() : defaultValue;
        }

        internal static List<string> ReadStringArray(JObject dict, string key)
        {
            var result = new List<string>();
            if (dict == null || !dict.TryGetValue(key, out var token) || token.Type != JTokenType.Array)
                return result;

            foreach (var item in (JArray)token)
            {
                if (item.Type == JTokenType.String)
                    result.Add(item.Value<string>());
            }
            return result;
        }

        /// <summary>
        /// Reads a `JTokenType.Integer`/`JTokenType.Float` token as a <see cref="double"/>
        /// (wide enough for any JSON number Newtonsoft can produce — long, ulong, or
        /// System.Numerics.BigInteger for values beyond Int64 range — without narrow-casting to
        /// `int`/`float` first, which is what threw <see cref="OverflowException"/> for
        /// out-of-Int32-range integers). Returns false (never throws) if the underlying conversion
        /// still somehow fails, so every call site can fall back to its own default.
        /// </summary>
        private static bool TryReadNumeric(JToken token, out double value)
        {
            value = 0d;
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float))
                return false;

            try
            {
                value = token.Value<double>();
                return true;
            }
            catch (Exception)
            {
                // token.Value<double>() itself throws (not just int/float) for a JTokenType.Integer
                // token backed by a System.Numerics.BigInteger too large for Newtonsoft's normal
                // numeric conversion path (JSON integer literals beyond Int64.MaxValue/MinValue).
                // BigInteger -> double never throws (it saturates to +-Infinity for truly
                // astronomical magnitudes rather than overflowing), so recover by reading the raw
                // boxed value and converting explicitly instead of giving up.
                try
                {
                    if (token is JValue jValue && jValue.Value is System.Numerics.BigInteger big)
                    {
                        value = (double)big;
                        return true;
                    }
                }
                catch (Exception)
                {
                    // fall through to failure below
                }

                value = 0d;
                return false;
            }
        }

        /// <summary>Clamps into the representable <see cref="int"/> range instead of overflowing.</summary>
        private static int ClampToInt(double value)
        {
            if (double.IsNaN(value)) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            if (value <= int.MinValue) return int.MinValue;
            return (int)value;
        }

        /// <summary>Clamps into the representable <see cref="float"/> range instead of overflowing.</summary>
        private static float ClampToFloat(double value)
        {
            if (double.IsNaN(value)) return 0f;
            if (value >= float.MaxValue) return float.MaxValue;
            if (value <= float.MinValue) return float.MinValue;
            return (float)value;
        }


        private static List<string> GetUnlockedSkinIds(List<CapySkin> skins)
        {
            var ids = new List<string>();
            if (skins == null) return ids;
            foreach (var skin in skins)
            {
                if (skin.Unlocked) ids.Add(skin.Id);
            }
            return ids;
        }

        private static List<string> ConvertArenaIdsToStrings(List<ArenaId> ids)
        {
            var result = new List<string>();
            if (ids == null) return result;
            foreach (var id in ids) result.Add(id.ToString());
            return result;
        }

        private static List<ArenaId> ParseUnlockedArenas(List<string> ids)
        {
            var list = new List<ArenaId>();
            if (ids != null)
            {
                foreach (var idStr in ids)
                {
                    if (TryParseDefinedArenaId(idStr, out var arenaId))
                        list.Add(arenaId);
                }
            }
            if (list.Count == 0) list.Add(ArenaId.Mall);
            return list;
        }

        private static JObject ConvertArenaHighScoresToDict(Dictionary<ArenaId, int> scores)
        {
            var obj = new JObject();
            if (scores == null) return obj;
            foreach (var kvp in scores) obj[kvp.Key.ToString()] = kvp.Value;
            return obj;
        }

        private static Dictionary<ArenaId, int> ParseArenaHighScores(JToken token)
        {
            var scores = new Dictionary<ArenaId, int>();
            if (!(token is JObject obj)) return scores;

            foreach (var prop in obj.Properties())
            {
                if (!TryParseDefinedArenaId(prop.Name, out var arenaId)) continue;
                scores[arenaId] = TryReadNumeric(prop.Value, out double numeric) ? ClampToInt(numeric) : 0;
            }
            return scores;
        }

        private static JObject ConvertArenaBestScoresToDict(Dictionary<ArenaId, List<int>> scores)
        {
            var obj = new JObject();
            if (scores == null) return obj;

            foreach (var kvp in scores)
            {
                var arr = new JArray();
                if (kvp.Value != null)
                {
                    foreach (var score in kvp.Value) arr.Add(score);
                }
                obj[kvp.Key.ToString()] = arr;
            }
            return obj;
        }

        private static Dictionary<ArenaId, List<int>> ParseArenaBestScores(JToken token)
        {
            var scores = new Dictionary<ArenaId, List<int>>();
            if (!(token is JObject obj)) return scores;

            foreach (var prop in obj.Properties())
            {
                if (!TryParseDefinedArenaId(prop.Name, out var arenaId)) continue;

                var list = new List<int>();
                if (prop.Value.Type == JTokenType.Array)
                {
                    foreach (var item in (JArray)prop.Value)
                    {
                        if (TryReadNumeric(item, out double numeric))
                            list.Add(ClampToInt(numeric));
                    }
                }

                list.Sort((a, b) => b.CompareTo(a));
                if (list.Count > 3) list.RemoveRange(3, list.Count - 3);

                scores[arenaId] = list;
            }
            return scores;
        }

        /// <summary>
        /// <see cref="Enum.TryParse{TEnum}(string,out TEnum)"/> alone accepts any numeric
        /// string as a raw underlying-value cast (e.g. `"99"` succeeds as `(ArenaId)99`, a value
        /// with no named member) — silently fabricating a phantom arena instead of dropping the
        /// unrecognized id the way a non-numeric garbage string already does. Gate every
        /// arena-id parse site with <see cref="Enum.IsDefined"/> so both kinds of unrecognized id
        /// are dropped identically.
        /// </summary>
        private static bool TryParseDefinedArenaId(string raw, out ArenaId arenaId)
        {
            return Enum.TryParse(raw, out arenaId) && Enum.IsDefined(typeof(ArenaId), arenaId);
        }
    }
}
