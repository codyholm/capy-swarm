using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using CapySwarm.Config;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [CreateAssetMenu(fileName = "ThemePalette", menuName = "Capy Swarm/UI/Theme Palette")]
    public sealed class ThemePalette : ScriptableObject
    {
        public const string ResourcePath = "Theme/ThemePalette";

        private static ThemePalette _cached;

        /// <summary>Loads the singleton theme asset from Resources (cached after first call).</summary>
        public static ThemePalette Load()
        {
            if (_cached != null)
                return _cached;

            _cached = Resources.Load<ThemePalette>(ResourcePath);
            if (_cached == null)
                Debug.LogError($"ThemePalette: no asset found at Resources/{ResourcePath}. Run " +
                                "CapySwarm.Editor.Import.ThemePaletteGenerator to create/refresh it.");
            return _cached;
        }

        // ==================== Gameplay colors (mapping 04 §3 "Gameplay") ====================
        [Header("Gameplay Colors")]
        public Color PlayerBrown = ColorHex.Parse("8B4513");
        public Color EnemyRed = ColorHex.Parse("CC4444");
        public Color FoodGreen = ColorHex.Parse("44AA44");
        public Color CoinGold = ColorHex.Parse("FFD700");
        public Color EnergyBlue = ColorHex.Parse("4488FF");
        public Color ShieldCyan = ColorHex.Parse("00DDDD");
        public Color ObstacleGray = ColorHex.Parse("666666");

        // ==================== Semantic UI light-theme fallback tokens (legacy, see class doc) ====================
        [Header("Semantic UI (legacy light-theme fallback — superseded by Arcade tokens below)")]
        public Color Primary = ColorHex.Parse("8B4513");
        public Color Secondary = ColorHex.Parse("4488FF");
        public Color Accent = ColorHex.Parse("FFD700");
        public Color Success = ColorHex.Parse("44AA44");
        public Color Warning = ColorHex.Parse("FFD700");
        public Color Danger = ColorHex.Parse("CC4444");
        public Color Neutral = ColorHex.Parse("666666");
        public Color LightBackground = ColorHex.Parse("F2F2F2");
        public Color LightSurface = ColorHex.Parse("FFFFFF");
        public Color TextPrimary = ColorHex.Parse("262626");
        public Color TextSecondary = ColorHex.Parse("808080");
        public Color TextDisabled = ColorHex.Parse("B3B3B3");

        // ==================== Arcade/neon dark tokens (the tokens actually driving the visual style) ====================
        [Header("Arcade / Neon Dark Tokens")]
        public Color NeonCyan = new Color(0f, 0.831373f, 0.831373f, 1f);
        public Color NeonCyanMuted = new Color(0f, 0.5f, 0.5f, 0.6f);
        public Color DarkBg = new Color(0.117647f, 0.137255f, 0.164706f, 1f);
        public Color DarkSurface = ColorHex.Parse("252B33");
        public Color LockedGray = new Color(0.35f, 0.35f, 0.38f, 1f);
        public Color ModeActiveColor = new Color(0f, 0.831373f, 0.831373f, 1f);
        public Color ModeInactiveColor = new Color(0.25f, 0.28f, 0.32f, 0.9f);
        public Color BottomNavBg = new Color(0.08f, 0.09f, 0.11f, 0.98f);

        [Header("Ambient Background Gradient (Menu/Shop)")]
        public Color MenuGradientTop = new Color(0.06f, 0.04f, 0.12f, 1f);
        public Color MenuGradientBottom = new Color(0.02f, 0.02f, 0.06f, 1f);

        [Header("Ambient Background Gradient (ArenaSelect)")]
        public Color ArenaSelectGradientTop = new Color(0.04f, 0.06f, 0.12f, 1f);
        public Color ArenaSelectGradientBottom = new Color(0.02f, 0.03f, 0.06f, 1f);

        // ==================== Arena accent pairs (card borders/glow/preview zoom tint) ====================
        [Serializable]
        public struct ArenaAccent
        {
            public ArenaId Arena;
            public Color Primary;
            public Color Secondary;
        }

        [Header("Arena Accents")]
        public ArenaAccent[] ArenaAccents =
        {
            new ArenaAccent { Arena = ArenaId.Mall, Primary = ColorHex.Parse("00CCCC"), Secondary = ColorHex.Parse("FF69B4") },
            new ArenaAccent { Arena = ArenaId.Ohio, Primary = ColorHex.Parse("EB7524"), Secondary = ColorHex.Parse("FFE800") },
            new ArenaAccent { Arena = ArenaId.PoolParty, Primary = ColorHex.Parse("0080FF"), Secondary = ColorHex.Parse("FF804F") },
            new ArenaAccent { Arena = ArenaId.Backrooms, Primary = ColorHex.Parse("E6E680"), Secondary = ColorHex.Parse("99CC66") },
            new ArenaAccent { Arena = ArenaId.NightMarket, Primary = ColorHex.Parse("7A2BBF"), Secondary = ColorHex.Parse("FF4500") },
            new ArenaAccent { Arena = ArenaId.VolcanoValley, Primary = ColorHex.Parse("F5421F"), Secondary = ColorHex.Parse("FF5500") },
        };

        public ArenaAccent GetArenaAccent(ArenaId arenaId)
        {
            foreach (var accent in ArenaAccents)
            {
                if (accent.Arena == arenaId)
                    return accent;
            }
            return new ArenaAccent { Arena = arenaId, Primary = NeonCyan, Secondary = NeonCyan };
        }

        // ==================== Rank colors (theme's 4-tier tokens — NOT the same as RankBadge's ====================
        // ==================== future 5-tier scheme; reconciliation is a later, non-foundation decision) ====
        [Header("Rank Colors (theme tokens)")]
        public Color RankBronze = ColorHex.Parse("B87333");
        public Color RankSilver = ColorHex.Parse("BFBFBF");
        public Color RankGold = ColorHex.Parse("FFD700");
        public Color RankMythic = ColorHex.Parse("E680FF");

        // ==================== Fonts ====================
        [Header("Fonts")]
        public TMP_FontAsset KenneyFuture;
        public TMP_FontAsset NunitoRegular;
        public TMP_FontAsset NunitoBold;

        // ==================== Emoji (Decision Log: icon Images/sprite assets, never a TMP emoji ====
        // ==================== fallback font — see EmojiTextUtil for the string-substitution side) ====
        [Header("Emoji Icon Sprite Asset")]
        public TMP_SpriteAsset EmojiSpriteAsset;

        // A real UnityEngine.Object reference (not a bare Shader.Find string lookup) so the build
        // pipeline includes CapyGlowRect in device builds — see GlowMaterialCache.ResolveShader's doc
        // for the full failure mode this fixes (Shader.Find silently returns null on a device build
        // when nothing else references the shader, rendering every glow as a flat white rect).
        [Header("Glow Shader")]
        public Shader GlowShader;

        [Serializable]
        public struct FontSizeScale
        {
            public float XS;  // 16 — version/timestamp
            public float SM;  // 20 — meta/labels
            public float MD;  // 24 — buttons/indicators
            public float LG;  // 30 — rank/section headers
            public float XL;  // 36 — coins/arena titles
            public float XXL; // 42 — game title/hero
        }

        public FontSizeScale SizeScale = new FontSizeScale { XS = 16, SM = 20, MD = 24, LG = 30, XL = 36, XXL = 42 };

        // ==================== Button text state colors + touch-target constants ====================
        [Header("Button Text State Colors")]
        public Color ButtonFontColor = Color.black;
        public Color ButtonFontHoverColor = Color.black;
        public Color ButtonFontPressedColor = new Color(0.1f, 0.1f, 0.1f, 1f);
        public Color ButtonFontDisabledColor = new Color(0.5f, 0.5f, 0.5f, 1f);

        [Header("Touch Target Constants")]
        public float ButtonContentMarginPx = 22f;
        public float MinTouchTargetPx = 44f;

        // ==================== Neon text recipe (MainMenuController.ApplyTapPromptNeonGlow) ====================
        [Serializable]
        public struct NeonTextRecipe
        {
            public Color FontColor;
            public Color ShadowColor;
            public float ShadowSize;
            public Vector2 ShadowOffset; // Unity UI space (+Y up); see GlowStyle's axis-flip note
            public Color OutlineColor;
            public float OutlineSize;
        }

        [Header("Neon Text Recipe")]
        public NeonTextRecipe NeonText = new NeonTextRecipe
        {
            FontColor = new Color(1f, 0.84f, 0f, 1f),
            ShadowColor = new Color(0f, 0.83f, 0.83f, 0.6f),
            ShadowSize = 10f,
            ShadowOffset = new Vector2(0f, -2f),
            OutlineColor = new Color(0f, 0.83f, 0.83f, 0.25f),
            OutlineSize = 3f,
        };

        [Header("Glow Style Presets")]

        public GlowStyle ArenaCard = new GlowStyle
        {
            Fill = new Color(0f, 0f, 0f, 0f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.60f),
            BorderWidth = 3f,
            CornerRadius = 22f,
            GlowColor = new Color(0f, 0.83f, 0.83f, 0.22f),
            GlowSize = 26f,
            GlowOffset = new Vector2(0f, -12f),
        };

        // Live source: ArenaCard.cs ApplyArenaCardStyle's `frame` StyleBoxFlat (locked branch).
        public GlowStyle ArenaCardLocked = new GlowStyle
        {
            Fill = new Color(0f, 0f, 0f, 0f),
            BorderColor = new Color(0.45f, 0.45f, 0.48f, 0.55f),
            BorderWidth = 3f,
            CornerRadius = 22f,
            GlowColor = new Color(0f, 0f, 0f, 0.30f),
            GlowSize = 14f,
            GlowOffset = new Vector2(0f, -10f),
        };

        // or author a background StyleBoxFlat/style resource for the toggle's own container — only the
        // two pill buttons (ModeActive/ModeInactive below) and the slide indicator get styled; the
        // container itself is genuinely transparent in the live game. Kept as a transparent no-op
        // rather than inventing values (ModeToggle is also hidden/dev-only per mapping 04 §2 — Arcade
        // mode is forced-hidden, so this preset has no current player-visible consumer either way).
        public GlowStyle ModeToggleBg = new GlowStyle
        {
            Fill = Color.clear,
            BorderColor = Color.clear,
            BorderWidth = 0f,
            CornerRadius = 22f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle ModeActive = new GlowStyle
        {
            Fill = new Color(0f, 0.831f, 0.831f, 1f),
            BorderColor = Color.clear,
            BorderWidth = 0f,
            CornerRadius = 18f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle ModeInactive = new GlowStyle
        {
            Fill = new Color(0.15f, 0.16f, 0.18f, 0.6f),
            BorderColor = Color.clear,
            BorderWidth = 0f,
            CornerRadius = 18f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle BottomNav = new GlowStyle
        {
            Fill = new Color(0f, 0.83f, 0.83f, 0.12f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.75f),
            BorderWidth = 3f,
            CornerRadius = 16f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle Panel = new GlowStyle
        {
            Fill = new Color(0.07f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(1f, 1f, 1f, 0.06f),
            BorderWidth = 2f,
            CornerRadius = 18f,
            GlowColor = new Color(0f, 0f, 0f, 0.55f),
            GlowSize = 14f,
            GlowOffset = new Vector2(0f, -10f),
        };

        public GlowStyle BtnNormal = new GlowStyle
        {
            Fill = new Color(1.0f, 0.84f, 0.0f, 1.0f),
            BorderColor = new Color(1.0f, 0.93f, 0.31f, 1.0f),
            BorderWidth = 4f,
            CornerRadius = 8f,
            GlowColor = new Color(0f, 0f, 0f, 0.5f),
            GlowSize = 6f,
            GlowOffset = new Vector2(2f, -3f),
        };

        public GlowStyle BtnHover = new GlowStyle
        {
            Fill = new Color(1.0f, 0.88f, 0.2f, 1.0f),
            BorderColor = new Color(1f, 1f, 0.5f, 1f),
            BorderWidth = 4f,
            CornerRadius = 8f,
            // Hover glow matches the gold bg, not black — hover = brighten the glow (mapping 04 §3 note).
            GlowColor = new Color(1.0f, 0.84f, 0f, 0.6f),
            GlowSize = 10f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle BtnPressed = new GlowStyle
        {
            Fill = new Color(0.8f, 0.67f, 0.0f, 1.0f),
            BorderColor = new Color(0.6f, 0.5f, 0f, 1f),
            BorderWidth = 4f,
            CornerRadius = 8f,
            GlowColor = new Color(0f, 0f, 0f, 0.5f),
            GlowSize = 2f,
            GlowOffset = new Vector2(1f, -1f),
        };

        public GlowStyle BtnDisabled = new GlowStyle
        {
            Fill = new Color(0.3f, 0.3f, 0.3f, 1.0f),
            BorderColor = new Color(0.4f, 0.4f, 0.4f, 1f),
            BorderWidth = 2f,
            CornerRadius = 8f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle BtnSecondary = new GlowStyle
        {
            Fill = new Color(0.0f, 0.8f, 0.8f, 1.0f),
            BorderColor = new Color(0f, 1f, 1f, 1f),
            BorderWidth = 3f,
            CornerRadius = 6f,
            GlowColor = new Color(0f, 0.6f, 0.6f, 0.6f),
            GlowSize = 10f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle Modal = new GlowStyle
        {
            Fill = new Color(0.06f, 0.08f, 0.09f, 1f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.35f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0.83f, 0.83f, 0.55f),
            GlowSize = 10f,
            GlowOffset = Vector2.zero,
        };

        public GlowStyle SettingsToggleOn = new GlowStyle
        {
            Fill = new Color(0.06f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.35f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0.83f, 0.83f, 0.55f),
            GlowSize = 10f,
            GlowOffset = Vector2.zero,
        };

        // Live source: SkinsShopController.cs CreateSkinCardStyleBox — the shared base (Fill/
        // BorderWidth/CornerRadius) plus the `isEquipped` branch. Confirms the review's stated
        // 4-state breakdown byte-for-byte (equipped cyan / unlocked-not-equipped white@0.08 /
        // canAfford gold / locked white@0.06) — see StyleFactory.GetSkinVisualState for the 4-way
        public GlowStyle SkinEquipped = new GlowStyle
        {
            Fill = new Color(0.07f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.55f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0.83f, 0.83f, 0.55f),
            GlowSize = 12f,
            GlowOffset = Vector2.zero,
        };

        // Live source: SkinsShopController.cs CreateSkinCardStyleBox, `else if (skin.Unlocked)` branch
        public GlowStyle SkinUnlocked = new GlowStyle
        {
            Fill = new Color(0.07f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(1f, 1f, 1f, 0.08f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0f, 0f, 0.55f),
            GlowSize = 12f,
            GlowOffset = new Vector2(0f, -10f),
        };

        // Live source: SkinsShopController.cs CreateSkinCardStyleBox, `else if (canAfford)` branch —
        // locked but the player has enough coins to buy it right now.
        public GlowStyle SkinPurchasable = new GlowStyle
        {
            Fill = new Color(0.07f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(1f, 0.84f, 0f, 0.25f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0f, 0f, 0.55f),
            GlowSize = 12f,
            GlowOffset = new Vector2(0f, -10f),
        };

        // Live source: SkinsShopController.cs CreateSkinCardStyleBox, final `else` branch — locked and
        // not affordable.
        public GlowStyle SkinLocked = new GlowStyle
        {
            Fill = new Color(0.07f, 0.08f, 0.09f, 0.92f),
            BorderColor = new Color(1f, 1f, 1f, 0.06f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0f, 0f, 0.55f),
            GlowSize = 10f,
            GlowOffset = new Vector2(0f, -8f),
        };

        // Live source: SettingsController.cs CreateToggleStyleBox(enabled: false) — the settings
        // toggle chip's "off" look. The `enabled` branch of that same method is the chip's "on" look,
        // now its own field <see cref="SettingsToggleOn"/> (it used to alias <see cref="Modal"/>
        // directly; decoupled when Modal became opaque — see SettingsToggleOn's doc).
        public GlowStyle SettingsToggleOff = new GlowStyle
        {
            Fill = new Color(0.05f, 0.05f, 0.06f, 0.9f),
            BorderColor = new Color(1f, 1f, 1f, 0.08f),
            BorderWidth = 2f,
            CornerRadius = 12f,
            GlowColor = new Color(0f, 0f, 0f, 0.55f),
            GlowSize = 10f,
            GlowOffset = new Vector2(0f, -8f),
        };

        public GlowStyle SkinButtonEquipped = new GlowStyle
        {
            Fill = new Color(0.02f, 0.12f, 0.12f, 0.95f),
            BorderColor = new Color(0f, 0.83f, 0.83f, 0.9f),
            BorderWidth = 3f,
            CornerRadius = 8f,
            GlowColor = new Color(0f, 0.83f, 0.83f, 0.6f),
            GlowSize = 10f,
            GlowOffset = Vector2.zero,
        };

        // Live source: SkinsShopController.cs ApplyUnaffordableButtonStyle — the action button's own
        // background when disabled+unaffordable ("BUY {price}", locked and can't afford it).
        public GlowStyle SkinButtonUnaffordable = new GlowStyle
        {
            Fill = new Color(0.16f, 0.16f, 0.16f, 1f),
            BorderColor = new Color(0.25f, 0.25f, 0.25f, 1f),
            BorderWidth = 2f,
            CornerRadius = 8f,
            GlowColor = Color.clear,
            GlowSize = 0f,
            GlowOffset = Vector2.zero,
        };

        /// <summary>All 21 named glow presets keyed by their stable style name — used
        /// by StyleFactory's string-keyed lookup and by the sign-off capture tool.</summary>
        public IReadOnlyDictionary<string, GlowStyle> AllGlowStyles()
        {
            return new Dictionary<string, GlowStyle>
            {
                ["arena_card"] = ArenaCard,
                ["arena_card_locked"] = ArenaCardLocked,
                ["mode_toggle_bg"] = ModeToggleBg,
                ["mode_active"] = ModeActive,
                ["mode_inactive"] = ModeInactive,
                ["bottom_nav"] = BottomNav,
                ["panel"] = Panel,
                ["btn_normal"] = BtnNormal,
                ["btn_hover"] = BtnHover,
                ["btn_pressed"] = BtnPressed,
                ["btn_disabled"] = BtnDisabled,
                ["btn_secondary"] = BtnSecondary,
                ["modal"] = Modal,
                ["settings_toggle_on"] = SettingsToggleOn,
                ["skin_equipped"] = SkinEquipped,
                ["skin_unlocked"] = SkinUnlocked,
                ["skin_purchasable"] = SkinPurchasable,
                ["skin_locked"] = SkinLocked,
                ["settings_toggle_off"] = SettingsToggleOff,
                ["skin_button_equipped"] = SkinButtonEquipped,
                ["skin_button_unaffordable"] = SkinButtonUnaffordable,
            };
        }
    }
}
