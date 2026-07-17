using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Services;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        private const float PulseSpeed = 2f;

        [Header("Wiring")]
        [SerializeField] private Button _tapArea;
        [SerializeField] private TextMeshProUGUI _tapPrompt;
        [SerializeField] private TextMeshProUGUI _versionLabel;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private BottomNavBar _bottomNav;

        [Header("Settings Modal")]
        [SerializeField] private GameObject _settingsModalPrefab;
        [SerializeField] private RectTransform _modalRoot;

        private float _pulseTime;
        private GameObject _activeSettingsModal;

        private void Awake()
        {
            if (_tapArea != null)
                _tapArea.onClick.AddListener(OnTapToStart);

            if (_bottomNav != null)
                _bottomNav.TabSelected += OnBottomNavTabSelected;

            if (_versionLabel != null)
                _versionLabel.text = Application.version;

            if (_tapPrompt != null)
            {
                var neon = _tapPrompt.GetComponent<NeonText>();
                if (neon == null)
                    neon = _tapPrompt.gameObject.AddComponent<NeonText>();
                neon.Apply();
            }
        }

        private void OnEnable()
        {
            // Explicit != null, not ?.: the null-conditional operator does not
            // route through UnityEngine.Object's overloaded ==/fake-null check — a destroyed-but-
            // not-yet-null-by-C#'s-rules BottomNavBar reference would still dispatch through ?. into a
            // MissingReferenceException, where an explicit != null check correctly sees it as gone.
            if (_bottomNav != null)
                _bottomNav.SetActiveTab(BottomNavBar.HomeTabIndex);
        }

        private void OnDestroy()
        {
            if (_tapArea != null)
                _tapArea.onClick.RemoveListener(OnTapToStart);
            if (_bottomNav != null)
                _bottomNav.TabSelected -= OnBottomNavTabSelected;
        }

        private void Update()
        {
            if (_tapPrompt != null)
            {
                if (AnimationSettings.IdleAnimationsEnabled)
                {
                    _pulseTime += Time.unscaledDeltaTime * PulseSpeed;
                    float alpha = 0.6f + 0.4f * Mathf.Sin(_pulseTime);
                    Color c = _tapPrompt.color;
                    _tapPrompt.color = new Color(c.r, c.g, c.b, alpha);
                }
                else
                {
                    Color c = _tapPrompt.color;
                    if (!Mathf.Approximately(c.a, 1f))
                        _tapPrompt.color = new Color(c.r, c.g, c.b, 1f);
                }
            }

            if (SubmitPressedThisFrame() && !SelectedSubmitHandlerOwnsSubmit())
                TryStartGame();
        }

        private static bool SelectedSubmitHandlerOwnsSubmit()
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            return selected != null && ExecuteEvents.GetEventHandler<ISubmitHandler>(selected) != null;
        }

        private static bool SubmitPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                return true;

            var gamepad = Gamepad.current;
            return gamepad != null && gamepad.buttonSouth.wasPressedThisFrame;
#else
            return false;
#endif
        }

        /// <summary>Routes every start input through the modal and transition guards before producing
        /// click feedback or requesting ArenaSelect.</summary>
        private void TryStartGame()
        {
            if (_activeSettingsModal != null)
                return;

            SceneTransition transition = SceneTransition.EnsureInstance();
            if (transition.IsTransitioning)
                return;

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            transition.TransitionTo(SceneNames.ArenaSelect);
        }

        /// <summary>Real navigation to ArenaSelect. Routes through <see cref="SceneTransition"/>'s
        /// fade like every other real navigation call site.</summary>
        private void OnTapToStart()
        {
            TryStartGame();
        }

        private void OnBottomNavTabSelected(int tabIndex)
        {
            switch (tabIndex)
            {
                case BottomNavBar.HomeTabIndex:
                    // Already on Home — genuine no-op, not a stub.
                    break;
                case BottomNavBar.SkinsTabIndex:
                    SceneTransition.EnsureInstance().TransitionTo(SceneNames.SkinsShop);
                    break;
                case BottomNavBar.SettingsTabIndex:
                    OpenSettingsModal();
                    if (_bottomNav != null)
                        _bottomNav.SetActiveTab(BottomNavBar.HomeTabIndex);
                    break;
            }
        }

        private void OpenSettingsModal()
        {
            if (_activeSettingsModal != null || _settingsModalPrefab == null || _modalRoot == null)
                return;

            _activeSettingsModal = Instantiate(_settingsModalPrefab, _modalRoot, false);
            var modal = _activeSettingsModal.GetComponent<SettingsModal>();
            if (modal != null)
                modal.Closed += OnSettingsModalClosed;
        }

        private void OnSettingsModalClosed()
        {
            _activeSettingsModal = null;
        }
    }
}
