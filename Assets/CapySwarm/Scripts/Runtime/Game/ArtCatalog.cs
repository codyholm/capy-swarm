using System;
using System.Collections.Generic;
using UnityEngine;

namespace CapySwarm.Game
{
    [CreateAssetMenu(fileName = "ArtCatalog", menuName = "CapySwarm/Art Catalog")]
    public sealed class ArtCatalog : ScriptableObject
    {
        [Serializable]
        public struct CharacterEntry
        {
            public string Key;
            public CharacterAnimationSet AnimationSet;
        }

        [SerializeField] private List<CharacterEntry> _characterAnimationSets = new List<CharacterEntry>();

        private Dictionary<string, CharacterAnimationSet> _lookup;

        public IReadOnlyList<CharacterEntry> CharacterAnimationSets => _characterAnimationSets;

        public CharacterAnimationSet GetCharacterAnimationSet(string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            EnsureLookup();
            return _lookup.TryGetValue(key, out var set) ? set : null;
        }

        public bool Contains(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;
            EnsureLookup();
            return _lookup.ContainsKey(key);
        }

        private void EnsureLookup()
        {
            if (_lookup != null)
                return;

            _lookup = new Dictionary<string, CharacterAnimationSet>();
            foreach (var entry in _characterAnimationSets)
            {
                if (!string.IsNullOrEmpty(entry.Key) && entry.AnimationSet != null)
                    _lookup[entry.Key] = entry.AnimationSet;
            }
        }

        // Rebuild the runtime cache whenever the serialized list changes in the editor.
        private void OnEnable() => _lookup = null;
        private void OnValidate() => _lookup = null;
    }
}
