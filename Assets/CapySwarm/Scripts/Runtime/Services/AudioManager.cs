using UnityEngine;

namespace CapySwarm.Services
{
    public enum SFX
    {
        ButtonClick,
        ButtonHover,
        Toggle,
        FoodPickup,
        CoinPickup,
        ShieldPickup,
        Grow,
        HitObstacle,
        Damage
    }

    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public bool MusicEnabled { get; private set; } = true;
        public bool SoundsEnabled { get; private set; } = true;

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

        public void PlaySFX(SFX sfx) { }

        public void PlayBackgroundMusic() { }

        public void StopBackgroundMusic() { }

        public void SetMusicEnabled(bool enabled) => MusicEnabled = enabled;

        public void SetSoundsEnabled(bool enabled) => SoundsEnabled = enabled;
    }
}
