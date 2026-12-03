using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Vendors
{
    /// <summary>The rolled stock of one vendor for one buyer level during one restock cycle.</summary>
    public sealed class VendorStock
    {
        private readonly List<VendorStockItem> m_Items = new();

        /// <summary>Identity of this stock; a request that names another id looked at a replaced stock.</summary>
        public uint Id { get; internal set; }

        /// <summary>Restock cycle the stock belongs to.</summary>
        public long Cycle { get; internal set; }

        /// <summary>Slots of the stock; a sold slot is empty.</summary>
        public IReadOnlyList<VendorStockItem> Items => m_Items;

        /// <summary>The list the roller fills.</summary>
        internal List<VendorStockItem> Slots => m_Items;

        /// <summary>True when <paramref name="slot"/> lies inside the stock.</summary>
        /// <param name="slot">Slot index.</param>
        public bool HasSlot(int slot) => slot >= 0 && slot < m_Items.Count;

        /// <summary>Empties a slot after its item was bought.</summary>
        /// <param name="slot">Slot index inside the stock.</param>
        public void MarkSold(int slot)
        {
            if (HasSlot(slot))
            {
                m_Items[slot] = new VendorStockItem(ItemInstance.Empty, 0);
            }
        }
    }

    /// <summary>
    /// Server: the rolled stocks of all vendor NPC instances. A stock is rolled on first request
    /// from the registry's seed, the vendor, the buyer level and the restock cycle, so all players
    /// of a level see the same items until the next cycle. No Unity objects; time is passed in.
    /// </summary>
    public sealed class VendorStocks
    {
        private readonly Dictionary<(ulong vendor, int level), VendorStock> m_Stocks = new();
        private readonly ulong m_Seed;

        /// <summary>Creates the registry.</summary>
        /// <param name="seed">Seed of every stock of this server run.</param>
        public VendorStocks(ulong seed)
        {
            m_Seed = seed;
        }

        /// <summary>Number of the restock cycle at a time.</summary>
        /// <param name="now">Seconds since the server started.</param>
        /// <param name="restockSeconds">Length of a cycle.</param>
        public static long CycleAt(double now, float restockSeconds)
        {
            return (long)Math.Floor(Math.Max(0.0, now) / Math.Max(1f, restockSeconds));
        }

        /// <summary>Seconds until the next restock.</summary>
        /// <param name="now">Seconds since the server started.</param>
        /// <param name="restockSeconds">Length of a cycle.</param>
        public static float SecondsUntilRestock(double now, float restockSeconds)
        {
            double length = Math.Max(1f, restockSeconds);
            return (float)(((CycleAt(now, restockSeconds) + 1) * length) - Math.Max(0.0, now));
        }

        /// <summary>
        /// The current stock of a vendor for a buyer level; rolled when there is none for this
        /// restock cycle yet.
        /// </summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="rows">Shown random rows of the vendor's template (<see cref="VendorCatalog.ShownRows"/>).</param>
        /// <param name="buyerLevel">Level of the player who asks.</param>
        /// <param name="now">Seconds since the server started.</param>
        /// <param name="pool">Gear templates to choose from.</param>
        /// <param name="settings">Vendor settings.</param>
        /// <param name="createInstance">Creates the instance of a template from a seed.</param>
        /// <param name="priceOf">Buy price of an instance for a row.</param>
        public VendorStock Get(ulong vendorId, IReadOnlyList<VendorRandomRow> rows, int buyerLevel, double now, VendorGearPool pool,
            VendorSettings settings, Func<int, ulong, ItemInstance> createInstance, Func<ItemInstance, VendorRandomRow, int> priceOf)
        {
            int level = VendorStockRoller.StockLevel(rows, buyerLevel, settings);
            long cycle = CycleAt(now, settings.RestockSeconds);
            (ulong, int) key = (vendorId, level);
            if (m_Stocks.TryGetValue(key, out VendorStock stock) && stock.Cycle == cycle)
            {
                return stock;
            }
            stock ??= new VendorStock();
            ulong seed = ItemRoller.MakeSeed(m_Seed ^ vendorId, (ulong)level, (ulong)cycle);
            stock.Cycle = cycle;
            stock.Id = unchecked((uint)(seed ^ (seed >> 32)));
            VendorStockRoller.Roll(rows, level, pool, settings, seed, createInstance, priceOf, stock.Slots);
            m_Stocks[key] = stock;
            return stock;
        }
    }
}
