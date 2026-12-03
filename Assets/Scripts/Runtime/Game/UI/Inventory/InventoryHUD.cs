using System.Collections.Generic;
using System.Globalization;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// UIToolkit-HUD fuer das Spieler-Inventar: Fensterrahmen (<see cref="HudWindowFrame"/>),
    /// Taschenleiste (<see cref="InventoryBagBar"/>), Slot-Grid in Abschnitten
    /// (<see cref="InventoryGridView"/>) und Fusszeile mit Gold und Slot-Zaehler.
    /// Zeigt den replizierten <see cref="PlayerInventory"/>-State des lokalen Spielers; Toggle via I-Taste.
    /// </summary>
    /// <remarks>
    /// Der lokale Spieler wird in <see cref="Update"/> nach-gebunden, sobald NGO ein
    /// <c>PlayerObject</c> geliefert hat. Maus: Linksklick ruestet aus, Rechtsklick benutzt, Ziehen
    /// verschiebt, ruestet aus oder laesst fallen (<see cref="ItemIconDrag"/>, <see cref="ItemDropRouter"/>).
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class InventoryHUD : MonoBehaviour
    {
        private const string k_RootName = "inventory-hud-root";
        private const string k_PanelName = "inventory-panel";
        private const string k_Title = "Inventory";
        private const string k_BackpackName = "Backpack";
        private const string k_UnknownBagName = "Bag";
        private const int k_NoSlot = -1;

        private UIDocument m_Document;
        private InventoryConfig m_Config;

        private VisualElement m_Root;
        private HudWindowFrame m_Frame;
        private InventoryBagBar m_BagBar;
        private InventoryGridView m_Grid;
        private Label m_GoldLabel;
        private Label m_SlotsLabel;

        private PlayerInventory m_BoundInventory;
        private PlayerBags m_BoundBags;
        private PlayerWallet m_BoundWallet;

        /// <summary>Geteiltes Tooltip-Overlay; eine Instanz fuer alle Slots.</summary>
        private TooltipPanel m_Tooltip;

        private readonly ItemTooltipSource m_TooltipSource = new();
        private readonly ItemDropRouter m_Router = new();
        private readonly List<InventorySection> m_Sections = new();
        private int[] m_BagSizes = System.Array.Empty<int>();
        private ItemIconDrag m_Drag;

        /// <summary>Index des aktuell gehoverten Slots oder -1.</summary>
        private int m_HoveredSlot = k_NoSlot;

        /// <summary>Taschen oder Kapazitaet haben sich geaendert; das Grid wird im naechsten Update einmal neu gelegt.</summary>
        private bool m_LayoutDirty;

        private bool Visible => m_Frame != null && m_Frame.Visible;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = InventoryConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            ApplyVisibility(false); // Inventar startet versteckt.
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => Visible, () => ApplyVisibility(false));
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            UnbindLocalPlayer();

            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Frame = null;
            m_BagBar = null;
            m_Grid = null;
            m_GoldLabel = null;
            m_SlotsLabel = null;
            m_Tooltip = null;
            m_Drag = null;
            m_HoveredSlot = k_NoSlot;
        }

        /// <summary>Liefert den Slot unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste; nur bei offenem Fenster.</summary>
        public bool TryGetSlotAt(Vector2 panelPosition, out int slotIndex)
        {
            slotIndex = k_NoSlot;
            return Visible && m_BoundInventory != null && m_Grid != null && m_Grid.TryGetSlotAt(panelPosition, out slotIndex);
        }

        /// <summary>Zeigt das Fenster, z. B. wenn ein Haendler-Fenster aufgeht.</summary>
        public void Open() => ApplyVisibility(true);

        /// <summary>Liefert den Taschenplatz unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste; nur bei offenem Fenster.</summary>
        public bool TryGetBagSlotAt(Vector2 panelPosition, out int bagSlot)
        {
            bagSlot = k_NoSlot;
            return Visible && m_BagBar != null && m_BagBar.TryGetBagSlotAt(panelPosition, out bagSlot);
        }

        private void Update()
        {
            if (GameInput.WasPressed(GameActions.ToggleInventory))
            {
                ApplyVisibility(!Visible);
            }
            if (m_BoundInventory == null)
            {
                TryBindLocalPlayer();
            }
            else if (m_LayoutDirty)
            {
                RebuildLayout();
            }
        }

        // ---------------------------------------------------------------------
        // Build
        // ---------------------------------------------------------------------

        private void BuildVisualTree()
        {
            VisualElement docRoot = m_Document.rootVisualElement;
            if (docRoot == null)
            {
                Debug.LogWarning("[InventoryHUD] UIDocument hat kein rootVisualElement.");
                return;
            }

            // Fullscreen-Root als Anker (Ignore, damit HUDs/Welt daneben klickbar bleiben).
            m_Root = new() { name = k_RootName };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0;
            m_Root.style.right = 0;
            m_Root.style.top = 0;
            m_Root.style.bottom = 0;
            m_Root.pickingMode = PickingMode.Ignore;
            docRoot.Add(m_Root);

            m_Frame = new(m_Root, k_PanelName, k_Title, m_Config.window, () => ApplyVisibility(false));
            m_Frame.Root.style.right = m_Config.anchorRight;
            m_Frame.Root.style.top = m_Config.anchorTop;

            // Geister-Icon und Tooltip nach dem Fenster, damit sie darueber liegen.
            m_Drag = new(m_Root, m_Config.slotSize);
            m_Tooltip = new(m_Root);

            m_BagBar = new(m_Frame.Content, m_Config, m_Drag, m_Router, m_Tooltip, m_TooltipSource);
            m_Grid = new(m_Frame.Content, m_Config, m_Drag, m_Router, ShowSlotTooltip, HideSlotTooltip);
            BuildFooter();
        }

        private void BuildFooter()
        {
            HudWindowStyle style = m_Config.window;
            VisualElement footer = new() { name = "inventory-footer" };
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.flexShrink = 0f;
            footer.style.marginTop = m_Config.footerSpacing;
            footer.style.height = Mathf.Max(m_Config.goldIconSize, m_Config.goldFontSize);
            m_Frame.Content.Add(footer);

            Texture2D coin = InventoryConfigLoader.LoadTextureOrNull(m_Config.goldIconTexture);
            if (coin != null)
            {
                VisualElement icon = new() { name = "inventory-gold-icon" };
                icon.style.width = m_Config.goldIconSize;
                icon.style.height = m_Config.goldIconSize;
                icon.style.marginRight = m_Config.goldIconSpacing;
                icon.style.backgroundImage = new StyleBackground(coin);
                icon.pickingMode = PickingMode.Ignore;
                footer.Add(icon);
            }

            m_GoldLabel = HudWindowFrame.BuildText("0", m_Config.goldFontSize, style.Accent);
            m_GoldLabel.name = "inventory-gold";
            m_GoldLabel.style.flexGrow = 1f;
            m_GoldLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            footer.Add(m_GoldLabel);

            m_SlotsLabel = HudWindowFrame.BuildText(string.Empty, m_Config.goldFontSize, style.Text);
            m_SlotsLabel.name = "inventory-slots-used";
            m_SlotsLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            footer.Add(m_SlotsLabel);
        }

        // ---------------------------------------------------------------------
        // Local-Player-Binding
        // ---------------------------------------------------------------------

        private void TryBindLocalPlayer()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient || m_Grid == null)
            {
                return;
            }
            NetworkObject playerObj = nm.LocalClient?.PlayerObject;
            if (playerObj == null)
            {
                return;
            }
            PlayerInventory inventory = playerObj.GetComponent<PlayerInventory>()
                ?? playerObj.GetComponentInChildren<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            m_BoundInventory = inventory;
            m_TooltipSource.Bind(playerObj);
            m_Router.Bind(playerObj);
            m_BoundInventory.SlotChanged += OnSlotChanged;
            m_BoundBags = playerObj.GetComponent<PlayerBags>();
            if (m_BoundBags != null)
            {
                m_BoundBags.CapacityChanged += OnBagsOrCapacityChanged;
                m_BoundBags.BagsChanged += OnBagsOrCapacityChanged;
            }
            m_BagBar.Bind(m_BoundBags);
            m_BoundWallet = playerObj.GetComponent<PlayerWallet>();
            if (m_BoundWallet != null)
            {
                m_BoundWallet.GoldChanged += OnGoldChanged;
                OnGoldChanged(m_BoundWallet.Gold, 0);
            }
            RebuildLayout();
        }

        private void UnbindLocalPlayer()
        {
            if (m_BoundInventory != null)
            {
                m_BoundInventory.SlotChanged -= OnSlotChanged;
                m_BoundInventory = null;
            }
            if (m_BoundBags != null)
            {
                m_BoundBags.CapacityChanged -= OnBagsOrCapacityChanged;
                m_BoundBags.BagsChanged -= OnBagsOrCapacityChanged;
                m_BoundBags = null;
            }
            if (m_BoundWallet != null)
            {
                m_BoundWallet.GoldChanged -= OnGoldChanged;
                m_BoundWallet = null;
            }
            m_BagBar?.Bind(null);
            m_TooltipSource.Bind(null);
            m_Router.Bind(null);
            m_LayoutDirty = false;
        }

        private void OnGoldChanged(int gold, int difference)
        {
            if (m_GoldLabel != null)
            {
                m_GoldLabel.text = gold.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void OnBagsOrCapacityChanged(int unused) => m_LayoutDirty = true;

        // ---------------------------------------------------------------------
        // Render
        // ---------------------------------------------------------------------

        /// <summary>Legt Taschenleiste und Abschnitte aus dem aktuellen Taschenstand neu und zeichnet alle Slots.</summary>
        private void RebuildLayout()
        {
            m_LayoutDirty = false;
            if (m_Grid == null || m_BoundInventory == null)
            {
                return;
            }
            int bagSlots = m_BoundBags != null ? m_BoundBags.BagSlotCount : 0;
            if (m_BagSizes.Length != bagSlots)
            {
                m_BagSizes = new int[bagSlots];
            }
            for (int bagSlot = 0; bagSlot < bagSlots; bagSlot++)
            {
                m_BagSizes[bagSlot] = m_BoundBags.GetBagSize(bagSlot);
            }
            int backpack = m_BoundBags != null ? m_BoundBags.BackpackSlots : m_BoundInventory.Count;
            InventoryGridLayout.CollectSections(backpack, m_BagSizes, m_Sections);

            m_BagBar.Refresh();
            m_Grid.Rebuild(m_Sections, ContainerName);
            for (int slot = 0; slot < m_Grid.Capacity; slot++)
            {
                m_Grid.Render(slot, m_BoundInventory.GetSlot(slot));
            }
            RefreshSlotsLabel();
        }

        private string ContainerName(int container)
        {
            if (container == BagLayout.Backpack || m_BoundBags == null)
            {
                return k_BackpackName;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(m_BoundBags.GetBag(container).TemplateId);
            return template != null && !string.IsNullOrWhiteSpace(template.Name) ? template.Name : k_UnknownBagName;
        }

        private void OnSlotChanged(int index, InventoryItem item)
        {
            if (m_Grid == null)
            {
                return;
            }
            m_Grid.Render(index, item);
            RefreshSlotsLabel();
            if (index == m_HoveredSlot)
            {
                ShowSlotTooltip(index);
            }
        }

        private void RefreshSlotsLabel()
        {
            if (m_SlotsLabel == null || m_BoundInventory == null)
            {
                return;
            }
            int capacity = m_BoundInventory.Count;
            int used = 0;
            for (int slot = 0; slot < capacity; slot++)
            {
                if (!m_BoundInventory.GetSlot(slot).IsEmpty)
                {
                    used++;
                }
            }
            m_SlotsLabel.text = used.ToString(CultureInfo.InvariantCulture) + " / " + capacity.ToString(CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------------
        // Sichtbarkeit
        // ---------------------------------------------------------------------

        private void ApplyVisibility(bool visible)
        {
            m_Frame?.SetVisible(visible);
            if (!visible)
            {
                m_HoveredSlot = k_NoSlot;
                m_BagBar?.HideTooltip();
                m_Drag?.Cancel();
            }
        }

        // ---------------------------------------------------------------------
        // Tooltip-Bruecke (Text baut ItemTooltipText aus der Instanz im Slot).
        // ---------------------------------------------------------------------

        private void ShowSlotTooltip(int slotIndex)
        {
            m_HoveredSlot = slotIndex;
            if (m_Tooltip == null || m_BoundInventory == null || slotIndex < 0 || slotIndex >= m_Grid.Capacity)
            {
                return;
            }
            InventoryItem item = m_BoundInventory.GetSlot(slotIndex);
            if (item.IsEmpty)
            {
                m_Tooltip.Hide();
                return;
            }
            m_TooltipSource.Show(m_Tooltip, item.Instance, item.Count, m_Grid.BoundsOf(slotIndex));
        }

        private void HideSlotTooltip(int slotIndex)
        {
            if (m_HoveredSlot == slotIndex)
            {
                m_HoveredSlot = k_NoSlot;
            }
            m_Tooltip?.Hide();
        }
    }
}
