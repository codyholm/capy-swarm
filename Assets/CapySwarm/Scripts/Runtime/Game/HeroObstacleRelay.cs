using System;
using UnityEngine;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class HeroObstacleRelay : MonoBehaviour
    {
        /// <summary>Raised on every OnCollisionEnter2D/Stay2D; the view filters for the Obstacle layer.</summary>
        public event Action<Collision2D> Collided;

        private void OnCollisionEnter2D(Collision2D collision)
        {
            Collided?.Invoke(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            Collided?.Invoke(collision);
        }
    }
}
