using System;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class ModeToggle : MonoBehaviour
    {
        [SerializeField] private Button _arcadeButton;
        [SerializeField] private Button _endlessButton;
        [SerializeField] private GlowPanel _arcadePanel;
        [SerializeField] private GlowPanel _endlessPanel;

        public GameMode CurrentMode { get; private set; } = GameMode.Endless;

        /// <summary>Fires only when <see cref="SetMode"/> actually changes <see cref="CurrentMode"/> —
        /// a redundant same-value SetMode call (e.g. ArenaSelectController's own
        /// OnEnable force-set) never re-fires, matching GlobalState's "only fire when the value
        /// actually changed" convention. ArenaSelectController subscribes to this and calls
        /// RefreshCard() so a dev-menu mode switch immediately re-evaluates the visible card's
        /// unlock/Play state instead of leaving it stale under the previous mode's progression rules.</summary>
        public event Action<GameMode> ModeChanged;

        private void Awake()
        {
            if (_arcadeButton != null) _arcadeButton.onClick.AddListener(OnArcadeClicked);
            if (_endlessButton != null) _endlessButton.onClick.AddListener(OnEndlessClicked);
        }

        private void OnDestroy()
        {
            if (_arcadeButton != null) _arcadeButton.onClick.RemoveListener(OnArcadeClicked);
            if (_endlessButton != null) _endlessButton.onClick.RemoveListener(OnEndlessClicked);
        }

        private void OnEnable()
        {
            SetMode(GlobalState.Instance != null ? GlobalState.Instance.SelectedMode : GameMode.Endless);
        }

        private void OnArcadeClicked()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SetMode(GameMode.Arcade);
        }

        private void OnEndlessClicked()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            SetMode(GameMode.Endless);
        }

        public void SetMode(GameMode mode)
        {
            bool changed = CurrentMode != mode;
            CurrentMode = mode;
            if (GlobalState.Instance != null)
                GlobalState.Instance.SelectedMode = mode;

            ApplyPillStyle(_arcadePanel, mode == GameMode.Arcade);
            ApplyPillStyle(_endlessPanel, mode == GameMode.Endless);

            if (changed)
                ModeChanged?.Invoke(mode);
        }

        private static void ApplyPillStyle(GlowPanel panel, bool active)
        {
            if (panel == null)
                return;
            panel.ApplyStyle(active ? StyleFactory.ModeActive() : StyleFactory.ModeInactive());
        }
    }
}
