using UnityEngine;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    public static class StyleFactory
    {
        private static ThemePalette Palette => ThemePalette.Load();

        // ==================== Static presets (thin pass-through, kept here so call sites never ====
        // ==================== need to know whether a style is static or reads ThemePalette directly) ====
        public static GlowStyle ArenaCard() => Palette.ArenaCard;
        public static GlowStyle ArenaCardLocked() => Palette.ArenaCardLocked;
        public static GlowStyle ModeToggleBg() => Palette.ModeToggleBg;
        public static GlowStyle ModeActive() => Palette.ModeActive;
        public static GlowStyle ModeInactive() => Palette.ModeInactive;
        public static GlowStyle BottomNav() => Palette.BottomNav;
        public static GlowStyle Panel() => Palette.Panel;
        public static GlowStyle BtnNormal() => Palette.BtnNormal;
        public static GlowStyle BtnHover() => Palette.BtnHover;
        public static GlowStyle BtnPressed() => Palette.BtnPressed;
        public static GlowStyle BtnDisabled() => Palette.BtnDisabled;
        public static GlowStyle BtnSecondary() => Palette.BtnSecondary;
        public static GlowStyle Modal() => Palette.Modal;

        /// <summary>Settings toggle chip, "on" state — returns the dedicated
        /// <see cref="ThemePalette.SettingsToggleOn"/> preset. This used to alias <see cref="Modal"/>
        /// directly (one preset binding both the modal card and the toggle chip); it was decoupled
        /// when Modal became opaque so the toggle chip could stay on its translucent 0.92 chip recipe
        /// (8% transmission is invisible on a small chip over the now-opaque card). See
        /// ThemePalette.SettingsToggleOn's and ThemePalette.Modal's docs for the bleed-through root
        /// cause this decoupling fixed.</summary>
        public static GlowStyle SettingsToggleOn() => Palette.SettingsToggleOn;

        /// <summary>Settings toggle chip, "off" state — SettingsController.cs
        /// CreateToggleStyleBox(enabled: false).</summary>
        public static GlowStyle SettingsToggleOff() => Palette.SettingsToggleOff;

        /// <summary>Button style for a given interaction state (normal/hover/pressed/disabled) —
        /// the gold arcade CTA family, mapping 04 §3.</summary>
        public static GlowStyle ButtonStyle(ButtonVisualState state)
        {
            switch (state)
            {
                case ButtonVisualState.Hover: return Palette.BtnHover;
                case ButtonVisualState.Pressed: return Palette.BtnPressed;
                case ButtonVisualState.Disabled: return Palette.BtnDisabled;
                default: return Palette.BtnNormal;
            }
        }

        public static GlowStyle ArenaCardForArena(ArenaId arenaId, bool locked)
        {
            if (locked)
                return Palette.ArenaCardLocked;

            var accent = Palette.GetArenaAccent(arenaId);
            var border = accent.Primary;
            border.a = 0.60f; // ArenaCard.cs ApplyArenaCardStyle: BorderColor accent @ 0.60.
            var glow = accent.Primary;
            glow.a = 0.22f; // ArenaCard.cs ApplyArenaCardStyle: ShadowColor accent @ 0.22.
            return Palette.ArenaCard.WithAccent(border, glow);
        }

        public enum SkinVisualState
        {
            Equipped,
            /// <summary>Owned (already purchased/unlocked) but not the currently equipped skin.</summary>
            Unlocked,
            /// <summary>Not owned yet, but the player can afford it right now.</summary>
            Purchasable,
            /// <summary>Not owned and not currently affordable.</summary>
            Locked,
        }

        public static SkinVisualState GetSkinVisualState(bool isEquipped, bool isUnlocked, bool canAfford)
        {
            if (isEquipped)
                return SkinVisualState.Equipped;
            if (isUnlocked)
                return SkinVisualState.Unlocked;
            if (canAfford)
                return SkinVisualState.Purchasable;
            return SkinVisualState.Locked;
        }

        public static GlowStyle SkinStyle(SkinVisualState state)
        {
            switch (state)
            {
                case SkinVisualState.Equipped: return Palette.SkinEquipped;
                case SkinVisualState.Unlocked: return Palette.SkinUnlocked;
                case SkinVisualState.Purchasable: return Palette.SkinPurchasable;
                default: return Palette.SkinLocked;
            }
        }

        public static GlowStyle SkinButtonStyle(SkinVisualState state)
        {
            switch (state)
            {
                case SkinVisualState.Equipped: return Palette.SkinButtonEquipped;
                case SkinVisualState.Locked: return Palette.SkinButtonUnaffordable;
                default: return Palette.BtnNormal; // Unlocked (EQUIP) and Purchasable (BUY) both active, gold CTA.
            }
        }
    }

    /// <summary>Button interaction states for <see cref="StyleFactory.ButtonStyle"/> — mirrors the
    /// btn_normal/btn_hover/btn_pressed/btn_disabled family (mapping 04 §3); intentionally excludes
    /// btn_secondary (cyan) since that's a distinct button KIND, not an interaction state of the gold
    /// CTA, and is exposed directly as <see cref="StyleFactory.BtnSecondary"/>.</summary>
    public enum ButtonVisualState
    {
        Normal,
        Hover,
        Pressed,
        Disabled,
    }
}
