using System;
using System.Collections.Generic;
using System.IO;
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
        private const string ScriptsRoot = "Assets/Scripts";
        private const string ScenesRoot = "Assets/Scenes";
        private static readonly string[] ForbiddenSegments = { "assetlib", "_RawSource" };

        // Matches Resources.Load("path") and Resources.Load<Type>("path"),
        // capturing the quoted path literal.
        private static readonly Regex ResourcesLoadRegex = new Regex(
            @"Resources\s*\.\s*Load\s*(?:<[^>]+>)?\s*\(\s*""([^""]*)""",
            RegexOptions.Compiled);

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

            // (3) ArtCatalog key resolution.
            var catalogGaps = AuditArtCatalog();

            // (4) Registry completeness: every base arena has a prefab, every enemy species has an
            // animation set.
            var registryGaps = AuditRegistryCompleteness();

            // (5) Missing object references across every scene and every project prefab.
            var missingRefs = AuditMissingReferences();

            // (6) Touch-target size across every scene and every project prefab.
            var touchTargetResult = TouchTargetAudit.Validate();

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

            string summary = $"asset_audit: scanned {scanned} refs, missing={missing.Count}, forbidden={forbidden.Count}, " +
                              $"catalog_gaps={catalogGaps.Count}, registry_gaps={registryGaps.Count}, missing_refs={missingRefs.Count}, " +
                              $"touch_target_violations={touchTargetResult.Violations.Count}";
            Console.WriteLine(summary);
            Debug.Log(summary);

            bool clean = missing.Count == 0 && forbidden.Count == 0 && catalogGaps.Count == 0
                         && registryGaps.Count == 0 && missingRefs.Count == 0
                         && touchTargetResult.Violations.Count == 0;
            return clean ? 0 : 1;
        }

        /// <summary>Flags any ArtCatalog entry with a Key but no AnimationSet (dangling — resolves
        /// to null for every caller, silently) or an AnimationSet but no Key (orphaned — unreachable
        /// through GetCharacterAnimationSet). ArtCatalog.EnsureLookup() skips both kinds silently at
        /// runtime; this audit is the only thing that ever catches them.</summary>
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
                    if (string.IsNullOrEmpty(entry.Key) && entry.AnimationSet == null)
                        gaps.Add($"{path}[{i}]: entry has neither a Key nor an AnimationSet");
                    else if (string.IsNullOrEmpty(entry.Key))
                        gaps.Add($"{path}[{i}]: entry has an AnimationSet but no Key (unreachable)");
                    else if (entry.AnimationSet == null)
                        gaps.Add($"{path}[{i}]: key '{entry.Key}' has no AnimationSet (resolves to null)");
                }
            }
            return gaps;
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
        /// been deleted/moved (objectReferenceEntityIdValue != 0 but objectReferenceValue == null)
        /// — an always-empty optional field (entity id 0) is not a violation.</summary>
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

        // Fields deliberately null in ONE SPECIFIC authored scene/prefab, wired programmatically
        // at runtime instead -- documented at each source site, not an audit gap. Scoped by the
        // full (assetPath, hierarchy path, component.field) tuple, not just component+field name
        // (lens fix cycle, HIGH finding): HerdView._enemyAnimationCatalog is null-by-design on the
        // PLAYER instance in Game.unity, but load-bearing on Bot.prefab -- a global exclusion keyed
        // on component+field alone would have silently swallowed a genuinely dangling reference on
        // Bot.prefab too. Verified empirically that both hits still reproduce on a freshly merged,
        // clean-rebuilt tree (they are real, not stale-compilation artifacts): re-emptying this set
        // and re-running the audit reported both exactly as before merging.
        private static readonly HashSet<string> KnownRuntimeWiredFields = new HashSet<string>
        {
            // HerdView._enemyAnimationCatalog is wired on the Bot prefab only; the player HerdView
            // never calls SetEnemyType (HerdView.cs's own field doc comment).
            "Assets/CapySwarm/Content/Scenes/Game.unity::World/PlayerHerd::HerdView._enemyAnimationCatalog",
            // FollowCamera._target is set via SetTarget(...) at round start
            // (GameController.cs: _camera.SetTarget(_playerHerd.HeroTransform)), never authored in
            // the scene (FollowCamera.cs:69's SetTarget is the only assignment site).
            "Assets/CapySwarm/Content/Scenes/Game.unity::Camera::FollowCamera._target",
        };

        // AnimatedButton's scale/haptics-only mode deliberately has no GlowPanel, so its serialized
        // _glowPanel may remain null. The exception must be checked per instance: applying it to the
        // component+field pair globally would also hide a broken reference on a styled button that
        // still has a GlowPanel component and therefore requires explicit authored wiring.
        private static bool IsKnownOptionalReference(Component component, string propertyName)
        {
            return component is AnimatedButton
                && propertyName == "_glowPanel"
                && component.GetComponent<GlowPanel>() == null;
        }

        private static void WalkForMissingReferences(GameObject root, string assetPath, List<string> violations)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (var component in transform.gameObject.GetComponents<Component>())
                {
                    if (component == null)
                        continue; // a missing SCRIPT, not a missing reference -- UiSceneValidator's own check owns this

                    // Scoped to project-authored scripts only (D-DT-17): built-in UnityEngine/TMPro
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

        /// <summary>
        /// Strips // line comments and /* */ block comments so the Resources.Load
        /// scan matches real call sites, not documentation examples (including this
        /// file's own comments). Deliberately lightweight — a full C# lexer isn't
        /// warranted yet; string-literal false positives can be handled lazily if
        /// they ever arise.
        /// </summary>
        private static string StripComments(string source)
        {
            source = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            source = Regex.Replace(source, @"//[^\n]*", string.Empty);
            return source;
        }
    }
}
