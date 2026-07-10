using TMPro;
using UnityEngine;

namespace CapySwarm.UI
{
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("Capy Swarm/UI/Neon Text")]
    public sealed class NeonText : MonoBehaviour
    {
        [SerializeField] private TMP_Text _text;

        private const float OutlinePxToTmpWidth = 1f / 12f;

        private const float ShadowPxToTmpSoftness = 1f / 20f;

        private void Awake()
        {
            if (_text == null)
                _text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            Apply();
        }

        /// <summary>Re-applies the palette's NeonText recipe. Safe to call any time (e.g. after a
        /// runtime theme swap); idempotent.</summary>
        public void Apply()
        {
            if (_text == null)
                _text = GetComponent<TMP_Text>();
            if (_text == null)
                return;

            var palette = ThemePalette.Load();
            if (palette == null)
                return;

            ApplyRecipe(_text, palette.NeonText);
        }

        public static void ApplyRecipe(TMP_Text text, ThemePalette.NeonTextRecipe recipe)
        {
            if (text == null)
                return;

            text.color = recipe.FontColor;

            Material material = text.fontMaterial; // TMP auto-instances on first access.

            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, recipe.ShadowColor);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, recipe.ShadowOffset.x);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, recipe.ShadowOffset.y);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, Mathf.Clamp01(recipe.ShadowSize * ShadowPxToTmpSoftness));

            material.SetColor(ShaderUtilities.ID_OutlineColor, recipe.OutlineColor);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, Mathf.Clamp01(recipe.OutlineSize * OutlinePxToTmpWidth));

            text.fontMaterial = material;
            text.UpdateMeshPadding();
        }
    }
}
