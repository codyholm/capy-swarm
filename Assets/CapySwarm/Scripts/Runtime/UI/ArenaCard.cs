using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Services;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    /// <summary>Renders one arena's preview, difficulty, best score, lock state, and play action.</summary>
    [DisallowMultipleComponent]
    public sealed class ArenaCard : MonoBehaviour
    {
        /// <summary>One arena's thumbnail sprite, wired by the arena-select scene builder — direct
        /// serialized references instead of an ArtCatalog lookup (menu scenes don't carry the
        /// catalog and six fixed sprites don't justify plumbing it in).</summary>
        [Serializable]
        public struct ArenaThumbEntry
        {
            public ArenaId Id;
            public Sprite Sprite;
        }

        [Header("Wiring")]
        [SerializeField] private GlowPanel _framePanel;
        [SerializeField] private Image _cardBackground;
        [SerializeField] private Shader _posterShader;
        [SerializeField] private Image _thumbnailImage;
        [SerializeField] private ArenaThumbEntry[] _thumbEntries;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _difficultyText;
        [SerializeField] private TextMeshProUGUI _bestScoreText;
        [SerializeField] private GameObject _lockOverlay;
        [SerializeField] private TextMeshProUGUI _lockText;
        [SerializeField] private Button _playButton;

        public event Action<ArenaId> PlayRequested;

        public ArenaId CurrentArenaId { get; private set; }

        private void Awake()
        {
            if (_playButton != null)
                _playButton.onClick.AddListener(OnPlayClicked);
        }

        private void OnDestroy()
        {
            if (_playButton != null)
                _playButton.onClick.RemoveListener(OnPlayClicked);
        }

        public void SetData(ArenaConfigBase config, bool isUnlocked, string lockRequirementText, int bestScore, ThemePalette palette)
        {
            if (config == null)
                return;

            CurrentArenaId = config.Id;

            if (_nameText != null)
                _nameText.text = config.DisplayName?.ToUpperInvariant();

            if (_difficultyText != null)
                _difficultyText.text = ArenaSelectFlow.GetDifficultyText(config.Difficulty);

            if (_bestScoreText != null)
                _bestScoreText.text = $"BEST: {bestScore}";

            if (_framePanel != null)
                _framePanel.ApplyStyle(StyleFactory.ArenaCardForArena(config.Id, locked: !isUnlocked));

            if (_cardBackground != null)
            {
                Material poster = _posterShader != null && palette != null
                    ? ArenaPosterMaterialCache.Get(_posterShader, config.Id, locked: !isUnlocked, palette)
                    : null;
                if (poster != null)
                {
                    _cardBackground.material = poster;
                    _cardBackground.color = Color.white;
                }
                else
                {
                    // No poster shader wired yet (or no palette to parameterize it) — flat safe
                    // fallback, never magenta/white (Unity's tell for a missing material/sprite).
                    _cardBackground.material = null;
                    _cardBackground.color = palette != null ? palette.DarkSurface : Color.black;
                }
            }

            if (_thumbnailImage != null)
            {
                Sprite thumb = ResolveThumbnail(config.Id);
                if (thumb != null)
                {
                    _thumbnailImage.sprite = thumb;
                    _thumbnailImage.color = isUnlocked ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
                    _thumbnailImage.enabled = true;
                }
                else
                {
                    // No wired entry for this arena: keep the image disabled rather than showing a
                    // white square (Unity's fallback for an Image with no sprite).
                    _thumbnailImage.enabled = false;
                }
            }

            if (_lockOverlay != null)
                _lockOverlay.SetActive(!isUnlocked);

            if (_lockText != null)
                EmojiTextUtil.Apply(_lockText, lockRequirementText ?? string.Empty);

            if (_playButton != null)
                _playButton.interactable = isUnlocked;
        }

        private void OnPlayClicked()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            PlayRequested?.Invoke(CurrentArenaId);
        }

        /// <summary>Looks up the wired thumbnail sprite for <paramref name="arenaId"/>, or null if
        /// no entry is wired for it — a missing entry is never an error, it just leaves the
        /// thumbnail image disabled.</summary>
        private Sprite ResolveThumbnail(ArenaId arenaId)
        {
            if (_thumbEntries == null)
                return null;

            foreach (var entry in _thumbEntries)
            {
                if (entry.Id == arenaId)
                    return entry.Sprite;
            }
            return null;
        }
    }
}
