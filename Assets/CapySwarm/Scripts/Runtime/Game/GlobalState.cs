using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class GlobalState : MonoBehaviour, IDevFlags
    {
        public static GlobalState Instance { get; private set; }

        // ==================== round-start selection ====================
        public ArenaId SelectedArenaId { get; set; } = ArenaId.Mall;

        public GameMode SelectedMode { get; set; } = GameMode.Endless;

        // ==================== dev flags (IDevFlags; runtime only, never persisted) ====================
        public bool ShowSpriteShowcase { get; set; }

        public GamePersistentState State { get; private set; } = new GamePersistentState();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
