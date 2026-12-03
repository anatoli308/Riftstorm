using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Progression;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Trade of a player with NPC vendors. The owner sends intentions (open, buy, sell, buy back);
    /// the server validates each one against the vendor, the range, the stock, gold and inventory
    /// room (<see cref="VendorTrade"/>) and answers refusals through the item message channel
    /// (<see cref="PlayerItemActions.ServerNotify"/>). The vendor's goods reach only the owner
    /// (<see cref="StockReceived"/>). The rolled stocks live in a server-side registry keyed by the
    /// NPC's network object id, so the NPC prefab needs no component. Must sit on the
    /// PlayerCharacter prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerWallet))]
    public sealed class PlayerVendor : NetworkBehaviour
    {
        private const ulong NoVendor = 0UL;

        private static readonly List<PlayerVendor> s_Viewers = new();
        private static readonly Func<int, ulong, ItemInstance> s_CreateInstance = ItemFactory.Create;
        private static readonly Func<ItemInstance, VendorRandomRow, int> s_PriceOfRolled = PriceOfRolled;
        private static readonly Func<int, int, int> s_PriceOfFixed = PriceOfFixed;
        private static VendorStocks s_Stocks;

        private readonly List<VendorBuybackEntry> m_Buyback = new();
        private readonly ulong[] m_OwnerClientIds = new ulong[1];
        private ClientRpcParams m_OwnerRpcParams;
        private PlayerInventory m_Inventory;
        private PlayerWallet m_Wallet;
        private PlayerItemActions m_Actions;
        private PlayerProgression m_Progression;
        private UnitStats m_Stats;
        private ulong m_OpenVendorId = NoVendor;

        /// <summary>Owner: the server sent the goods of the vendor the player trades with.</summary>
        public event Action<VendorStockMessage> StockReceived;

        /// <summary>Owner: the trade the player has open, from the first stock message until <see cref="RequestClose"/>.</summary>
        public VendorSession Session { get; } = new();

        /// <summary>Owner: asks the server for the goods of a vendor; the answer arrives as <see cref="StockReceived"/>.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        public void RequestOpen(ulong vendorId)
        {
            if (IsSpawned && IsOwner && vendorId != NoVendor)
            {
                Session.NoteRequested(vendorId);
                OpenServerRpc(vendorId);
            }
        }

        /// <summary>Owner: ends the trade and tells the server that the vendor window was closed, so it stops sending stock updates.</summary>
        public void RequestClose()
        {
            Session.Close();
            if (IsSpawned && IsOwner)
            {
                CloseServerRpc();
            }
        }

        /// <summary>Owner: asks to buy pieces of one of the vendor's fixed goods.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="itemEntry">Entry of the item template.</param>
        /// <param name="count">Pieces; at most one stack.</param>
        public void RequestBuyFixed(ulong vendorId, int itemEntry, int count)
        {
            if (IsSpawned && IsOwner && count > 0)
            {
                BuyFixedServerRpc(vendorId, itemEntry, count);
            }
        }

        /// <summary>Owner: asks to buy a slot of the vendor's rolled stock.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="stockId">Identity of the stock the player looks at (<see cref="VendorStockMessage.StockId"/>).</param>
        /// <param name="slot">Slot index inside that stock.</param>
        public void RequestBuyRolled(ulong vendorId, uint stockId, int slot)
        {
            if (IsSpawned && IsOwner)
            {
                BuyRolledServerRpc(vendorId, stockId, slot);
            }
        }

        /// <summary>Owner: asks to sell pieces of an inventory slot to the vendor.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="inventorySlot">Inventory slot.</param>
        /// <param name="templateId">Item the player sees in that slot.</param>
        /// <param name="count">Pieces to sell.</param>
        public void RequestSell(ulong vendorId, int inventorySlot, int templateId, int count)
        {
            if (IsSpawned && IsOwner && count > 0)
            {
                SellServerRpc(vendorId, inventorySlot, templateId, count);
            }
        }

        /// <summary>Owner: asks to buy back an item he sold.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        /// <param name="index">Index in the buy-back list.</param>
        /// <param name="templateId">Item the player sees at that index.</param>
        public void RequestBuyBack(ulong vendorId, int index, int templateId)
        {
            if (IsSpawned && IsOwner)
            {
                BuyBackServerRpc(vendorId, index, templateId);
            }
        }

        private void Awake()
        {
            m_Inventory = GetComponent<PlayerInventory>();
            m_Wallet = GetComponent<PlayerWallet>();
            m_Actions = GetComponent<PlayerItemActions>();
            m_Progression = GetComponent<PlayerProgression>();
            m_Stats = GetComponent<UnitStats>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_OwnerClientIds[0] = OwnerClientId;
            m_OwnerRpcParams = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = m_OwnerClientIds } };
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            StopViewing();
            m_Buyback.Clear();
            Session.Close();
        }

        private static VendorStocks Stocks => s_Stocks ??= new VendorStocks(unchecked((ulong)DateTime.UtcNow.Ticks));

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private int BuyerLevel => m_Progression != null ? m_Progression.Level : 1;

        private int Gold => m_Wallet != null ? m_Wallet.Gold : 0;

        private static int PriceOfRolled(ItemInstance item, VendorRandomRow row)
        {
            return VendorPrices.BuyPrice(ItemCatalogLoader.GetTemplateOrNull(item.TemplateId), item, 1, row.PriceFactor, VendorSettings.Current);
        }

        /// <summary>Price of one piece of a fixed good, without the affixes an equippable piece only rolls on purchase.</summary>
        private static int PriceOfFixed(int npcEntry, int itemEntry)
        {
            return VendorPrices.FixedBuyPrice(ItemCatalogLoader.GetTemplateOrNull(itemEntry),
                VendorCatalogLoader.Current.FixedPrice(npcEntry, itemEntry), 1, VendorSettings.Current);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Viewers.Clear();
            s_Stocks = null;
        }

        // ---- Server: requests ---------------------------------------------

        [ServerRpc]
        private void OpenServerRpc(ulong vendorId)
        {
            VendorResult result = VendorTrade.CheckAccess(Resolve(vendorId, out NetworkObject vendor, out NpcTemplate template), VendorSettings.Current);
            if (result != VendorResult.Ok)
            {
                Refuse(result);
                return;
            }
            m_OpenVendorId = vendorId;
            if (!s_Viewers.Contains(this))
            {
                s_Viewers.Add(this);
            }
            SendStock(vendor, template);
        }

        [ServerRpc]
        private void CloseServerRpc()
        {
            StopViewing();
        }

        [ServerRpc]
        private void BuyFixedServerRpc(ulong vendorId, int itemEntry, int count)
        {
            VendorSettings settings = VendorSettings.Current;
            VendorAccess access = Resolve(vendorId, out _, out NpcTemplate npc);
            ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(itemEntry);
            int stackMax = item != null && item.IsStackable ? item.StackCount : 1;
            bool offered = npc != null && item != null && count >= 1 && count <= stackMax
                && Contains(VendorCatalogLoader.Current.FixedGoods(npc.Entry), itemEntry);
            ItemInstance instance = offered ? ItemFactory.CreateNew(itemEntry) : ItemInstance.Empty;
            // Preis wie im Fenster: ohne die Affixe, die ein anlegbares Stueck erst beim Kauf rollt.
            int price = offered
                ? VendorPrices.FixedBuyPrice(item, VendorCatalogLoader.Current.FixedPrice(npc.Entry, itemEntry), count, settings)
                : 0;
            bool fits = offered && m_Inventory.RoomFor(instance, count) >= count;
            VendorResult result = VendorTrade.CheckBuyFixed(access, settings, offered, price, Gold, fits);
            if (result != VendorResult.Ok || !m_Wallet.ServerTrySpend(price))
            {
                Refuse(result == VendorResult.Ok ? VendorResult.NotEnoughGold : result);
                return;
            }
            m_Inventory.AddServer(instance, count);
        }

        [ServerRpc]
        private void BuyRolledServerRpc(ulong vendorId, uint stockId, int slot)
        {
            VendorSettings settings = VendorSettings.Current;
            VendorAccess access = Resolve(vendorId, out NetworkObject vendor, out NpcTemplate npc);
            VendorStock stock = npc != null ? StockOf(vendorId, npc) : null;
            bool slotExists = stock != null && stock.HasSlot(slot);
            VendorStockItem offer = slotExists ? stock.Items[slot] : default;
            bool fits = !offer.IsEmpty && m_Inventory.RoomFor(offer.Item, 1) >= 1;
            VendorResult result = VendorTrade.CheckBuyRolled(access, settings, stock != null && stock.Id == stockId, slotExists,
                offer.IsEmpty, offer.Price, Gold, fits);
            if (result == VendorResult.Ok && !m_Wallet.ServerTrySpend(offer.Price))
            {
                result = VendorResult.NotEnoughGold;
            }
            if (result != VendorResult.Ok)
            {
                Refuse(result);
                if (result == VendorResult.StockChanged || result == VendorResult.SoldOut)
                {
                    SendStock(vendor, npc);
                }
                return;
            }
            m_Inventory.AddServer(offer.Item, 1);
            stock.MarkSold(slot);
            NotifyViewers(vendorId);
        }

        [ServerRpc]
        private void SellServerRpc(ulong vendorId, int inventorySlot, int templateId, int count)
        {
            VendorSettings settings = VendorSettings.Current;
            VendorAccess access = Resolve(vendorId, out NetworkObject vendor, out NpcTemplate npc);
            InventoryItem slot = inventorySlot >= 0 && inventorySlot < m_Inventory.Count ? m_Inventory.GetSlot(inventorySlot) : InventoryItem.Empty;
            bool holds = !slot.IsEmpty && templateId > 0 && slot.TemplateId == templateId && count >= 1 && slot.Count >= count;
            int price = holds ? VendorPrices.SellPrice(ItemCatalogLoader.GetTemplateOrNull(templateId), slot.Instance, count, settings) : 0;
            VendorResult result = VendorTrade.CheckSell(access, settings, holds, price);
            if (result != VendorResult.Ok || !m_Inventory.TryRemoveAtServer(inventorySlot, count))
            {
                Refuse(result == VendorResult.Ok ? VendorResult.CannotSell : result);
                return;
            }
            m_Wallet.ServerAdd(price);
            VendorBuyback.Add(m_Buyback, new VendorBuybackEntry(slot.Instance, count, price), settings.BuybackSlots);
            SendStock(vendor, npc);
        }

        [ServerRpc]
        private void BuyBackServerRpc(ulong vendorId, int index, int templateId)
        {
            VendorSettings settings = VendorSettings.Current;
            VendorAccess access = Resolve(vendorId, out NetworkObject vendor, out NpcTemplate npc);
            bool exists = VendorBuyback.Holds(m_Buyback, index, templateId);
            VendorBuybackEntry entry = exists ? m_Buyback[index] : default;
            bool fits = exists && m_Inventory.RoomFor(entry.Item, entry.Count) >= entry.Count;
            VendorResult result = VendorTrade.CheckBuyBack(access, settings, exists, entry.Price, Gold, fits);
            if (result == VendorResult.Ok && !m_Wallet.ServerTrySpend(entry.Price))
            {
                result = VendorResult.NotEnoughGold;
            }
            if (result != VendorResult.Ok)
            {
                Refuse(result);
                if (result == VendorResult.StockChanged)
                {
                    SendStock(vendor, npc);
                }
                return;
            }
            m_Inventory.AddServer(entry.Item, entry.Count);
            m_Buyback.RemoveAt(index);
            SendStock(vendor, npc);
        }

        // ---- Server: helpers ----------------------------------------------

        /// <summary>Finds the vendor and measures what the trade rules need; a missing or unfit vendor yields no template.</summary>
        private VendorAccess Resolve(ulong vendorId, out NetworkObject vendor, out NpcTemplate template)
        {
            vendor = null;
            template = null;
            bool alive = m_Stats == null || !m_Stats.IsDead;
            NetworkManager network = NetworkManager;
            if (vendorId == NoVendor || network == null || network.SpawnManager == null
                || !network.SpawnManager.SpawnedObjects.TryGetValue(vendorId, out NetworkObject found)
                || !NpcInteractions.IsInteractable(found) || !NpcInteractions.TryGetTemplate(found, out template))
            {
                template = null;
                return new VendorAccess(alive, false, float.MaxValue);
            }
            vendor = found;
            return new VendorAccess(alive, true, NpcInteractions.DistanceCells(transform.position, found.transform.position));
        }

        private VendorStock StockOf(ulong vendorId, NpcTemplate npc)
        {
            VendorSettings settings = VendorSettings.Current;
            return Stocks.Get(vendorId, VendorCatalogLoader.Current.ShownRows(npc.Entry, settings.MaxRandomSlots), BuyerLevel, Now,
                VendorCatalogLoader.GearPool, settings, s_CreateInstance, s_PriceOfRolled);
        }

        private void Refuse(VendorResult result)
        {
            if (m_Actions != null)
            {
                m_Actions.ServerNotify(VendorTrade.Message(result));
            }
        }

        private void StopViewing()
        {
            m_OpenVendorId = NoVendor;
            s_Viewers.Remove(this);
        }

        /// <summary>Sends the changed stock to every player who has this vendor open.</summary>
        private static void NotifyViewers(ulong vendorId)
        {
            for (int index = s_Viewers.Count - 1; index >= 0; index--)
            {
                PlayerVendor viewer = s_Viewers[index];
                if (viewer == null || !viewer.IsSpawned)
                {
                    s_Viewers.RemoveAt(index);
                }
                else if (viewer.m_OpenVendorId == vendorId
                    && VendorTrade.CheckAccess(viewer.Resolve(vendorId, out NetworkObject vendor, out NpcTemplate npc), VendorSettings.Current) == VendorResult.Ok)
                {
                    viewer.SendStock(vendor, npc);
                }
            }
        }

        private void SendStock(NetworkObject vendor, NpcTemplate npc)
        {
            if (vendor == null || npc == null)
            {
                return;
            }
            VendorStockMessage message = VendorStockMessage.Create(vendor.NetworkObjectId, npc.Entry,
                VendorCatalogLoader.Current.FixedGoods(npc.Entry), StockOf(vendor.NetworkObjectId, npc), m_Buyback,
                VendorStocks.SecondsUntilRestock(Now, VendorSettings.Current.RestockSeconds), s_PriceOfFixed);
            StockClientRpc(message, m_OwnerRpcParams);
        }

        private static bool Contains(IReadOnlyList<int> values, int value)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (values[index] == value)
                {
                    return true;
                }
            }
            return false;
        }

        [ClientRpc]
        private void StockClientRpc(VendorStockMessage message, ClientRpcParams rpcParams = default)
        {
            if (StockReceived == null)
            {
                // Ohne Fenster bliebe der Handel offen, ohne dass der Spieler ihn sieht.
                RequestClose();
                return;
            }
            if (Session.Accept(message.VendorId))
            {
                StockReceived.Invoke(message);
            }
        }
    }
}
