using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Console;
using Riftstorm.Management.FontManagement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// Spellbook-Overlay: listet alle Spieler-Spells aus <c>spells/_templates.json</c>
    /// (<see cref="SpellTemplate.IsPlayerAbility"/>), gruppiert nach
    /// <see cref="SpellTemplate.AbilitiesTab"/>. Ein Spell wird mit gedrueckter linker
    /// Maustaste auf einen Slot der <see cref="ActionBarHUD"/> gezogen. Toggle per
    /// Taste aus <see cref="SpellbookConfig.toggleBinding"/> (Default: P).
    /// </summary>
    /// <remarks>
    /// Es gibt kein Lern-System: jeder Spieler sieht alle Spieler-Spells. Ob ein
    /// Cast zulaessig ist, entscheidet weiterhin der Server.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class SpellbookHUD : MonoBehaviour
    {
        private const int GeneralTab = 0;

        [Tooltip("Action-Bar, auf deren Slots Spells gezogen werden.")]
        [SerializeField] private ActionBarHUD m_ActionBar;

        private UIDocument m_Document;
        private SpellbookConfig m_Config;

        private VisualElement m_Root;
        private VisualElement m_Panel;
        private TooltipPanel m_Tooltip;
        private SpellIconDrag m_Drag;

        private InputAction m_ToggleAction;
        private bool m_Visible;

        private UnitStats m_BoundStats;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = SpellbookConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            ApplyVisibility(false);

            m_ToggleAction = new(name: "SpellbookToggle", type: InputActionType.Button, binding: m_Config.toggleBinding);
            m_ToggleAction.performed += OnToggleSpellbook;
            m_ToggleAction.Enable();
        }

        private void OnDisable()
        {
            if (m_ToggleAction != null)
            {
                m_ToggleAction.performed -= OnToggleSpellbook;
                m_ToggleAction.Disable();
                m_ToggleAction.Dispose();
                m_ToggleAction = null;
            }

            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Panel = null;
            m_Tooltip = null;
            m_Drag = null;
            m_BoundStats = null;
        }

        private void BuildVisualTree()
        {
            VisualElement docRoot = m_Document.rootVisualElement;
            if (docRoot == null)
            {
                Debug.LogWarning("[SpellbookHUD] UIDocument hat kein rootVisualElement.");
                return;
            }

            m_Root = new() { name = "spellbook-hud-root" };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0;
            m_Root.style.right = 0;
            m_Root.style.top = 0;
            m_Root.style.bottom = 0;
            m_Root.pickingMode = PickingMode.Ignore;
            docRoot.Add(m_Root);

            float gridWidth = m_Config.columns * m_Config.slotSize + (m_Config.columns - 1) * m_Config.slotSpacing;

            m_Panel = new() { name = "spellbook-panel" };
            m_Panel.style.position = Position.Absolute;
            m_Panel.style.left = m_Config.anchorLeft;
            m_Panel.style.top = m_Config.anchorTop;
            m_Panel.style.height = m_Config.panelHeight;
            m_Panel.style.paddingLeft = m_Config.padding;
            m_Panel.style.paddingRight = m_Config.padding;
            m_Panel.style.paddingTop = m_Config.padding;
            m_Panel.style.paddingBottom = m_Config.padding;
            m_Panel.style.backgroundColor = new StyleColor(HudStyle.PanelBackground);
            HudStyle.ApplyBorder(m_Panel, HudStyle.AccentGold, 1f);
            m_Root.Add(m_Panel);

            Label title = new("Spellbook") { name = "spellbook-title" };
            title.style.fontSize = m_Config.titleFontSize;
            title.style.color = new StyleColor(HudStyle.AccentGold);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            UIFonts.Apply(title, UIFonts.Heading);
            m_Panel.Add(title);

            Label hint = new("Drag a spell onto the action bar.") { name = "spellbook-hint" };
            hint.style.fontSize = m_Config.sectionFontSize;
            hint.style.color = new StyleColor(new Color(0.7f, 0.7f, 0.72f, 1f));
            hint.style.marginBottom = m_Config.slotSpacing;
            UIFonts.Apply(hint, UIFonts.Small);
            m_Panel.Add(hint);

            ScrollView list = new(ScrollViewMode.Vertical) { name = "spellbook-list" };
            list.style.flexGrow = 1f;
            list.style.width = gridWidth + 18f; // Platz fuer den vertikalen Scroller.
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            m_Panel.Add(list);

            // Tooltip und Geister-Icon nach dem Panel, damit sie darueber liegen.
            m_Tooltip = new(m_Root);
            m_Drag = new(m_Root, m_Config.slotSize);

            Texture2D idleFrame = SpellbookConfigLoader.LoadTextureOrNull(m_Config.slotIdleTexture);
            Texture2D hoverFrame = SpellbookConfigLoader.LoadTextureOrNull(m_Config.slotHoverTexture);
            Texture2D pressFrame = SpellbookConfigLoader.LoadTextureOrNull(m_Config.slotPressTexture);

            foreach (KeyValuePair<int, List<SpellTemplate>> section in CollectPlayerSpells())
            {
                Label header = new(section.Key == GeneralTab ? "General" : "Abilities");
                header.style.fontSize = m_Config.sectionFontSize;
                header.style.color = Color.white;
                header.style.marginTop = m_Config.slotSpacing;
                header.style.marginBottom = m_Config.slotSpacing;
                UIFonts.Apply(header, UIFonts.Small);
                list.Add(header);

                VisualElement grid = new();
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.width = gridWidth;
                list.Add(grid);

                for (int i = 0; i < section.Value.Count; i++)
                {
                    bool lastColumn = i % m_Config.columns == m_Config.columns - 1;
                    grid.Add(BuildSpellSlot(section.Value[i], lastColumn, idleFrame, hoverFrame, pressFrame));
                }
            }
        }

        /// <summary>Spieler-Spells je Tab, Faehigkeiten vor Allgemein, innerhalb eines Tabs nach Name.</summary>
        private static SortedDictionary<int, List<SpellTemplate>> CollectPlayerSpells()
        {
            SortedDictionary<int, List<SpellTemplate>> byTab =
                new(Comparer<int>.Create((a, b) => b.CompareTo(a)));
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (spell == null || !spell.IsPlayerAbility)
                {
                    continue;
                }
                int tab = spell.AbilitiesTab.Value;
                if (!byTab.TryGetValue(tab, out List<SpellTemplate> spells))
                {
                    spells = new List<SpellTemplate>();
                    byTab[tab] = spells;
                }
                spells.Add(spell);
            }
            foreach (List<SpellTemplate> spells in byTab.Values)
            {
                spells.Sort((a, b) =>
                {
                    int byName = string.CompareOrdinal(a.Name, b.Name);
                    return byName != 0 ? byName : a.Entry.CompareTo(b.Entry);
                });
            }
            return byTab;
        }

        private VisualElement BuildSpellSlot(SpellTemplate spell, bool lastColumn,
            Texture2D idleFrame, Texture2D hoverFrame, Texture2D pressFrame)
        {
            VisualElement slot = HudStyle.BuildTexturedActionSlot(m_Config.slotSize, keyBind: null, idleFrame, hoverFrame, pressFrame);
            slot.style.marginRight = lastColumn ? 0f : m_Config.slotSpacing;
            slot.style.marginBottom = m_Config.slotSpacing;

            VisualElement icon = new() { name = "spellbook-slot-icon" };
            icon.style.position = Position.Absolute;
            icon.style.left = 0;
            icon.style.right = 0;
            icon.style.top = 0;
            icon.style.bottom = 0;
            icon.pickingMode = PickingMode.Ignore;
            Texture2D iconTexture = SpellIcons.LoadOrNull(spell);
            if (iconTexture != null)
            {
                icon.style.backgroundImage = new StyleBackground(iconTexture);
            }
            else
            {
                icon.style.backgroundColor = new StyleColor(HudStyle.SlotBackground);
            }
            slot.Insert(0, icon);

            int spellEntry = spell.Entry;
            slot.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(spell, slot));
            slot.RegisterCallback<PointerLeaveEvent>(_ => m_Tooltip?.Hide());
            m_Drag.Register(slot, () => spellEntry, OnSpellDropped);
            return slot;
        }

        private void OnSpellDropped(int spellEntry, Vector2 panelPosition)
        {
            if (m_ActionBar != null && m_ActionBar.TryGetSlotAt(panelPosition, out int slotIndex))
            {
                m_ActionBar.AssignSpell(slotIndex, spellEntry);
            }
        }

        private void ShowTooltip(SpellTemplate spell, VisualElement slot)
        {
            if (m_Tooltip == null)
            {
                return;
            }
            ICombatUnit caster = ResolveLocalCaster();
            string name = string.IsNullOrWhiteSpace(spell.Name) ? $"#{spell.Entry}" : spell.Name;
            m_Tooltip.Show(
                name,
                TooltipPanel.BuildSpellMeta(spell, caster),
                TooltipPanel.GetSpellDescription(spell, caster),
                slot.worldBound,
                TooltipPlacement.Below);
        }

        /// <summary>Lokaler Spieler fuer Tooltip-Werte; <c>null</c>, solange er nicht gespawnt ist.</summary>
        private ICombatUnit ResolveLocalCaster()
        {
            if (m_BoundStats == null)
            {
                NetworkManager nm = NetworkManager.Singleton;
                NetworkObject playerObj = nm != null && nm.IsClient ? nm.LocalClient?.PlayerObject : null;
                if (playerObj != null)
                {
                    m_BoundStats = playerObj.GetComponent<UnitStats>();
                }
            }
            return m_BoundStats;
        }

        private void OnToggleSpellbook(InputAction.CallbackContext _)
        {
            if (ChatFocusState.IsTyping)
            {
                return;
            }
            ApplyVisibility(!m_Visible);
        }

        private void ApplyVisibility(bool visible)
        {
            m_Visible = visible;
            if (m_Panel != null)
            {
                m_Panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!visible)
            {
                m_Tooltip?.Hide();
            }
        }
    }
}
