using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Console;
using Riftstorm.Gameplay.Progression;
using Riftstorm.Management.FontManagement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// Spellbook-Overlay: listet die Spieler-Spells aus <c>spells/_templates.json</c>
    /// (<see cref="SpellTemplate.IsPlayerAbility"/>), die der Server ausfuehren kann
    /// (<see cref="SpellEffectSupport.HasSupportedEffect"/>), gruppiert nach
    /// <see cref="SpellTemplate.AbilitiesTab"/>. Jeder Eintrag (<see cref="SpellbookEntryView"/>) zeigt den
    /// Lernstand des lokalen Spielers aus <see cref="PlayerProgression"/>: gelernt mit Rang oder nicht
    /// gelernt (ausgegraut) mit "Learn"-Button, dazu "+" zum Erhoehen des Rangs. Ein gelernter Spell
    /// wird mit gedrueckter linker Maustaste auf einen Slot der <see cref="ActionBarHUD"/> gezogen.
    /// Toggle per Taste aus <see cref="SpellbookConfig.toggleBinding"/> (Default: P).
    /// </summary>
    /// <remarks>
    /// Lernen und Rang-Erhoehen sind Anfragen an den Server
    /// (<see cref="PlayerProgression.RequestLearnSpell"/>, <see cref="PlayerProgression.RequestRaiseSpellRank"/>);
    /// die Anzeige folgt erst dessen Antwort ueber <see cref="PlayerProgression.KnownSpellsChanged"/> und
    /// <see cref="PlayerProgression.ProgressChanged"/>.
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
        private Label m_SkillPointsLabel;
        private readonly List<SpellbookEntryView> m_Entries = new();
        private SpellbookEntryView m_HoveredEntry;

        private InputAction m_ToggleAction;
        private bool m_Visible;

        private UnitStats m_BoundStats;
        private PlayerProgression m_BoundProgression;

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

            UnbindLocalPlayer();
            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Panel = null;
            m_Tooltip = null;
            m_Drag = null;
            m_SkillPointsLabel = null;
            m_Entries.Clear();
            m_HoveredEntry = null;
        }

        private void Update()
        {
            if (m_BoundProgression == null)
            {
                TryBindLocalPlayer();
            }
        }

        /// <summary>Bindet Stats und Progression des lokalen Spielers, sobald NGO ihn gespawnt hat.</summary>
        private void TryBindLocalPlayer()
        {
            NetworkManager nm = NetworkManager.Singleton;
            NetworkObject playerObj = nm != null && nm.IsClient ? nm.LocalClient?.PlayerObject : null;
            if (playerObj == null || !playerObj.TryGetComponent(out PlayerProgression progression))
            {
                return;
            }
            m_BoundStats = playerObj.GetComponent<UnitStats>();
            m_BoundProgression = progression;
            m_BoundProgression.ProgressChanged += RefreshEntries;
            m_BoundProgression.KnownSpellsChanged += RefreshEntries;
            m_BoundProgression.LevelChanged += OnLevelChanged;
            RefreshEntries();
        }

        private void UnbindLocalPlayer()
        {
            if (m_BoundProgression != null)
            {
                m_BoundProgression.ProgressChanged -= RefreshEntries;
                m_BoundProgression.KnownSpellsChanged -= RefreshEntries;
                m_BoundProgression.LevelChanged -= OnLevelChanged;
                m_BoundProgression = null;
            }
            m_BoundStats = null;
        }

        private void OnLevelChanged(int level) => RefreshEntries();

        /// <summary>Lernstand, Raenge, Button-Zustaende und Skill-Punkte aus der Progression des lokalen Spielers.</summary>
        private void RefreshEntries()
        {
            bool hasData = m_BoundProgression != null && m_BoundProgression.HasOwnerData;
            if (m_SkillPointsLabel != null)
            {
                m_SkillPointsLabel.text = hasData
                    ? ProgressionHudText.SkillPoints(m_BoundProgression.UnspentSkillPoints)
                    : string.Empty;
            }
            for (int i = 0; i < m_Entries.Count; i++)
            {
                m_Entries[i].Refresh(m_BoundProgression);
            }
            if (m_HoveredEntry != null)
            {
                ShowTooltip(m_HoveredEntry);
            }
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

            m_SkillPointsLabel = new Label { name = "spellbook-skill-points" };
            m_SkillPointsLabel.style.fontSize = m_Config.sectionFontSize;
            m_SkillPointsLabel.style.color = new StyleColor(HudStyle.AccentGold);
            UIFonts.Apply(m_SkillPointsLabel, UIFonts.Small);
            m_Panel.Add(m_SkillPointsLabel);

            Label hint = new("Drag a learned spell onto the action bar.") { name = "spellbook-hint" };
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
                    grid.Add(BuildEntry(section.Value[i], lastColumn, idleFrame, hoverFrame, pressFrame));
                }
            }
            RefreshEntries();
        }

        /// <summary>Spieler-Spells je Tab, Faehigkeiten vor Allgemein, innerhalb eines Tabs nach Name.</summary>
        private static SortedDictionary<int, List<SpellTemplate>> CollectPlayerSpells()
        {
            SortedDictionary<int, List<SpellTemplate>> byTab =
                new(Comparer<int>.Create((a, b) => b.CompareTo(a)));
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (spell == null || !spell.IsPlayerAbility || !SpellEffectSupport.HasSupportedEffect(spell))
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

        /// <summary>Baut den Eintrag eines Spells und haengt Tooltip, Zieh-Geste und Lern-Aktionen an.</summary>
        private VisualElement BuildEntry(SpellTemplate spell, bool lastColumn,
            Texture2D idleFrame, Texture2D hoverFrame, Texture2D pressFrame)
        {
            SpellbookEntryView entry = new(spell, m_Config, idleFrame, hoverFrame, pressFrame, OnLearnClicked, OnRaiseRankClicked);
            entry.Root.style.marginRight = lastColumn ? 0f : m_Config.slotSpacing;
            entry.Root.RegisterCallback<PointerEnterEvent>(_ => OnEntryHovered(entry));
            entry.Root.RegisterCallback<PointerLeaveEvent>(_ => OnEntryLeft(entry));
            // Nur gelernte Spells lassen sich auf die Action-Bar ziehen.
            m_Drag.Register(entry.Slot, () => entry.IsKnown ? spell.Entry : 0, OnSpellDropped);
            m_Entries.Add(entry);
            return entry.Root;
        }

        /// <summary>"Learn": bittet den Server, den Spell fuer einen Skill-Punkt zu lernen.</summary>
        private void OnLearnClicked(SpellTemplate spell)
        {
            if (m_BoundProgression != null && m_BoundProgression.CheckLearnSpell(spell.Entry) == ProgressionResult.Ok)
            {
                m_BoundProgression.RequestLearnSpell(spell.Entry);
            }
        }

        /// <summary>"+": bittet den Server, den Rang des Spells fuer einen Skill-Punkt zu erhoehen.</summary>
        private void OnRaiseRankClicked(SpellTemplate spell)
        {
            if (m_BoundProgression != null && m_BoundProgression.CheckRaiseSpellRank(spell.Entry) == ProgressionResult.Ok)
            {
                m_BoundProgression.RequestRaiseSpellRank(spell.Entry);
            }
        }

        private void OnSpellDropped(int spellEntry, Vector2 panelPosition)
        {
            if (m_ActionBar != null && m_ActionBar.TryGetSlotAt(panelPosition, out int slotIndex))
            {
                m_ActionBar.AssignSpell(slotIndex, spellEntry);
            }
        }

        private void OnEntryHovered(SpellbookEntryView entry)
        {
            m_HoveredEntry = entry;
            ShowTooltip(entry);
        }

        private void OnEntryLeft(SpellbookEntryView entry)
        {
            if (m_HoveredEntry == entry)
            {
                m_HoveredEntry = null;
            }
            m_Tooltip?.Hide();
        }

        private void ShowTooltip(SpellbookEntryView entry)
        {
            if (m_Tooltip == null)
            {
                return;
            }
            SpellTemplate spell = entry.Spell;
            // Unity-Null-Pruefung: nach einem Disconnect ist die Komponente zerstoert.
            ICombatUnit caster = m_BoundStats != null ? m_BoundStats : null;
            string name = string.IsNullOrWhiteSpace(spell.Name) ? $"#{spell.Entry}" : spell.Name;
            m_Tooltip.Show(
                name,
                SpellbookTooltipText.Meta(spell, caster, m_BoundProgression),
                SpellbookTooltipText.Description(spell, caster, m_BoundProgression),
                entry.Root.worldBound,
                TooltipPlacement.Below);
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
                m_HoveredEntry = null;
                m_Tooltip?.Hide();
            }
        }
    }
}
