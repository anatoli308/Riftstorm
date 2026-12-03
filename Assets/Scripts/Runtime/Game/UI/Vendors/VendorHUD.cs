using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Npc;
using Riftstorm.Game.UI.Inventory;
using Riftstorm.Game.Vendors;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>
    /// The vendor window of the local player: window frame (<see cref="HudWindowFrame"/>), header
    /// with the vendor's subname and the player's gold, and the goods (<see cref="VendorStockView"/>;
    /// clicks on them go to <see cref="VendorOrders"/>).
    /// It opens with the stock the server sends (<see cref="PlayerVendor.StockReceived"/>), opens the
    /// inventory with it, and closes on Escape, its close button, when the player leaves the
    /// interaction range, when the vendor is gone and when the player dies
    /// (<see cref="VendorWindowRules.CloseReason"/>). Clicks only send requests; the server's
    /// refusals appear in the cast-failed toast like every item message.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class VendorHUD : MonoBehaviour
    {
        private const string RootName = "vendor-hud-root";
        private const string PanelName = "vendor-panel";
        private const float CheckIntervalSeconds = 0.25f;
        // Abstand zur Restock-Zeit, damit die Nachfrage sicher im neuen Zyklus des Servers landet.
        private const float RestockRequestDelaySeconds = 1f;
        private const int NoRestockSeconds = int.MinValue;

        private readonly ItemTooltipSource m_TooltipSource = new();
        private readonly VendorOrders m_Orders = new();

        private UIDocument m_Document;
        private VendorWindowConfig m_Config;
        private VisualElement m_Root;
        private HudWindowFrame m_Frame;
        private VendorStockView m_StockView;
        private Label m_Subtitle;
        private Label m_GoldLabel;
        private TooltipPanel m_Tooltip;

        private NetworkObject m_Player;
        private PlayerVendor m_Vendor;
        private PlayerWallet m_Wallet;
        private UnitStats m_PlayerStats;

        private NetworkObject m_VendorObject;
        private ulong m_VendorId;
        private float m_SecondsUntilRestock;
        private bool m_HasRolledRows;
        private float m_StockReceivedAt;
        private float m_NextCheckTime;
        private int m_ShownRestockSeconds = NoRestockSeconds;
        private bool m_RestockRequested;

        private VendorSection m_HoverSection;
        private int m_HoverIndex;
        private Rect m_HoverBounds;
        private bool m_HasHover;

        /// <summary>True while the vendor window is on screen.</summary>
        public bool IsOpen => m_Frame != null && m_Frame.Visible;

        private int Gold => m_Wallet != null ? m_Wallet.Gold : 0;

        /// <summary>True when a panel position, e.g. the end of a drag, lies on the open window.</summary>
        /// <param name="panelPosition">Position in panel coordinates.</param>
        public bool ContainsPanelPosition(Vector2 panelPosition)
        {
            return IsOpen && m_Frame.Root.worldBound.Contains(panelPosition);
        }

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
            m_Config = VendorWindowConfigLoader.Load();
        }

        private void OnEnable()
        {
            BuildVisualTree();
            EscapeChain.Register(this, EscapeStep.CloseWindows, () => IsOpen, Close);
        }

        private void OnDisable()
        {
            EscapeChain.Unregister(this);
            Close();
            UnbindLocalPlayer();
            if (m_StockView != null)
            {
                m_StockView.Clicked -= m_Orders.Click;
                m_StockView.Entered -= OnSlotEntered;
                m_StockView.Left -= OnSlotLeft;
            }
            m_Root?.RemoveFromHierarchy();
            m_Root = null;
            m_Frame = null;
            m_StockView = null;
            m_Subtitle = null;
            m_GoldLabel = null;
            m_Tooltip = null;
        }

        private void Update()
        {
            if (m_Vendor == null)
            {
                if (!ReferenceEquals(m_Vendor, null))
                {
                    // Das Spielerobjekt ist weg (Kartenwechsel, Trennung): ohne Anfrage schliessen.
                    HideWindow();
                    UnbindLocalPlayer();
                }
                TryBindLocalPlayer();
                return;
            }
            if (!IsOpen || Time.unscaledTime < m_NextCheckTime)
            {
                return;
            }
            m_NextCheckTime = Time.unscaledTime + CheckIntervalSeconds;
            if (CloseReasonNow() != VendorCloseReason.None)
            {
                Close();
                return;
            }
            TickRestock();
        }

        // ---- Build ----------------------------------------------------------

        private void BuildVisualTree()
        {
            VisualElement documentRoot = m_Document.rootVisualElement;
            if (documentRoot == null)
            {
                Debug.LogWarning("[VendorHUD] UIDocument hat kein rootVisualElement.");
                return;
            }
            m_Root = new VisualElement { name = RootName };
            m_Root.style.position = Position.Absolute;
            m_Root.style.left = 0f;
            m_Root.style.right = 0f;
            m_Root.style.top = 0f;
            m_Root.style.bottom = 0f;
            m_Root.pickingMode = PickingMode.Ignore;
            documentRoot.Add(m_Root);

            m_Frame = new HudWindowFrame(m_Root, PanelName, VendorHudText.DefaultTitle, m_Config.window, Close);
            m_Frame.Root.style.left = m_Config.anchorLeft;
            m_Frame.Root.style.top = m_Config.anchorTop;

            // Tooltip nach dem Fenster, damit er darueber liegt.
            m_Tooltip = new TooltipPanel(m_Root);

            BuildHeader();
            m_StockView = new VendorStockView(m_Frame.Content, m_Config);
            m_StockView.Clicked += m_Orders.Click;
            m_StockView.Entered += OnSlotEntered;
            m_StockView.Left += OnSlotLeft;

            Label hint = HudWindowFrame.BuildText(VendorHudText.Hint, m_Config.hintFontSize, m_Config.window.MutedText);
            hint.name = "vendor-hint";
            hint.style.width = VendorStockView.Width(m_Config);
            hint.style.marginTop = m_Config.hintSpacing;
            hint.style.whiteSpace = WhiteSpace.Normal;
            m_Frame.Content.Add(hint);
        }

        private void BuildHeader()
        {
            HudWindowStyle style = m_Config.window;
            VisualElement header = new() { name = "vendor-header" };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0f;
            header.style.width = VendorStockView.Width(m_Config);
            header.style.height = Mathf.Max(m_Config.goldIconSize, m_Config.headerFontSize);
            header.style.marginBottom = m_Config.headerSpacing;
            m_Frame.Content.Add(header);

            m_Subtitle = HudWindowFrame.BuildText(string.Empty, m_Config.headerFontSize, style.Text);
            m_Subtitle.name = "vendor-subname";
            m_Subtitle.style.flexGrow = 1f;
            m_Subtitle.style.unityTextAlign = TextAnchor.MiddleLeft;
            header.Add(m_Subtitle);

            Texture2D coin = ConfigTextureResolver.LoadTextureOrNull(nameof(VendorHUD), m_Config.goldIconTexture);
            if (coin != null)
            {
                VisualElement icon = new() { name = "vendor-gold-icon" };
                icon.style.width = m_Config.goldIconSize;
                icon.style.height = m_Config.goldIconSize;
                icon.style.marginRight = m_Config.goldIconSpacing;
                icon.style.backgroundImage = new StyleBackground(coin);
                icon.pickingMode = PickingMode.Ignore;
                header.Add(icon);
            }

            m_GoldLabel = HudWindowFrame.BuildText(VendorHudText.Gold(0), m_Config.headerFontSize, style.Accent);
            m_GoldLabel.name = "vendor-gold";
            m_GoldLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            header.Add(m_GoldLabel);
        }

        // ---- Local player ---------------------------------------------------

        private void TryBindLocalPlayer()
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject player = network != null && network.IsClient ? network.LocalClient?.PlayerObject : null;
            if (m_StockView == null || player == null || !player.TryGetComponent(out PlayerVendor vendor))
            {
                return;
            }
            m_Player = player;
            m_Vendor = vendor;
            m_Vendor.StockReceived += OnStockReceived;
            m_Wallet = player.GetComponent<PlayerWallet>();
            if (m_Wallet != null)
            {
                m_Wallet.GoldChanged += OnGoldChanged;
            }
            m_PlayerStats = player.GetComponent<UnitStats>();
            m_Orders.Bind(player);
            m_TooltipSource.Bind(player);
        }

        private void UnbindLocalPlayer()
        {
            if (!ReferenceEquals(m_Vendor, null))
            {
                m_Vendor.StockReceived -= OnStockReceived;
            }
            if (!ReferenceEquals(m_Wallet, null))
            {
                m_Wallet.GoldChanged -= OnGoldChanged;
            }
            m_Player = null;
            m_Vendor = null;
            m_Wallet = null;
            m_PlayerStats = null;
            m_VendorObject = null;
            m_Orders.Bind(null);
            m_TooltipSource.Bind(null);
        }

        // ---- Stock ----------------------------------------------------------

        private void OnStockReceived(VendorStockMessage message)
        {
            if (m_StockView == null)
            {
                return;
            }
            m_Orders.SetStock(message);
            m_VendorId = message.VendorId;
            m_SecondsUntilRestock = message.SecondsUntilRestock;
            m_HasRolledRows = message.Rolled != null && message.Rolled.Length > 0;
            m_StockReceivedAt = Time.unscaledTime;
            m_ShownRestockSeconds = NoRestockSeconds;
            m_RestockRequested = false;
            m_VendorObject = FindSpawned(message.VendorId);

            NpcTemplate npc = NpcCatalogLoader.GetTemplateOrNull(message.NpcEntry);
            m_Frame.SetTitle(VendorHudText.Title(npc?.Name));
            m_Subtitle.text = VendorHudText.Subtitle(npc?.Subname);
            m_GoldLabel.text = VendorHudText.Gold(Gold);
            m_StockView.Show(message, Gold);
            if (IsOpen)
            {
                return;
            }
            m_Frame.SetVisible(true);
            m_NextCheckTime = Time.unscaledTime + CheckIntervalSeconds;
            InventoryHUD inventory = FindFirstObjectByType<InventoryHUD>();
            if (inventory != null)
            {
                inventory.Open();
            }
        }

        private void OnGoldChanged(int gold, int difference)
        {
            if (m_StockView == null)
            {
                return;
            }
            m_GoldLabel.text = VendorHudText.Gold(gold);
            m_StockView.SetGold(gold);
            ShowHoverTooltip();
        }

        private static NetworkObject FindSpawned(ulong networkObjectId)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                return null;
            }
            return network.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject found) ? found : null;
        }

        private VendorCloseReason CloseReasonNow()
        {
            bool playerAlive = m_PlayerStats == null || !m_PlayerStats.IsDead;
            bool vendorTrades = m_Player != null && m_Player.IsSpawned && NpcInteractions.IsInteractable(m_VendorObject);
            float distance = vendorTrades
                ? NpcInteractions.DistanceCells(m_Player.transform.position, m_VendorObject.transform.position)
                : float.MaxValue;
            return VendorWindowRules.CloseReason(playerAlive, vendorTrades, distance, VendorSettings.Current.InteractRangeCells);
        }

        /// <summary>Counts the restock time down in the caption and asks for the new stock once it has passed.</summary>
        private void TickRestock()
        {
            if (!m_HasRolledRows)
            {
                return;
            }
            float remaining = m_SecondsUntilRestock - (Time.unscaledTime - m_StockReceivedAt);
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            if (seconds != m_ShownRestockSeconds)
            {
                m_ShownRestockSeconds = seconds;
                m_StockView.SetRolledCaption(VendorHudText.RolledCaption(m_StockView.SlotCount(VendorSection.Rolled), remaining));
            }
            if (!m_RestockRequested && remaining <= -RestockRequestDelaySeconds)
            {
                m_RestockRequested = true;
                m_Vendor.RequestOpen(m_VendorId);
            }
        }

        // ---- Open / close ---------------------------------------------------

        /// <summary>Closes the window and tells the server; does nothing while it is closed.</summary>
        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            HideWindow();
            if (m_Vendor != null)
            {
                m_Vendor.RequestClose();
            }
        }

        private void HideWindow()
        {
            m_Frame?.SetVisible(false);
            m_Tooltip?.Hide();
            m_HasHover = false;
        }

        // ---- Tooltip --------------------------------------------------------

        private void OnSlotEntered(VendorSection section, int index, Rect bounds)
        {
            m_HasHover = true;
            m_HoverSection = section;
            m_HoverIndex = index;
            m_HoverBounds = bounds;
            ShowHoverTooltip();
        }

        private void OnSlotLeft()
        {
            m_HasHover = false;
            m_Tooltip?.Hide();
        }

        /// <summary>The normal item tooltip with the vendor's price as its last line.</summary>
        private void ShowHoverTooltip()
        {
            if (!m_HasHover || m_Tooltip == null)
            {
                return;
            }
            if (!m_Orders.TryGetOffer(m_HoverSection, m_HoverIndex, out ItemInstance item, out int count, out int price))
            {
                m_Tooltip.Hide();
                return;
            }
            string priceLine = VendorHudText.PriceLine(price, VendorWindowRules.CanAfford(price, Gold));
            m_TooltipSource.Show(m_Tooltip, item, count, m_HoverBounds, priceLine);
        }
    }
}
