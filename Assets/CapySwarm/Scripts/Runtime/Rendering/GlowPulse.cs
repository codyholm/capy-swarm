using UnityEngine;

namespace CapySwarm.Rendering
{
    [DisallowMultipleComponent]
    public sealed class GlowPulse : MonoBehaviour
    {
        [SerializeField] private float _pulseSpeed = 2.0f;
        [SerializeField] private float _pulseAmount = 0.2f;

        private Vector3 _baseScale;

        private float _pulseTime;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        private void Update()
        {
            _pulseTime += Time.deltaTime * _pulseSpeed;
            float pulse = 1f + Mathf.Sin(_pulseTime * Mathf.PI * 2f) * _pulseAmount;
            transform.localScale = _baseScale * pulse;
        }
    }
}
