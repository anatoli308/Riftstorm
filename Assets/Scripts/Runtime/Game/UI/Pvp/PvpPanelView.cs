using System;
using System.Collections.Generic;
using Riftstorm.Game.Player;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Pvp;
using Riftstorm.Gameplay.Pvp;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>
    /// The PvP window: status of both switches, the switches themselves, the rules in short and
    /// the players this client knows. It shows what the bound <see cref="PlayerPvp"/> reports;
    /// the switches only raise requests.
    /// </summary>
    internal sealed class PvpPanelView
    {
        private static readonly Color s_TextColor = new(0.90f, 0.88f, 0.80f, 1f);
        private static readonly Color s_MutedColor = new(0.66f, 0.66f, 0.68f, 1f);
        private static readonly Color s_SwitchOnColor = new(0.36f, 0.28f, 0.08f, 0.95f);

        private readonly HudConfig m_Config;
        private readonly VisualElement m_Panel;
        private readonly Label m_PvpStatus;
        private readonly Label m_HardcoreStatus;
        private readonly Label m_PvpSwitch;
        private readonly Label m_HardcoreSwitch;
        private readonly Label m_Rules;
        private readonly ScrollView m_Nearby;
        private readonly List<PvpNearbyEntry> m_Entries = new();

        private PlayerPvp m_Pvp;

        /// <summary>True while the window is on screen.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Builds the hidden window below <paramref name="root"/>.</summary>
        /// <param name="root">Full-screen root of the PvP HUD.</param>
        /// <param name="config">HUD config with position and sizes.</param>
        /// <param name="togglePvp">Runs when the PvP switch is clicked.</param>
        /// <param name="toggleHardcore">Runs when the hardcore switch is clicked.</param>
        public PvpPanelView(VisualElement root, HudConfig config, Action togglePvp, Action toggleHardcore)
        {
            m_Config = config;
            m_Panel = new VisualElement { name = "pvp-panel" };
            m_Panel.style.position = Position.Absolute;
            m_Panel.style.left = config.pvpPanelLeft;
            m_Panel.style.top = config.pvpPanelTop;
            m_Panel.style.width = config.pvpPanelWidth;
            m_Panel.style.paddingLeft = config.pvpPanelPadding;
            m_Panel.style.paddingRight = config.pvpPanelPadding;
            m_Panel.style.paddingTop = config.pvpPanelPadding;
            m_Panel.style.paddingBottom = config.pvpPanelPadding;
            m_Panel.style.backgroundColor = new StyleColor(HudStyle.PanelBackground);
            HudStyle.ApplyBorder(m_Panel, HudStyle.AccentGold, 1f);
            m_Panel.style.display = DisplayStyle.None;
            root.Add(m_Panel);

            Label title = AddText("pvp-panel-title", "PvP", HudStyle.AccentGold, config.pvpPanelTitleFontSize);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            UIFonts.Apply(title, UIFonts.Heading);

            m_PvpStatus = AddText("pvp-status", string.Empty, s_TextColor, config.pvpPanelFontSize);
            m_HardcoreStatus = AddText("pvp-hardcore-status", string.Empty, s_TextColor, config.pvpPanelFontSize);
            m_PvpSwitch = AddSwitchRow("pvp-switch", "PvP", togglePvp);
            m_HardcoreSwitch = AddSwitchRow("pvp-hardcore-switch", "Hardcore PvP", toggleHardcore);

            m_Rules = AddText("pvp-rules", string.Empty, s_MutedColor, config.pvpPanelFontSize);
            m_Rules.style.marginTop = config.pvpPanelPadding * 0.5f;

            Label nearbyTitle = AddText("pvp-nearby-title", "Players nearby", HudStyle.AccentGold, config.pvpPanelFontSize);
            nearbyTitle.style.marginTop = config.pvpPanelPadding * 0.5f;

            m_Nearby = new ScrollView(ScrollViewMode.Vertical) { name = "pvp-nearby" };
            m_Nearby.style.height = config.pvpNearbyListHeight;
            m_Nearby.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            m_Panel.Add(m_Nearby);
        }

        /// <summary>Binds the window to the local player's PvP state; <c>null</c> unbinds.</summary>
        /// <param name="pvp">PvP component of the local player.</param>
        public void Bind(PlayerPvp pvp)
        {
            if (!ReferenceEquals(m_Pvp, null))
            {
                m_Pvp.StateChanged -= RefreshStatus;
                m_Pvp.ModeChanged -= OnModeChanged;
            }
            m_Pvp = pvp;
            if (pvp != null)
            {
                pvp.StateChanged += RefreshStatus;
                pvp.ModeChanged += OnModeChanged;
            }
            RefreshStatus();
        }

        /// <summary>Shows or hides the window; opening refreshes everything.</summary>
        /// <param name="open">True to show it.</param>
        public void SetOpen(bool open)
        {
            if (open == IsOpen)
            {
                return;
            }
            IsOpen = open;
            m_Panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                PlayerPvp.RosterChanged += RefreshNearby;
                m_Rules.text = PvpHudText.Rules(PvpSettings.Current);
                RefreshStatus();
                RefreshNearby();
            }
            else
            {
                PlayerPvp.RosterChanged -= RefreshNearby;
            }
        }

        /// <summary>Status lines and switch positions from the bound state; also the once-per-second countdown.</summary>
        public void RefreshStatus()
        {
            bool bound = m_Pvp != null;
            double now = bound ? m_Pvp.ServerTime : 0.0;
            bool pvpOn = bound && m_Pvp.IsPvpEnabled;
            bool hardcoreOn = bound && m_Pvp.IsHardcoreEnabled;
            m_PvpStatus.text = PvpHudText.PvpStatus(pvpOn, bound && m_Pvp.IsFlagged, bound ? m_Pvp.FlagEndsAt : 0.0, now);
            m_HardcoreStatus.text = PvpHudText.HardcoreStatus(hardcoreOn, bound ? m_Pvp.HardcoreEndsAt : 0.0, now);
            ApplySwitch(m_PvpSwitch, pvpOn);
            // Ein laufendes Abschalten zeigt den Schalter schon aus; ein Klick schaltet dann wieder ein.
            ApplySwitch(m_HardcoreSwitch, hardcoreOn && m_Pvp.HardcoreEndsAt <= 0.0);
        }

        private void OnModeChanged(PvpMode mode) => RefreshStatus();

        /// <summary>Rebuilds the list from the player objects this client knows; the local player is not listed.</summary>
        private void RefreshNearby()
        {
            m_Entries.Clear();
            PlayerPvp[] players = UnityEngine.Object.FindObjectsByType<PlayerPvp>(FindObjectsSortMode.None);
            for (int index = 0; index < players.Length; index++)
            {
                PlayerPvp player = players[index];
                if (player == m_Pvp || !player.IsSpawned)
                {
                    continue;
                }
                PvpNearbyEntry entry = new() { Mode = player.Mode, Name = player.name, Level = 1 };
                if (player.TryGetComponent(out PlayerIdentity identity) && !string.IsNullOrWhiteSpace(identity.DisplayName))
                {
                    entry.Name = identity.DisplayName;
                }
                if (player.TryGetComponent(out PlayerProgression progression))
                {
                    entry.Level = progression.Level;
                }
                m_Entries.Add(entry);
            }
            PvpHudText.SortNearby(m_Entries);

            m_Nearby.Clear();
            if (m_Entries.Count == 0)
            {
                m_Nearby.Add(BuildText("pvp-nearby-empty", "Nobody else is here.", s_MutedColor, m_Config.pvpPanelFontSize));
                return;
            }
            for (int index = 0; index < m_Entries.Count; index++)
            {
                PvpNearbyEntry entry = m_Entries[index];
                PvpNameTone tone = PvpHudText.NameTone(true, false, entry.Mode != PvpMode.None, entry.Mode == PvpMode.Hardcore);
                Color color = PvpMarkerStyle.NameColor(tone, s_TextColor);
                m_Nearby.Add(BuildText("pvp-nearby-entry", PvpHudText.NearbyLine(entry), color, m_Config.pvpPanelFontSize));
            }
        }

        private Label AddSwitchRow(string name, string text, Action onClick)
        {
            VisualElement row = new() { name = name + "-row" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.height = m_Config.pvpRowHeight;
            row.style.marginTop = 4f;
            row.Add(BuildText(name + "-label", text, s_TextColor, m_Config.pvpPanelFontSize));
            Label button = HudStyle.BuildSmallButton("OFF", m_Config.pvpSwitchWidth, m_Config.pvpRowHeight - 4f, m_Config.pvpPanelFontSize);
            button.name = name;
            button.RegisterCallback<ClickEvent>(_ => onClick());
            // Der Hover des Buttons setzt beim Verlassen die Grundfarbe; die Schalterstellung kommt danach wieder.
            button.RegisterCallback<PointerLeaveEvent>(_ => RefreshStatus());
            row.Add(button);
            m_Panel.Add(row);
            return button;
        }

        private static void ApplySwitch(Label button, bool on)
        {
            button.text = on ? "ON" : "OFF";
            button.style.backgroundColor = new StyleColor(on ? s_SwitchOnColor : HudStyle.SlotBackground);
        }

        private Label AddText(string name, string text, Color color, float fontSize)
        {
            Label label = BuildText(name, text, color, fontSize);
            m_Panel.Add(label);
            return label;
        }

        private static Label BuildText(string name, string text, Color color, float fontSize)
        {
            Label label = new(text) { name = name };
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.style.whiteSpace = WhiteSpace.Normal;
            UIFonts.Apply(label, UIFonts.Body);
            return label;
        }
    }
}
