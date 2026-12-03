using System;
using System.Collections.Generic;
using Riftstorm.Game.Social;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Social
{
    /// <summary>
    /// Content of the social window: the count of this server, the count of all servers when the
    /// account service told it, and the scrollable list of players (PvP marker, name, level,
    /// map). A press on a row selects it; the selection follows the player through refreshes.
    /// </summary>
    public sealed class SocialWindowView
    {
        /// <summary>Element name of the count line of this server.</summary>
        public const string CountName = "social-count";
        /// <summary>Element name of the count line of all servers.</summary>
        public const string GlobalName = "social-global";
        /// <summary>Element name of the scroll view.</summary>
        public const string ListName = "social-list";
        /// <summary>Element name of the loading / empty line inside the list.</summary>
        public const string StateName = "social-state";
        /// <summary>Element name of every player row.</summary>
        public const string RowName = "social-row";
        /// <summary>Element name of the name label of a row.</summary>
        public const string RowNameLabel = "social-row-name";
        /// <summary>Element name of the level label of a row.</summary>
        public const string RowLevelLabel = "social-row-level";
        /// <summary>Element name of the map label of a row.</summary>
        public const string RowMapLabel = "social-row-map";

        private sealed class Row
        {
            public VisualElement Root;
            public VisualElement Marker;
            public Label Name;
            public Label Level;
            public Label Map;
            public string PlayerName;
            public bool Hovered;
        }

        private readonly SocialWindowConfig m_Config;
        private readonly Func<PvpMode, Texture2D> m_SkullOf;
        private readonly Func<int, string> m_MapNameOf;
        private readonly Label m_Count;
        private readonly Label m_Global;
        private readonly ScrollView m_List;
        private readonly Label m_State;
        private readonly List<Row> m_Rows = new();

        /// <summary>Number of player rows on screen.</summary>
        public int RowCount { get; private set; }

        /// <summary>Name of the selected player; <c>null</c> without a selection.</summary>
        public string SelectedName { get; private set; }

        /// <summary>Builds the content as children of <paramref name="parent"/>; it starts in the loading state.</summary>
        /// <param name="parent">Content area of the window.</param>
        /// <param name="config">Layout of the window.</param>
        /// <param name="skullOf">Skull texture of a PvP mode; <c>null</c> or a <c>null</c> result shows a text marker instead.</param>
        /// <param name="mapNameOf">Name of a map id as the map list has it; <c>null</c> shows every map as unknown.</param>
        public SocialWindowView(VisualElement parent, SocialWindowConfig config,
            Func<PvpMode, Texture2D> skullOf = null, Func<int, string> mapNameOf = null)
        {
            m_Config = config;
            m_SkullOf = skullOf;
            m_MapNameOf = mapNameOf;
            HudWindowStyle style = config.window;

            m_Count = HudWindowFrame.BuildText(SocialHudText.CountLine(0, 0), config.countFontSize, style.Text);
            m_Count.name = CountName;
            parent.Add(m_Count);

            m_Global = HudWindowFrame.BuildText(string.Empty, config.countFontSize, style.MutedText);
            m_Global.name = GlobalName;
            m_Global.style.display = DisplayStyle.None;
            parent.Add(m_Global);

            m_List = HudWindowFrame.BuildScrollView(ListName, style);
            m_List.style.width = config.listWidth;
            m_List.style.height = config.listHeight;
            m_List.style.marginTop = config.countSpacing;
            parent.Add(m_List);

            m_State = HudWindowFrame.BuildText(SocialHudText.Loading, config.rowFontSize, style.MutedText);
            m_State.name = StateName;
            m_List.Add(m_State);
        }

        /// <summary>Shows the loading line instead of players (window opened, no answer yet).</summary>
        public void ShowLoading()
        {
            HideRowsFrom(0);
            m_Count.text = SocialHudText.CountLine(0, 0);
            ShowState(SocialHudText.Loading);
        }

        /// <summary>Shows the players of <paramref name="roster"/> in its order and the count line.</summary>
        /// <param name="roster">Answer of the server.</param>
        public void Show(in RosterMessage roster)
        {
            int count = roster.Count;
            m_Count.text = SocialHudText.CountLine(count, roster.Total);
            for (int index = 0; index < count; index++)
            {
                if (index == m_Rows.Count)
                {
                    m_Rows.Add(BuildRow(index));
                }
                Fill(m_Rows[index], roster.Entries[index]);
            }
            HideRowsFrom(count);
            if (count == 0)
            {
                ShowState(SocialHudText.Empty);
            }
            else
            {
                m_State.style.display = DisplayStyle.None;
            }
        }

        /// <summary>Shows the count of all servers below the count of this server.</summary>
        /// <param name="online">Players online on all servers.</param>
        public void SetGlobalCount(int online)
        {
            m_Global.text = SocialHudText.GlobalLine(online);
            m_Global.style.display = DisplayStyle.Flex;
        }

        /// <summary>Hides the count of all servers (no account login, or the account service did not answer).</summary>
        public void ClearGlobalCount()
        {
            m_Global.style.display = DisplayStyle.None;
        }

        /// <summary>Selects the player of a row; an index without a row clears the selection.</summary>
        /// <param name="index">Row index in the shown order.</param>
        public void Select(int index)
        {
            SelectedName = index >= 0 && index < RowCount ? m_Rows[index].PlayerName : null;
            for (int row = 0; row < RowCount; row++)
            {
                ApplyBackground(m_Rows[row]);
            }
        }

        private void ShowState(string text)
        {
            m_State.text = text;
            m_State.style.display = DisplayStyle.Flex;
        }

        private void HideRowsFrom(int first)
        {
            RowCount = first;
            for (int index = first; index < m_Rows.Count; index++)
            {
                m_Rows[index].Root.style.display = DisplayStyle.None;
            }
        }

        private Row BuildRow(int index)
        {
            HudWindowStyle style = m_Config.window;
            Row row = new() { Root = new VisualElement { name = RowName } };
            row.Root.style.flexDirection = FlexDirection.Row;
            row.Root.style.alignItems = Align.Center;
            row.Root.style.flexShrink = 0f;
            row.Root.style.height = m_Config.rowHeight;
            row.Root.style.marginRight = HudWindowFrame.ScrollerReserve;
            row.Root.style.paddingLeft = m_Config.columnSpacing * 0.5f;

            row.Marker = new VisualElement { name = "social-row-marker", pickingMode = PickingMode.Ignore };
            row.Marker.style.width = m_Config.markerSize;
            row.Marker.style.height = m_Config.markerSize;
            row.Marker.style.flexShrink = 0f;
            row.Marker.style.marginRight = m_Config.columnSpacing;
            row.Root.Add(row.Marker);

            row.Name = HudWindowFrame.BuildText(string.Empty, m_Config.rowFontSize, style.Text);
            row.Name.name = RowNameLabel;
            row.Name.style.flexGrow = 1f;
            row.Name.style.flexShrink = 1f;
            row.Name.style.overflow = Overflow.Hidden;
            row.Root.Add(row.Name);

            row.Level = BuildColumn(RowLevelLabel, m_Config.levelWidth, style.Text);
            row.Root.Add(row.Level);
            row.Map = BuildColumn(RowMapLabel, m_Config.mapWidth, style.MutedText);
            row.Root.Add(row.Map);

            row.Root.RegisterCallback<PointerDownEvent>(_ => Select(index));
            row.Root.RegisterCallback<PointerEnterEvent>(_ => SetHovered(row, true));
            row.Root.RegisterCallback<PointerLeaveEvent>(_ => SetHovered(row, false));
            m_List.Add(row.Root);
            return row;
        }

        private Label BuildColumn(string name, float width, Color color)
        {
            Label label = HudWindowFrame.BuildText(string.Empty, m_Config.rowFontSize, color);
            label.name = name;
            label.style.width = width;
            label.style.flexShrink = 0f;
            label.style.marginLeft = m_Config.columnSpacing;
            label.style.overflow = Overflow.Hidden;
            return label;
        }

        private void Fill(Row row, in RosterEntry entry)
        {
            HudWindowStyle style = m_Config.window;
            row.PlayerName = entry.Name.ToString();
            Texture2D skull = m_SkullOf != null ? m_SkullOf(entry.Mode) : null;
            row.Marker.style.backgroundImage = skull != null ? new StyleBackground(skull) : new StyleBackground(StyleKeyword.None);

            string name = SocialHudText.RowName(entry);
            string marker = skull == null ? SocialHudText.ModeMarker(entry) : string.Empty;
            row.Name.text = marker.Length == 0 ? name : name + " " + marker;
            row.Name.style.color = new StyleColor(entry.IsSelf ? style.Accent : entry.IsGm ? m_Config.GmName : style.Text);
            row.Level.text = SocialHudText.RowLevel(entry);
            row.Map.text = SocialHudText.RowMap(entry, m_MapNameOf);
            row.Root.style.display = DisplayStyle.Flex;
            ApplyBackground(row);
        }

        private void SetHovered(Row row, bool hovered)
        {
            row.Hovered = hovered;
            ApplyBackground(row);
        }

        private void ApplyBackground(Row row)
        {
            bool selected = SelectedName != null && row.PlayerName == SelectedName;
            Color color = selected ? m_Config.SelectedRow : row.Hovered ? m_Config.window.SlotHover : Color.clear;
            row.Root.style.backgroundColor = new StyleColor(color);
        }
    }
}
