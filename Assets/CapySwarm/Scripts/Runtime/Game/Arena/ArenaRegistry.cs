using System;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    /// <summary>
    /// Serialized <see cref="ArenaId"/> → arena-prefab map. This ScriptableObject IS
    /// the prefab-reference channel that replaces the dropped
    /// <c>ArenaConfigBase.ScenePath</c> string — instead of loading a scene by path, the loader
    /// instantiates the prefab referenced here.
    ///
    /// Authored by the ArenaPrefabBuilder (Editor). At runtime it is a serialized field on the round
    /// bootstrap; <see cref="ArenaLoader.Load"/> reads it.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaRegistry", menuName = "CapySwarm/Arena Registry")]
    public sealed class ArenaRegistry : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ArenaId Id;
            public GameObject Prefab;
        }

        [SerializeField] private List<Entry> _arenas = new List<Entry>();

        private Dictionary<ArenaId, GameObject> _lookup;

        public IReadOnlyList<Entry> Arenas => _arenas;

        /// <summary>Returns the prefab for <paramref name="id"/>, or null if unregistered.</summary>
        public GameObject GetPrefab(ArenaId id)
        {
            EnsureLookup();
            return _lookup.TryGetValue(id, out var prefab) ? prefab : null;
        }

        public bool Contains(ArenaId id)
        {
            EnsureLookup();
            return _lookup.ContainsKey(id);
        }

        private void EnsureLookup()
        {
            if (_lookup != null)
                return;

            _lookup = new Dictionary<ArenaId, GameObject>();
            foreach (var entry in _arenas)
            {
                if (entry.Prefab != null)
                    _lookup[entry.Id] = entry.Prefab;
            }
        }

        // Rebuild the runtime cache whenever the serialized list changes in the editor.
        private void OnEnable() => _lookup = null;
        private void OnValidate() => _lookup = null;
    }
}
