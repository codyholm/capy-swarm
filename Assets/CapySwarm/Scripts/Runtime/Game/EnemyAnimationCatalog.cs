using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Serialized <see cref="EnemyType"/> → <see cref="CharacterAnimationSet"/> map, mirroring
    /// <see cref="ArenaRegistry"/>'s exact shape: a serialized entry list + a lazily-built runtime
    /// dictionary, invalidated on enable/validate.
    ///
    /// Before this asset existed, every bot in the game rendered with the single Hedgehog
    /// <see cref="CharacterAnimationSet"/> the Game-scene builder hard-wired onto the shared
    /// Bot.prefab — <c>HerdView.SetEnemyType</c> only ever updated the FORMATION profile
    /// (<c>EnemyTypes.Configs</c>), never the visual/footprint set. This catalog is the missing
    /// species→art dispatch: <see cref="HerdView"/> holds an optional reference to it and, when
    /// present, resolves the correct set for the <see cref="EnemyType"/> passed to
    /// <c>SetEnemyType</c> before re-measuring footprints — see the class doc there for the exact
    /// call order.
    ///
    /// Authored by <c>CharacterAnimationSetBuilder</c> (Editor). At runtime it is a serialized field
    /// on the Bot prefab's <see cref="HerdView"/> (player HerdView leaves it null — the player never
    /// calls SetEnemyType).
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyAnimationCatalog", menuName = "CapySwarm/Enemy Animation Catalog")]
    public sealed class EnemyAnimationCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public EnemyType Type;
            public CharacterAnimationSet AnimationSet;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<EnemyType, CharacterAnimationSet> _lookup;

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>Returns the animation set for <paramref name="type"/>, or null if unregistered.</summary>
        public CharacterAnimationSet GetAnimationSet(EnemyType type)
        {
            EnsureLookup();
            return _lookup.TryGetValue(type, out var set) ? set : null;
        }

        public bool Contains(EnemyType type)
        {
            EnsureLookup();
            return _lookup.ContainsKey(type);
        }

        private void EnsureLookup()
        {
            if (_lookup != null)
                return;

            _lookup = new Dictionary<EnemyType, CharacterAnimationSet>();
            foreach (var entry in _entries)
            {
                if (entry.AnimationSet != null)
                    _lookup[entry.Type] = entry.AnimationSet;
            }
        }

        // Rebuild the runtime cache whenever the serialized list changes in the editor.
        private void OnEnable() => _lookup = null;
        private void OnValidate() => _lookup = null;
    }
}
