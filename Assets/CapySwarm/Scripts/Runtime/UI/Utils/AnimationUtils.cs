using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace CapySwarm.UI
{
    public static class AnimationUtils
    {
        /// <summary>
        /// Generic tween primitive every named helper below builds on: calls <paramref name="onUpdate"/>
        /// once per frame with a 0..1 eased-or-linear progress value for <paramref name="duration"/>
        /// seconds (unscaled time), then <paramref name="onComplete"/>. Under reduced motion, skips
        /// straight to progress=1 in a single step (matches AnimationSettings' "eliminate" rule).
        /// </summary>
        public static Coroutine Tween(MonoBehaviour host, float duration, Action<float> onUpdate, Action onComplete = null)
        {
            if (host == null || !host.isActiveAndEnabled || onUpdate == null)
                return null;
            return host.StartCoroutine(TweenRoutine(duration, onUpdate, onComplete));
        }

        private static IEnumerator TweenRoutine(float duration, Action<float> onUpdate, Action onComplete)
        {
            if (duration <= 0f || !AnimationSettings.ShouldAnimate)
            {
                onUpdate(1f);
                onComplete?.Invoke();
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                onUpdate(Mathf.Clamp01(t / duration));
                yield return null;
            }
            onUpdate(1f);
            onComplete?.Invoke();
        }

        /// <summary>Half-in/half-out alpha pulse on a GlowPanel's glow color — 200ms total (100ms in,
        /// 100ms out), matching mapping 04 §4's "glow pulse 200ms half-in/half-out" juice number.
        /// Restores the panel's original style afterward (pulses are additive flourishes, not
        /// permanent restyles). Every in-flight frame goes through
        /// bot review — the Lerp'd glow color is a different GlowStyle value nearly every frame, and
        /// ApplyStyle's shared cache never evicts, so it would leak one Material per frame forever);
        /// only the FINAL restore-to-baseStyle call uses ApplyStyle, since baseStyle is a real static
        /// palette preset worth its place in the shared cache.</summary>
        public static Coroutine EmitGlowPulse(MonoBehaviour host, GlowPanel panel, float peakAlphaMultiplier = 1.6f, float totalDuration = 0.2f)
        {
            if (panel == null)
                return null;

            GlowStyle baseStyle = panel.CurrentStyle;
            float half = totalDuration * 0.5f;

            return host.StartCoroutine(GlowPulseRoutine(host, panel, baseStyle, peakAlphaMultiplier, half));
        }

        private static IEnumerator GlowPulseRoutine(MonoBehaviour host, GlowPanel panel, GlowStyle baseStyle, float peakMultiplier, float half)
        {
            Color peakGlow = baseStyle.GlowColor;
            peakGlow.a = Mathf.Clamp01(peakGlow.a * peakMultiplier);
            GlowStyle peakStyle = baseStyle;
            peakStyle.GlowColor = peakGlow;

            bool done1 = false;
            Tween(host, half, tRatio =>
            {
                var lerped = baseStyle;
                lerped.GlowColor = Color.Lerp(baseStyle.GlowColor, peakStyle.GlowColor, tRatio);
                panel.ApplyStyleAnimated(lerped);
            }, () => done1 = true);
            while (!done1) yield return null;

            bool done2 = false;
            Tween(host, half, tRatio =>
            {
                var lerped = baseStyle;
                lerped.GlowColor = Color.Lerp(peakStyle.GlowColor, baseStyle.GlowColor, tRatio);
                panel.ApplyStyleAnimated(lerped);
            }, () => done2 = true);
            while (!done2) yield return null;

            panel.ApplyStyle(baseStyle); // settle back onto the shared cache — baseStyle is a static preset.
        }

        public static Coroutine AnimateBorderGlow(MonoBehaviour host, GlowPanel panel, Color targetBorderColor, float duration = 0.3f)
        {
            if (panel == null)
                return null;

            GlowStyle baseStyle = panel.CurrentStyle;
            return Tween(host, duration, tRatio =>
            {
                var lerped = baseStyle;
                lerped.BorderColor = Color.Lerp(baseStyle.BorderColor, targetBorderColor, tRatio);
                panel.ApplyStyleAnimated(lerped);
            }, () => panel.ApplyStyle(baseStyle));
        }

        public static Coroutine FlashScreen(float duration = 0.15f)
        {
            var transition = SceneTransition.EnsureInstance();
            return transition.Flash(duration);
        }

        /// <summary>Reveals <paramref name="fullText"/> one character at a time over
        /// <paramref name="charsPerSecond"/> characters/sec. Skips straight to the full string under
        /// reduced motion (typewriter reveal is decorative).</summary>
        public static Coroutine TypewriterText(MonoBehaviour host, TMP_Text text, string fullText, float charsPerSecond = 40f)
        {
            if (host == null || !host.isActiveAndEnabled || text == null)
                return null;
            return host.StartCoroutine(TypewriterRoutine(text, fullText, charsPerSecond));
        }

        private static IEnumerator TypewriterRoutine(TMP_Text text, string fullText, float charsPerSecond)
        {
            fullText ??= string.Empty;

            if (!AnimationSettings.ShouldAnimate || charsPerSecond <= 0f)
            {
                text.text = fullText;
                yield break;
            }

            float secondsPerChar = 1f / charsPerSecond;
            float accumulator = 0f;
            int shown = 0;
            text.text = string.Empty;

            while (shown < fullText.Length)
            {
                accumulator += Time.unscaledDeltaTime;
                while (accumulator >= secondsPerChar && shown < fullText.Length)
                {
                    accumulator -= secondsPerChar;
                    shown++;
                }
                text.text = fullText.Substring(0, shown);
                if (shown < fullText.Length)
                    yield return null;
            }
            text.text = fullText;
        }

        public static Coroutine AnimateRainbowBorder(MonoBehaviour host, GlowPanel panel, float cycleDuration = 2f, int loops = -1)
        {
            if (panel == null || host == null || !host.isActiveAndEnabled)
                return null;
            if (!AnimationSettings.ShouldAnimate)
                return null;

            return host.StartCoroutine(RainbowBorderRoutine(panel, cycleDuration, loops));
        }

        private static IEnumerator RainbowBorderRoutine(GlowPanel panel, float cycleDuration, int loops)
        {
            GlowStyle baseStyle = panel.CurrentStyle;
            float baseAlpha = baseStyle.BorderColor.a;
            int completedLoops = 0;

            while (loops < 0 || completedLoops < loops)
            {
                float t = 0f;
                while (t < cycleDuration)
                {
                    t += Time.unscaledDeltaTime;
                    float hue = Mathf.Repeat(t / cycleDuration, 1f);
                    Color rainbow = Color.HSVToRGB(hue, 0.85f, 1f);
                    rainbow.a = baseAlpha;

                    var lerped = baseStyle;
                    lerped.BorderColor = rainbow;
                    panel.ApplyStyleAnimated(lerped);
                    yield return null;
                }
                completedLoops++;
            }

            panel.ApplyStyle(baseStyle); // only reached for a finite `loops` — settles onto the shared cache.
        }
    }
}
