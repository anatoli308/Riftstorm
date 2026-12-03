using System;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>
    /// Small menu that opens at the player frame: PvP on/off, hardcore on/off, open the PvP
    /// window. A full-screen layer behind it takes the next press anywhere else and closes the
    /// menu, so that press does not act in the world.
    /// </summary>
    internal sealed class PvpContextMenu
    {
        private static readonly Color s_TextColor = new(0.90f, 0.88f, 0.80f, 1f);
        private static readonly Color s_BackgroundColor = new(0.04f, 0.04f, 0.06f, 0.95f);

        private readonly VisualElement m_Catcher;
        private readonly VisualElement m_Box;
        private readonly Label m_PvpRow;
        private readonly Label m_HardcoreRow;

        /// <summary>True while the menu is on screen.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Builds the hidden menu below <paramref name="root"/>.</summary>
        /// <param name="root">Full-screen root of the PvP HUD.</param>
        /// <param name="config">HUD config with the sizes.</param>
        /// <param name="togglePvp">Runs for the PvP row.</param>
        /// <param name="toggleHardcore">Runs for the hardcore row.</param>
        /// <param name="openPanel">Runs for "Open PvP panel".</param>
        public PvpContextMenu(VisualElement root, HudConfig config, Action togglePvp, Action toggleHardcore, Action openPanel)
        {
            m_Catcher = new VisualElement { name = "pvp-menu-catcher" };
            m_Catcher.style.position = Position.Absolute;
            m_Catcher.style.left = 0f;
            m_Catcher.style.right = 0f;
            m_Catcher.style.top = 0f;
            m_Catcher.style.bottom = 0f;
            m_Catcher.style.display = DisplayStyle.None;
            m_Catcher.RegisterCallback<PointerDownEvent>(OnCatcherPressed);
            root.Add(m_Catcher);

            m_Box = new VisualElement { name = "pvp-menu" };
            m_Box.style.position = Position.Absolute;
            m_Box.style.width = config.pvpMenuWidth;
            m_Box.style.backgroundColor = new StyleColor(s_BackgroundColor);
            HudStyle.ApplyBorder(m_Box, HudStyle.AccentGold, 1f);
            m_Catcher.Add(m_Box);

            m_PvpRow = AddRow("pvp-menu-pvp", config, togglePvp);
            m_HardcoreRow = AddRow("pvp-menu-hardcore", config, toggleHardcore);
            AddRow("pvp-menu-panel", config, openPanel).text = "Open PvP panel";
        }

        /// <summary>Opens the menu with its top left corner at <paramref name="panelPosition"/>.</summary>
        /// <param name="panelPosition">Position in panel coordinates.</param>
        /// <param name="pvpEnabled">Current position of the PvP switch.</param>
        /// <param name="hardcoreActive">Hardcore is on and no switch-off is pending.</param>
        public void Open(Vector2 panelPosition, bool pvpEnabled, bool hardcoreActive)
        {
            m_PvpRow.text = pvpEnabled ? "PvP: Disable" : "PvP: Enable";
            m_HardcoreRow.text = hardcoreActive ? "Hardcore PvP: Disable" : "Hardcore PvP: Enable";
            m_Box.style.left = panelPosition.x;
            m_Box.style.top = panelPosition.y;
            m_Catcher.style.display = DisplayStyle.Flex;
            IsOpen = true;
        }

        /// <summary>Closes the menu.</summary>
        public void Close()
        {
            m_Catcher.style.display = DisplayStyle.None;
            IsOpen = false;
        }

        private void OnCatcherPressed(PointerDownEvent evt)
        {
            if (evt.target == m_Catcher)
            {
                Close();
                evt.StopPropagation();
            }
        }

        private Label AddRow(string name, HudConfig config, Action onClick)
        {
            Label row = new() { name = name };
            row.style.height = config.pvpRowHeight;
            row.style.paddingLeft = 10f;
            row.style.fontSize = config.pvpPanelFontSize;
            row.style.color = new StyleColor(s_TextColor);
            row.style.unityTextAlign = TextAnchor.MiddleLeft;
            UIFonts.Apply(row, UIFonts.Body);
            row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = new StyleColor(HudStyle.ButtonHover));
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = new StyleColor(Color.clear));
            row.RegisterCallback<ClickEvent>(_ =>
            {
                Close();
                onClick();
            });
            m_Box.Add(row);
            return row;
        }
    }
}
