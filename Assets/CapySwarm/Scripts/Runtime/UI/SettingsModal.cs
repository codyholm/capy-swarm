using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class SettingsModal : MonoBehaviour
    {
        private const int DevAddCoinsAmount = 10000;

        private static readonly Color AccentTextColor = new Color(0f, 0.83f, 0.83f, 1f);
        private static readonly Color DimTextColor = new Color(0.65f, 0.65f, 0.65f, 1f);

        [Header("Toggles")]
        [SerializeField] private Toggle _musicToggle;
        [SerializeField] private GlowPanel _musicPanel;
        [SerializeField] private TextMeshProUGUI _musicLabel;
        [SerializeField] private Toggle _soundToggle;
        [SerializeField] private GlowPanel _soundPanel;
        [SerializeField] private TextMeshProUGUI _soundLabel;
        [SerializeField] private Toggle _hapticsToggle;
        [SerializeField] private GlowPanel _hapticsPanel;
        [SerializeField] private TextMeshProUGUI _hapticsLabel;
        [SerializeField] private Toggle _reducedMotionToggle;
        [SerializeField] private GlowPanel _reducedMotionPanel;
        [SerializeField] private TextMeshProUGUI _reducedMotionLabel;
        [SerializeField] private Toggle _highContrastToggle;
        [SerializeField] private GlowPanel _highContrastPanel;
        [SerializeField] private TextMeshProUGUI _highContrastLabel;

        [Header("Joystick")]
        [SerializeField] private Slider _joystickSizeSlider;
        [SerializeField] private TextMeshProUGUI _joystickSizeLabel;
        [SerializeField] private TMP_Dropdown _joystickModeDropdown;

        [Header("Chrome")]
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backgroundButton;
        [SerializeField] private TextMeshProUGUI _versionLabel;

        [Header("Dev Menu (runtime-visible, never compiled out)")]
        [SerializeField] private GameObject _devMenuSection;
        [SerializeField] private Button _unlockAllArenasButton;
        [SerializeField] private Button _addCoinsButton;
        [SerializeField] private Button _showSpriteShowcaseButton;
        [SerializeField] private TextMeshProUGUI _showSpriteShowcaseLabel;
        [SerializeField] private Button _howToPlayButton;
        [SerializeField] private GameObject _tutorialOverlayPrefab;

        private GameObject _activeTutorialOverlay;

        private string _musicBaseText;
        private string _soundBaseText;
        private string _hapticsBaseText;
        private string _reducedMotionBaseText;
        private string _highContrastBaseText;

        public event Action Closed;

        private void Awake()
        {
            GamePersistentState state = GlobalState.Instance != null ? GlobalState.Instance.State : null;

            _musicBaseText = _musicLabel != null ? _musicLabel.text : "Music";
            _soundBaseText = _soundLabel != null ? _soundLabel.text : "Sound Effects";
            _hapticsBaseText = _hapticsLabel != null ? _hapticsLabel.text : "Haptics";
            _reducedMotionBaseText = _reducedMotionLabel != null ? _reducedMotionLabel.text : "Reduced Motion";
            _highContrastBaseText = _highContrastLabel != null ? _highContrastLabel.text : "High Contrast";

            bool musicOn = state?.MusicEnabled ?? true;
            bool soundOn = state?.SoundEnabled ?? true;
            bool hapticsOn = state?.HapticsEnabled ?? true;
            bool reducedMotionOn = state?.ReducedMotionMode ?? false;
            bool highContrastOn = state?.HighContrastMode ?? false;

            if (_musicToggle != null) _musicToggle.SetIsOnWithoutNotify(musicOn);
            if (_soundToggle != null) _soundToggle.SetIsOnWithoutNotify(soundOn);
            if (_hapticsToggle != null) _hapticsToggle.SetIsOnWithoutNotify(hapticsOn);
            if (_reducedMotionToggle != null) _reducedMotionToggle.SetIsOnWithoutNotify(reducedMotionOn);
            if (_highContrastToggle != null) _highContrastToggle.SetIsOnWithoutNotify(highContrastOn);

            ApplyToggleStyle(_musicPanel, _musicLabel, _musicBaseText, musicOn);
            ApplyToggleStyle(_soundPanel, _soundLabel, _soundBaseText, soundOn);
            ApplyToggleStyle(_hapticsPanel, _hapticsLabel, _hapticsBaseText, hapticsOn);
            ApplyToggleStyle(_reducedMotionPanel, _reducedMotionLabel, _reducedMotionBaseText, reducedMotionOn);
            ApplyToggleStyle(_highContrastPanel, _highContrastLabel, _highContrastBaseText, highContrastOn);

            if (_joystickSizeSlider != null)
            {
                _joystickSizeSlider.minValue = SaveLogic.SmallJoystickSize;
                _joystickSizeSlider.maxValue = SaveLogic.LargeJoystickSize;
                float snapped = SaveLogic.SnapJoystickSize(state?.JoystickSize ?? 1f);
                _joystickSizeSlider.SetValueWithoutNotify(snapped);
                UpdateJoystickSizeLabel(snapped);

                var relay = _joystickSizeSlider.GetComponent<SliderReleaseRelay>();
                if (relay != null) relay.Released += CommitJoystickSize;
            }

            if (_joystickModeDropdown != null)
                _joystickModeDropdown.SetValueWithoutNotify(state?.JoystickMode ?? (int)VirtualJoystickMode.Dynamic);

            if (_devMenuSection != null)
            {
                _devMenuSection.SetActive(true);
                UpdateShowSpriteShowcaseLabel();
            }

            if (_versionLabel != null)
                _versionLabel.text = Application.version;

            if (_musicToggle != null) _musicToggle.onValueChanged.AddListener(OnMusicToggled);
            if (_soundToggle != null) _soundToggle.onValueChanged.AddListener(OnSoundToggled);
            if (_hapticsToggle != null) _hapticsToggle.onValueChanged.AddListener(OnHapticsToggled);
            if (_reducedMotionToggle != null) _reducedMotionToggle.onValueChanged.AddListener(OnReducedMotionToggled);
            if (_highContrastToggle != null) _highContrastToggle.onValueChanged.AddListener(OnHighContrastToggled);
            if (_joystickSizeSlider != null) _joystickSizeSlider.onValueChanged.AddListener(OnJoystickSizeChanged);
            if (_joystickModeDropdown != null) _joystickModeDropdown.onValueChanged.AddListener(OnJoystickModeChanged);
            if (_closeButton != null) _closeButton.onClick.AddListener(OnClosePressed);
            if (_backgroundButton != null) _backgroundButton.onClick.AddListener(OnClosePressed);
            if (_unlockAllArenasButton != null) _unlockAllArenasButton.onClick.AddListener(OnUnlockAllArenasPressed);
            if (_addCoinsButton != null) _addCoinsButton.onClick.AddListener(OnAddCoinsPressed);
            if (_showSpriteShowcaseButton != null) _showSpriteShowcaseButton.onClick.AddListener(OnShowSpriteShowcasePressed);
            if (_howToPlayButton != null) _howToPlayButton.onClick.AddListener(OnHowToPlayPressed);
        }

        private void OnDestroy()
        {
            if (_musicToggle != null) _musicToggle.onValueChanged.RemoveListener(OnMusicToggled);
            if (_soundToggle != null) _soundToggle.onValueChanged.RemoveListener(OnSoundToggled);
            if (_hapticsToggle != null) _hapticsToggle.onValueChanged.RemoveListener(OnHapticsToggled);
            if (_reducedMotionToggle != null) _reducedMotionToggle.onValueChanged.RemoveListener(OnReducedMotionToggled);
            if (_highContrastToggle != null) _highContrastToggle.onValueChanged.RemoveListener(OnHighContrastToggled);
            if (_joystickSizeSlider != null)
            {
                _joystickSizeSlider.onValueChanged.RemoveListener(OnJoystickSizeChanged);
                var relay = _joystickSizeSlider.GetComponent<SliderReleaseRelay>();
                if (relay != null) relay.Released -= CommitJoystickSize;
            }
            if (_joystickModeDropdown != null) _joystickModeDropdown.onValueChanged.RemoveListener(OnJoystickModeChanged);
            if (_closeButton != null) _closeButton.onClick.RemoveListener(OnClosePressed);
            if (_backgroundButton != null) _backgroundButton.onClick.RemoveListener(OnClosePressed);
            if (_unlockAllArenasButton != null) _unlockAllArenasButton.onClick.RemoveListener(OnUnlockAllArenasPressed);
            if (_addCoinsButton != null) _addCoinsButton.onClick.RemoveListener(OnAddCoinsPressed);
            if (_showSpriteShowcaseButton != null) _showSpriteShowcaseButton.onClick.RemoveListener(OnShowSpriteShowcasePressed);
            if (_howToPlayButton != null) _howToPlayButton.onClick.RemoveListener(OnHowToPlayPressed);
        }

        private void ApplyToggleStyle(GlowPanel panel, TextMeshProUGUI label, string baseText, bool enabled)
        {
            if (label != null)
            {
                label.text = $"{baseText}: {(enabled ? "ON" : "OFF")}";
                label.color = enabled ? AccentTextColor : DimTextColor;
            }
            if (panel != null)
                panel.ApplyStyle(enabled ? StyleFactory.SettingsToggleOn() : StyleFactory.SettingsToggleOff());
        }

        private void OnMusicToggled(bool enabled)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Toggle);
            if (GlobalState.Instance != null) GlobalState.Instance.SetMusicEnabled(enabled);
            ApplyToggleStyle(_musicPanel, _musicLabel, _musicBaseText, enabled);
        }

        private void OnSoundToggled(bool enabled)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Toggle);
            if (GlobalState.Instance != null) GlobalState.Instance.SetSoundEnabled(enabled);
            ApplyToggleStyle(_soundPanel, _soundLabel, _soundBaseText, enabled);
        }

        private void OnHapticsToggled(bool enabled)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Toggle);
            if (GlobalState.Instance != null) GlobalState.Instance.SetHapticsEnabled(enabled);
            ApplyToggleStyle(_hapticsPanel, _hapticsLabel, _hapticsBaseText, enabled);
        }

        private void OnReducedMotionToggled(bool enabled)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Toggle);
            if (GlobalState.Instance != null) GlobalState.Instance.SetReducedMotionMode(enabled);
            ApplyToggleStyle(_reducedMotionPanel, _reducedMotionLabel, _reducedMotionBaseText, enabled);
        }

        private void OnHighContrastToggled(bool enabled)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.Toggle);
            if (GlobalState.Instance != null) GlobalState.Instance.SetHighContrastMode(enabled);
            ApplyToggleStyle(_highContrastPanel, _highContrastLabel, _highContrastBaseText, enabled);
        }

        private void OnJoystickSizeChanged(float value)
        {
            float size = SaveLogic.SnapJoystickSize(value);
            if (_joystickSizeSlider != null && !Mathf.Approximately(_joystickSizeSlider.value, size))
                _joystickSizeSlider.value = size;
            UpdateJoystickSizeLabel(size);
        }

        /// <summary>The ONLY call site that saves the joystick size — fired once per
        /// <see cref="SliderReleaseRelay.Released"/> (pointer-up), not once per drag tick.</summary>
        private void CommitJoystickSize()
        {
            if (_joystickSizeSlider == null || GlobalState.Instance == null) return;
            GlobalState.Instance.SetJoystickSize(SaveLogic.SnapJoystickSize(_joystickSizeSlider.value));
        }

        private void UpdateJoystickSizeLabel(float size)
        {
            if (_joystickSizeLabel != null)
                _joystickSizeLabel.text = $"Joystick Size: {JoystickSizeName(size)}";
        }

        private static string JoystickSizeName(float size)
        {
            if (Mathf.Abs(size - SaveLogic.SmallJoystickSize) < 0.01f) return "Small";
            if (Mathf.Abs(size - SaveLogic.LargeJoystickSize) < 0.01f) return "Large";
            return "Medium";
        }

        private void OnJoystickModeChanged(int index)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            if (GlobalState.Instance != null)
                GlobalState.Instance.SetJoystickMode((VirtualJoystickMode)index);
        }

        private void OnUnlockAllArenasPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            if (GlobalState.Instance == null) return;
            foreach (ArenaId arenaId in Enum.GetValues(typeof(ArenaId)))
                GlobalState.Instance.UnlockArena(arenaId);
        }

        private void OnAddCoinsPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            if (GlobalState.Instance != null)
                GlobalState.Instance.AddCoins(DevAddCoinsAmount);
        }

        private void OnShowSpriteShowcasePressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            if (GlobalState.Instance == null) return;
            GlobalState.Instance.ShowSpriteShowcase = !GlobalState.Instance.ShowSpriteShowcase;
            UpdateShowSpriteShowcaseLabel();
        }

        private void UpdateShowSpriteShowcaseLabel()
        {
            if (_showSpriteShowcaseLabel == null) return;
            bool on = GlobalState.Instance != null && GlobalState.Instance.ShowSpriteShowcase;
            _showSpriteShowcaseLabel.text = on ? "DemoLab Entry: ON" : "DemoLab Entry: OFF";
        }

        /// <summary>Dev-menu-only entry point for
        /// <see cref="TutorialOverlay"/> until the user separately decides on a player-facing
        /// trigger — see class doc.</summary>
        private void OnHowToPlayPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            if (_activeTutorialOverlay != null || _tutorialOverlayPrefab == null)
                return;

            Transform parent = transform.parent != null ? transform.parent : transform;
            _activeTutorialOverlay = Instantiate(_tutorialOverlayPrefab, parent, false);
            var overlay = _activeTutorialOverlay.GetComponent<TutorialOverlay>();
            if (overlay != null)
                overlay.Closed += OnTutorialOverlayClosed;
        }

        private void OnTutorialOverlayClosed()
        {
            _activeTutorialOverlay = null;
        }

        /// <summary>Whether a nested <see cref="TutorialOverlay"/> this modal opened is still alive —
        /// <see cref="PauseMenu"/>'s three-deep Pause→Settings→Tutorial stack needs
        /// this to decide whether dismissing THIS modal would orphan a still-open child (the Tutorial
        /// is a SIBLING of this modal, not its child, so destroying this modal would NOT take the
        /// Tutorial down with it).</summary>
        public bool HasActiveNestedOverlay => _activeTutorialOverlay != null;

        /// <summary>Dismisses the nested <see cref="TutorialOverlay"/> (if one is open) through its
        /// OWN close path — mirrors <see cref="RequestClose"/>'s "route through the real dismissal
        /// path so events/guards clear" convention. No-op if no nested overlay is open. The external
        /// entry point <see cref="PauseMenu"/> uses to peel the topmost layer off the stack one press
        /// at a time, without touching this modal itself.</summary>
        public void CloseActiveNestedOverlay()
        {
            if (_activeTutorialOverlay == null)
                return;

            var overlay = _activeTutorialOverlay.GetComponent<TutorialOverlay>();
            if (overlay != null)
            {
                // Routes through the overlay's own close path so its Closed event still fires —
                // OnTutorialOverlayClosed clears _activeTutorialOverlay from that callback, exactly
                // like every other dismissal path (its own Close button).
                overlay.RequestClose();
            }
            else
            {
                // Defensive: no TutorialOverlay component to route a close request through — destroy
                // directly so it doesn't linger as an orphaned, still-interactive/raycast-blocking object.
                if (Application.isPlaying) Destroy(_activeTutorialOverlay);
                else DestroyImmediate(_activeTutorialOverlay);
                _activeTutorialOverlay = null;
            }
        }

        private void OnClosePressed() => Close();

        /// <summary>Public dismissal entry point for hosts that need to close this modal from OUTSIDE
        /// its own button/background-tap handlers — <see cref="PauseMenu"/>
        /// routes Escape/<c>Close()</c> through this when a nested modal is on top of pause, so the
        /// same <see cref="Closed"/> event and destroy path fire as any other dismissal (close button,
        /// background tap).</summary>
        public void RequestClose() => Close();

        private void Close()
        {
            // A Tutorial THIS modal opened is a SIBLING, not a child — destroying this
            // GameObject would NOT take it down, leaving it alive, orphaned, and still raycast-
            // blocking with nothing left to ever dismiss it. Cascade-dismiss the nested overlay FIRST
            // and refuse to close THIS modal on the same call, mirroring PauseMenu.Close()'s identical
            // nested-modal guard one layer up. Applies regardless of caller (close button, background
            // tap, or PauseMenu's own cascade via RequestClose) — see HasActiveNestedOverlay's doc.
            if (_activeTutorialOverlay != null)
            {
                CloseActiveNestedOverlay();
                return;
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            Closed?.Invoke();

            // Application.isPlaying guard (same fix every other self-managing MonoBehaviour in this
            // codebase needs — see GlobalState/AudioManager/SceneTransition's identical split):
            // Destroy() is deferred and only reliable in real Play Mode; an EditMode test that
            // instantiates this modal directly (no scene load) needs DestroyImmediate instead.
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
