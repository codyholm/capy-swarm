using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CapySwarm.Types;
using CapySwarm.Rendering;
using CapySwarm.UI;

namespace CapySwarm.Game
{
    /// <summary>
    /// The MonoBehaviour body of a herd (player or bot): it owns the one physics-simulated
    /// <see cref="Rigidbody2D"/> hero mover plus
    /// the pooled follower segment GameObjects and the direction-driven sprite animation. It drives
    /// the pure <see cref="HerdState"/> (which owns path history + formation + separation in gameplay
    /// PIXELS) each FixedUpdate and renders its outputs in view UNITS.
    ///
    /// COORDINATE SEAM: everything Unity transforms/physics touch is VIEW UNITS at
    /// 96 PPU (+Y up, centered); HerdState + this class's public px API are GAMEPLAY PIXELS
    /// (corner-origin, +Y down).
    /// This class is the ONLY place they convert, using the SAME affine map as
    /// <see cref="ArenaLoader"/> (bounds-relative scale + Y flip); px in / px out.
    ///
    /// The Dynamic body provides the wall-slide behavior through Unity's contact solver.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HerdView : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private bool _isPlayer = true;
        [SerializeField] private int _initialFollowerCount = 0;

        [Header("Animation data")]
        [Tooltip("Skin-specific frames for the hero segment (player=capybara, enemy=that enemy).")]
        [SerializeField] private CharacterAnimationSet _heroAnimationSet;
        [Tooltip("Frames for follower segments (player=default capybara, enemy=that enemy).")]
        [SerializeField] private CharacterAnimationSet _followerAnimationSet;
        [Tooltip("Baked soft-ellipse under-body shadow.")]
        [SerializeField] private Sprite _segmentShadowSprite;
        [Tooltip("Optional EnemyType -> CharacterAnimationSet dispatch. Wired on the Bot prefab " +
                 "only (null for the player HerdView, which never calls SetEnemyType). When present, " +
                 "SetEnemyType swaps hero+follower to the catalog's set for that species BEFORE " +
                 "re-measuring footprints, so each species renders (and spaces its formation) with its " +
                 "OWN art instead of whatever set the prefab happened to be Configure()'d with.")]
        [SerializeField] private EnemyAnimationCatalog _enemyAnimationCatalog;

        [Header("Rendering")]
        [SerializeField] private string _sortingLayer = "Default";
        [Tooltip("Shadow width as a multiple of the set's measured footprint (>1 lets the shadow " +
                 "peek past the silhouette, reading as a floor-contact patch rather than clipping to it).")]
        [SerializeField] private float _shadowOverhang = 1.4f;
        [Tooltip("Shadow height as a fraction of its derived width, keeping it a flattened " +
                 "ground-contact ellipse rather than a circle.")]
        [SerializeField] private float _shadowFlatness = 0.18f;
        [Tooltip("Raises the shadow so its top edge sits this many px ABOVE the feet line — the " +
                 "ellipse overlaps the lower legs and bodies draw over it, so feet read as planted in " +
                 "the contact patch instead of perched on its rim (compensates the ellipse's soft " +
                 "falloff making its true top edge invisible).")]
        [SerializeField] private float _shadowTuckPx = 4f;
        [SerializeField] private float _segmentShadowAlpha = 0.32f;

        // ---- physics / view ----
        private Rigidbody2D _heroRb;
        private CircleCollider2D _heroCollider;
        private HerdSegmentFactory.Segment _heroSegment;
        private readonly List<HerdSegmentFactory.Segment> _followerSegments = new List<HerdSegmentFactory.Segment>();

        private float _heroBodyRecenterUnits;
        private float _followerBodyRecenterUnits;

        // ---- shadow composition (view units, segment-root-local) ----
        // Derived from the same per-set measurements as the body recenter above (see
        // DeriveShadowComposition) instead of an authored scale/offset, so every species' shadow
        // reads as a grounded floor-contact patch with zero per-species tuning.
        private Vector2 _heroShadowSizeUnits;
        private float _heroShadowCenterYUnits;
        private Vector2 _followerShadowSizeUnits;
        private float _followerShadowCenterYUnits;

        // ---- pure brain ----
        private HerdState _state;

        [NonSerialized]
        private readonly EnemyActivationProtection _spawnProtection = new EnemyActivationProtection();

        // ---- view-space movement input (Unity +Y up; preserves native analog magnitude for Rigidbody velocity) ----
        private Vector2 _viewDirection = Vector2.zero;

        // ---- bounds clamp (view units) ----
        private Rect _boundsUnits = ArenaDefinition.DefaultWorldBoundsUnits;
        private float _boundsMarginUnits = 20f / ViewScale.PixelsPerUnit;

        // ---- animation state ----
        private AnimDirection _lastDir = AnimDirection.Down;
        private AnimDirection _lastHorizontal = AnimDirection.Right;
        private AnimDirection _appliedDir = AnimDirection.Down;
        private bool _appliedIsIdle = true;
        private bool _appliedFlipX;
        private float _lastDirectionChangeTime;
        private const float DirectionChangeMinInterval = 0.2f; // 200ms anti-flicker throttle

        private Coroutine _flashRoutine;
        private Coroutine _flickerRoutine;
        private Coroutine _fadeRoutine;
        private Coroutine _pulseRoutine;

        private const int HeroBodySortingOrder = 2; // Lift the hero above followers.
        private const int FollowerSortingOrder = 0;
        private const int ShadowSortingOrder = -1;

        // reusable scratch to keep GetSegmentPositions allocation-free
        private static readonly AnimDirection[] FallbackDirs =
            { AnimDirection.Down, AnimDirection.Up, AnimDirection.Left, AnimDirection.Right };

        // ==================== EVENTS ====================

        /// <summary>Raised when the hero body bumps an <c>Obstacle</c>-layer collider.</summary>
        public event Action<Collider2D> ObstacleBumped;

        // ==================== PUBLIC READ-ONLY STATE (px out) ====================

        /// <summary>Leader (hero) position in GAMEPLAY PIXELS.</summary>
        public Vector2 LeaderPosition => _state?.LeaderPosition ?? Vector2.zero;

        /// <summary>Movement direction in gameplay-pixel space (+Y down), mirroring HerdController.</summary>
        public Vector2 TargetDirection => _state?.TargetDirection ?? Vector2.zero;

        public int TotalSize => _state?.TotalSize ?? 1;
        public int FollowerCount => _state?.FollowerCount ?? 0;

        public float EffectiveCollisionRadius => _state?.EffectiveCollisionRadius ?? 0f;
        public float GetEffectiveLeaderRadius() => _state?.GetEffectiveLeaderRadius() ?? 0f;
        public float GetEffectiveFoodRadius() => _state?.GetEffectiveFoodRadius() ?? 0f;
        public float GetEffectiveCoinRadius() => _state?.GetEffectiveCoinRadius() ?? 0f;

        /// <summary>Current commanded move speed (gameplay px/s), reflecting the last
        /// <see cref="SetMoveSpeedPx"/>/<see cref="SetSpeedMultiplier"/> calls. Read-only pass-through
        /// exposed for ability wiring and tests.</summary>
        public float EffectiveMoveSpeedPx => _state?.EffectiveMoveSpeedPx ?? 0f;

        public float LeaderRenderedFootprintPx => _state?.LeaderRenderedFootprintPx ?? 0f;
        public float FollowerRenderedFootprintPx => _state?.FollowerRenderedFootprintPx ?? 0f;

        /// <summary>The pure brain, for orchestrators/tests that read formation targets directly.</summary>
        public HerdState State => _state;

        /// <summary>Test observability for pulse requests, including EditMode no-ops.</summary>
        internal int PulseLeaderRequests { get; private set; }

        /// <summary>Test observability for the shadow-overhang ratio knob (see DeriveShadowComposition).</summary>
        internal float ShadowOverhang => _shadowOverhang;

        /// <summary>Test observability for the shadow-tuck offset knob (px; see DeriveShadowComposition).</summary>
        internal float ShadowTuckPx => _shadowTuckPx;

        /// <summary>Enemy type of this herd (null for the player) — mirrors HerdController.EnemyType.</summary>
        public EnemyType? EnemyType => _state?.EnemyType;

        public bool IsSpawnProtected => _spawnProtection.IsProtected;

        /// <summary>The moving hero body transform (VIEW units) — the FollowCamera target. The HerdView
        /// root itself does not move; the Rigidbody2D lives on the "HeroBody" child.</summary>
        public Transform HeroTransform => _heroRb != null ? _heroRb.transform : transform;

        // ---- bot visibility (mirrors HerdController.Visible; bots hide-and-reuse on respawn) ----
        private bool _visible = true;

        /// <summary>
        /// Renderer visibility, via the shared <see cref="SpriteVisibility"/> seam. Defeated bots are
        /// hidden (Visible=false) and reused on respawn rather than destroyed — the AI/collision loops
        /// skip non-visible bots. Toggles the SpriteRenderers only; the herd keeps ticking while hidden
        /// and is repositioned by <c>BotManager.RespawnBot</c> when it comes back.
        /// </summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                SpriteVisibility.SetVisible(this, value);
            }
        }

        public void BeginSpawnProtection()
        {
            _spawnProtection.Activate();
        }

        public void TickSpawnProtection(float dt)
        {
            _spawnProtection.Tick(dt);
        }

        // ==================== LIFECYCLE ====================

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_state != null)
                return;

            _state = new HerdState(_isPlayer, HerdState.NextHerdId(), _initialFollowerCount);
            MeasureAndApplyFootprints();

            BuildHeroBody();
            BuildInitialFollowers();
            SyncColliderRadius();

            // Seed the trail at the current view position so followers don't beeline from origin.
            Vector2 startPx = UnitsToPx(_heroRb.transform.position);
            _state.SetLeaderPosition(startPx);
            RepositionSegments();
        }

        private void BuildHeroBody()
        {
            var bodyGo = new GameObject("HeroBody");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.position = transform.position;

            int herdLayer = LayerMask.NameToLayer("Herd");
            if (herdLayer >= 0)
                bodyGo.layer = herdLayer;

            _heroRb = bodyGo.AddComponent<Rigidbody2D>();
            _heroRb.bodyType = RigidbodyType2D.Dynamic;
            _heroRb.gravityScale = 0f;
            _heroRb.constraints = RigidbodyConstraints2D.FreezeRotation;
            _heroRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _heroRb.interpolation = RigidbodyInterpolation2D.Interpolate;

            _heroCollider = bodyGo.AddComponent<CircleCollider2D>();

            var relay = bodyGo.AddComponent<HeroObstacleRelay>();
            relay.Collided += OnHeroCollided;

            // Hero segment visuals live under the physics body so they move with it.
            _heroSegment = HerdSegmentFactory.Create(
                "HeroSprite", bodyGo.transform, _segmentShadowSprite, _sortingLayer,
                HeroBodySortingOrder, ShadowSortingOrder, _segmentShadowAlpha);
            // Apply the visual scale to the segment root at creation.
            if (_heroSegment.Root != null)
                _heroSegment.Root.transform.localScale = Vector3.one * _state.LeaderVisualScale;
            ApplyComposition();
        }

        private void BuildInitialFollowers()
        {
            SyncFollowerSegments();
        }

        private void OnDestroy()
        {
            if (_heroRb != null)
            {
                var relay = _heroRb.GetComponent<HeroObstacleRelay>();
                if (relay != null)
                    relay.Collided -= OnHeroCollided;
            }
        }

        // ==================== FIXED UPDATE (movement + tick, in pinned order) ====================

        private void FixedUpdate()
        {
            EnsureInitialized();

            // 1) The Rigidbody moved+slid during the previous physics step. Read that settled
            //    position, clamp it to bounds, and treat it as the new leader truth.
            Vector2 posUnits = _heroRb.position;
            posUnits = ClampToBounds(posUnits);
            if (_heroRb.position != posUnits)
                _heroRb.position = posUnits;

            // 2) Feed the leader position (px) to the pure brain: path history + follower targets.
            _state.Tick(UnitsToPx(posUnits));

            // 3) Render follower targets in view units.
            RepositionSegments();

            // 4) Reapply the current command for the UPCOMING physics step. Slide-along vs.
            //    obstacle colliders is resolved by the contact solver next step.
            RefreshVelocity();
        }

        private void Update()
        {
            if (_state == null)
                return;
            UpdateAnimation();
        }

        // ==================== PUBLIC API (mirrors HerdController; px in / px out) ====================

        /// <summary>Set a digital movement direction from VIEW space (+Y up, e.g. keyboard).</summary>
        public void SetDirection(Vector2 viewDirection)
        {
            EnsureInitialized();
            _viewDirection = viewDirection.sqrMagnitude > 0.01f ? viewDirection.normalized : Vector2.zero;
            _state.SetDirection(ViewDirToGameplay(_viewDirection));
            RefreshVelocity();
        }

        /// <summary>
        /// Set native-processed analog player input from VIEW space (+Y up). The bounded input is
        /// preserved unchanged for Rigidbody velocity; only a Y-flipped copy is published to the
        /// gameplay-space heading state.
        /// </summary>
        public void SetAnalogDirection(Vector2 viewDirection)
        {
            EnsureInitialized();
            _viewDirection = viewDirection;
            _state.SetDirection(ViewDirToGameplay(viewDirection));
            RefreshVelocity();
        }

        /// <summary>
        /// Set movement direction from GAMEPLAY space (+Y down) — the space <see cref="BotAIHelper"/>
        /// returns. Used to drive bots (whose AI works in gameplay pixels): sets the pure brain's
        /// forward direction directly and mirrors it back into the +Y-up view direction that drives
        /// the Rigidbody velocity.
        /// </summary>
        public void SetDirectionGameplay(Vector2 gameplayDirection)
        {
            EnsureInitialized();
            Vector2 g = gameplayDirection.sqrMagnitude > 0.01f ? gameplayDirection.normalized : Vector2.zero;
            _state.SetDirection(g);
            // gameplay (+Y down) → view (+Y up): negate Y only (magnitude preserved).
            _viewDirection = new Vector2(g.x, -g.y);
            RefreshVelocity();
        }

        /// <summary>Set the absolute base move speed (px/s) for this herd — BotManager sets the
        /// computed bot speed; the player keeps HerdState's PlayerSpeed default.</summary>
        public void SetMoveSpeedPx(float pxPerSecond)
        {
            EnsureInitialized();
            _state.SetBaseMoveSpeedPx(pxPerSecond);
        }

        /// <summary>Teleport the leader to a GAMEPLAY-PIXEL position and re-seed the trail (respawn).</summary>
        public void SetLeaderPosition(Vector2 positionPx)
        {
            EnsureInitialized();
            _state.SetLeaderPosition(positionPx);
            Vector2 units = PxToUnits(positionPx);
            _heroRb.position = units;
            _heroRb.linearVelocity = Vector2.zero;
            RepositionSegments();
        }

        /// <summary>Shift the whole herd to a GAMEPLAY-PIXEL position without snapping followers (knockback).</summary>
        public void NudgeLeaderTo(Vector2 positionPx)
        {
            EnsureInitialized();
            _state.NudgeLeaderTo(positionPx);
            _heroRb.position = PxToUnits(positionPx);
            RepositionSegments();
        }

        public void Grow(int amount = 1)
        {
            EnsureInitialized();
            _state.Grow(amount);
            SyncFollowerSegments();
            RepositionSegments();
        }

        public void Shrink(int amount)
        {
            EnsureInitialized();
            _state.Shrink(amount);
            SyncFollowerSegments();
        }

        /// <summary>Reset the herd to its authored starting size/state for a new round. Shrinks/grows followers
        /// back to the authored initial count and zeroes the movement direction so a restart
        /// begins stationary. Called by GameController.StartRound every round (no-op on the first).</summary>
        public void ResetToStartingSize()
        {
            EnsureInitialized();
            // Zero the movement direction so the herd begins the round stationary (a fresh
            // HerdView starts with _viewDirection = zero). The SetLeaderPosition call that
            // follows in StartRound re-seeds the trail + zeroes the Rigidbody velocity.
            SetDirection(Vector2.zero);
            int target = _initialFollowerCount;
            int current = FollowerCount;
            if (current > target)
                Shrink(current - target);
            else if (current < target)
                Grow(target - current);
        }

        /// <summary>Hero + follower positions in GAMEPLAY PIXELS, into a caller-owned buffer.</summary>
        public void GetSegmentPositions(List<Vector2> buffer)
        {
            EnsureInitialized();
            _state.GetSegmentPositions(buffer);
        }

        public bool LeaderCollidesWith(Vector2 positionPx, float radiusPx)
            => _state != null && _state.LeaderCollidesWith(positionPx, radiusPx);

        /// <summary>Diagnostics-only within-herd overlap
        /// metric (demo/autotest bot_metrics telemetry) — delegates to <see cref="HerdState.ComputeOverlapMetrics"/>.</summary>
        public HerdState.OverlapMetrics ComputeOverlapMetrics(float radiusMultiplier = 1.0f)
            => _state != null
                ? _state.ComputeOverlapMetrics(radiusMultiplier)
                : new HerdState.OverlapMetrics(1, 0, 1.0f, 0f);

        // ---- size / scale forwarders ----

        public void SetEnemyType(EnemyType type)
        {
            EnsureInitialized();

            // Swap a registered species-specific set before assigning formation profiles and measuring
            // footprints so multi-species bots render and space from their own animation set.
            if (_enemyAnimationCatalog != null)
            {
                var set = _enemyAnimationCatalog.GetAnimationSet(type);
                if (set != null)
                {
                    _heroAnimationSet = set;
                    _followerAnimationSet = set;
                }
            }

            _state.SetEnemyType(type);
            MeasureAndApplyFootprints();
            SyncColliderRadius();
            ApplyVisualScales();
        }

        public void SetCategoryScale(float leaderScale, float followerScale)
        {
            EnsureInitialized();
            _state.SetCategoryScale(leaderScale, followerScale);
            SyncColliderRadius();
            ApplyVisualScales();
        }

        public void SetSizeMultiplier(float multiplier)
        {
            EnsureInitialized();
            _state.SetSizeMultiplier(multiplier);
            SyncColliderRadius();
            ApplyVisualScales();
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            EnsureInitialized();
            _state.SetSpeedMultiplier(multiplier);
        }

        public void SetPickupRadiusMultipliers(float foodMultiplier, float coinMultiplier)
        {
            EnsureInitialized();
            _state.SetPickupRadiusMultipliers(foodMultiplier, coinMultiplier);
        }

        /// <summary>Arena bounds for hero clamping, in VIEW UNITS (centered, +Y up).</summary>
        public void SetBounds(Rect boundsUnits, float marginUnits)
        {
            _boundsUnits = boundsUnits;
            _boundsMarginUnits = marginUnits;
        }

        /// <summary>
        /// Programmatic configuration (no prefab needed): assign the
        /// animation sets + shadow, then (re)initialize. Safe to call before the first FixedUpdate.
        /// </summary>
        public void Configure(bool isPlayer, CharacterAnimationSet heroSet, CharacterAnimationSet followerSet, Sprite shadow)
        {
            _isPlayer = isPlayer;
            _heroAnimationSet = heroSet;
            _followerAnimationSet = followerSet;
            _segmentShadowSprite = shadow;
            // If already initialized, re-measure now; otherwise EnsureInitialized() will pick up the
            // stored fields when the body is first built (Configure is meant to run before Awake).
            if (_state != null)
            {
                MeasureAndApplyFootprints();
                ApplyVisualScales(); // footprint change can alter the player skin-normalization factor.
            }
        }

        /// <summary>
        /// Swaps the hero/follower animation sets in place without touching isPlayer/shadow —
        /// used by <see cref="GameController"/> to resolve the equipped player skin (via
        /// <see cref="ArtCatalog"/>) at round start, on top of whatever <see cref="Configure"/> wired
        /// at scene-build time. A null argument leaves that side's current set untouched (caller
        /// decides whether "no catalog entry" should fall back to the default rather than clearing a
        /// working set). "Untouched" means whatever this HerdView was left
        /// with on a PREVIOUS call, which is restart-fragile if a caller ever wants to guarantee a side
        /// resets to a known value every round (e.g. followers must always be the default capybara
        /// regardless of what skin the previous round equipped) — such callers must resolve and pass
        /// an explicit non-null value, never rely on null-as-reset. Re-measures footprints the same way
        /// <see cref="Configure"/> does, since a skin swap can change sprite dimensions.
        /// </summary>
        public void ApplyAnimationSets(CharacterAnimationSet heroSet, CharacterAnimationSet followerSet)
        {
            if (heroSet != null)
                _heroAnimationSet = heroSet;
            if (followerSet != null)
                _followerAnimationSet = followerSet;
            if (_state != null)
            {
                MeasureAndApplyFootprints();
                ApplyVisualScales();
            }
        }

        // ==================== FEEDBACK ====================

        /// <summary>
        /// Reveal a hidden (respawning) bot with a brief alpha fade-in.
        /// </summary>
        public void FadeIn(float durationSeconds)
        {
            EnsureInitialized();
            Visible = true;
            if (_flickerRoutine != null)
            {
                StopCoroutine(_flickerRoutine);
                _flickerRoutine = null;
            }
            if (_fadeRoutine != null)
                StopCoroutine(_fadeRoutine);

            SetHerdAlpha(0f);
            if (!Application.isPlaying || durationSeconds <= 0f)
            {
                SetHerdAlpha(1f);
                _fadeRoutine = null;
                return;
            }

            _fadeRoutine = StartCoroutine(FadeInRoutine(durationSeconds));
        }

        private IEnumerator FadeInRoutine(float durationSeconds)
        {
            float t = 0f;
            while (t < durationSeconds)
            {
                yield return null;
                t += Time.deltaTime;
                SetHerdAlpha(Mathf.Clamp01(t / durationSeconds));
            }
            SetHerdAlpha(1f);
            _fadeRoutine = null;
        }

        /// <summary>
        /// Brief scale pop on the hero sprite when the herd eats food or wins a battle steal. Pulses the sprite child only — not the physics body — so the
        /// collider is untouched. Cosmetic; safe to no-op if the hero sprite isn't built yet.
        /// <paramref name="peakScaleMultiplier"/> defaults to a 1.25x pop (food/coin pickup,
        /// per-exchange battle win); a full herd kill passes a bigger value so it reads as a distinctly bigger moment than a routine exchange.
        /// </summary>
        public void PulseLeader(float peakScaleMultiplier = 1.25f)
        {
            PulseLeaderRequests++;
            EnsureInitialized();
            if (!Application.isPlaying || _heroSegment.Body == null) return;
            if (_pulseRoutine != null) StopCoroutine(_pulseRoutine);
            _pulseRoutine = StartCoroutine(PulseLeaderRoutine(peakScaleMultiplier));
        }

        private IEnumerator PulseLeaderRoutine(float peakScaleMultiplier)
        {
            Transform sprite = _heroSegment.Body.transform;
            Vector3 baseScale = Vector3.one;
            Vector3 peak = baseScale * peakScaleMultiplier;
            yield return LerpScale(sprite, baseScale, peak, 0.06f);
            yield return LerpScale(sprite, peak, baseScale, 0.10f);
            sprite.localScale = baseScale;
        }

        private static IEnumerator LerpScale(Transform t, Vector3 from, Vector3 to, float duration)
        {
            if (t == null) yield break;
            float e = 0f;
            while (e < duration)
            {
                e += Time.deltaTime;
                t.localScale = Vector3.Lerp(from, to, Mathf.Clamp01(e / duration));
                yield return null;
            }
            t.localScale = to;
        }

        /// <summary>Last value <see cref="SetShieldActive"/> was called with — kept for tests/
        /// observability independent of the actual bubble artwork below.</summary>
        public bool ShieldVisualActive { get; private set; }

        // BubbleGuard's "bubbles around the hero, count = charges" display uses small ring sprites
        // orbiting the hero and reusing CapySwarm.Rendering.AbilityVisualFactory
        // (the same procedural ring AbilitySystem's HerdRoar/BubbleGuard-break visuals use, so this is
        // one shared asset, not new bespoke art). Capped at BubbleGuard's own catalog max (3 charges,
        // AbilityCatalog.cs tier 4/5) — a plain pickup shield (no BubbleGuard tier) shows ONE bubble as
        // a generic "shielded" indicator.
        private const int MaxShieldBubbles = 3;
        private const float ShieldBubbleOrbitRadiusUnits = 0.42f;
        private const float ShieldBubbleRadiusUnits = 0.15f;
        private static readonly Color GenericShieldBubbleColor = new Color(0.55f, 0.95f, 1f, 0.75f);
        private readonly List<SpriteRenderer> _shieldBubbles = new List<SpriteRenderer>(MaxShieldBubbles);

        /// <summary>
        /// Toggle the herd's shield visual and, when active,
        /// show <paramref name="chargeCount"/> small bubble sprites orbiting the hero (0 or omitted =
        /// a single generic bubble for a plain, non-BubbleGuard shield). <paramref name="stage"/>
        /// selects the BubbleGuard evolution-stage tint (see
        /// <see cref="CapySwarm.Rendering.AbilityStagePresentation"/>); the sentinel -1 keeps the
        /// generic cyan used by a plain, non-BubbleGuard shield.
        /// </summary>
        public void SetShieldActive(bool active, int chargeCount = 0, int stage = -1)
        {
            ShieldVisualActive = active;
            EnsureShieldBubblesBuilt();

            Color tint = stage >= 0
                ? CapySwarm.Rendering.AbilityStagePresentation.Get(AbilityId.BubbleGuard, stage).EdgeColor
                : GenericShieldBubbleColor;

            int visibleCount = active ? Mathf.Clamp(chargeCount > 0 ? chargeCount : 1, 0, MaxShieldBubbles) : 0;
            for (int i = 0; i < _shieldBubbles.Count; i++)
            {
                var bubble = _shieldBubbles[i];
                if (bubble == null)
                    continue;

                bool show = i < visibleCount;
                bubble.enabled = show;
                if (!show)
                    continue;

                bubble.color = tint;
                float angle = ((Mathf.PI * 2f) / visibleCount * i) + (Mathf.PI / 2f);
                bubble.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * ShieldBubbleOrbitRadiusUnits;
            }
        }

        private void EnsureShieldBubblesBuilt()
        {
            if (_shieldBubbles.Count > 0)
                return;

            Transform parent = HeroTransform;
            if (parent == null)
                return;

            for (int i = 0; i < MaxShieldBubbles; i++)
            {
                var go = new GameObject($"ShieldBubble{i}");
                go.transform.SetParent(parent, false);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = CapySwarm.Rendering.AbilityVisualFactory.RingSprite;
                sr.color = GenericShieldBubbleColor; // retinted per call in SetShieldActive
                sr.sortingOrder = HeroBodySortingOrder + 1;
                sr.enabled = false;
                CapySwarm.Rendering.AbilityVisualFactory.ScaleSpriteToRadius(sr, ShieldBubbleRadiusUnits);

                _shieldBubbles.Add(sr);
            }
        }

        /// <summary>Quick red damage flash on the hero sprite (0.05s in → 0.1s out), on scaled time.
        /// Gated on <see cref="AnimationSettings.ShouldAnimate"/>.</summary>
        public void FlashDamage()
        {
            EnsureInitialized();
            if (!Application.isPlaying || !AnimationSettings.ShouldAnimate || _heroSegment.Body == null) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashDamageRoutine());
        }

        private IEnumerator FlashDamageRoutine()
        {
            var body = _heroSegment.Body;
            Color original = Color.white;
            Color damage = new Color(1.0f, 0.3f, 0.3f, body.color.a);
            yield return LerpColor(body, body.color, damage, 0.05f);
            yield return LerpColor(body, body.color, original, 0.1f);
        }

        /// <summary>Green win-side exchange feedback. Gated the same way as <see cref="FlashDamage"/>.</summary>
        public void FlashVictory()
        {
            EnsureInitialized();
            if (!Application.isPlaying || !AnimationSettings.ShouldAnimate || _heroSegment.Body == null) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashVictoryRoutine());
        }

        private IEnumerator FlashVictoryRoutine()
        {
            var body = _heroSegment.Body;
            Color original = Color.white;
            Color victory = new Color(0.35f, 1.0f, 0.4f, body.color.a);
            yield return LerpColor(body, body.color, victory, 0.05f);
            yield return LerpColor(body, body.color, original, 0.1f);
        }

        /// <summary>
        /// Invulnerability flicker: 8 flashes over <paramref name="durationSeconds"/> across the whole
        /// herd (scaled time). Gated on <see cref="AnimationSettings.ShouldAnimate"/>.
        /// </summary>
        public void StartDamageFlicker(float durationSeconds)
        {
            EnsureInitialized();
            if (!Application.isPlaying || !AnimationSettings.ShouldAnimate || durationSeconds <= 0f) return;
            if (_flickerRoutine != null) StopCoroutine(_flickerRoutine);
            _flickerRoutine = StartCoroutine(DamageFlickerRoutine(durationSeconds));
        }

        private IEnumerator DamageFlickerRoutine(float durationSeconds)
        {
            const int flashes = 8;
            float step = Mathf.Max(0.03f, durationSeconds / (flashes * 2f));
            for (int i = 0; i < flashes; i++)
            {
                SetHerdAlpha(0.35f);
                yield return new WaitForSeconds(step);
                SetHerdAlpha(1.0f);
                yield return new WaitForSeconds(step);
            }
            SetHerdAlpha(1.0f);
        }

        private static IEnumerator LerpColor(SpriteRenderer sr, Color from, Color to, float duration)
        {
            if (sr == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                sr.color = Color.Lerp(from, to, Mathf.Clamp01(t / duration));
                yield return null;
            }
            sr.color = to;
        }

        private void SetHerdAlpha(float alpha)
        {
            SetBodyAlpha(_heroSegment.Body, alpha);
            for (int i = 0; i < _followerSegments.Count; i++)
                SetBodyAlpha(_followerSegments[i].Body, alpha);
        }

        private static void SetBodyAlpha(SpriteRenderer sr, float alpha)
        {
            if (sr == null) return;
            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        // ==================== SEGMENT POOLING / RENDER ====================

        private void SyncFollowerSegments()
        {
            int count = _state.FollowerCount;
            while (_followerSegments.Count < count)
            {
                int idx = _followerSegments.Count;
                var seg = HerdSegmentFactory.Create(
                    $"Follower{idx}", transform, _segmentShadowSprite, _sortingLayer,
                    FollowerSortingOrder, ShadowSortingOrder, _segmentShadowAlpha);
                // Apply the visual scale at creation.
                if (seg.Root != null)
                    seg.Root.transform.localScale = Vector3.one * _state.FollowerVisualScale;
                // Compose the new segment's body + shadow (measurement already ran; see ApplyComposition).
                ApplySegmentComposition(seg, _followerBodyRecenterUnits, _followerShadowSizeUnits, _followerShadowCenterYUnits);
                _followerSegments.Add(seg);
            }
            for (int i = 0; i < _followerSegments.Count; i++)
                _followerSegments[i].Root.SetActive(i < count);
        }

        private void RepositionSegments()
        {
            int count = _state.FollowerCount;
            for (int i = 0; i < count && i < _followerSegments.Count; i++)
                _followerSegments[i].Root.transform.position = PxToUnits(_state.GetFollowerTarget(i));
        }

        private void MeasureAndApplyFootprints()
        {
            float heroFootprint = _heroAnimationSet != null
                ? SpriteFootprintMath.MeasureMaxFootprintPx(_heroAnimationSet.EnumerateAllSprites())
                : 0f;
            float followerFootprint = _followerAnimationSet != null
                ? SpriteFootprintMath.MeasureMaxFootprintPx(_followerAnimationSet.EnumerateAllSprites())
                : heroFootprint;
            _state.SetFootprints(heroFootprint, followerFootprint);

            float heroHeight = _heroAnimationSet != null
                ? SpriteFootprintMath.MeasureMaxHeightPx(_heroAnimationSet.EnumerateAllSprites())
                : 0f;
            float followerHeight = _followerAnimationSet != null
                ? SpriteFootprintMath.MeasureMaxHeightPx(_followerAnimationSet.EnumerateAllSprites())
                : heroHeight;
            _heroBodyRecenterUnits = -heroHeight / (2f * ViewScale.PixelsPerUnit);
            _followerBodyRecenterUnits = -followerHeight / (2f * ViewScale.PixelsPerUnit);

            (_heroShadowSizeUnits, _heroShadowCenterYUnits) =
                DeriveShadowComposition(heroFootprint, _heroBodyRecenterUnits);
            (_followerShadowSizeUnits, _followerShadowCenterYUnits) =
                DeriveShadowComposition(followerFootprint, _followerBodyRecenterUnits);

            ApplyComposition();
        }

        /// <summary>
        /// Derives a segment's shadow size + center-Y (child-local view units) from the same
        /// per-set measurements the body recenter uses, instead of an authored scale/offset: the
        /// shadow's TOP edge sits <c>_shadowTuckPx</c> above the feet line (the body's canvas-bottom
        /// recenter offset plus the frame contract's margin — see <see cref="CharacterFrameContract"/>
        /// — converted to units). The tuck lifts the ellipse so the opaque body overlaps its soft
        /// top band, reading as planted rather than perched on the rim. Sized as a ratio of the set's
        /// measured footprint. Zero footprint (no animation set) degrades to a zero-size shadow at
        /// that line rather than NaN or a divide-by-zero.
        /// </summary>
        private (Vector2 sizeUnits, float centerYUnits) DeriveShadowComposition(float footprintPx, float bodyRecenterUnits)
        {
            float ppu = ViewScale.PixelsPerUnit;
            float feetYUnits = bodyRecenterUnits + CharacterFrameContract.MarginPx / ppu;
            float widthUnits = footprintPx * _shadowOverhang / ppu;
            float heightUnits = widthUnits * _shadowFlatness;
            float tuckUnits = _shadowTuckPx / ppu;
            return (new Vector2(widthUnits, heightUnits), feetYUnits + tuckUnits - heightUnits / 2f);
        }

        /// <summary>
        /// Place every segment's body child at its set's recenter offset (see the
        /// <c>_heroBodyRecenterUnits</c> field doc) and its shadow child at the derived feet-line
        /// composition (see <see cref="DeriveShadowComposition"/>). Child-local, so segment-root
        /// visual scaling keeps body + shadow composed together. Idempotent; safely no-ops for
        /// segments not built yet (EnsureInitialized measures before it builds).
        /// </summary>
        private void ApplyComposition()
        {
            ApplySegmentComposition(_heroSegment, _heroBodyRecenterUnits, _heroShadowSizeUnits, _heroShadowCenterYUnits);

            for (int i = 0; i < _followerSegments.Count; i++)
            {
                ApplySegmentComposition(
                    _followerSegments[i], _followerBodyRecenterUnits, _followerShadowSizeUnits, _followerShadowCenterYUnits);
            }
        }

        private static void ApplySegmentComposition(
            HerdSegmentFactory.Segment segment, float bodyRecenterUnits, Vector2 shadowSizeUnits, float shadowCenterYUnits)
        {
            if (segment.Body != null)
                segment.Body.transform.localPosition = new Vector3(0f, bodyRecenterUnits, 0f);

            if (segment.Shadow != null)
            {
                segment.Shadow.transform.localPosition = new Vector3(0f, shadowCenterYUnits, 0f);
                segment.Shadow.transform.localScale = ShadowLocalScale(segment.Shadow.sprite, shadowSizeUnits);
            }
        }

        /// <summary>
        /// The shadow child's <c>localScale</c> that renders it at <paramref name="targetSizeUnits"/>,
        /// computed from the shadow SPRITE's own world-space bounds rather than a hardcoded pixel
        /// size (the shadow art can change without a code change). A null sprite or degenerate
        /// (zero) sprite bounds fall back to identity/zero scale — never a divide-by-zero or NaN.
        /// </summary>
        private static Vector3 ShadowLocalScale(Sprite shadowSprite, Vector2 targetSizeUnits)
        {
            if (shadowSprite == null)
                return Vector3.one;

            Vector2 spriteBoundsSize = shadowSprite.bounds.size;
            float scaleX = spriteBoundsSize.x > 0f ? targetSizeUnits.x / spriteBoundsSize.x : 0f;
            float scaleY = spriteBoundsSize.y > 0f ? targetSizeUnits.y / spriteBoundsSize.y : 0f;
            return new Vector3(scaleX, scaleY, 1f);
        }

        private void SyncColliderRadius()
        {
            if (_heroCollider != null)
                _heroCollider.radius = _state.EffectiveCollisionRadius / ViewScale.PixelsPerUnit;
        }

        /// <summary>
        /// Apply the hero + follower VISUAL scale factors (from <see cref="HerdState"/>) to the segment
        /// ROOT transforms' <c>localScale</c>. Scaling the ROOT (not the
        /// sprite child) scales the body + shadow together and lets <see cref="PulseLeaderRoutine"/>'s
        /// body-child pop compound on top. Idempotent; no-op before segments are built.
        /// </summary>
        private void ApplyVisualScales()
        {
            if (_state == null)
                return;

            if (_heroSegment.Root != null)
                _heroSegment.Root.transform.localScale = Vector3.one * _state.LeaderVisualScale;

            Vector3 followerLocalScale = Vector3.one * _state.FollowerVisualScale;
            for (int i = 0; i < _followerSegments.Count; i++)
            {
                if (_followerSegments[i].Root != null)
                    _followerSegments[i].Root.transform.localScale = followerLocalScale;
            }
        }

        // ==================== ANIMATION ====================

        private void UpdateAnimation()
        {
            (AnimDirection desiredDir, bool moving) = ResolveDesiredDirection();
            bool isIdle = !moving;

            bool directionChanged = desiredDir != _appliedDir || isIdle != _appliedIsIdle;
            bool throttled = directionChanged && (Time.time - _lastDirectionChangeTime) < DirectionChangeMinInterval;
            if (!throttled && directionChanged)
            {
                _appliedDir = desiredDir;
                _appliedIsIdle = isIdle;
                _lastDirectionChangeTime = Time.time;
                _lastDir = desiredDir;
            }

            // Advance frames every visual frame (scaled time), even when direction is unchanged.
            ApplyFrame(_heroSegment.Body, _heroAnimationSet, _appliedDir, _appliedIsIdle);
            for (int i = 0; i < _state.FollowerCount && i < _followerSegments.Count; i++)
                ApplyFrame(_followerSegments[i].Body, _followerAnimationSet, _appliedDir, _appliedIsIdle);
        }

        private (AnimDirection dir, bool moving) ResolveDesiredDirection()
        {
            Vector2 d = _state.TargetDirection; // gameplay space (+Y down)
            if (d.sqrMagnitude < 0.01f)
                return (_lastDir, false);

            float absX = Mathf.Abs(d.x);
            float absY = Mathf.Abs(d.y);

            if (_isPlayer)
            {
                if (absX > absY)
                    return (d.x < 0f ? AnimDirection.Left : AnimDirection.Right, true);
                // +Y down: negative Y is "up".
                return (d.y < 0f ? AnimDirection.Up : AnimDirection.Down, true);
            }

            // Enemies: 2-direction side-facing with sticky horizontal (switch only when |x| > 0.3).
            const float horizontalThreshold = 0.3f;
            if (absX > horizontalThreshold)
                _lastHorizontal = d.x < 0f ? AnimDirection.Left : AnimDirection.Right;
            return (_lastHorizontal, true);
        }

        private void ApplyFrame(SpriteRenderer sr, CharacterAnimationSet set, AnimDirection dir, bool isIdle)
        {
            if (sr == null || set == null)
                return;

            if (isIdle)
            {
                Sprite idle = set.IdleFrame != null ? set.IdleFrame : FirstFrame(set, dir, out _);
                if (idle != null) sr.sprite = idle;
                sr.flipX = false;
                return;
            }

            IReadOnlyList<Sprite> frames = ResolveWalkFrames(set, dir, out bool flipX);
            if (frames == null || frames.Count == 0)
                return;

            int idx = frames.Count > 1 && set.WalkFps > 0f
                ? (int)(Time.time * set.WalkFps) % frames.Count
                : 0;
            sr.sprite = frames[idx];
            sr.flipX = flipX;
        }

        // Fallback chain: desired direction → mirror opposite horizontal → walk_down → first available.
        private static IReadOnlyList<Sprite> ResolveWalkFrames(CharacterAnimationSet set, AnimDirection desired, out bool flipX)
        {
            flipX = false;
            if (set.HasDirection(desired))
                return set.GetWalkFrames(desired);

            if (desired == AnimDirection.Left && set.HasDirection(AnimDirection.Right)) { flipX = true; return set.GetWalkFrames(AnimDirection.Right); }
            if (desired == AnimDirection.Right && set.HasDirection(AnimDirection.Left)) { flipX = true; return set.GetWalkFrames(AnimDirection.Left); }

            if (set.HasDirection(AnimDirection.Down))
                return set.GetWalkFrames(AnimDirection.Down);

            foreach (var d in FallbackDirs)
                if (set.HasDirection(d))
                    return set.GetWalkFrames(d);

            return Array.Empty<Sprite>();
        }

        private static Sprite FirstFrame(CharacterAnimationSet set, AnimDirection dir, out bool flipX)
        {
            var frames = ResolveWalkFrames(set, dir, out flipX);
            return frames.Count > 0 ? frames[0] : null;
        }

        // ==================== OBSTACLE BUMP ====================

        private void OnHeroCollided(Collision2D collision)
        {
            if (collision == null || collision.collider == null)
                return;

            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            if (obstacleLayer >= 0 && collision.collider.gameObject.layer == obstacleLayer)
                ObstacleBumped?.Invoke(collision.collider);
        }

        // ==================== COORDINATE SEAM (CoordinateMap; WORLD space) ====================
        // CoordinateMap uses the same formula as ArenaLoader over
        // root-LOCAL space, and GameContext uses over WORLD space) — see that class's doc comment
        // for the identity-invariant that makes the two spaces interchangeable.

        private Vector2 UnitsToPx(Vector2 units) => CoordinateMap.UnitsToPx(units, _boundsUnits, ViewScale.PixelsPerUnit);

        private Vector2 PxToUnits(Vector2 px) => CoordinateMap.PxToUnits(px, _boundsUnits, ViewScale.PixelsPerUnit);

        // View direction (+Y up) → gameplay direction (+Y down): negate Y only.
        private static Vector2 ViewDirToGameplay(Vector2 viewDir) => new Vector2(viewDir.x, -viewDir.y);

        private void RefreshVelocity()
        {
            float speedUnits = _state.EffectiveMoveSpeedPx / ViewScale.PixelsPerUnit;
            _heroRb.linearVelocity = _viewDirection * speedUnits;
        }

        private Vector2 ClampToBounds(Vector2 posUnits)
        {
            float minX = _boundsUnits.xMin + _boundsMarginUnits;
            float maxX = _boundsUnits.xMax - _boundsMarginUnits;
            float minY = _boundsUnits.yMin + _boundsMarginUnits;
            float maxY = _boundsUnits.yMax - _boundsMarginUnits;
            return new Vector2(Mathf.Clamp(posUnits.x, minX, maxX), Mathf.Clamp(posUnits.y, minY, maxY));
        }
    }
}
