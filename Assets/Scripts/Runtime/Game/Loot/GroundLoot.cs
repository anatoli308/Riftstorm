using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Npc;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Server-authoritative registry of all loot on the ground of the Game scene. One in-scene
    /// NetworkObject; the list is readable by every client and written by the server only.
    /// The server drops the loot of killed NPCs here, expires it, hands gold to players that
    /// walk over it and serves pickup requests. Clients render from the list and its events
    /// through the <see cref="GroundLootView"/> this registry creates on them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundLoot : NetworkBehaviour
    {
        private const float CheckIntervalSeconds = 0.25f;
        private const int PlacementAttempts = 6;

        private readonly NetworkList<GroundLootEntry> m_Entries = new(
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly List<LootDrop> m_Drops = new();
        private DropRandom m_Random;
        private Func<Vector2, Vector2, bool> m_IsFree;
        private WorldMaps m_Maps;
        private uint m_LastId;
        private float m_NextCheckTime;
        private GroundLootView m_View;

        /// <summary>The registry of the loaded Game scene; <c>null</c> until it is spawned.</summary>
        public static GroundLoot Instance { get; private set; }

        /// <summary>Number of entries on the ground.</summary>
        public int Count => m_Entries.Count;

        /// <summary>Current server time in seconds, the clock of reservations and lifetimes.</summary>
        public double ServerTime => NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0;

        /// <summary>Every peer: an entry appeared.</summary>
        public event Action<GroundLootEntry> Added;

        /// <summary>Every peer: an entry disappeared (picked up, expired or evicted).</summary>
        public event Action<GroundLootEntry> Removed;

        /// <summary>Every peer: an entry changed in place (its count after a partial pickup).</summary>
        public event Action<GroundLootEntry> Changed;

        /// <summary>Every peer: the whole list was replaced; enumerate it again.</summary>
        public event Action Reset;

        /// <summary>Entry at <paramref name="index"/> (0..<see cref="Count"/> - 1), oldest first.</summary>
        public GroundLootEntry GetAt(int index) => m_Entries[index];

        /// <summary>Finds the entry with <paramref name="id"/>.</summary>
        public bool TryGet(uint id, out GroundLootEntry entry)
        {
            int index = IndexOf(id);
            entry = index >= 0 ? m_Entries[index] : default;
            return index >= 0;
        }

        /// <summary>True when <paramref name="clientId"/> may pick <paramref name="entry"/> up right now.</summary>
        public bool MayPickUp(in GroundLootEntry entry, ulong clientId)
        {
            return GroundLootRules.MayPickUp(entry, clientId, ServerTime);
        }

        /// <summary>Server: puts <paramref name="count"/> pieces of an item on the ground. Returns the entry id, 0 on refusal.</summary>
        /// <param name="position">World position.</param>
        /// <param name="item">Item instance.</param>
        /// <param name="count">Number of pieces.</param>
        /// <param name="reservedFor">Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</param>
        public uint ServerDropItem(Vector2 position, ItemInstance item, int count, ulong reservedFor)
        {
            if (!IsServer || item.IsEmpty || count <= 0)
            {
                return 0;
            }
            return ServerAddEntry(position, item, count, 0, reservedFor);
        }

        /// <summary>Server: puts gold on the ground. Returns the entry id, 0 on refusal.</summary>
        /// <param name="position">World position.</param>
        /// <param name="amount">Amount of gold.</param>
        /// <param name="reservedFor">Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</param>
        public uint ServerDropGold(Vector2 position, int amount, ulong reservedFor)
        {
            if (!IsServer || amount <= 0)
            {
                return 0;
            }
            return ServerAddEntry(position, ItemInstance.Empty, 0, amount, reservedFor);
        }

        /// <summary>
        /// Server: puts an item of <paramref name="batch"/> on the ground, scattered around its origin
        /// with the batch's lifetime and reservation. Returns the entry id, 0 on refusal.
        /// </summary>
        /// <param name="batch">Group of drops the item belongs to.</param>
        /// <param name="item">Item instance.</param>
        /// <param name="count">Number of pieces.</param>
        public uint ServerDropItem(ref LootBatch batch, ItemInstance item, int count)
        {
            if (!IsServer || item.IsEmpty || count <= 0)
            {
                return 0;
            }
            return ServerAddBatchEntry(ref batch, item, count, 0);
        }

        /// <summary>Server: puts gold of <paramref name="batch"/> on the ground. Returns the entry id, 0 on refusal.</summary>
        /// <param name="batch">Group of drops the gold belongs to.</param>
        /// <param name="amount">Amount of gold.</param>
        public uint ServerDropGold(ref LootBatch batch, int amount)
        {
            if (!IsServer || amount <= 0)
            {
                return 0;
            }
            return ServerAddBatchEntry(ref batch, ItemInstance.Empty, 0, amount);
        }

        /// <summary>
        /// Server: validates and executes a pickup of <paramref name="lootId"/> by <paramref name="player"/>.
        /// Items go into the inventory as far as they fit (the rest stays on the ground), gold into
        /// the wallet.
        /// </summary>
        /// <param name="player">Player object of the requester.</param>
        /// <param name="lootId">Id of the entry.</param>
        public LootPickupResult ServerPickUp(NetworkObject player, uint lootId)
        {
            int index = IsServer && player != null ? IndexOf(lootId) : -1;
            if (index < 0)
            {
                return LootPickupResult.NotFound;
            }
            GroundLootEntry entry = m_Entries[index];
            bool alive = !player.TryGetComponent(out UnitStats stats) || !stats.IsDead;
            float distanceCells = CellMapSpace.CellDistance(player.transform.position - (Vector3)entry.Position);
            LootPickupResult result = GroundLootRules.CheckPickup(
                entry, player.OwnerClientId, alive, distanceCells, ServerTime, DropRules.Current);
            if (result != LootPickupResult.Ok)
            {
                return result;
            }
            if (entry.IsGold)
            {
                if (!player.TryGetComponent(out PlayerWallet wallet) || !wallet.ServerAdd(entry.Gold))
                {
                    return LootPickupResult.NotFound;
                }
                m_Entries.RemoveAt(index);
                return LootPickupResult.Ok;
            }
            int added = player.TryGetComponent(out PlayerInventory inventory) ? inventory.AddServer(entry.Item, entry.Count) : 0;
            if (added >= entry.Count)
            {
                m_Entries.RemoveAt(index);
                return LootPickupResult.Ok;
            }
            if (added > 0)
            {
                entry.Count -= added;
                m_Entries[index] = entry;
            }
            return LootPickupResult.InventoryFull;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            Instance = this;
            m_Entries.OnListChanged += OnListChanged;
            if (IsClient)
            {
                m_View = GroundLootView.Create(this);
            }
            if (IsServer)
            {
                m_Random = new SeededDropRandom(Guid.NewGuid().GetHashCode());
                m_IsFree = IsFreePosition;
                // Tabellen jetzt bauen, nicht beim ersten Kill.
                _ = LootTablesLoader.Current;
                NpcKillNotifier.Killed += OnNpcKilled;
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Entries.OnListChanged -= OnListChanged;
            if (m_View != null)
            {
                Destroy(m_View.gameObject);
                m_View = null;
            }
            if (IsServer)
            {
                NpcKillNotifier.Killed -= OnNpcKilled;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.time < m_NextCheckTime)
            {
                return;
            }
            m_NextCheckTime = Time.time + CheckIntervalSeconds;
            double now = ServerTime;
            for (int index = m_Entries.Count - 1; index >= 0; index--)
            {
                if (GroundLootRules.IsExpired(m_Entries[index], now))
                {
                    m_Entries.RemoveAt(index);
                }
            }
            ServerCollectGoldNearPlayers(now);
        }

        private void ServerCollectGoldNearPlayers(double now)
        {
            float range = DropRules.Current.AutoPickupGoldRangeCells;
            if (range <= 0f || m_Entries.Count == 0)
            {
                return;
            }
            IReadOnlyList<NetworkClient> clients = NetworkManager.ConnectedClientsList;
            for (int clientIndex = 0; clientIndex < clients.Count; clientIndex++)
            {
                NetworkObject player = clients[clientIndex].PlayerObject;
                if (player == null || !player.TryGetComponent(out PlayerWallet wallet)
                    || (player.TryGetComponent(out UnitStats stats) && stats.IsDead))
                {
                    continue;
                }
                Vector3 position = player.transform.position;
                for (int index = m_Entries.Count - 1; index >= 0; index--)
                {
                    GroundLootEntry entry = m_Entries[index];
                    if (entry.IsGold
                        && GroundLootRules.MayPickUp(entry, player.OwnerClientId, now)
                        && CellMapSpace.CellDistance(position - (Vector3)entry.Position) <= range
                        && wallet.ServerAdd(entry.Gold))
                    {
                        m_Entries.RemoveAt(index);
                    }
                }
            }
        }

        private void OnNpcKilled(NpcKill kill)
        {
            NpcController npc = kill.Npc;
            if (npc == null)
            {
                return;
            }
            DropRules rules = DropRules.Current;
            NpcLootSource source = NpcLootSource.From(npc.Template, npc.Level, npc.IsElite, npc.IsBoss);
            // Die Find-Stats zaehlen fuer den Spieler, dem die Drops reserviert werden.
            ICombatUnit ownerUnit = ResolveOwnerUnit(kill);
            IUnitStats finder = ownerUnit?.Stats;
            LootRoller.Roll(source, LootTablesLoader.Current, rules, m_Random, m_Drops,
                finder != null ? finder.MagicFind : 0, finder != null ? finder.GoldFind : 0);
            ulong owner = ownerUnit is NetworkBehaviour ownerBehaviour ? ownerBehaviour.OwnerClientId : GroundLootEntry.NoOwner;
            Vector2 corpse = npc.transform.position;
            for (int index = 0; index < m_Drops.Count; index++)
            {
                ServerPlaceDrop(m_Drops[index], corpse, owner, rules);
            }
            m_Drops.Clear();
        }

        private void ServerPlaceDrop(LootDrop drop, Vector2 corpse, ulong owner, DropRules rules)
        {
            if (drop.IsGold)
            {
                ServerDropGold(NextPosition(corpse, rules), drop.Gold, owner);
                return;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(drop.ItemEntry);
            if (template == null)
            {
                return;
            }
            // Jedes nicht stapelbare Stueck bekommt seinen eigenen Affix-Wurf.
            int piles = template.IsStackable ? 1 : drop.Count;
            int perPile = template.IsStackable ? drop.Count : 1;
            for (int pile = 0; pile < piles; pile++)
            {
                ServerDropItem(NextPosition(corpse, rules), ItemFactory.CreateNew(drop.ItemEntry), perPile, owner);
            }
        }

        private Vector2 NextPosition(Vector2 corpse, DropRules rules)
        {
            return GroundLootRules.PickPosition(corpse, rules.ScatterCells, m_Random, m_IsFree, PlacementAttempts);
        }

        private bool IsFreePosition(Vector2 corpse, Vector2 candidate)
        {
            if (m_Maps == null)
            {
                m_Maps = FindAnyObjectByType<WorldMaps>();
            }
            return (m_Maps == null || m_Maps.FindAt(candidate) != null)
                && WorldCollision2D.IsPathClear(corpse, candidate, WorldCollision2D.DefaultFootRadius);
        }

        /// <summary>The killer when it is a player, else the first participant, else nobody.</summary>
        private static ICombatUnit ResolveOwnerUnit(NpcKill kill)
        {
            if (kill.Killer != null && kill.Killer.IsPlayer && kill.Killer is NetworkBehaviour)
            {
                return kill.Killer;
            }
            IReadOnlyList<ICombatUnit> participants = kill.Participants;
            if (participants != null && participants.Count > 0 && participants[0] is NetworkBehaviour)
            {
                return participants[0];
            }
            return null;
        }

        private uint ServerAddBatchEntry(ref LootBatch batch, ItemInstance item, int count, int gold)
        {
            Vector2 position = GroundLootRules.PickPosition(batch.Origin, batch.ScatterCells, m_Random, m_IsFree, PlacementAttempts);
            uint id = ServerAddEntry(position, item, count, gold, batch.ReservedFor, batch.Placed,
                batch.LifetimeSeconds, batch.ReservedSeconds);
            batch.Placed++;
            return id;
        }

        private uint ServerAddEntry(Vector2 position, ItemInstance item, int count, int gold, ulong reservedFor,
            int protectedNewest = 0, double lifetimeSeconds = -1.0, double reservedSeconds = -1.0)
        {
            DropRules rules = DropRules.Current;
            for (int evict = GroundLootRules.EntriesToEvict(m_Entries.Count, protectedNewest, rules); evict > 0; evict--)
            {
                m_Entries.RemoveAt(0);
            }
            m_LastId = m_LastId == uint.MaxValue ? 1u : m_LastId + 1u;
            // Negative Zeiten = die Werte der Drop-Regeln.
            m_Entries.Add(GroundLootRules.CreateEntry(m_LastId, position, item, count, gold, reservedFor, ServerTime,
                lifetimeSeconds < 0.0 ? rules.LifetimeSeconds : lifetimeSeconds,
                reservedSeconds < 0.0 ? rules.OwnerReservedSeconds : reservedSeconds));
            return m_LastId;
        }

        private int IndexOf(uint id)
        {
            for (int index = 0; id != 0 && index < m_Entries.Count; index++)
            {
                if (m_Entries[index].Id == id)
                {
                    return index;
                }
            }
            return -1;
        }

        private void OnListChanged(NetworkListEvent<GroundLootEntry> change)
        {
            switch (change.Type)
            {
                case NetworkListEvent<GroundLootEntry>.EventType.Add:
                case NetworkListEvent<GroundLootEntry>.EventType.Insert:
                    Added?.Invoke(change.Value);
                    break;
                case NetworkListEvent<GroundLootEntry>.EventType.Remove:
                case NetworkListEvent<GroundLootEntry>.EventType.RemoveAt:
                    // Ohne den entfernten Wert bleibt nur, die Liste neu zu lesen.
                    if (change.Value.Id != 0) { Removed?.Invoke(change.Value); }
                    else { Reset?.Invoke(); }
                    break;
                case NetworkListEvent<GroundLootEntry>.EventType.Value:
                    Changed?.Invoke(change.Value);
                    break;
                default:
                    Reset?.Invoke();
                    break;
            }
        }
    }
}
