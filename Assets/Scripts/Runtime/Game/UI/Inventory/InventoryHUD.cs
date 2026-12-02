using System;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Console;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>
    /// UIToolkit-HUD fuer das Spieler-Inventar (49 Slots im 7x7-Grid).
    /// Visualisiert den replizierten <see cref="PlayerInventory"/>-State des
    /// lokalen Spielers, erlaubt Quick-Equip via Klick und Toggle via I-Taste.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Lifecycle / Bindings spiegeln <see cref="ActionBarHUD"/>: das HUD lebt
    /// auf einem MonoBehaviour mit <c>UIDocument</c>; der lokale Spieler wird
    /// in <see cref="Update"/> nach-gebunden, sobald NGO ein <c>PlayerObject</c>
    /// geliefert hat.
    /// </para>
    /// <para>
    /// Maus: Linksklick ruestet aus, Rechtsklick benutzt, Ziehen verschiebt, ruestet aus oder
    /// laesst fallen. Slot-Inhalt zeichnet <see cref="ItemSlotView"/>, Zeigerlogik liegt in
    /// <see cref="ItemIconDrag"/>, die Anfragen sendet <see cref="ItemDropRouter"/>.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class InventoryHUD : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        // Konstanten / USS-Klassen
        // ---------------------------------------------------------------------

        private const string k_RootName = "inventory-hud-root";
        private const string k_PanelName = "inventory-panel";
        private const string k_GridName = "inventory-grid";
        private const string k_SlotClass = "inventory-slot";
        private const string k_GoldName = "inventory-gold";

        // ---------------------------------------------------------------------
        // Felder
        // ---------------------------------------------------------------------

        private UIDocument m_Document;
        private InventoryConfig m_Config;

        private VisualElement m_Root;
        private VisualElement m_Panel;
        private ItemSlotView[] m_Slots;
        private Label m_GoldLabel;

        private InputAction m_ToggleAction;
        private bool m_Visible;

        private PlayerInventory m_BoundInventory;
        private PlayerWallet m_BoundWallet;

        /// <summary>Geteiltes Tooltip-Overlay; eine Instanz fuer alle 49 Slots.</summary>
        private TooltipPanel m_Tooltip;

        private readonly ItemTooltipSource m_TooltipSource = new();
        private readonly ItemDropRouter m_Router = new();
        private ItemIconDrag m_Drag;

        /// <summary>Index des aktuell gehoverten Slots oder -1.</summary>
        private int m_HoveredSlot = -1;

        // ---------------------------------------------------------------------
        // Unity-Lifecycle
        // ---------------------------------------------------------------------

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = InventoryConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            ApplyVisibility(false); // Inventar startet versteckt; Toggle via I-Taste.

            // Code-erzeugte InputAction (mirror PlayerInputController Spell-Slots).
            m_ToggleAction = new(name: "InventoryToggle", type: InputActionType.Button, binding: m_Config.toggleBinding);
            m_ToggleAction.performed += OnToggleInventory;
            m_ToggleAction.Enable();
        }

        private void OnDisable()
        {
            if (m_ToggleAction != null)
            {
                m_ToggleAction.performed -= OnToggleInventory;
                m_ToggleAction.Disable();
                m_ToggleAction.Dispose();
                m_ToggleAction = null;
            }

            UnbindLocalPlayer();

            m_Root = null;
            m_Panel = null;
            m_Slots = null;
            m_GoldLabel = null;
            m_Tooltip = null;
            m_Drag = null;
            m_HoveredSlot = -1;
        }

        /// <summary>Liefert den Slot unter einer Panel-Position, z. B. dem Ende einer Zieh-Geste; nur bei offenem Fenster.</summary>
        public bool TryGetSlotAt(Vector2 panelPosition, out int slotIndex)
        {
            if (m_Visible && m_Slots != null)
            {
                for (int i = 0; i < m_Slots.Length; i++)
                {
                    if (m_Slots[i].Root.worldBound.Contains(panelPosition))
                    {
                        slotIndex = i;
                        return true;
                    }
                }
            }
            slotIndex = -1;
            return false;
        }

        private void Update()
        {
            if (m_BoundInventory == null)
            {
                TryBindLocalPlayer();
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

            // Fullscreen-Root als Anker (pickingMode = Ignore, damit darunterliegende
            // HUDs/Worldspace-Clicks nicht geblockt werden).
            m_Root = new() { name = k_RootName };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0;
            m_Root.style.right = 0;
            m_Root.style.top = 0;
            m_Root.style.bottom = 0;
            m_Root.pickingMode = PickingMode.Ignore;
            docRoot.Add(m_Root);

            // Panel
            m_Panel = new() { name = k_PanelName };
            m_Panel.style.position = Position.Absolute;
            m_Panel.style.right = m_Config.anchorRight;
            m_Panel.style.bottom = m_Config.anchorBottom;
            m_Panel.style.width = m_Config.panelWidth;
            m_Panel.style.height = m_Config.panelHeight;

            Texture2D bg = InventoryConfigLoader.LoadTextureOrNull(m_Config.backgroundTexture);
            if (bg != null)
            {
                m_Panel.style.backgroundImage = new StyleBackground(bg);
            }
            m_Root.Add(m_Panel);

            // Ziehen braucht das bildschirmfuellende Root fuer das Geister-Icon.
            m_Drag = new(m_Root, m_Config.slotSize);
            BuildGrid();
            BuildGoldLabel();

            // Tooltip-Overlay als letztes Kind, damit es per Z-Order ueber dem
            // Inventar-Panel liegt (gleiche Konvention wie ActionBarHUD).
            m_Tooltip = new(m_Root);
        }

        private void BuildGrid()
        {
            VisualElement grid = new() { name = k_GridName };
            grid.style.position = Position.Absolute;
            grid.style.left = m_Config.gridLeft;
            grid.style.top = m_Config.gridTop;
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            float totalWidth = (m_Config.slotSize * m_Config.columns) + (m_Config.slotSpacing * (m_Config.columns - 1));
            grid.style.width = totalWidth;
            m_Panel.Add(grid);

            int total = m_Config.columns * m_Config.rows;
            if (total > PlayerInventory.Capacity)
            {
                total = PlayerInventory.Capacity;
            }

            m_Slots = new ItemSlotView[total];

            Texture2D idleFrame = InventoryConfigLoader.LoadTextureOrNull(m_Config.slotIdleTexture);
            Texture2D hoverFrame = InventoryConfigLoader.LoadTextureOrNull(m_Config.slotHoverTexture);
            Texture2D pressFrame = InventoryConfigLoader.LoadTextureOrNull(m_Config.slotPressTexture);

            for (int i = 0; i < total; i++)
            {
                int slotIndex = i; // Local-Capture fuer die Callbacks.

                // Gleiche Optik + Hover/Press-Logik wie ActionBars und Charakter-Fenster.
                VisualElement slot = HudStyle.BuildTexturedActionSlot(
                    m_Config.slotSize, keyBind: null, idleFrame, hoverFrame, pressFrame);
                slot.name = $"inventory-slot-{i}";
                slot.AddToClassList(k_SlotClass);

                // Spacing: rechts/unten, ausser letzte Spalte/Reihe.
                int col = i % m_Config.columns;
                int row = i / m_Config.columns;
                slot.style.marginRight = col == m_Config.columns - 1 ? 0 : m_Config.slotSpacing;
                slot.style.marginBottom = row == m_Config.rows - 1 ? 0 : m_Config.slotSpacing;

                // Per-Spalte/Zeile Pixel-Offsets via translate — beeinflusst nur
                // die visuelle Position, nicht den Layout-Flow von flex-wrap.
                float ox = (m_Config.slotOffsetsX != null && col < m_Config.slotOffsetsX.Length)
                    ? m_Config.slotOffsetsX[col] : 0f;
                float oy = (m_Config.slotOffsetsY != null && row < m_Config.slotOffsetsY.Length)
                    ? m_Config.slotOffsetsY[row] : 0f;
                if (ox != 0f || oy != 0f)
                {
                    slot.style.translate = new StyleTranslate(new Translate(ox, oy));
                }

                ItemSlotView view = new(slot, m_Config.itemIconKeyPrefix, m_Config.qualityBorderWidth, m_Config.countFontSize);
                m_Drag.Register(slot, () => view.HasItem, () => view.Icon,
                    () => m_Router.QuickEquip(slotIndex),
                    () => m_Router.Use(slotIndex),
                    (position, shift) => m_Router.DropFromInventory(slotIndex, position, shift));

                slot.RegisterCallback<PointerEnterEvent>(_ => ShowSlotTooltip(slotIndex));
                slot.RegisterCallback<PointerLeaveEvent>(_ => HideSlotTooltip(slotIndex));

                grid.Add(slot);
                m_Slots[i] = view;
            }
        }

        private void BuildGoldLabel()
        {
            Texture2D coin = InventoryConfigLoader.LoadTextureOrNull(m_Config.goldIconTexture);
            float textLeft = m_Config.goldLeft;
            if (coin != null)
            {
                VisualElement icon = new() { name = "inventory-gold-icon" };
                icon.style.position = Position.Absolute;
                icon.style.left = m_Config.goldLeft;
                icon.style.bottom = m_Config.goldBottom;
                icon.style.width = m_Config.goldIconSize;
                icon.style.height = m_Config.goldIconSize;
                icon.style.backgroundImage = new StyleBackground(coin);
                icon.pickingMode = PickingMode.Ignore;
                m_Panel.Add(icon);
                textLeft += m_Config.goldIconSize + m_Config.goldIconSpacing;
            }

            m_GoldLabel = new() { name = k_GoldName };
            m_GoldLabel.style.position = Position.Absolute;
            m_GoldLabel.style.left = textLeft;
            m_GoldLabel.style.bottom = m_Config.goldBottom;
            m_GoldLabel.style.fontSize = m_Config.goldFontSize;
            m_GoldLabel.style.color = new StyleColor(new Color(1f, 0.84f, 0f, 1f)); // Gold
            m_GoldLabel.text = "0";
            m_Panel.Add(m_GoldLabel);
        }

        // ---------------------------------------------------------------------
        // Local-Player-Binding
        // ---------------------------------------------------------------------

        private void TryBindLocalPlayer()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient)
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
            m_BoundWallet = playerObj.GetComponent<PlayerWallet>();
            if (m_BoundWallet != null)
            {
                m_BoundWallet.GoldChanged += OnGoldChanged;
                OnGoldChanged(m_BoundWallet.Gold, 0);
            }

            // Initiale Belegung uebernehmen (replizierter State ist hier bereits da).
            int snapshot = Mathf.Min(m_Slots?.Length ?? 0, m_BoundInventory.Count);
            for (int i = 0; i < snapshot; i++)
            {
                RenderSlot(i, m_BoundInventory.GetSlot(i));
            }
        }

        private void UnbindLocalPlayer()
        {
            if (m_BoundInventory != null)
            {
                m_BoundInventory.SlotChanged -= OnSlotChanged;
                m_BoundInventory = null;
            }
            if (m_BoundWallet != null)
            {
                m_BoundWallet.GoldChanged -= OnGoldChanged;
                m_BoundWallet = null;
            }
            m_TooltipSource.Bind(null);
            m_Router.Bind(null);
        }

        private void OnGoldChanged(int gold, int difference)
        {
            if (m_GoldLabel != null)
            {
                m_GoldLabel.text = gold.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        // ---------------------------------------------------------------------
        // Render
        // ---------------------------------------------------------------------

        private void OnSlotChanged(int index, InventoryItem item) => RenderSlot(index, item);

        private void RenderSlot(int index, InventoryItem item)
        {
            if (m_Slots == null || index < 0 || index >= m_Slots.Length)
            {
                return;
            }
            m_Slots[index].Render(item.TemplateId, item.Count);
            if (index == m_HoveredSlot)
            {
                ShowSlotTooltip(index);
            }
        }

        // ---------------------------------------------------------------------
        // Input
        // ---------------------------------------------------------------------

        private void OnToggleInventory(InputAction.CallbackContext _)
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
                m_HoveredSlot = -1;
                m_Tooltip?.Hide();
                m_Drag?.Cancel();
            }
        }

        // ---------------------------------------------------------------------
        // Tooltip-Bruecke (Text baut ItemTooltipText aus der Instanz im Slot).
        // ---------------------------------------------------------------------

        private void ShowSlotTooltip(int slotIndex)
        {
            m_HoveredSlot = slotIndex;
            if (m_Tooltip == null || m_BoundInventory == null || slotIndex < 0 || slotIndex >= (m_Slots?.Length ?? 0))
            {
                return;
            }
            InventoryItem item = m_BoundInventory.GetSlot(slotIndex);
            if (item.IsEmpty)
            {
                m_Tooltip.Hide();
                return;
            }
            m_TooltipSource.Show(m_Tooltip, item.Instance, item.Count, m_Slots[slotIndex].Root.worldBound);
        }

        private void HideSlotTooltip(int slotIndex)
        {
            if (m_HoveredSlot == slotIndex)
            {
                m_HoveredSlot = -1;
            }
            m_Tooltip?.Hide();
        }
    }
}
