using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Game.Npc;

namespace Riftstorm.Game.Vendors
{
    /// <summary>Outcome of a trade request.</summary>
    public enum VendorResult : byte
    {
        /// <summary>The request is valid.</summary>
        Ok = 0,
        /// <summary>The player stands beyond the interaction range.</summary>
        TooFar = 1,
        /// <summary>The price is above the player's gold.</summary>
        NotEnoughGold = 2,
        /// <summary>The inventory has no room for the item.</summary>
        InventoryFull = 3,
        /// <summary>The vendor does not sell that item.</summary>
        NotSoldHere = 4,
        /// <summary>The item has no value, or the slot does not hold it.</summary>
        CannotSell = 5,
        /// <summary>The vendor does not exist, is dead, is not friendly or does not trade.</summary>
        VendorGone = 6,
        /// <summary>The stock the player looked at was replaced.</summary>
        StockChanged = 7,
        /// <summary>Somebody else bought the item first.</summary>
        SoldOut = 8,
        /// <summary>The player is dead.</summary>
        PlayerDead = 9,
    }

    /// <summary>What the server knows about player and vendor when a trade request arrives.</summary>
    public readonly struct VendorAccess
    {
        /// <summary>The player is alive.</summary>
        public bool PlayerAlive { get; }

        /// <summary>The vendor object exists and is a living friendly NPC that trades.</summary>
        public bool VendorTrades { get; }

        /// <summary>Distance between player and vendor in map cells.</summary>
        public float DistanceCells { get; }

        /// <summary>Creates the snapshot.</summary>
        public VendorAccess(bool playerAlive, bool vendorTrades, float distanceCells)
        {
            PlayerAlive = playerAlive;
            VendorTrades = vendorTrades;
            DistanceCells = distanceCells;
        }
    }

    /// <summary>Validation of trade requests and the messages of their refusals. Pure.</summary>
    public static class VendorTrade
    {
        /// <summary>Message when the price is above the player's gold.</summary>
        public const string NotEnoughGoldMessage = "You do not have enough gold.";

        /// <summary>Message when the inventory has no room.</summary>
        public const string InventoryFullMessage = "Your inventory is full.";

        /// <summary>Message when the vendor does not sell the item.</summary>
        public const string NotSoldHereMessage = "That is not for sale here.";

        /// <summary>Message when an item cannot be sold.</summary>
        public const string CannotSellMessage = "You cannot sell that.";

        /// <summary>Message when the vendor is gone, dead or does not trade.</summary>
        public const string VendorGoneMessage = "The vendor is not available.";

        /// <summary>Message when the stock was replaced.</summary>
        public const string StockChangedMessage = "The vendor's stock has changed.";

        /// <summary>Message when somebody else bought the item first.</summary>
        public const string SoldOutMessage = "That item has already been sold.";

        /// <summary>Message when the player is dead.</summary>
        public const string PlayerDeadMessage = "You cannot trade while dead.";

        /// <summary>Text for the player; empty for <see cref="VendorResult.Ok"/>.</summary>
        /// <param name="result">Outcome of a request.</param>
        public static string Message(VendorResult result) => result switch
        {
            VendorResult.TooFar => NpcInteractions.TooFarMessage,
            VendorResult.NotEnoughGold => NotEnoughGoldMessage,
            VendorResult.InventoryFull => InventoryFullMessage,
            VendorResult.NotSoldHere => NotSoldHereMessage,
            VendorResult.CannotSell => CannotSellMessage,
            VendorResult.VendorGone => VendorGoneMessage,
            VendorResult.StockChanged => StockChangedMessage,
            VendorResult.SoldOut => SoldOutMessage,
            VendorResult.PlayerDead => PlayerDeadMessage,
            _ => string.Empty,
        };

        /// <summary>
        /// May the player trade with the vendor at all: alive, the vendor trades, and within the
        /// interaction range plus the server tolerance.
        /// </summary>
        /// <param name="access">Player and vendor at the time of the request.</param>
        /// <param name="settings">Vendor settings.</param>
        public static VendorResult CheckAccess(in VendorAccess access, VendorSettings settings)
        {
            if (!access.PlayerAlive)
            {
                return VendorResult.PlayerDead;
            }
            if (!access.VendorTrades)
            {
                return VendorResult.VendorGone;
            }
            return access.DistanceCells > settings.InteractRangeCells + settings.ServerRangeToleranceCells
                ? VendorResult.TooFar
                : VendorResult.Ok;
        }

        /// <summary>Buying one of the vendor's fixed goods.</summary>
        /// <param name="access">Player and vendor at the time of the request.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="isOffered">The vendor sells the requested item and the count is valid.</param>
        /// <param name="price">Gold asked for the requested count.</param>
        /// <param name="gold">Gold of the player.</param>
        /// <param name="fits">The inventory has room for every requested piece.</param>
        public static VendorResult CheckBuyFixed(in VendorAccess access, VendorSettings settings, bool isOffered, int price, int gold, bool fits)
        {
            VendorResult result = CheckAccess(access, settings);
            if (result != VendorResult.Ok)
            {
                return result;
            }
            return !isOffered ? VendorResult.NotSoldHere : CheckPayment(price, gold, fits);
        }

        /// <summary>Buying a slot of the vendor's rolled stock.</summary>
        /// <param name="access">Player and vendor at the time of the request.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="stockMatches">The stock the request names is still the vendor's stock for this player.</param>
        /// <param name="slotExists">The slot index lies inside the stock.</param>
        /// <param name="slotIsEmpty">The slot holds nothing (sold, or never rolled).</param>
        /// <param name="price">Gold asked for the item.</param>
        /// <param name="gold">Gold of the player.</param>
        /// <param name="fits">The inventory has room for the item.</param>
        public static VendorResult CheckBuyRolled(in VendorAccess access, VendorSettings settings, bool stockMatches, bool slotExists,
            bool slotIsEmpty, int price, int gold, bool fits)
        {
            VendorResult result = CheckAccess(access, settings);
            if (result != VendorResult.Ok)
            {
                return result;
            }
            if (!stockMatches)
            {
                return VendorResult.StockChanged;
            }
            if (!slotExists)
            {
                return VendorResult.NotSoldHere;
            }
            return slotIsEmpty ? VendorResult.SoldOut : CheckPayment(price, gold, fits);
        }

        /// <summary>Selling an inventory slot to the vendor.</summary>
        /// <param name="access">Player and vendor at the time of the request.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="slotHoldsItem">The slot holds the named item in at least the named count.</param>
        /// <param name="price">Gold the vendor pays; 0 for items without value.</param>
        public static VendorResult CheckSell(in VendorAccess access, VendorSettings settings, bool slotHoldsItem, int price)
        {
            VendorResult result = CheckAccess(access, settings);
            if (result != VendorResult.Ok)
            {
                return result;
            }
            return slotHoldsItem && price > 0 ? VendorResult.Ok : VendorResult.CannotSell;
        }

        /// <summary>Buying back an item the player sold.</summary>
        /// <param name="access">Player and vendor at the time of the request.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="entryExists">The buy-back list still holds the named item at the named index.</param>
        /// <param name="price">Gold the player was paid.</param>
        /// <param name="gold">Gold of the player.</param>
        /// <param name="fits">The inventory has room for the item.</param>
        public static VendorResult CheckBuyBack(in VendorAccess access, VendorSettings settings, bool entryExists, int price, int gold, bool fits)
        {
            VendorResult result = CheckAccess(access, settings);
            if (result != VendorResult.Ok)
            {
                return result;
            }
            return !entryExists ? VendorResult.StockChanged : CheckPayment(price, gold, fits);
        }

        private static VendorResult CheckPayment(int price, int gold, bool fits)
        {
            if (price <= 0 || price > gold)
            {
                return VendorResult.NotEnoughGold;
            }
            return fits ? VendorResult.Ok : VendorResult.InventoryFull;
        }
    }

    /// <summary>An item a player sold and can buy back.</summary>
    public readonly struct VendorBuybackEntry
    {
        /// <summary>The sold item with its modifiers.</summary>
        public ItemInstance Item { get; }

        /// <summary>Pieces sold.</summary>
        public int Count { get; }

        /// <summary>Gold the player was paid and pays to get the item back.</summary>
        public int Price { get; }

        /// <summary>Creates the entry.</summary>
        public VendorBuybackEntry(ItemInstance item, int count, int price)
        {
            Item = item;
            Count = count;
            Price = price;
        }
    }

    /// <summary>The buy-back list of a player: newest first, limited in length.</summary>
    public static class VendorBuyback
    {
        /// <summary>Puts a sold item at the front and drops the oldest entries beyond <paramref name="maxEntries"/>.</summary>
        /// <param name="entries">List of the player.</param>
        /// <param name="entry">Item just sold.</param>
        /// <param name="maxEntries">Longest list; 0 keeps nothing.</param>
        public static void Add(List<VendorBuybackEntry> entries, in VendorBuybackEntry entry, int maxEntries)
        {
            if (maxEntries <= 0)
            {
                entries.Clear();
                return;
            }
            entries.Insert(0, entry);
            if (entries.Count > maxEntries)
            {
                entries.RemoveRange(maxEntries, entries.Count - maxEntries);
            }
        }

        /// <summary>True when the list holds <paramref name="templateId"/> at <paramref name="index"/>.</summary>
        /// <param name="entries">List of the player.</param>
        /// <param name="index">Index the request names.</param>
        /// <param name="templateId">Item the request names.</param>
        public static bool Holds(List<VendorBuybackEntry> entries, int index, int templateId)
        {
            return index >= 0 && index < entries.Count && templateId > 0 && entries[index].Item.TemplateId == templateId;
        }
    }
}
