using System;
using Riftstorm.Game.Items;
using Riftstorm.Game.Vendors;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>
    /// The offers of the stock the server sent last and the requests a click on one of them sends
    /// for the local player (<see cref="VendorWindowRules.Click"/>). It only decides which request
    /// to send; the server validates each one and its refusals arrive as item messages.
    /// </summary>
    internal sealed class VendorOrders
    {
        private const int OnePiece = 1;

        private PlayerVendor m_Vendor;
        private PlayerInventory m_Inventory;
        private PlayerWallet m_Wallet;
        private VendorStockMessage m_Stock;
        private InventoryItem[] m_RoomScratch = Array.Empty<InventoryItem>();

        /// <summary>Uses the trade components of <paramref name="player"/>; <c>null</c> unbinds.</summary>
        /// <param name="player">Local player object.</param>
        public void Bind(NetworkObject player)
        {
            m_Vendor = player != null ? player.GetComponent<PlayerVendor>() : null;
            m_Inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            m_Wallet = player != null ? player.GetComponent<PlayerWallet>() : null;
        }

        /// <summary>Takes the stock the window shows; slot indices of later clicks refer to it.</summary>
        /// <param name="stock">Stock message of the server.</param>
        public void SetStock(in VendorStockMessage stock)
        {
            m_Stock = stock;
        }

        /// <summary>The offer a slot of the window shows.</summary>
        /// <param name="section">Block of the slot.</param>
        /// <param name="index">Index inside that block's arrays of the stock message.</param>
        /// <param name="item">Offered item; a fixed good is the plain template.</param>
        /// <param name="count">Pieces of the offer; more than one only for a buy-back entry.</param>
        /// <param name="price">Gold asked for the offer.</param>
        /// <returns>False when the stock holds nothing at that place.</returns>
        public bool TryGetOffer(VendorSection section, int index, out ItemInstance item, out int count, out int price)
        {
            item = ItemInstance.Empty;
            count = OnePiece;
            price = 0;
            if (index < 0)
            {
                return false;
            }
            switch (section)
            {
                case VendorSection.Goods when Holds(m_Stock.FixedItems, index) && Holds(m_Stock.FixedPrices, index):
                    item = ItemInstance.FromTemplate(m_Stock.FixedItems[index]);
                    price = m_Stock.FixedPrices[index];
                    break;
                case VendorSection.Rolled when Holds(m_Stock.Rolled, index) && Holds(m_Stock.RolledPrices, index):
                    item = m_Stock.Rolled[index];
                    price = m_Stock.RolledPrices[index];
                    break;
                case VendorSection.Buyback when Holds(m_Stock.Buyback, index) && Holds(m_Stock.BuybackCounts, index)
                    && Holds(m_Stock.BuybackPrices, index):
                    item = m_Stock.Buyback[index];
                    count = m_Stock.BuybackCounts[index];
                    price = m_Stock.BuybackPrices[index];
                    break;
            }
            return !item.IsEmpty;
        }

        /// <summary>A click on an offer: sends the purchase the click stands for.</summary>
        /// <param name="section">Block of the clicked slot.</param>
        /// <param name="index">Index inside that block's arrays of the stock message.</param>
        /// <param name="button">Pointer button of the click.</param>
        /// <param name="shift">Shift was held.</param>
        public void Click(VendorSection section, int index, int button, bool shift)
        {
            if (m_Vendor == null || !TryGetOffer(section, index, out ItemInstance item, out _, out _))
            {
                return;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(item.TemplateId);
            VendorClick click = VendorWindowRules.Click(section, button, shift, template != null && template.IsStackable);
            switch (click.Action)
            {
                case VendorClickAction.BuyFixed:
                    m_Vendor.RequestBuyFixed(m_Stock.VendorId, item.TemplateId, BuyCount(template, click.Count));
                    break;
                case VendorClickAction.BuyRolled:
                    m_Vendor.RequestBuyRolled(m_Stock.VendorId, m_Stock.StockId, index);
                    break;
                case VendorClickAction.BuyBack:
                    m_Vendor.RequestBuyBack(m_Stock.VendorId, index, item.TemplateId);
                    break;
            }
        }

        private static bool Holds<T>(T[] values, int index) => values != null && index < values.Length;

        /// <summary>Pieces to ask for; a count the server would refuse still asks for one, so the player reads why.</summary>
        private int BuyCount(ItemTemplate template, int wanted)
        {
            if (wanted <= OnePiece || template == null)
            {
                return OnePiece;
            }
            int gold = m_Wallet != null ? m_Wallet.Gold : 0;
            int count = VendorWindowRules.AffordableCount(template, wanted, RoomFor(template, wanted), gold, VendorSettings.Current);
            return Mathf.Max(OnePiece, count);
        }

        /// <summary>Pieces of a plain item the replicated inventory can take: the dry run the server does before a purchase.</summary>
        private int RoomFor(ItemTemplate template, int count)
        {
            if (m_Inventory == null)
            {
                return 0;
            }
            int slots = m_Inventory.Count;
            if (m_RoomScratch.Length < slots)
            {
                m_RoomScratch = new InventoryItem[slots];
            }
            for (int slot = 0; slot < slots; slot++)
            {
                m_RoomScratch[slot] = m_Inventory.GetSlot(slot);
            }
            return InventoryStacking.Add(m_RoomScratch, slots, ItemInstance.FromTemplate(template.Entry), count,
                template.IsStackable ? template.StackCount : OnePiece);
        }
    }
}
