using CapySwarm.Game;
using CapySwarm.Types;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    /// <summary>Projects shared rank progress into a reusable, non-interactive uGUI insignia.</summary>
    [DisallowMultipleComponent]
    public sealed class RankBadge : MonoBehaviour
    {
        internal const float RestingGlowAlpha = 0.34f;
        internal const float MinimumGlowAlpha = 0.22f;
        internal const float MaximumGlowAlpha = 0.46f;

        private const float GlowCycleSeconds = 3f;
        private const float ProgressTrackAlpha = 0.25f;

        [SerializeField] private Image _glow;
        [SerializeField] private Image _outerHex;
        [SerializeField] private Image _innerFace;
        [SerializeField] private TextMeshProUGUI _tierNumeral;
        [SerializeField] private TextMeshProUGUI _rankName;
        [SerializeField] private Image _progressTrack;
        [SerializeField] private Image _progressFill;

        private float _glowPhaseSeconds;

        private void Update()
        {
            TickGlow(Time.unscaledDeltaTime, AnimationSettings.IdleAnimationsEnabled);
        }

        /// <summary>Replaces the badge's complete visible state with one rank-progress snapshot.</summary>
        public void SetRank(RankProgress progress)
        {
            if (progress.Tier == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            _glow.gameObject.SetActive(true);
            _outerHex.gameObject.SetActive(true);
            _innerFace.gameObject.SetActive(true);
            _tierNumeral.gameObject.SetActive(true);
            _rankName.gameObject.SetActive(true);
            _progressTrack.gameObject.SetActive(true);
            _progressFill.gameObject.SetActive(true);

            Color tierColor = progress.Tier.GetColor();
            _outerHex.color = tierColor;
            _tierNumeral.color = Color.white;
            _rankName.color = tierColor;
            _rankName.text = progress.Tier.Label.ToUpperInvariant();
            _tierNumeral.text = GetRomanNumeral(progress.Tier.Rank);

            _progressTrack.color = WithAlpha(tierColor, ProgressTrackAlpha);
            _progressFill.color = tierColor;
            _progressFill.fillAmount = Mathf.Clamp01(progress.Progress01);

            _glowPhaseSeconds = 0f;
            ApplyGlowAlpha(RestingGlowAlpha, tierColor);
        }

        /// <summary>
        /// Advances the cosmetic glow deterministically. Reduced Motion holds the visible resting
        /// alpha without advancing the phase, so resuming animation continues from the prior phase.
        /// </summary>
        internal void TickGlow(float deltaSeconds, bool animate)
        {
            if (!animate)
            {
                ApplyGlowAlpha(RestingGlowAlpha, _glow.color);
                return;
            }

            if (deltaSeconds > 0f)
            {
                _glowPhaseSeconds += deltaSeconds;
                if (_glowPhaseSeconds >= GlowCycleSeconds)
                    _glowPhaseSeconds %= GlowCycleSeconds;
            }

            float radians = _glowPhaseSeconds / GlowCycleSeconds * Mathf.PI * 2f;
            float amplitude = (MaximumGlowAlpha - MinimumGlowAlpha) * 0.5f;
            float alpha = RestingGlowAlpha + Mathf.Sin(radians) * amplitude;
            ApplyGlowAlpha(alpha, _glow.color);
        }

        private void ApplyGlowAlpha(float alpha, Color sourceColor)
        {
            _glow.color = WithAlpha(sourceColor, alpha);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static string GetRomanNumeral(PlayerRank rank)
        {
            switch (rank)
            {
                case PlayerRank.Bronze: return "I";
                case PlayerRank.Silver: return "II";
                case PlayerRank.Gold: return "III";
                case PlayerRank.Platinum: return "IV";
                case PlayerRank.Emerald: return "V";
                case PlayerRank.Diamond: return "VI";
                case PlayerRank.Master: return "VII";
                case PlayerRank.Legendary: return "VIII";
                case PlayerRank.Mythic: return "IX";
                case PlayerRank.Celestial: return "X";
                default: return string.Empty;
            }
        }
    }
}
