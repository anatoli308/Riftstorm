using Riftstorm.Core.Settings;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.ActionBar;
using Riftstorm.Game.UI.Inventory;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Action-Bar-HUD des lokalen Spielers: die untere Bar (Zahlenreihe, Maus-Slot und Slot am linken Ende, darin die
    /// XP-Bar) und die vertikale Bar am rechten Bildrand. Diese Klasse setzt nur zusammen: die Bars
    /// baut <see cref="ActionBarView"/>, einen Slot zeigt <see cref="ActionSlotView"/>, Cooldowns
    /// und Slot-Zustaende haelt <see cref="ActionBarSlotUpdater"/> aktuell, die Belegung gehoert
    /// <see cref="PlayerSpellInput"/>.
    /// <para>
    /// Bedienung: Linksklick loest einen Slot aus wie seine Taste. Ziehen tauscht zwei Slots (auch
    /// ueber die Bars hinweg), Loslassen neben den Bars leert den Slot; gezogen wird nur bei offener
    /// Sperre oder mit Shift (<see cref="ActionBarSettings"/>). Spellbook und Inventar legen ueber
    /// <see cref="TryGetSlotAt"/> + <see cref="Assign"/> ab.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class ActionBarHUD : MonoBehaviour
    {
        private const string LockedText = "L";
        private const string UnlockedText = "U";
        private const string LockedHint = "Action bars are locked. Hold Shift to drag a slot.";
        private const string UnlockedHint = "Action bars are unlocked. Drag slots to rearrange them, click to lock.";

        private UIDocument m_Document;
        private VisualElement m_Root;
        private ActionBarView m_BottomBar;
        private ActionBarView m_RightBar;
        private ActionSlotView[] m_Slots;
        private ActionBarSlotUpdater m_Updater;
        private TooltipPanel m_Tooltip;
        private ItemIconDrag m_Drag;
        private ExperienceBarView m_ExperienceBar;
        private Label m_LockButton;
        private DisplaySettings m_Display;
        private readonly ItemTooltipSource m_ItemTooltip = new();

        private PlayerSpellInput m_BoundInput;
        private PlayerProgression m_BoundProgression;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            m_Display = ServiceLocator.Get<DisplaySettings>();
            BuildVisualTree();
            GameInput.Bindings.Changed += RefreshKeyLabels;
        }

        private void OnDisable()
        {
            GameInput.Bindings.Changed -= RefreshKeyLabels;
            Unbind();
            m_Drag?.Cancel();
            m_ExperienceBar = null;
            m_BottomBar = null;
            m_RightBar = null;
            m_Slots = null;
            m_Updater = null;
            m_Tooltip = null;
            m_Drag = null;
            m_LockButton = null;
        }

        /// <summary>Liefert den Slot unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste.</summary>
        /// <param name="panelPosition">Position in Panel-Koordinaten.</param>
        /// <param name="slot">Bar und Index des Slots.</param>
        public bool TryGetSlotAt(Vector2 panelPosition, out ActionSlotRef slot)
        {
            if (m_BottomBar != null
                && (m_BottomBar.TryGetSlotAt(panelPosition, out ActionSlotView view)
                    || m_RightBar.TryGetSlotAt(panelPosition, out view)))
            {
                slot = view.Slot;
                return true;
            }
            slot = default;
            return false;
        }

        /// <summary>Belegt einen Slot des lokalen Spielers mit einer Faehigkeit oder einem Item (leer leert ihn).</summary>
        /// <param name="slot">Slot einer der beiden Bars.</param>
        /// <param name="content">Neue Belegung.</param>
        /// <returns><c>true</c>, wenn sich die Belegung geaendert hat.</returns>
        public bool Assign(ActionSlotRef slot, ActionSlotContent content)
        {
            return m_BoundInput != null && m_BoundInput.SetSlot(slot, content);
        }

        private void Update()
        {
            if (m_Slots == null)
            {
                return;
            }
            if (m_BoundInput == null)
            {
                TryBindLocalPlayer();
            }
            m_RightBar.SetVisible(m_Display == null || m_Display.ShowRightActionBar);
            m_Updater.Tick(Time.unscaledTime);
        }

        private void BuildVisualTree()
        {
            m_Root = m_Document.rootVisualElement;
            if (m_Root == null)
            {
                return;
            }
            m_Root.Clear();
            m_Root.pickingMode = PickingMode.Ignore;

            HudConfig config = HudConfigLoader.Load();
            ActionBarTextures textures = new()
            {
                Base = HudConfigLoader.LoadTextureOrNull(config.actionBarBaseTexture),
                SlotIdle = HudConfigLoader.LoadTextureOrNull(config.actionSlotIconIdleTexture),
                SlotHover = HudConfigLoader.LoadTextureOrNull(config.actionSlotIconHoverTexture),
                SlotPress = HudConfigLoader.LoadTextureOrNull(config.actionSlotIconPressTexture),
            };
            string itemIconKeyPrefix = InventoryConfigLoader.Load().itemIconKeyPrefix;

            m_BottomBar = new ActionBarView(m_Root, ActionBarLayout.Bottom(config), textures, itemIconKeyPrefix, config.actionSlotCountFontSize);
            // Die XP-Bar liegt in der Basis-Textur, unter der Slot-Reihe.
            m_ExperienceBar = new ExperienceBarView(m_BottomBar.Root, config,
                HudConfigLoader.LoadTextureOrNull(config.actionBarXpFillTexture));
            m_BottomBar.SlotRun.BringToFront();
            m_RightBar = new ActionBarView(m_Root, ActionBarLayout.Right(config), textures, itemIconKeyPrefix, config.actionSlotCountFontSize);

            m_Slots = new ActionSlotView[ActionBarLoadout.TotalSlotCount];
            m_BottomBar.Slots.CopyTo(m_Slots, 0);
            m_RightBar.Slots.CopyTo(m_Slots, m_BottomBar.Slots.Length);
            m_Updater = new ActionBarSlotUpdater(m_Slots, config.actionSlotStateInterval);

            // Tooltip und Zieh-Icon zuletzt: sie liegen ueber beiden Bars.
            m_Tooltip = new TooltipPanel(m_Root);
            m_ExperienceBar.SetTooltip(m_Tooltip);
            m_Drag = new ItemIconDrag(m_Root, config.actionBarBottomSlotSize);
            for (int index = 0; index < m_Slots.Length; index++)
            {
                RegisterSlot(m_Slots[index]);
            }
            BuildLockButton(config);
            RefreshKeyLabels();
        }

        private void RegisterSlot(ActionSlotView view)
        {
            m_Drag.Register(view.Root,
                hasItem: () => !view.Content.IsEmpty,
                getIcon: () => view.Icon,
                onClicked: () => OnSlotClicked(view),
                onRightClicked: null,
                onDropped: (position, _) => OnSlotDropped(view, position),
                canDrag: shiftHeld => ActionBarDragRules.CanDrag(ActionBarSettings.Locked, shiftHeld));
            view.Root.RegisterCallback<MouseEnterEvent>(_ => ShowSlotTooltip(view));
            view.Root.RegisterCallback<MouseLeaveEvent>(_ => m_Tooltip?.Hide());
        }

        /// <summary>Kleiner Umschalter rechts neben dem Maus-Slot der unteren Bar.</summary>
        private void BuildLockButton(HudConfig config)
        {
            ActionSlotView lastSlot = m_BottomBar.Slots[PlayerSpellInput.MouseSlotIndex];
            m_LockButton = HudStyle.BuildSmallButton(string.Empty, config.actionBarLockButtonWidth,
                config.actionBarLockButtonHeight, config.actionBarLockButtonFontSize);
            m_LockButton.name = "action-bar-lock";
            m_LockButton.style.position = Position.Absolute;
            m_LockButton.style.left = lastSlot.Root.style.left.value.value + config.actionBarBottomSlotSize + config.actionBarLockButtonGap;
            m_LockButton.style.top = Mathf.Round((config.actionBarBottomSlotSize - config.actionBarLockButtonHeight) * 0.5f);
            m_LockButton.RegisterCallback<ClickEvent>(_ =>
            {
                ActionBarSettings.Locked = !ActionBarSettings.Locked;
                RefreshLockButton();
                ShowLockTooltip();
            });
            m_LockButton.RegisterCallback<MouseEnterEvent>(_ => ShowLockTooltip());
            m_LockButton.RegisterCallback<MouseLeaveEvent>(_ => m_Tooltip?.Hide());
            m_BottomBar.SlotRun.Add(m_LockButton);
            RefreshLockButton();
        }

        private void RefreshLockButton()
        {
            bool locked = ActionBarSettings.Locked;
            m_LockButton.text = locked ? LockedText : UnlockedText;
            m_LockButton.style.opacity = locked ? 1f : HudStyle.DisabledOpacity;
        }

        private void ShowLockTooltip()
        {
            bool locked = ActionBarSettings.Locked;
            m_Tooltip?.Show(locked ? "Locked" : "Unlocked", string.Empty, locked ? LockedHint : UnlockedHint,
                m_LockButton.worldBound, TooltipPlacement.Above);
        }

        /// <summary>Schreibt die aktuelle Taste jedes Slots (Kurzform, z. B. "1", "S-1", "RMB") und des XP-Hinweises.</summary>
        private void RefreshKeyLabels()
        {
            if (m_Slots == null)
            {
                return;
            }
            KeyBindingStore bindings = GameInput.Bindings;
            for (int index = 0; index < m_Slots.Length; index++)
            {
                ActionSlotView view = m_Slots[index];
                view.SetBindingLabel(InputChordText.ToShortLabel(bindings.GetShown(GameActions.ActionBarSlot(view.Slot))));
            }
            m_ExperienceBar?.Refresh();
        }

        private void TryBindLocalPlayer()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsClient)
            {
                return;
            }
            NetworkObject player = networkManager.LocalClient?.PlayerObject;
            if (player == null)
            {
                return;
            }
            PlayerSpellInput input = player.GetComponentInChildren<PlayerSpellInput>();
            UnitStats stats = player.GetComponentInChildren<UnitStats>();
            if (input == null || stats == null)
            {
                return;
            }
            m_BoundInput = input;
            m_BoundInput.SlotChanged += OnSlotChanged;
            m_BoundInput.SlotTriggered += OnSlotTriggered;
            m_BoundProgression = player.GetComponent<PlayerProgression>();
            m_ExperienceBar?.Bind(m_BoundProgression);
            m_ItemTooltip.Bind(player);
            m_Updater.Bind(player, stats);
            for (int index = 0; index < m_Slots.Length; index++)
            {
                m_Slots[index].SetContent(m_BoundInput.GetSlot(m_Slots[index].Slot));
            }
        }

        private void Unbind()
        {
            if (m_BoundInput != null)
            {
                m_BoundInput.SlotChanged -= OnSlotChanged;
                m_BoundInput.SlotTriggered -= OnSlotTriggered;
            }
            m_BoundInput = null;
            m_BoundProgression = null;
            m_ExperienceBar?.Unbind();
            m_ItemTooltip.Bind(null);
            m_Updater?.Unbind();
        }

        private ActionSlotView ViewOf(ActionSlotRef slot)
        {
            ActionBarView bar = slot.Bar == ActionBarId.Right ? m_RightBar : m_BottomBar;
            return bar != null && slot.Index >= 0 && slot.Index < bar.Slots.Length ? bar.Slots[slot.Index] : null;
        }

        private void OnSlotChanged(ActionSlotRef slot)
        {
            ActionSlotView view = ViewOf(slot);
            if (view != null)
            {
                view.SetContent(m_BoundInput.GetSlot(slot));
                m_Updater.RequestStateRefresh();
            }
        }

        private void OnSlotTriggered(ActionSlotRef slot)
        {
            ViewOf(slot)?.Flash(Time.unscaledTime);
        }

        private void OnSlotClicked(ActionSlotView view)
        {
            if (m_BoundInput != null)
            {
                m_BoundInput.TriggerSlot(view.Slot, SlotPressSource.HudClick);
            }
        }

        /// <summary>Ende einer Zieh-Geste aus einem Slot: auf einem anderen Slot tauschen, sonst leeren.</summary>
        private void OnSlotDropped(ActionSlotView source, Vector2 panelPosition)
        {
            if (m_BoundInput == null)
            {
                return;
            }
            if (TryGetSlotAt(panelPosition, out ActionSlotRef target))
            {
                m_BoundInput.SwapSlots(source.Slot, target);
                return;
            }
            m_BoundInput.SetSlot(source.Slot, ActionSlotContent.Empty);
        }

        private void ShowSlotTooltip(ActionSlotView view)
        {
            if (m_Tooltip == null || view.Content.IsEmpty)
            {
                return;
            }
            string key = InputChordText.ToDisplay(GameInput.Bindings.GetShown(GameActions.ActionBarSlot(view.Slot)));
            if (view.Content.IsItem)
            {
                ShowItemTooltip(view, key);
                return;
            }
            SpellTemplate spell = view.Spell;
            if (spell == null)
            {
                return;
            }
            ICombatUnit caster = m_Updater.Caster;
            int rank = m_BoundProgression != null ? m_BoundProgression.GetSpellRank(spell.Entry) : 0;
            int highestRank = m_BoundProgression != null ? m_BoundProgression.GetMaxSpellRank(spell.Entry) : 0;
            m_Tooltip.Show(
                ActionBarTooltipText.AbilityName(spell.Name, spell.Entry, rank, highestRank),
                ActionBarTooltipText.WithKey(TooltipPanel.BuildSpellMeta(spell, caster), key),
                TooltipPanel.GetSpellDescription(spell, caster),
                view.Root.worldBound,
                TooltipPlacement.Above);
        }

        /// <summary>Tooltip des ersten Stapels; ohne Stapel nur Name und Anzahl.</summary>
        private void ShowItemTooltip(ActionSlotView view, string key)
        {
            PlayerInventory inventory = m_Updater.Inventory;
            int firstSlot = inventory != null
                ? InventoryItemCounts.FirstSlotOf(inventory.GetSlot, inventory.Count, view.Content.Id)
                : InventoryItemCounts.NoSlot;
            if (firstSlot != InventoryItemCounts.NoSlot)
            {
                InventoryItem item = inventory.GetSlot(firstSlot);
                m_ItemTooltip.Show(m_Tooltip, item.Instance, view.ItemCount, view.Root.worldBound);
                return;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(view.Content.Id);
            m_Tooltip.Show(template != null ? template.Name : string.Empty,
                ActionBarTooltipText.WithKey(ActionBarTooltipText.NoneInInventory, key), string.Empty,
                view.Root.worldBound, TooltipPlacement.Above);
        }
    }
}
