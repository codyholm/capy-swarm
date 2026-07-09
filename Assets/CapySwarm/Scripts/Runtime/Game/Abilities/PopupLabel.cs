using TMPro;
using UnityEngine;
using CapySwarm.Rendering;

namespace CapySwarm.Game.Abilities
{
    [DisallowMultipleComponent]
    public sealed class PopupLabel : MonoBehaviour
    {
        private const float DurationSeconds = 0.6f;
        private const float SpeedPixelsPerSecond = 60f;
        private static readonly float SpeedUnitsPerSecond = SpeedPixelsPerSecond / ViewScale.PixelsPerUnit;

        [SerializeField] private TextMeshPro _label;

        private float _elapsed;
        private AbilityEffectPool _pool;
        private bool _released;

        private void Awake()
        {
            if (_label == null)
                _label = GetComponentInChildren<TextMeshPro>(true);
        }

        /// <summary>Programmatic template construction (no .prefab asset exists yet): builds a hidden
        /// GameObject carrying a <see cref="TextMeshPro"/> + <see cref="PopupLabel"/>, suitable as an
        /// <see cref="AbilityEffectPool"/> Instantiate source.</summary>
        public static GameObject CreateTemplate()
        {
            var go = new GameObject("PopupLabelTemplate");
            go.SetActive(false);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 3.5f;
            tmp.color = Color.white;

            go.AddComponent<PopupLabel>();
            return go;
        }

        /// <summary>(Re)configure a rented instance: text/color, and which pool to self-release to once
        /// its rise-and-fade animation completes. Safe to call every rental (component persists).</summary>
        public void Setup(string text, Color color, AbilityEffectPool pool)
        {
            Awake();
            if (_label != null)
            {
                _label.text = text;
                _label.color = color;
            }

            _pool = pool;
            _elapsed = 0f;
            _released = false;
            enabled = true;
        }

        /// <summary>Currently-displayed text (for tests/inspection without exposing the TMPro type).</summary>
        public string CurrentText => _label != null ? _label.text : null;

        /// <summary>Currently-applied alpha (for tests/inspection without exposing the TMPro type).</summary>
        public float CurrentAlpha => _label != null ? _label.color.a : 1f;

        private void Update()
        {
            float dt = Time.deltaTime;
            _elapsed += dt;

            transform.position += new Vector3(0f, SpeedUnitsPerSecond * dt, 0f);

            if (_label != null)
            {
                float alpha = 1.0f - Mathf.Clamp01(_elapsed / DurationSeconds);
                Color c = _label.color;
                c.a = alpha;
                _label.color = c;
            }

            if (_elapsed >= DurationSeconds)
                Release();
        }

        private void Release()
        {
            if (_released)
                return;

            _released = true;
            enabled = false;

            if (_pool != null)
                _pool.Release(gameObject);
            else
                gameObject.SetActive(false);
        }
    }
}
