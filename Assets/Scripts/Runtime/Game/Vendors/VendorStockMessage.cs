using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using Unity.Netcode;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// What the server sends the owner about the vendor he trades with: fixed goods, the rolled
    /// stock for his level and his buy-back list, each with prices. Arrays of one section have
    /// the same length; an empty rolled slot is sold.
    /// </summary>
    public struct VendorStockMessage : INetworkSerializable
    {
        /// <summary>Network object id of the vendor NPC.</summary>
        public ulong VendorId;

        /// <summary>Entry of the vendor's NPC template.</summary>
        public int NpcEntry;

        /// <summary>Identity of the rolled stock; sent back with a purchase.</summary>
        public uint StockId;

        /// <summary>Seconds until the rolled stock is replaced.</summary>
        public float SecondsUntilRestock;

        /// <summary>Item template entries of the fixed goods.</summary>
        public int[] FixedItems;

        /// <summary>Gold asked for one piece of each fixed good.</summary>
        public int[] FixedPrices;

        /// <summary>Rolled items; an empty instance is a sold slot.</summary>
        public ItemInstance[] Rolled;

        /// <summary>Gold asked for each rolled item.</summary>
        public int[] RolledPrices;

        /// <summary>Items the player sold, newest first.</summary>
        public ItemInstance[] Buyback;

        /// <summary>Pieces of each buy-back entry.</summary>
        public int[] BuybackCounts;

        /// <summary>Gold each buy-back entry costs.</summary>
        public int[] BuybackPrices;

        /// <summary>Fills a message from what the server knows about one vendor and one buyer.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="npcEntry">Entry of the vendor's NPC template.</param>
        /// <param name="goods">Item template entries of the fixed goods.</param>
        /// <param name="stock">Rolled stock for the buyer's level.</param>
        /// <param name="buyback">Buy-back list of the buyer, newest first.</param>
        /// <param name="secondsUntilRestock">Seconds until the rolled stock is replaced.</param>
        /// <param name="fixedPriceOf">Gold asked for one piece of a fixed good, by NPC template entry and item entry.</param>
        public static VendorStockMessage Create(ulong vendorId, int npcEntry, IReadOnlyList<int> goods, VendorStock stock,
            IReadOnlyList<VendorBuybackEntry> buyback, float secondsUntilRestock, Func<int, int, int> fixedPriceOf)
        {
            VendorStockMessage message = new()
            {
                VendorId = vendorId,
                NpcEntry = npcEntry,
                StockId = stock.Id,
                SecondsUntilRestock = secondsUntilRestock,
                FixedItems = new int[goods.Count],
                FixedPrices = new int[goods.Count],
                Rolled = new ItemInstance[stock.Items.Count],
                RolledPrices = new int[stock.Items.Count],
                Buyback = new ItemInstance[buyback.Count],
                BuybackCounts = new int[buyback.Count],
                BuybackPrices = new int[buyback.Count],
            };
            for (int index = 0; index < goods.Count; index++)
            {
                message.FixedItems[index] = goods[index];
                message.FixedPrices[index] = fixedPriceOf(npcEntry, goods[index]);
            }
            for (int index = 0; index < stock.Items.Count; index++)
            {
                message.Rolled[index] = stock.Items[index].Item;
                message.RolledPrices[index] = stock.Items[index].Price;
            }
            for (int index = 0; index < buyback.Count; index++)
            {
                message.Buyback[index] = buyback[index].Item;
                message.BuybackCounts[index] = buyback[index].Count;
                message.BuybackPrices[index] = buyback[index].Price;
            }
            return message;
        }

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref VendorId);
            serializer.SerializeValue(ref NpcEntry);
            serializer.SerializeValue(ref StockId);
            serializer.SerializeValue(ref SecondsUntilRestock);
            SerializeInts(serializer, ref FixedItems);
            SerializeInts(serializer, ref FixedPrices);
            SerializeItems(serializer, ref Rolled);
            SerializeInts(serializer, ref RolledPrices);
            SerializeItems(serializer, ref Buyback);
            SerializeInts(serializer, ref BuybackCounts);
            SerializeInts(serializer, ref BuybackPrices);
        }

        private static void SerializeInts<T>(BufferSerializer<T> serializer, ref int[] values) where T : IReaderWriter
        {
            int length = values != null ? values.Length : 0;
            serializer.SerializeValue(ref length);
            if (serializer.IsReader)
            {
                values = length > 0 ? new int[length] : Array.Empty<int>();
            }
            for (int index = 0; index < length; index++)
            {
                serializer.SerializeValue(ref values[index]);
            }
        }

        private static void SerializeItems<T>(BufferSerializer<T> serializer, ref ItemInstance[] items) where T : IReaderWriter
        {
            int length = items != null ? items.Length : 0;
            serializer.SerializeValue(ref length);
            if (serializer.IsReader)
            {
                items = length > 0 ? new ItemInstance[length] : Array.Empty<ItemInstance>();
            }
            for (int index = 0; index < length; index++)
            {
                items[index].NetworkSerialize(serializer);
            }
        }
    }
}
