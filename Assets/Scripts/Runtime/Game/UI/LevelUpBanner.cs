using Riftstorm.Gameplay.Progression;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Centred banner for a level-up of the local player, e.g. <c>Level 3 — Lance Corporal</c>.
    /// Stays for a few seconds and fades out; position, size and timing come from <see cref="HudConfig"/>.
    /// </summary>
    internal sealed class LevelUpBanner
    {
        private static readonly Color s_TextColor = new(1f, 0.84f, 0f, 1f);
        private static readonly Color s_ShadowColor = new(0f, 0f, 0f, 0.85f);

        private readonly FadingMessage m_Message;

        /// <summary>Builds the hidden banner as a child of <paramref name="root"/>.</summary>
        /// <param name="root">Full-screen root of the HUD document.</param>
        /// <param name="config">HUD layout.</param>
        public LevelUpBanner(VisualElement root, HudConfig config)
        {
            Label label = new() { name = "level-up-banner" };
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.right = 0f;
            label.style.top = config.levelUpBannerTop;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.color = new StyleColor(s_TextColor);
            label.style.fontSize = config.levelUpBannerFontSize;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.textShadow = new StyleTextShadow(new TextShadow
            {
                offset = new Vector2(2f, 2f),
                blurRadius = 3f,
                color = s_ShadowColor,
            });
            label.pickingMode = PickingMode.Ignore;
            UIFonts.Apply(label, UIFonts.Heading);
            root.Add(label);

            m_Message = new FadingMessage(label, config.levelUpBannerVisibleSeconds, config.levelUpBannerFadeSeconds);
        }

        /// <summary>Shows the banner for <paramref name="level"/> with the rank title of that level.</summary>
        /// <param name="level">Level the player reached.</param>
        public void Show(int level)
        {
            // Title from the table, not the component: the RPC may arrive before the replicated level.
            string title = ProgressionTables.Current.GetLevel(level).Title;
            m_Message.Show(ProgressionHudText.LevelUpBanner(level, title));
        }

        /// <summary>Stops the fade timing.</summary>
        public void Stop() => m_Message.Stop();
    }
}
