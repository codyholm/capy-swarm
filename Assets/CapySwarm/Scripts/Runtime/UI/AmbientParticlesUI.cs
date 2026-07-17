using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Game;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class AmbientParticlesUI : MonoBehaviour
    {
        private const int ParticleCount = 15;
        private const float Lifetime = 8f;
        private const float MinSpeed = 5f;
        private const float MaxSpeed = 15f;
        private const float SpreadDegrees = 15f;
        private const float MinScale = 0.2f;
        private const float MaxScale = 0.4f;
        private const float EmissionWidth = 1200f;
        private const float EmissionHeight = 800f;

        private static readonly Color ParticleColor = new Color(0f, 0.8f, 0.8f, 0.065f);

        [SerializeField] private Sprite _particleSprite;

        private readonly Image[] _particles = new Image[ParticleCount];
        private readonly Vector2[] _velocities = new Vector2[ParticleCount];
        private readonly float[] _ages = new float[ParticleCount];
        private readonly int[] _respawnCounts = new int[ParticleCount];
        private bool _particlesEnabled = true;

        private void Awake()
        {
            for (int i = 0; i < ParticleCount; i++)
            {
                var go = new GameObject("Particle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(transform, false);

                var image = go.GetComponent<Image>();
                image.sprite = _particleSprite;
                if (_particleSprite != null) image.SetNativeSize();
                image.color = ParticleColor;
                image.raycastTarget = false;

                RectTransform rt = image.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                _particles[i] = image;
                Respawn(i, respawnCount: 0, applyPhaseStagger: true);
            }

            if (GlobalState.Instance != null)
                GlobalState.Instance.SettingsChanged += OnSettingsChanged;
        }

        private void OnEnable()
        {
            ApplyParticlesEnabled(AnimationSettings.ParticlesEnabled);
        }

        private void OnDestroy()
        {
            if (GlobalState.Instance != null)
                GlobalState.Instance.SettingsChanged -= OnSettingsChanged;
        }

        private void Update()
        {
            TickForTests(Time.unscaledDeltaTime);
        }

        private void OnSettingsChanged()
        {
            ApplyParticlesEnabled(AnimationSettings.ParticlesEnabled);
        }

        /// <summary>
        /// Checked on <see cref="OnEnable"/> (covers both the initial activation and any later
        /// re-activation) and on every <see cref="GlobalState.SettingsChanged"/>. Respawning only
        /// happens on an actual off-to-on transition — an idempotent call (nothing changed) just
        /// re-asserts the pool's active state, so re-enabling this component without a real Reduced
        /// Motion flip never resets particles already mid-flight. The resume respawn is phase-staggered
        /// (same as the initial pool build in <see cref="Awake"/>) rather than starting every particle
        /// at age zero together — besides avoiding a synchronized recycle every 8s afterward, the field
        /// also reads better visually, appearing already in flight instead of popping in all at once.
        /// </summary>
        private void ApplyParticlesEnabled(bool enabled)
        {
            bool turningOn = enabled && !_particlesEnabled;
            _particlesEnabled = enabled;

            if (turningOn)
            {
                for (int i = 0; i < ParticleCount; i++)
                {
                    _respawnCounts[i]++;
                    Respawn(i, _respawnCounts[i], applyPhaseStagger: true);
                }
            }

            for (int i = 0; i < ParticleCount; i++)
            {
                if (_particles[i] != null) _particles[i].gameObject.SetActive(enabled);
            }
        }

        /// <summary>Internal integration seam: <see cref="Update"/> drives this with
        /// <see cref="Time.unscaledDeltaTime"/>; EditMode tests call it directly to advance particle
        /// drift and lifetime deterministically without real frames.</summary>
        internal void TickForTests(float dt)
        {
            if (!_particlesEnabled) return;

            for (int i = 0; i < ParticleCount; i++)
            {
                Image image = _particles[i];
                if (image == null) continue;

                _ages[i] += dt;
                if (_ages[i] >= Lifetime)
                {
                    _respawnCounts[i]++;
                    Respawn(i, _respawnCounts[i], applyPhaseStagger: false);
                    continue;
                }

                image.rectTransform.anchoredPosition += _velocities[i] * dt;
            }
        }

        /// <summary>
        /// (Re)spawns particle <paramref name="index"/> at a fresh hash-derived position, velocity, and
        /// scale. <paramref name="applyPhaseStagger"/> is true for the initial pool build in
        /// <see cref="Awake"/> AND for a Reduced-Motion off-to-on resume (<see cref="ApplyParticlesEnabled"/>)
        /// — both fast-forward the particle to a hash-derived point partway through its lifetime so the
        /// pool doesn't spawn (or resume) and later recycle in lockstep; every natural mid-flight
        /// respawn (lifetime elapsed, handled in <see cref="TickForTests"/>) starts fresh at age zero
        /// instead, since the staggered ages already keep the pool desynchronized from then on.
        /// </summary>
        private void Respawn(int index, int respawnCount, bool applyPhaseStagger)
        {
            float x = index;
            float y = respawnCount;

            float speedT = Hash12(x, y);
            float angleT = Hash12(x + 17f, y + 3f);
            float scaleT = Hash12(x + 41f, y + 7f);
            float spawnXT = Hash12(x + 71f, y + 13f);
            float spawnYT = Hash12(x + 97f, y + 19f);

            float speed = Mathf.Lerp(MinSpeed, MaxSpeed, speedT);
            float angleDeg = Mathf.Lerp(-SpreadDegrees, SpreadDegrees, angleT);
            float scale = Mathf.Lerp(MinScale, MaxScale, scaleT);
            float spawnX = Mathf.Lerp(-EmissionWidth * 0.5f, EmissionWidth * 0.5f, spawnXT);
            float spawnY = Mathf.Lerp(-EmissionHeight * 0.5f, EmissionHeight * 0.5f, spawnYT);

            float angleRad = angleDeg * Mathf.Deg2Rad;
            // Straight up is (0, 1) in Unity's +Y-up canvas space; the spread tilts it left/right.
            Vector2 velocity = speed * new Vector2(Mathf.Sin(angleRad), Mathf.Cos(angleRad));

            float phaseSeconds = 0f;
            if (applyPhaseStagger)
            {
                float phaseT = Hash12(x + 131f, y + 29f);
                phaseSeconds = phaseT * Lifetime;
            }

            _velocities[index] = velocity;
            _ages[index] = phaseSeconds;

            RectTransform rt = _particles[index].rectTransform;
            rt.anchoredPosition = new Vector2(spawnX, spawnY) + velocity * phaseSeconds;
            rt.localScale = new Vector3(scale, scale, 1f);
        }

        internal static float Hash12(float x, float y)
        {
            float p0 = Frac(x * 0.1031f);
            float p1 = Frac(y * 0.1031f);
            float p2 = p0; // the shader's vec3(p.xyx) duplicates p.x into the third component.

            float d = p0 * (p1 + 33.33f) + p1 * (p2 + 33.33f) + p2 * (p0 + 33.33f);
            p0 += d;
            p1 += d;
            p2 += d;

            return Frac((p0 + p1) * p2);
        }

        private static float Frac(float value) => value - Mathf.Floor(value);
    }
}
