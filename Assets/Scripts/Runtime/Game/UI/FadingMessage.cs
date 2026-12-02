using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Shows a text in a label for a while and then fades it out. A new text restarts the timing.
    /// Runs on the UI Toolkit scheduler of the label, without an Update tick.
    /// </summary>
    internal sealed class FadingMessage
    {
        private const long FadeTickMilliseconds = 16;
        private const float MillisecondsPerSecond = 1000f;
        private const float MinFadeSeconds = 0.01f;

        private readonly Label m_Label;
        private readonly float m_VisibleSeconds;
        private readonly float m_FadeSeconds;

        private IVisualElementScheduledItem m_HideTick;
        private IVisualElementScheduledItem m_FadeTick;
        private float m_FadeStartUnscaled;

        /// <summary>Takes over <paramref name="label"/> and hides it until the first text.</summary>
        /// <param name="label">Label that shows the text.</param>
        /// <param name="visibleSeconds">Seconds the text stays fully visible.</param>
        /// <param name="fadeSeconds">Seconds the fade-out takes.</param>
        public FadingMessage(Label label, float visibleSeconds, float fadeSeconds)
        {
            m_Label = label;
            m_VisibleSeconds = Mathf.Max(0f, visibleSeconds);
            m_FadeSeconds = Mathf.Max(MinFadeSeconds, fadeSeconds);
            m_Label.style.opacity = 0f;
        }

        /// <summary>Shows <paramref name="text"/> and restarts the timing.</summary>
        /// <param name="text">Text to show.</param>
        public void Show(string text)
        {
            m_Label.text = text;
            m_Label.style.opacity = 1f;
            Stop();
            m_HideTick = m_Label.schedule.Execute(StartFadeOut)
                .StartingIn((long)(m_VisibleSeconds * MillisecondsPerSecond));
        }

        /// <summary>Stops the timing; the label keeps its current opacity.</summary>
        public void Stop()
        {
            m_HideTick?.Pause();
            m_HideTick = null;
            m_FadeTick?.Pause();
            m_FadeTick = null;
        }

        /// <summary>Starts the fade-out after the visible time.</summary>
        private void StartFadeOut()
        {
            m_FadeStartUnscaled = Time.unscaledTime;
            m_FadeTick = m_Label.schedule.Execute(TickFade).Every(FadeTickMilliseconds);
        }

        /// <summary>Lowers the opacity along the fade time and stops at 0.</summary>
        private void TickFade()
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - m_FadeStartUnscaled) / m_FadeSeconds);
            m_Label.style.opacity = 1f - progress;
            if (progress >= 1f)
            {
                m_FadeTick?.Pause();
                m_FadeTick = null;
            }
        }
    }
}
