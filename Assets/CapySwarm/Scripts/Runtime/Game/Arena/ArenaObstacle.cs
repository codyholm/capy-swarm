using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class ArenaObstacle : MonoBehaviour
    {
        [Tooltip("Cosmetic obstacle taxonomy (never read by gameplay; mirrors the authored prop kind).")]
        [SerializeField] private ObstacleType _type = ObstacleType.Plant;

        [Tooltip("Collision radius in WORLD UNITS. If <= 0, derived from the attached CircleCollider2D.")]
        [SerializeField] private float _radius = 0f;

        public ObstacleType Type => _type;

        /// <summary>Serialized radius override in world units (0 = auto-derive from the collider).</summary>
        public float Radius => _radius;

        /// <summary>
        /// Effective collision radius in WORLD UNITS: the serialized override if set (&gt; 0),
        /// otherwise the attached <see cref="CircleCollider2D"/>'s radius. The prop root is authored
        /// at scale 1, so the collider's local radius is already in arena units.
        /// </summary>
        public float EffectiveRadius
        {
            get
            {
                if (_radius > 0f)
                    return _radius;
                var circle = GetComponent<CircleCollider2D>();
                if (circle != null)
                    return circle.radius;

                Debug.LogWarning(
                    $"ArenaObstacle '{name}': no serialized _radius and no CircleCollider2D found; " +
                    "EffectiveRadius is 0. This prop will not collide — check arena authoring.", this);
                return 0f;
            }
        }
    }
}
