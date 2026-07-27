using UnityEngine;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Capy Swarm/UI/Background Gradient")]
    public sealed class BackgroundGradient : MonoBehaviour
    {
        [SerializeField] private Color _topColor = new Color(0.06f, 0.04f, 0.12f, 1f);
        [SerializeField] private Color _bottomColor = new Color(0.02f, 0.02f, 0.06f, 1f);

        private Image _image;
        private Texture2D _texture;
        private Sprite _sprite;

        public Color TopColor => _topColor;
        public Color BottomColor => _bottomColor;

        private void Awake()
        {
            _image = GetComponent<Image>();
        }

        private void OnEnable()
        {
            Apply(_topColor, _bottomColor);
        }

        /// <summary><see cref="Sprite.Create"/> allocates a SEPARATE
        /// <see cref="UnityEngine.Object"/> from the <see cref="Texture2D"/> it wraps — destroying only
        /// the texture (the original version of this method) leaves the Sprite itself leaked (an
        /// orphaned object referencing an already-destroyed texture). Destroy both.</summary>
        private void OnDestroy()
        {
            DestroyIfNotNull(_sprite);
            _sprite = null;
            DestroyIfNotNull(_texture);
            _texture = null;
        }

        private void DestroyIfNotNull(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        /// <summary>Rebuilds the gradient texture from a new color pair (e.g. a future per-screen
        /// palette swap — ArenaSelect's own blue-ish gradient) and re-assigns it. Safe to call any
        /// time; idempotent for the same two colors (only rebuilds the texture, doesn't churn the
        /// Image/GameObject).</summary>
        public void Apply(Color topColor, Color bottomColor)
        {
            _topColor = topColor;
            _bottomColor = bottomColor;

            if (_image == null)
                _image = GetComponent<Image>();
            if (_image == null)
                return;

            if (_texture == null)
            {
                _texture = new Texture2D(1, 2, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "BackgroundGradientTexture",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            }

            // Row 0 = bottom, row 1 = top: Texture2D's (0,0) origin is bottom-left, and Sprite/Image
            // UV sampling follows the same convention, so this maps directly onto the on-screen
            // top-to-bottom gradient without any extra flip bookkeeping.
            _texture.SetPixel(0, 0, _bottomColor);
            _texture.SetPixel(0, 1, _topColor);
            _texture.Apply(updateMipmaps: false);

            if (_sprite == null || _sprite.texture != _texture)
            {
                DestroyIfNotNull(_sprite); // only reachable if _texture itself was ever replaced; defensive.
                _sprite = Sprite.Create(_texture, new Rect(0, 0, 1, 2), new Vector2(0.5f, 0.5f), 1f);
                _image.sprite = _sprite;
            }
            _image.color = Color.white;
            _image.type = Image.Type.Simple;
            _image.raycastTarget = false;
        }
    }
}
