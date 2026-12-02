using System;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Menu
{
    /// <summary>
    /// Building blocks shared by the in-game menu and its pages: the dark panel with the gold
    /// border of the other HUD windows, titles, buttons and row labels.
    /// </summary>
    internal static class GameMenuWidgets
    {
        /// <summary>Text colour of labels inside a menu panel.</summary>
        public static readonly Color TextColor = new(0.90f, 0.88f, 0.80f, 1f);

        /// <summary>Text colour of hints and of a binding that cannot be changed.</summary>
        public static readonly Color MutedColor = new(0.62f, 0.62f, 0.64f, 1f);

        /// <summary>Background of the selected choice of an option row.</summary>
        public static readonly Color SelectedColor = new(0.36f, 0.28f, 0.08f, 0.95f);

        private static readonly Color s_PanelColor = new(0.04f, 0.04f, 0.06f, 0.95f);

        /// <summary>A centred panel of the given width with a title; hidden until its page is shown.</summary>
        public static VisualElement BuildPanel(string name, string title, float width, GameMenuConfig config)
        {
            VisualElement panel = new() { name = name };
            panel.style.width = width;
            panel.style.paddingLeft = config.padding;
            panel.style.paddingRight = config.padding;
            panel.style.paddingTop = config.padding;
            panel.style.paddingBottom = config.padding;
            panel.style.backgroundColor = new StyleColor(s_PanelColor);
            HudStyle.ApplyBorder(panel, HudStyle.AccentGold, 1f);
            panel.style.display = DisplayStyle.None;

            Label heading = new(title) { name = name + "-title" };
            heading.style.fontSize = config.titleFontSize;
            heading.style.color = new StyleColor(HudStyle.AccentGold);
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.marginBottom = config.padding * 0.75f;
            UIFonts.Apply(heading, UIFonts.Heading);
            panel.Add(heading);
            return panel;
        }

        /// <summary>A text button; <paramref name="onClick"/> runs on a left click.</summary>
        public static Label BuildButton(string name, string text, float width, float height, float fontSize, Action onClick)
        {
            Label button = HudStyle.BuildSmallButton(text, width, height, fontSize);
            button.name = name;
            UIFonts.Apply(button, UIFonts.Body);
            if (onClick != null)
            {
                button.RegisterCallback<ClickEvent>(_ => onClick());
            }
            return button;
        }

        /// <summary>A left-aligned text label of a row.</summary>
        public static Label BuildText(string text, float fontSize, Color color)
        {
            Label label = new(text);
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.whiteSpace = WhiteSpace.Normal;
            UIFonts.Apply(label, UIFonts.Body);
            return label;
        }

        /// <summary>A horizontal row for the buttons below a page.</summary>
        public static VisualElement BuildFooter(float topMargin)
        {
            VisualElement footer = new() { name = "menu-footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.marginTop = topMargin;
            return footer;
        }
    }

    /// <summary>
    /// The yes/no question of the menu ("Leave the game?"). It covers the page below it, so nothing
    /// there can be clicked until it is answered.
    /// </summary>
    internal sealed class MenuConfirmDialog
    {
        private readonly VisualElement m_Cover;
        private readonly Label m_Message;
        private readonly Label m_ConfirmButton;
        private Action m_OnConfirm;

        /// <summary>Builds the hidden dialog as the last child of <paramref name="overlay"/>.</summary>
        public MenuConfirmDialog(VisualElement overlay, GameMenuConfig config)
        {
            m_Cover = new VisualElement { name = "menu-confirm" };
            m_Cover.style.position = Position.Absolute;
            m_Cover.style.left = 0f;
            m_Cover.style.right = 0f;
            m_Cover.style.top = 0f;
            m_Cover.style.bottom = 0f;
            m_Cover.style.alignItems = Align.Center;
            m_Cover.style.justifyContent = Justify.Center;
            m_Cover.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, config.dimOpacity));
            m_Cover.style.display = DisplayStyle.None;
            overlay.Add(m_Cover);

            VisualElement panel = GameMenuWidgets.BuildPanel("menu-confirm-panel", "Confirm", config.confirmWidth, config);
            panel.style.display = DisplayStyle.Flex;
            m_Cover.Add(panel);

            m_Message = GameMenuWidgets.BuildText(string.Empty, config.rowFontSize, GameMenuWidgets.TextColor);
            m_Message.name = "menu-confirm-message";
            m_Message.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Add(m_Message);

            float buttonWidth = (config.confirmWidth - 3f * config.padding) * 0.5f;
            VisualElement footer = GameMenuWidgets.BuildFooter(config.padding);
            m_ConfirmButton = GameMenuWidgets.BuildButton("menu-confirm-yes", "Yes", buttonWidth, config.footerButtonHeight, config.buttonFontSize, Confirm);
            footer.Add(m_ConfirmButton);
            footer.Add(GameMenuWidgets.BuildButton("menu-confirm-no", "Cancel", buttonWidth, config.footerButtonHeight, config.buttonFontSize, Close));
            panel.Add(footer);
        }

        /// <summary>True while the question is on screen.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Asks <paramref name="message"/>; <paramref name="onConfirm"/> runs when the player agrees.</summary>
        public void Show(string message, string confirmText, Action onConfirm)
        {
            m_Message.text = message;
            m_ConfirmButton.text = confirmText;
            m_OnConfirm = onConfirm;
            IsOpen = true;
            m_Cover.style.display = DisplayStyle.Flex;
        }

        /// <summary>Closes the question without running anything.</summary>
        public void Close()
        {
            m_OnConfirm = null;
            IsOpen = false;
            m_Cover.style.display = DisplayStyle.None;
        }

        private void Confirm()
        {
            Action onConfirm = m_OnConfirm;
            Close();
            onConfirm?.Invoke();
        }
    }
}
