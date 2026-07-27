using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class SceneTransition : MonoBehaviour
    {
        public const float FadeOutDuration = 0.2f;
        public const float FadeInDuration = 0.3f;

        public static SceneTransition Instance { get; private set; }

        private Image _fadeOverlay;
        private Image _screenFlash;
        private Canvas _canvas;
        private bool _isTransitioning;

        /// <summary>True from the moment <see cref="TransitionTo"/> starts until its fade-in
        /// completes — <c>PauseMenu</c>'s Escape handling gates on this so a
        /// stray Escape press mid-quit-fade can't re-open the pause menu (Close→Open) while the
        /// scene is already on its way out.</summary>
        public bool IsTransitioning => _isTransitioning;

        public static SceneTransition EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var existing = FindObjectOfType<SceneTransition>();
            if (existing != null)
            {
                // This branch used to Bootstrap() the found instance without ever
                // assigning it to Instance — every SUBSEQUENT EnsureInstance() call would then miss the
                // `Instance != null` fast path above, re-run FindObjectOfType, and re-run Bootstrap()
                // (harmless since Bootstrap is idempotent, but pointless work, and any code path that
                // reads SceneTransition.Instance directly instead of going through EnsureInstance would
                // see null even though a live instance genuinely exists).
                Instance = existing;
                existing.Bootstrap();
                return existing;
            }

            var go = new GameObject("SceneTransition");
            return go.AddComponent<SceneTransition>();
        }

        // Application.isPlaying guard on DontDestroyOnLoad + a Destroy/DestroyImmediate split for
        // the duplicate-instance branch: same fix GlobalState.EnsureInitialized needed (see its doc).
        // An ad-hoc `new GameObject().AddComponent<SceneTransition>()` in an EditMode test is NOT a
        // scene load and NOT Play Mode, so unguarded DontDestroyOnLoad throws
        // InvalidOperationException here too, silently eating the rest of Awake() and leaving
        // _canvas/_fadeOverlay/_screenFlash unset.
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            Instance = this;

            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            Bootstrap();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>Test-only seam (mirrors <c>GlobalState.ResetForTests</c>): unconditionally clears
        /// the static singleton so the next EditMode test's <see cref="EnsureInstance"/> call builds
        /// a fresh instance instead of observing a stale reference from an earlier test.</summary>
        internal static void ResetForTests()
        {
            Instance = null;
        }

        private void Bootstrap()
        {
            if (_canvas != null)
                return;

            _canvas = gameObject.GetComponent<Canvas>();
            if (_canvas == null)
                _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            // A Canvas alone does not intercept pointer input — uGUI only
            // raycasts against a canvas that carries a GraphicRaycaster. Without one, FadeOverlay's
            // raycastTarget=true (below) was completely inert: EventSystem.RaycastAll never even
            // considered this canvas, so clicks landing mid-fade passed straight through to whatever
            // scene canvas was underneath. An earlier fix only ever asserted the flag's
            // VALUE, never the actual blocking BEHAVIOR, which is how this went unnoticed.
            if (gameObject.GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();

            _fadeOverlay = CreateFullRectOverlay("FadeOverlay", Color.black, blocksInput: true);
            _screenFlash = CreateFullRectOverlay("ScreenFlash", Color.white, blocksInput: false);
        }

        private Image CreateFullRectOverlay(string name, Color color, bool blocksInput)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.color = new Color(color.r, color.g, color.b, 0f);
            image.raycastTarget = blocksInput;
            go.SetActive(false);
            return image;
        }

        public void TransitionTo(Action loadScene)
        {
            if (_isTransitioning)
                return;

            _isTransitioning = true;
            StartCoroutine(TransitionRoutine(loadScene));
        }

        /// <summary>Convenience overload for the common case (load by scene name).</summary>
        public void TransitionTo(string sceneName)
        {
            TransitionTo(() => SceneManager.LoadScene(sceneName));
        }

        private IEnumerator TransitionRoutine(Action loadScene)
        {
            try
            {
                yield return FadeRoutine(_fadeOverlay, 0f, 1f, FadeOutDuration);
                loadScene?.Invoke();
                yield return null;
                yield return FadeRoutine(_fadeOverlay, 1f, 0f, FadeInDuration);
            }
            finally
            {
                // Cleared even if loadScene throws (or a scene switch aborts the coroutine some other
                // way) — `finally` still runs on Unity's own coroutine teardown when a MonoBehaviour's
                // coroutine host GameObject would otherwise be destroyed, but SceneTransition is
                // DontDestroyOnLoad specifically so this coroutine survives the scene switch and
                // finishes normally instead.
                _isTransitioning = false;
            }
        }

        public Coroutine FadeOut(float duration = FadeOutDuration) =>
            StartCoroutine(FadeRoutine(_fadeOverlay, 0f, 1f, duration));

        public Coroutine FadeIn(float duration = FadeInDuration) =>
            StartCoroutine(FadeRoutine(_fadeOverlay, 1f, 0f, duration));

        public Coroutine Flash(float duration = 0.15f) =>
            StartCoroutine(FlashRoutine(duration));

        private IEnumerator FlashRoutine(float duration)
        {
            float half = Mathf.Max(duration * 0.5f, 0.001f);
            yield return FadeRoutine(_screenFlash, 0f, 0.6f, half);
            yield return FadeRoutine(_screenFlash, 0.6f, 0f, half);
        }

        private IEnumerator FadeRoutine(Image overlay, float fromAlpha, float toAlpha, float duration)
        {
            if (overlay == null)
                yield break;

            overlay.gameObject.SetActive(true);
            Color c = overlay.color;

            if (duration <= 0f || !AnimationSettings.ShouldAnimate)
            {
                overlay.color = new Color(c.r, c.g, c.b, toAlpha);
            }
            else
            {
                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(t / duration));
                    overlay.color = new Color(c.r, c.g, c.b, a);
                    yield return null;
                }
                overlay.color = new Color(c.r, c.g, c.b, toAlpha);
            }

            if (toAlpha <= 0f)
                overlay.gameObject.SetActive(false);
        }
    }
}
