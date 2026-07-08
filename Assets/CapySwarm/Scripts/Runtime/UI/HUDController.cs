using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;
using CapySwarm.Game.Orchestrators;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private PauseMenu _pauseMenu;

        [Header("Texts")]
        [SerializeField] private TextMeshProUGUI _timeText;
        [SerializeField] private TextMeshProUGUI _herdSizeText;
        [SerializeField] private TextMeshProUGUI _livesText;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private TextMeshProUGUI _coinsText;

        [Header("Buttons")]
        [SerializeField] private Button _pauseButton;

        private void Awake()
        {
            if (_pauseButton != null)
                _pauseButton.onClick.AddListener(OnPausePressed);
        }

        private void OnDestroy()
        {
            if (_pauseButton != null)
                _pauseButton.onClick.RemoveListener(OnPausePressed);
        }

        private void Update()
        {
            if (_controller == null)
                return;

            HudState hud = _controller.Hud;
            RoundState state = _controller.Context?.State;

            if (_timeText != null)
                _timeText.text = FormatTime(hud.TimeSeconds);

            if (_herdSizeText != null)
                _herdSizeText.text = $"Herd: {hud.HerdSize}";

            if (_livesText != null)
            {
                bool showLives = hud.Mode == GameMode.Endless;
                _livesText.gameObject.SetActive(showLives);
                if (showLives)
                    _livesText.text = $"Lives: {Mathf.Max(0, hud.Lives)}";
            }

            if (_scoreText != null)
                _scoreText.text = $"Score: {hud.Score}";

            if (_coinsText != null)
                _coinsText.text = $"Coins: {hud.Coins}";

            // Belt-and-suspenders: hide the pause button once the round is over (results overlay owns
            // the screen at that point) rather than relying solely on PauseMenu's own guard.
            if (_pauseButton != null)
                _pauseButton.interactable = state == null || !state.IsGameOver;
        }

        private void OnPausePressed()
        {
            if (_pauseMenu != null)
                _pauseMenu.Toggle();
        }

        private static string FormatTime(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mm = whole / 60;
            int ss = whole % 60;
            return $"{mm}:{ss:D2}";
        }
    }
}
