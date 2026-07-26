using System;
using System.Collections.Generic;
using CapySwarm.Types;
using UnityEngine;

namespace CapySwarm.Rendering
{
    /// <summary>
    /// One ability's presentation at one evolution stage: fill colour, edge colour and boundary-ring
    /// count. Ring count is the deliberate non-colour channel — a hazard boundary's presence and ring
    /// COUNT read as "danger" and "stage" even in greyscale, so meaning never depends on hue alone.
    /// Ring THICKNESS is not authored here: it is baked into the ring sprite's own band, so a width
    /// carried on this struct could never actually be honoured.
    /// </summary>
    public readonly struct AbilityStageVisual
    {
        public AbilityStageVisual(Color fillColor, Color edgeColor, int ringCount)
        {
            FillColor = fillColor;
            EdgeColor = edgeColor;
            RingCount = ringCount;
        }

        public Color FillColor { get; }
        public Color EdgeColor { get; }
        public int RingCount { get; }
    }

    /// <summary>
    /// Data-driven per-(ability, evolution-stage) presentation lookup, so tuning a look never touches
    /// the ability's own simulation code. Stage follows the existing evolution mapping
    /// (<see cref="CapySwarm.Game.AbilityChoiceSystem.GetStageForTier"/>: tiers 1-2 = 0, 3-4 = 1,
    /// 5 = 2). Populated only for the abilities this presentation pass covers; every other ability
    /// (and any out-of-range stage) gets a safe neutral default rather than a lookup failure.
    /// </summary>
    public static class AbilityStagePresentation
    {
        private static readonly AbilityStageVisual DefaultVisual =
            new AbilityStageVisual(new Color(0.82f, 0.82f, 0.82f, 0.3f), new Color(0.92f, 0.92f, 0.92f, 0.6f), 1);

        private static readonly Dictionary<(AbilityId Id, int Stage), AbilityStageVisual> Entries =
            new Dictionary<(AbilityId, int), AbilityStageVisual>
            {
                // Snack Toss -- warm snack tones for the crumb zone that expired projectiles leave
                // behind. That zone only exists at stage 2 (Buffet Barrage), so stage 2 is the only
                // row with a live consumer today; the flying projectile itself is tinted against its
                // own food-icon sprite rather than from this table. Stages 0-1 are kept so every
                // covered ability presents the same three-stage tuning surface. Stage 2 reuses the
                // established crumb-zone colours -- only its ring gains the notched hazard
                // treatment.
                [(AbilityId.SnackToss, 0)] = new AbilityStageVisual(new Color(0.98f, 0.86f, 0.42f, 0.18f), new Color(1f, 0.9f, 0.55f, 0.5f), 1),
                [(AbilityId.SnackToss, 1)] = new AbilityStageVisual(new Color(1f, 0.82f, 0.32f, 0.2f), new Color(1f, 0.88f, 0.42f, 0.55f), 1),
                [(AbilityId.SnackToss, 2)] = new AbilityStageVisual(new Color(0.98f, 0.86f, 0.42f, 0.22f), new Color(1f, 0.94f, 0.6f, 0.55f), 1),

                // Mud Puddle -- mid-brown base; stage 1+ is darker/denser AND gains a second inner
                // ring, so "stickier" reads through ring count, not hue alone (existing
                // MudPuddle fill/edge colours -- only the ring geometry changes).
                [(AbilityId.MudPuddle, 0)] = new AbilityStageVisual(new Color(0.26f, 0.18f, 0.08f, 0.32f), new Color(0.64f, 0.44f, 0.18f, 0.62f), 1),
                [(AbilityId.MudPuddle, 1)] = new AbilityStageVisual(new Color(0.16f, 0.11f, 0.04f, 0.42f), new Color(0.5f, 0.32f, 0.1f, 0.7f), 2),
                [(AbilityId.MudPuddle, 2)] = new AbilityStageVisual(new Color(0.16f, 0.11f, 0.04f, 0.42f), new Color(0.5f, 0.32f, 0.1f, 0.7f), 2),

                // Thunder Lash -- cool white-blue core at stage 0; the existing brighter crackle tint
                // carries stage 1-2 (existing bolt colours). The bolt reads through geometry,
                // not rings, so RingCount is unused for this ability.
                [(AbilityId.ThunderLash, 0)] = new AbilityStageVisual(new Color(0.92f, 0.97f, 1f, 0.88f), new Color(0.92f, 0.97f, 1f, 0.88f), 0),
                [(AbilityId.ThunderLash, 1)] = new AbilityStageVisual(new Color(0.98f, 1f, 0.55f, 0.92f), new Color(0.98f, 1f, 0.55f, 0.92f), 0),
                [(AbilityId.ThunderLash, 2)] = new AbilityStageVisual(new Color(0.98f, 1f, 0.55f, 0.92f), new Color(0.98f, 1f, 0.55f, 0.92f), 0),

                // Picnic Patch -- green/gold picnic zone. Unlike the pulses below, this zone persists
                // on screen for its whole lifetime, so a second concentric ring reads cleanly as "this
                // patch evolved" without desyncing from any animation -- RingCount is therefore LIVE
                // here (1 -> 2 rings at Evolution 1), the only defensive ability where that channel
                // drives the render. Evolution 2 keeps 2 rings and separates itself with a brighter
                // warm edge plus the catalog's larger radius.
                [(AbilityId.PicnicPatch, 0)] = new AbilityStageVisual(new Color(0.36f, 0.72f, 0.34f, 0.20f), new Color(0.90f, 0.94f, 0.56f, 0.62f), 1),
                [(AbilityId.PicnicPatch, 1)] = new AbilityStageVisual(new Color(0.30f, 0.76f, 0.32f, 0.24f), new Color(0.84f, 0.96f, 0.50f, 0.68f), 2),
                [(AbilityId.PicnicPatch, 2)] = new AbilityStageVisual(new Color(0.46f, 0.80f, 0.30f, 0.26f), new Color(0.99f, 0.90f, 0.44f, 0.74f), 2),

                // Bubble Guard -- cool cyan deepening to blue, then a bright fortress pop. EdgeColor
                // doubles as the orbiting shield-bubble tint (see HerdView.SetShieldActive), so charge
                // count stays the primary, non-colour read for "how many hits are left" while colour
                // carries the finer stage identity. RingCount is authored for tuning consistency
                // with the other abilities but stays inert on the break-pop pulse -- same reasoning as
                // Thunder Lash above: the pulse's AbilityPulseAnimator scales only the Outline child,
                // so a static concentric ring would desync from the expand.
                [(AbilityId.BubbleGuard, 0)] = new AbilityStageVisual(new Color(0.55f, 0.95f, 1.0f, 0.12f), new Color(0.72f, 0.98f, 1.0f, 0.78f), 1),
                [(AbilityId.BubbleGuard, 1)] = new AbilityStageVisual(new Color(0.42f, 0.82f, 1.0f, 0.14f), new Color(0.56f, 0.90f, 1.0f, 0.82f), 1),
                [(AbilityId.BubbleGuard, 2)] = new AbilityStageVisual(new Color(0.62f, 0.98f, 1.0f, 0.16f), new Color(0.88f, 1.0f, 1.0f, 0.90f), 1),

                // Herd Roar -- cool blue-white base warming through amber to a hot amber-red at
                // Evolution 2. The pulse is a single expanding ring, so -- exactly like Thunder Lash
                // above -- RingCount is authored here for tuning consistency but left inert: the
                // critical meaning (the ring reached radius R) is carried by shape and radius, not
                // colour or ring count, and Evolution 1/2 each add their own non-colour tell (staggering
                // bots, then the player speed surge) beyond the palette shift.
                [(AbilityId.HerdRoar, 0)] = new AbilityStageVisual(new Color(0.90f, 0.95f, 1.0f, 0.05f), new Color(0.90f, 0.95f, 1.0f, 0.42f), 1),
                [(AbilityId.HerdRoar, 1)] = new AbilityStageVisual(new Color(1.0f, 0.96f, 0.82f, 0.06f), new Color(1.0f, 0.86f, 0.50f, 0.50f), 1),
                [(AbilityId.HerdRoar, 2)] = new AbilityStageVisual(new Color(1.0f, 0.82f, 0.60f, 0.08f), new Color(1.0f, 0.60f, 0.32f, 0.56f), 1),
            };

        public static AbilityStageVisual Get(AbilityId id, int stage)
        {
            int clampedStage = Math.Clamp(stage, 0, 2);
            return Entries.TryGetValue((id, clampedStage), out var visual) ? visual : DefaultVisual;
        }
    }
}
