using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Types;
using CapySwarm.UI;

namespace CapySwarm.Validation
{
    public static class AssetAudit
    {
        private const string ScriptsRoot = "Assets/CapySwarm/Scripts";
        private const string ScenesRoot = "Assets/CapySwarm/Content/Scenes";
        private const string GlowMaterialCachePath = "Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCache.cs";
        private const string GlowMaterialCacheFallbackArgument = "ShaderName";
        private static readonly string[] ForbiddenSegments = { "assetlib", "_RawSource" };

        // Matches Resources.Load("path") and Resources.Load<Type>("path"),
        // capturing the quoted path literal.
        private static readonly Regex ResourcesLoadRegex = new Regex(
            @"Resources\s*\.\s*Load\s*(?:<[^>]+>)?\s*\(\s*""([^""]*)""",
            RegexOptions.Compiled);

        // Also matches the bare-identifier form, Resources.Load<T>(SomeConstName) —
        // ThemePalette.Load() writes it this way (Resources.Load<ThemePalette>(ResourcePath)), which
        // the quoted-literal-only regex above silently never matched, undercounting `scanned` and
        // missing a real check on our own highest-traffic Resources.Load call site.
        private static readonly Regex ResourcesLoadIdentifierRegex = new Regex(
            @"Resources\s*\.\s*Load\s*(?:<[^>]+>)?\s*\(\s*([A-Za-z_][A-Za-z0-9_]*)\s*\)",
            RegexOptions.Compiled);

        // Resolves a `private/public/internal const string Name = "value";` declaration textually
        // within the SAME file. Deliberately not a real C# semantic resolver (no cross-file constant
        // lookup, no expression evaluation) — good enough for the "ResourcePath is a const in the same
        // class that calls Resources.Load" pattern this codebase actually uses; anything more exotic
        // is silently skipped rather than guessed at.
        private static readonly Regex ConstStringDeclRegex = new Regex(
            @"const\s+string\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*""([^""]*)""",
            RegexOptions.Compiled);

        // The audit deliberately uses a source scan, not IL inspection: a runtime call is a
        // build-safety violation even if it only survives in a dead branch. Whitespace is allowed
        // around tokens to match ordinary C# formatting without introducing a parser.
        private static readonly Regex ShaderFindRegex = new Regex(
            @"Shader\s*\.\s*Find\s*\(",
            RegexOptions.Compiled);

        private static readonly Regex GlowMaterialCacheFallbackRegex = new Regex(
            @"Shader\s*\.\s*Find\s*\(\s*" + GlowMaterialCacheFallbackArgument + @"\s*\)",
            RegexOptions.Compiled);

        // GlowMaterialCache's documented warning includes the fallback syntax as text. It is not a
        // C# invocation (single quotes cannot supply Shader.Find's string argument), so do not count
        // this exact diagnostic text against the one permitted fallback call below.
        private static readonly Regex GlowMaterialCacheWarningTextRegex = new Regex(
            @"Shader\s*\.\s*Find\s*\(\s*'\{" + GlowMaterialCacheFallbackArgument + @"\}'\s*\)",
            RegexOptions.Compiled);

        /// <summary>Entry point for -executeMethod. Exits the editor process.</summary>
        public static void Run()
        {
            int exitCode = 1;
            try
            {
                exitCode = Audit();
            }
            catch (Exception e)
            {
                Console.WriteLine($"asset_audit: ERROR {e.GetType().Name}: {e.Message}");
                Debug.LogError($"asset_audit: ERROR {e}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        /// <summary>
        /// Runs the audit and returns a process exit code (0 = clean, 1 = violations).
        /// Separated from Run() so it stays unit-testable without terminating the editor.
        /// </summary>
        public static int Audit()
        {
            int scanned = 0;
            var missing = new List<string>();
            var forbidden = new List<string>();

            // (1) Resources.Load path resolution.
            string scriptsDir = ScriptsRoot;
            if (Directory.Exists(scriptsDir))
            {
                foreach (string file in Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories))
                {
                    string source = StripComments(File.ReadAllText(file));
                    foreach (Match m in ResourcesLoadRegex.Matches(source))
                    {
                        string path = m.Groups[1].Value;
                        scanned++;
                        if (Resources.Load<UnityEngine.Object>(path) == null)
                        {
                            missing.Add($"{path}  (in {file})");
                        }
                    }

                    // Bare-identifier form: resolve against same-file `const string Name = "...";`.
                    Dictionary<string, string> constStrings = null;
                    foreach (Match m in ResourcesLoadIdentifierRegex.Matches(source))
                    {
                        constStrings ??= BuildConstStringMap(source);
                        string identifier = m.Groups[1].Value;
                        if (!constStrings.TryGetValue(identifier, out string path))
                            continue; // not a same-file const string — outside this lightweight resolver's scope, skip.

                        scanned++;
                        if (Resources.Load<UnityEngine.Object>(path) == null)
                        {
                            missing.Add($"{path}  (const {identifier}, in {file})");
                        }
                    }
                }
            }

            // (2) Forbidden folder segments across all project assets.
            foreach (string assetPath in AssetDatabase.GetAllAssetPaths())
            {
                if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    continue; // ignore Packages/ and built-in assets
                }

                foreach (string segment in ForbiddenSegments)
                {
                    if (assetPath.IndexOf(segment, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        forbidden.Add(assetPath);
                        break;
                    }
                }
            }

            // (3) ArtCatalog key and required idle-preview resolution.
            var catalogGaps = AuditArtCatalog();

            // (4) Registry completeness: every base arena has a prefab, every enemy species has an
            // animation set.
            var registryGaps = AuditRegistryCompleteness();

            // (5) Missing object references across every scene and every project prefab.
            var missingRefs = AuditMissingReferences();

            // (6) Touch-target size across every scene and every project prefab.
            var touchTargetResult = TouchTargetAudit.Validate();

            // (7) Runtime Shader.Find calls bypass serialized build dependencies.
            var shaderFindViolations = FindRuntimeShaderFindViolations(Directory.GetCurrentDirectory());

            foreach (string m in missing)
            {
                Debug.LogError($"asset_audit: missing Resources ref -> {m}");
            }
            foreach (string f in forbidden)
            {
                Debug.LogError($"asset_audit: forbidden asset path -> {f}");
            }
            foreach (string c in catalogGaps)
            {
                Debug.LogError($"asset_audit: catalog gap -> {c}");
            }
            foreach (string r in registryGaps)
            {
                Debug.LogError($"asset_audit: registry gap -> {r}");
            }
            foreach (string mr in missingRefs)
            {
                Debug.LogError($"asset_audit: missing object reference -> {mr}");
            }
            foreach (var tt in touchTargetResult.Violations)
            {
                Debug.LogError($"asset_audit: touch target undersized -> {tt}");
            }
            foreach (string violation in shaderFindViolations)
            {
                Debug.LogError($"asset_audit: runtime Shader.Find -> {violation}");
            }

            string summary = $"asset_audit: scanned {scanned} refs, missing={missing.Count}, forbidden={forbidden.Count}, " +
                              $"catalog_gaps={catalogGaps.Count}, registry_gaps={registryGaps.Count}, missing_refs={missingRefs.Count}, " +
                              $"touch_target_violations={touchTargetResult.Violations.Count}, " +
                              $"runtime_shader_finds={shaderFindViolations.Count}";
            Console.WriteLine(summary);
            Debug.Log(summary);

            bool clean = missing.Count == 0 && forbidden.Count == 0 && catalogGaps.Count == 0
                         && registryGaps.Count == 0 && missingRefs.Count == 0
                         && touchTargetResult.Violations.Count == 0
                         && shaderFindViolations.Count == 0;
            return clean ? 0 : 1;
        }

        /// <summary>
        /// Finds nonallowlisted runtime <c>Shader.Find</c> calls below a project root. The only
        /// permitted path is <c>Assets/CapySwarm/Scripts/Runtime/UI/Glow/GlowMaterialCache.cs</c>, where the lookup is
        /// a documented fallback behind ThemePalette's serialized shader reference. Landing
        /// inventory: GlowMaterialCache permits one <c>Shader.Find(ShaderName)</c> fallback;
        /// AbilitySystem now uses the serialized AbilityLine material.
        /// </summary>
        /// <remarks>
        /// This is public so EditMode coverage can exercise isolated temporary project roots rather
        /// than modifying the live <c>Assets/CapySwarm/Scripts</c> tree.
        /// </remarks>
        public static List<string> FindRuntimeShaderFindViolations(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
                throw new ArgumentException("A project root is required for the runtime Shader.Find audit.", nameof(projectRoot));

            string fullProjectRoot = Path.GetFullPath(projectRoot);
            string scriptsDirectory = Path.Combine(fullProjectRoot, ScriptsRoot);
            var violations = new List<string>();

            if (!Directory.Exists(scriptsDirectory))
                return violations;

            foreach (string file in Directory.GetFiles(scriptsDirectory, "*.cs", SearchOption.AllDirectories))
            {
                string assetPath = GetProjectRelativePath(fullProjectRoot, file);
                if (assetPath.StartsWith("Assets/CapySwarm/Scripts/Editor/", StringComparison.Ordinal))
                {
                    continue;
                }

                string source = StripComments(File.ReadAllText(file));
                bool isGlowMaterialCache = string.Equals(assetPath, GlowMaterialCachePath, StringComparison.Ordinal);
                int permittedGlowFallbacks = 0;
                foreach (Match match in ShaderFindRegex.Matches(source))
                {
                    if (isGlowMaterialCache && IsMatchAt(GlowMaterialCacheWarningTextRegex, source, match.Index))
                        continue;

                    if (isGlowMaterialCache
                        && permittedGlowFallbacks == 0
                        && IsMatchAt(GlowMaterialCacheFallbackRegex, source, match.Index))
                    {
                        permittedGlowFallbacks++;
                        continue;
                    }

                    int line = GetLineNumber(source, match.Index);
                    violations.Add($"{assetPath}:{line} uses runtime Shader.Find; use a serialized shader or material reference instead.");
                }
            }

            return violations;
        }

        private static bool IsMatchAt(Regex regex, string source, int index)
        {
            Match match = regex.Match(source, index);
            return match.Success && match.Index == index;
        }

        /// <summary>Flags unreachable/dangling ArtCatalog entries and registered animation sets that
        /// cannot provide their required idle preview. Runtime lookup remains non-throwing; this
        /// authoring audit is the strict boundary.</summary>
        private static List<string> AuditArtCatalog()
        {
            var gaps = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:ArtCatalog"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(path);
                if (catalog == null)
                    continue;

                for (int i = 0; i < catalog.CharacterAnimationSets.Count; i++)
                {
                    var entry = catalog.CharacterAnimationSets[i];
                    string gap = GetArtCatalogEntryGap(path, i, entry);
                    if (gap != null)
                        gaps.Add(gap);
                }
            }
            return gaps;
        }

        internal static string GetArtCatalogEntryGap(
            string catalogPath,
            int entryIndex,
            ArtCatalog.CharacterEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Key) && entry.AnimationSet == null)
                return $"{catalogPath}[{entryIndex}]: entry has neither a Key nor an AnimationSet";
            if (string.IsNullOrEmpty(entry.Key))
                return $"{catalogPath}[{entryIndex}]: entry has an AnimationSet but no Key (unreachable)";
            if (entry.AnimationSet == null)
                return $"{catalogPath}[{entryIndex}]: key '{entry.Key}' has no AnimationSet (resolves to null)";
            if (entry.AnimationSet.IdleFrame == null)
                return $"{catalogPath}[{entryIndex}]: key '{entry.Key}' AnimationSet '{entry.AnimationSet.name}' has no IdleFrame";
            return null;
        }

        /// <summary>Every ArenaId in Arenas.BaseArenas must resolve through ArenaRegistry; every
        /// EnemyType in EnemyTypes.Configs must resolve through EnemyAnimationCatalog.</summary>
        private static List<string> AuditRegistryCompleteness()
        {
            var gaps = new List<string>();

            ArenaRegistry arenaRegistry = LoadSingleAsset<ArenaRegistry>("t:ArenaRegistry", gaps, "ArenaRegistry");
            if (arenaRegistry != null)
            {
                foreach (ArenaId id in Arenas.BaseArenas.Keys)
                {
                    if (!arenaRegistry.Contains(id))
                        gaps.Add($"ArenaRegistry: no prefab registered for ArenaId.{id}");
                }
            }

            EnemyAnimationCatalog enemyCatalog = LoadSingleAsset<EnemyAnimationCatalog>(
                "t:EnemyAnimationCatalog", gaps, "EnemyAnimationCatalog");
            if (enemyCatalog != null)
            {
                foreach (EnemyType type in EnemyTypes.Configs.Keys)
                {
                    if (!enemyCatalog.Contains(type))
                        gaps.Add($"EnemyAnimationCatalog: no animation set registered for EnemyType.{type}");
                }
            }

            return gaps;
        }

        /// <summary>Loads the single project asset of type T, recording a gap if none (or more than
        /// one) exists rather than throwing -- an audit should report a problem, not crash the whole
        /// run over a missing/duplicated registry asset.</summary>
        private static T LoadSingleAsset<T>(string filter, List<string> gaps, string label) where T : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            if (guids.Length == 0)
            {
                gaps.Add($"{label}: no asset found in the project (filter '{filter}')");
                return null;
            }
            if (guids.Length > 1)
            {
                gaps.Add($"{label}: {guids.Length} assets found, expected exactly 1 (filter '{filter}')");
            }
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        /// <summary>Walks every scene under Assets/CapySwarm/Content/Scenes/ and every prefab under Assets/ via
        /// SerializedObject, flagging a property only when it was assigned and the target has since
        /// been deleted/moved (objectReferenceEntityIdValue != 0 but objectReferenceValue == null).
        /// Unity 6 can also give never-assigned references a nonzero entity id, so deliberately empty
        /// fields require the instance-scoped rules in <see cref="IsKnownOptionalReference"/>.</summary>
        private static List<string> AuditMissingReferences()
        {
            var violations = new List<string>();

            if (Directory.Exists(ScenesRoot))
            {
                foreach (string scenePath in Directory.GetFiles(ScenesRoot, "*.unity", SearchOption.AllDirectories))
                {
                    string normalizedPath = scenePath.Replace('\\', '/');
                    Scene scene = default;
                    try
                    {
                        scene = EditorSceneManager.OpenScene(normalizedPath, OpenSceneMode.Additive);
                        if (!scene.IsValid())
                            continue;

                        foreach (var root in scene.GetRootGameObjects())
                            WalkForMissingReferences(root, normalizedPath, violations);
                    }
                    finally
                    {
                        if (scene.IsValid())
                            EditorSceneManager.CloseScene(scene, removeScene: true);
                    }
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                    continue; // ignore Packages/ prefabs -- not this project's code to fix

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                    WalkForMissingReferences(prefab, path, violations);
            }

            return violations;
        }

        // Fields deliberately null in ONE SPECIFIC authored scene/prefab -- either wired
        // programmatically at runtime, or never wired because the optional thing they point at is
        // absent from that instance. Documented at each source site, not an audit gap. Scoped by the
        // full (assetPath, hierarchy path, component.field) tuple, not just component+field name:
        // HerdView._enemyAnimationCatalog is null-by-design on the
        // PLAYER instance in Game.unity, but load-bearing on Bot.prefab -- a global exclusion keyed
        // on component+field alone would have silently swallowed a genuinely dangling reference on
        // Bot.prefab too. Verified empirically that both of those hits still reproduce on a freshly
        // merged, clean-rebuilt tree (they are real, not stale-compilation artifacts): re-emptying this
        // set and re-running the audit reported both exactly as before merging.
        private static readonly HashSet<string> KnownRuntimeWiredFields = new HashSet<string>
        {
            // HerdView._enemyAnimationCatalog is wired on the Bot prefab only; the player HerdView
            // never calls SetEnemyType (HerdView.cs's own field doc comment).
            "Assets/CapySwarm/Content/Scenes/Game.unity::World/PlayerHerd::HerdView._enemyAnimationCatalog",
            // FollowCamera._target is set via SetTarget(...) at round start
            // (GameController.cs: _camera.SetTarget(_playerHerd.HeroTransform)), never authored in
            // the scene (FollowCamera.cs:69's SetTarget is the only assignment site).
            "Assets/CapySwarm/Content/Scenes/Game.unity::Camera::FollowCamera._target",
            // CappedScrollPanel._overflowHint points at an OPTIONAL affordance, not wiring a panel
            // owes: RefreshLayout is its only reader and null-guards it, and HasLayoutReferences names
            // the six refs a panel does owe while deliberately omitting this one. The Results card is
            // authored without an overflow affordance (GameSceneBuilder's results wiring takes no hint
            // argument, where SettingsModalPrefabBuilder's does), so nothing was ever assigned here.
            // Scoped to this one instance rather than excluded for the whole component+field pair: the
            // Settings modal DOES wire a hint, and a global rule would make a genuinely dangling hint
            // there permanently invisible, since this audit cannot tell "never assigned" from
            // "assigned, then deleted". SettingsModalPrefabTests
            // .Prefab_CappedPanelWiringUsesSafeRegionScrollBodyAndMusicInitialSelection asserts that
            // instance's hint stays wired, so the two together leave no unguarded direction.
            "Assets/CapySwarm/Content/Scenes/Game.unity::Canvas/HUD/Results/Panel/SafeRegion/ResultsCard::CappedScrollPanel._overflowHint",
        };

        // These modes deliberately leave _glowPanel null. Exceptions must be checked per instance:
        // applying either component+field pair globally would hide broken references on controls
        // whose enabled styling mode requires explicit authored wiring.
        private static bool IsKnownOptionalReference(Component component, string propertyName)
        {
            if (component is AnimatedButton && propertyName == "_glowPanel")
                return component.GetComponent<GlowPanel>() == null;

            if (component is ScrollFocusTarget && propertyName == "_glowPanel")
            {
                var serialized = new SerializedObject(component);
                SerializedProperty applyGlowStyles = serialized.FindProperty("_applyGlowStyles");
                return applyGlowStyles != null && !applyGlowStyles.boolValue;
            }

            if (component is ScrollFocusTarget && propertyName == "_owner")
                return component.GetComponentInParent<CappedScrollPanel>(includeInactive: true) == null;

            return false;
        }

        private static void WalkForMissingReferences(GameObject root, string assetPath, List<string> violations)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (var component in transform.gameObject.GetComponents<Component>())
                {
                    if (component == null)
                        continue; // a missing SCRIPT, not a missing reference -- UiSceneValidator's own check owns this

                    // Scoped to project-authored scripts only: built-in UnityEngine/TMPro
                    // component types (Camera, Canvas, Image, TextMeshProUGUI, ...) serialize many
                    // legitimately-unassigned internal fields (default material, font asset
                    // overrides, linked-component backreferences) with a nonzero
                    // objectReferenceEntityIdValue even when never authored -- verified empirically
                    // (an unscoped walk of this project's real scenes/prefabs flagged 4087 "gaps,"
                    // every single one a built-in-type field that was never actually assigned).
                    // objectReferenceEntityIdValue does not reliably distinguish "assigned, now
                    // deleted" from "never assigned" for those types on this Unity version, so
                    // there is no safe generic technique for them here; this audit's actionable
                    // scope is our own code's serialized references going stale, not the engine's.
                    Type componentType = component.GetType();
                    if (componentType.Namespace == null || !componentType.Namespace.StartsWith("CapySwarm", StringComparison.Ordinal))
                        continue;

                    var so = new SerializedObject(component);
                    var prop = so.GetIterator();
                    bool enterChildren = true;
                    while (prop.NextVisible(enterChildren))
                    {
                        enterChildren = true;
                        if (prop.propertyType != SerializedPropertyType.ObjectReference
                            || prop.objectReferenceValue != null
                            || prop.objectReferenceEntityIdValue == 0)
                        {
                            continue;
                        }

                        // Uses prop.name, not prop.propertyPath (the violation message below does).
                        // Identical for today's simple top-level fields; if a new allowlist entry
                        // is built by copying a violation message for a nested/array field,
                        // substitute propertyPath -> name.

                        if (IsKnownOptionalReference(component, prop.name))
                            continue;

                        string fieldKey = $"{assetPath}::{GetHierarchyPath(transform)}::{componentType.Name}.{prop.name}";
                        if (KnownRuntimeWiredFields.Contains(fieldKey))
                            continue;

                        violations.Add($"{assetPath} :: {GetHierarchyPath(transform)} " +
                                       $"({componentType.Name}.{prop.propertyPath})");
                    }
                }
            }
        }

        // Identical to UiSceneValidator.GetPath; not unified since neither is public and
        // there's no shared call site today. Unify if either evolves.
        private static string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        /// <summary>Maps every `const string Name = "value";` declaration found in a file's source to
        /// its literal value — see <see cref="ConstStringDeclRegex"/>'s doc for the resolver's scope.</summary>
        private static Dictionary<string, string> BuildConstStringMap(string source)
        {
            var map = new Dictionary<string, string>();
            foreach (Match m in ConstStringDeclRegex.Matches(source))
            {
                map[m.Groups[1].Value] = m.Groups[2].Value;
            }
            return map;
        }

        private static string GetProjectRelativePath(string fullProjectRoot, string file)
        {
            string normalizedProjectRoot = fullProjectRoot.Replace('\\', '/').TrimEnd('/');
            string normalizedFile = Path.GetFullPath(file).Replace('\\', '/');
            return normalizedFile.Substring(normalizedProjectRoot.Length + 1);
        }

        private static int GetLineNumber(string source, int index)
        {
            int line = 1;
            for (int i = 0; i < index; i++)
            {
                if (source[i] == '\n')
                    line++;
            }

            return line;
        }

        /// <summary>
        /// Strips // line comments and /* */ block comments so the Resources.Load and
        /// Shader.Find scans match real call sites, not documentation examples (including
        /// this file's own comments). Recognizes normal, verbatim, character, and interpolated
        /// literals so their contents cannot hide a real later call. Interpolation holes recurse
        /// into code scanning, including nested braces, literals, and comments. Replaced comment
        /// characters become spaces and newline characters remain intact, preserving source-match
        /// line numbers.
        /// This remains a comment stripper rather than a token parser, so literal text containing
        /// Shader.Find( can still be reported conservatively.
        /// </summary>
        private static string StripComments(string source)
        {
            var stripped = new StringBuilder(source.Length);
            int index = 0;
            StripCode(source, stripped, ref index, stopAtInterpolationEnd: false, interpolationIsVerbatim: false);
            return stripped.ToString();
        }

        private static void StripCode(
            string source,
            StringBuilder stripped,
            ref int index,
            bool stopAtInterpolationEnd,
            bool interpolationIsVerbatim)
        {
            int nestedBraceDepth = 0;
            int parenthesisDepth = 0;
            int bracketDepth = 0;

            while (index < source.Length)
            {
                char current = source[index];
                char next = index + 1 < source.Length ? source[index + 1] : '\0';

                if (stopAtInterpolationEnd && current == '}')
                {
                    if (nestedBraceDepth == 0)
                    {
                        stripped.Append(current);
                        index++;
                        return;
                    }

                    nestedBraceDepth--;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (stopAtInterpolationEnd && current == '{')
                {
                    nestedBraceDepth++;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                bool isAtInterpolationTopLevel = stopAtInterpolationEnd
                                                 && nestedBraceDepth == 0
                                                 && parenthesisDepth == 0
                                                 && bracketDepth == 0;
                if (isAtInterpolationTopLevel && current == ',')
                {
                    // A top-level comma starts the optional alignment clause, which remains code
                    // until a later top-level format separator begins format text.
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (isAtInterpolationTopLevel && current == ':' && IsInterpolationFormatSeparator(source, index))
                {
                    stripped.Append(current);
                    index++;
                    StripInterpolationFormat(source, stripped, ref index, interpolationIsVerbatim);
                    return;
                }

                if (current == '(')
                {
                    parenthesisDepth++;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (current == ')' && parenthesisDepth > 0)
                {
                    parenthesisDepth--;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (current == '[')
                {
                    bracketDepth++;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (current == ']' && bracketDepth > 0)
                {
                    bracketDepth--;
                    stripped.Append(current);
                    index++;
                    continue;
                }

                if (current == '/' && next == '/')
                {
                    StripLineComment(source, stripped, ref index);
                }
                else if (current == '/' && next == '*')
                {
                    StripBlockComment(source, stripped, ref index);
                }
                else if (IsInterpolatedStringStart(source, index, out bool isVerbatimInterpolated, out int openingLength))
                {
                    StripInterpolatedString(source, stripped, ref index, isVerbatimInterpolated, openingLength);
                }
                else if (current == '@' && next == '"')
                {
                    StripVerbatimString(source, stripped, ref index, openingLength: 2);
                }
                else if (current == '"')
                {
                    StripEscapedLiteral(source, stripped, ref index, '"');
                }
                else if (current == '\'')
                {
                    StripEscapedLiteral(source, stripped, ref index, '\'');
                }
                else
                {
                    stripped.Append(current);
                    index++;
                }
            }
        }

        private static bool IsInterpolatedStringStart(
            string source,
            int index,
            out bool isVerbatim,
            out int openingLength)
        {
            isVerbatim = false;
            openingLength = 0;

            if (source[index] == '$' && index + 1 < source.Length && source[index + 1] == '"')
            {
                openingLength = 2;
                return true;
            }

            if (index + 2 >= source.Length)
                return false;

            bool hasAtDollarPrefix = (source[index] == '@' && source[index + 1] == '$')
                                     || (source[index] == '$' && source[index + 1] == '@');
            if (hasAtDollarPrefix && source[index + 2] == '"')
            {
                isVerbatim = true;
                openingLength = 3;
                return true;
            }

            return false;
        }

        private static void StripInterpolatedString(
            string source,
            StringBuilder stripped,
            ref int index,
            bool isVerbatim,
            int openingLength)
        {
            AppendSourceCharacters(source, stripped, ref index, openingLength);

            while (index < source.Length)
            {
                char current = source[index];
                char next = index + 1 < source.Length ? source[index + 1] : '\0';

                if (current == '{')
                {
                    if (next == '{')
                    {
                        AppendSourceCharacters(source, stripped, ref index, 2);
                    }
                    else
                    {
                        stripped.Append(current);
                        index++;
                        StripCode(
                            source,
                            stripped,
                            ref index,
                            stopAtInterpolationEnd: true,
                            interpolationIsVerbatim: isVerbatim);
                    }
                }
                else if (current == '}' && next == '}')
                {
                    AppendSourceCharacters(source, stripped, ref index, 2);
                }
                else if (isVerbatim)
                {
                    stripped.Append(current);
                    index++;
                    if (current == '"')
                    {
                        if (next == '"')
                        {
                            stripped.Append(next);
                            index++;
                        }
                        else
                        {
                            return;
                        }
                    }
                }
                else
                {
                    stripped.Append(current);
                    index++;
                    if (current == '\\' && index < source.Length)
                    {
                        stripped.Append(source[index]);
                        index++;
                    }
                    else if (current == '"')
                    {
                        return;
                    }
                }
            }
        }

        private static bool IsInterpolationFormatSeparator(string source, int index)
        {
            char previous = index > 0 ? source[index - 1] : '\0';
            char next = index + 1 < source.Length ? source[index + 1] : '\0';
            return previous != ':' && next != ':';
        }

        private static void StripInterpolationFormat(
            string source,
            StringBuilder stripped,
            ref int index,
            bool isVerbatim)
        {
            while (index < source.Length)
            {
                char current = source[index];
                char next = index + 1 < source.Length ? source[index + 1] : '\0';

                if (current == '}' && next == '}')
                {
                    AppendSourceCharacters(source, stripped, ref index, 2);
                    continue;
                }

                if (current == '}')
                {
                    stripped.Append(current);
                    index++;
                    return;
                }

                stripped.Append(current);
                index++;

                if (isVerbatim)
                {
                    if (current == '"' && next == '"')
                    {
                        stripped.Append(next);
                        index++;
                    }
                }
                else if (current == '\\' && index < source.Length)
                {
                    stripped.Append(source[index]);
                    index++;
                }
            }
        }

        private static void StripEscapedLiteral(string source, StringBuilder stripped, ref int index, char terminator)
        {
            stripped.Append(source[index]);
            index++;

            while (index < source.Length)
            {
                char current = source[index];
                stripped.Append(current);
                index++;

                if (current == '\\' && index < source.Length)
                {
                    stripped.Append(source[index]);
                    index++;
                }
                else if (current == terminator)
                {
                    return;
                }
            }
        }

        private static void StripVerbatimString(string source, StringBuilder stripped, ref int index, int openingLength)
        {
            AppendSourceCharacters(source, stripped, ref index, openingLength);

            while (index < source.Length)
            {
                char current = source[index];
                char next = index + 1 < source.Length ? source[index + 1] : '\0';
                stripped.Append(current);
                index++;

                if (current != '"')
                    continue;

                if (next == '"')
                {
                    stripped.Append(next);
                    index++;
                }
                else
                {
                    return;
                }
            }
        }

        private static void StripLineComment(string source, StringBuilder stripped, ref int index)
        {
            while (index < source.Length)
            {
                char current = source[index];
                AppendCommentCharacter(stripped, current);
                index++;
                if (current == '\r' || current == '\n')
                    return;
            }
        }

        private static void StripBlockComment(string source, StringBuilder stripped, ref int index)
        {
            while (index < source.Length)
            {
                char current = source[index];
                char next = index + 1 < source.Length ? source[index + 1] : '\0';
                AppendCommentCharacter(stripped, current);
                index++;

                if (current == '*' && next == '/')
                {
                    AppendCommentCharacter(stripped, next);
                    index++;
                    return;
                }
            }
        }

        private static void AppendSourceCharacters(string source, StringBuilder stripped, ref int index, int count)
        {
            for (int i = 0; i < count && index < source.Length; i++)
            {
                stripped.Append(source[index]);
                index++;
            }
        }

        private static void AppendCommentCharacter(StringBuilder stripped, char character)
        {
            stripped.Append(character == '\r' || character == '\n' ? character : ' ');
        }

    }
}
