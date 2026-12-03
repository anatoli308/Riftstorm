using System;
using Riftstorm.Game.Items;
using Riftstorm.Game.Vendors;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>The blocks of the vendor window, in display order.</summary>
    public enum VendorSection
    {
        /// <summary>Fixed goods, unlimited.</summary>
        Goods = 0,
        /// <summary>Rolled gear; a bought item is gone until the next restock.</summary>
        Rolled = 1,
        /// <summary>Items the player sold and can buy back.</summary>
        Buyback = 2,
    }

    /// <summary>Request a click on a slot of the vendor window sends.</summary>
    public enum VendorClickAction
    {
        /// <summary>The click does nothing.</summary>
        None = 0,
        /// <summary>Buy pieces of a fixed good.</summary>
        BuyFixed = 1,
        /// <summary>Buy a rolled item.</summary>
        BuyRolled = 2,
        /// <summary>Buy a sold item back.</summary>
        BuyBack = 3,
    }

    /// <summary>What a click on a slot of the vendor window does.</summary>
    public readonly struct VendorClick
    {
        /// <summary>Request to send.</summary>
        public VendorClickAction Action { get; }

        /// <summary>Pieces the player wants; more than one only for a fixed good.</summary>
        public int Count { get; }

        /// <summary>Creates the decision.</summary>
        public VendorClick(VendorClickAction action, int count)
        {
            Action = action;
            Count = count;
        }
    }

    /// <summary>What a right click on an inventory item does.</summary>
    public enum InventoryRightClickAction
    {
        /// <summary>Use the item.</summary>
        Use = 0,
        /// <summary>Sell the whole stack to the vendor the player trades with.</summary>
        Sell = 1,
    }

    /// <summary>Why the vendor window closes by itself.</summary>
    public enum VendorCloseReason
    {
        /// <summary>The window stays open.</summary>
        None = 0,
        /// <summary>The player died.</summary>
        PlayerDead = 1,
        /// <summary>The vendor despawned, died or no longer trades.</summary>
        VendorGone = 2,
        /// <summary>The player left the interaction range.</summary>
        OutOfRange = 3,
    }

    /// <summary>Decisions of the vendor window on the client; the server validates every request anyway. Pure.</summary>
    public static class VendorWindowRules
    {
        /// <summary>Pointer button of a left click.</summary>
        public const int LeftButton = 0;

        /// <summary>Pointer button of a right click.</summary>
        public const int RightButton = 1;

        /// <summary>Pieces a Shift+click on a stackable fixed good asks for.</summary>
        public const int BulkBuyCount = 5;

        private const int OnePiece = 1;

        /// <summary>
        /// A left or right click buys one piece of what the slot shows; Shift on a stackable fixed
        /// good asks for <see cref="BulkBuyCount"/>. Other buttons do nothing.
        /// </summary>
        /// <param name="section">Block the clicked slot belongs to.</param>
        /// <param name="button">Pointer button of the click.</param>
        /// <param name="shift">Shift was held.</param>
        /// <param name="stackable">The item of the slot stacks.</param>
        public static VendorClick Click(VendorSection section, int button, bool shift, bool stackable)
        {
            if (button != LeftButton && button != RightButton)
            {
                return new VendorClick(VendorClickAction.None, 0);
            }
            return section switch
            {
                VendorSection.Goods => new VendorClick(VendorClickAction.BuyFixed, shift && stackable ? BulkBuyCount : OnePiece),
                VendorSection.Rolled => new VendorClick(VendorClickAction.BuyRolled, OnePiece),
                VendorSection.Buyback => new VendorClick(VendorClickAction.BuyBack, OnePiece),
                _ => new VendorClick(VendorClickAction.None, 0),
            };
        }

        /// <summary>
        /// Pieces of a fixed good one request can buy: at most <paramref name="wanted"/>, one stack
        /// and the free room, and not more than the gold pays for. The server takes a request whole
        /// or not at all, so the count is cut down here. 0 = not even one piece.
        /// </summary>
        /// <param name="template">Template of the good; may be <c>null</c>.</param>
        /// <param name="wanted">Pieces the click asks for.</param>
        /// <param name="room">Pieces the inventory can take.</param>
        /// <param name="gold">Gold of the player.</param>
        /// <param name="settings">Vendor settings.</param>
        public static int AffordableCount(ItemTemplate template, int wanted, int room, int gold, VendorSettings settings)
        {
            if (template == null)
            {
                return 0;
            }
            int stackMax = template.IsStackable ? template.StackCount : OnePiece;
            ItemInstance instance = ItemInstance.FromTemplate(template.Entry);
            for (int count = Math.Min(wanted, Math.Min(stackMax, room)); count >= OnePiece; count--)
            {
                if (VendorPrices.BuyPrice(template, instance, count, 1f, settings) <= gold)
                {
                    return count;
                }
            }
            return 0;
        }

        /// <summary>While the player trades with a vendor a right click on an inventory item sells it instead of using it.</summary>
        /// <param name="vendorOpen">The player trades with a vendor (<see cref="VendorSession.IsOpen"/>).</param>
        public static InventoryRightClickAction InventoryRightClick(bool vendorOpen)
        {
            return vendorOpen ? InventoryRightClickAction.Sell : InventoryRightClickAction.Use;
        }

        /// <summary>True when <paramref name="gold"/> pays <paramref name="price"/>; a price of 0 or less is no offer.</summary>
        /// <param name="price">Gold asked.</param>
        /// <param name="gold">Gold of the player.</param>
        public static bool CanAfford(int price, int gold)
        {
            return price > 0 && price <= gold;
        }

        /// <summary>
        /// Should the open window close: the player died, the vendor is gone (despawned, dead, no
        /// longer trading) or the player stands beyond the interaction range.
        /// </summary>
        /// <param name="playerAlive">The local player is alive.</param>
        /// <param name="vendorTrades">The vendor object exists and is a living friendly NPC that trades.</param>
        /// <param name="distanceCells">Distance between player and vendor in map cells.</param>
        /// <param name="rangeCells">Interaction range in map cells.</param>
        public static VendorCloseReason CloseReason(bool playerAlive, bool vendorTrades, float distanceCells, float rangeCells)
        {
            if (!playerAlive)
            {
                return VendorCloseReason.PlayerDead;
            }
            if (!vendorTrades)
            {
                return VendorCloseReason.VendorGone;
            }
            return distanceCells > rangeCells ? VendorCloseReason.OutOfRange : VendorCloseReason.None;
        }
    }
}
