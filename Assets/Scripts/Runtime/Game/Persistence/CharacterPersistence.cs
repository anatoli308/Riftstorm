using System;
using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Pvp;
using Riftstorm.Game.Spells;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Server: captures everything a spawned player owns into a <see cref="CharacterSnapshot"/> and
    /// applies a snapshot to a spawned player through the server APIs of its components. The rules
    /// live in <see cref="Riftstorm.Gameplay.Progression.SnapshotProgress"/>,
    /// <see cref="SnapshotInventory"/> and <see cref="SnapshotItems"/>; this class only moves data
    /// between them and the components, in a fixed order.
    /// </summary>
    public static class CharacterPersistence
    {
        private static readonly Func<int, ItemTemplate> s_FindTemplate = ItemCatalogLoader.GetTemplateOrNull;
        private static readonly Func<int, bool> s_AffixExists = AffixExists;
        private static readonly List<ItemInstance> s_LooseBags = new();
        private static readonly List<SnapshotSlotItem> s_Equipment = new();

        /// <summary>
        /// Server: the snapshot of <paramref name="player"/> as it is now. A dead player is saved
        /// with health 0; a position outside every map is not saved.
        /// </summary>
        /// <param name="player">Spawned player object whose components still hold their state.</param>
        public static CharacterSnapshot Capture(GameObject player)
        {
            CharacterSnapshot snapshot = new();
            if (player.TryGetComponent(out PlayerProgression progression))
            {
                progression.ServerCaptureProgress(snapshot);
            }
            CaptureInventory(player, snapshot);
            CaptureEquipment(player, snapshot);
            if (player.TryGetComponent(out PlayerWallet wallet))
            {
                snapshot.Gold = wallet.Gold;
            }
            if (player.TryGetComponent(out UnitStats stats))
            {
                snapshot.Health = stats.IsDead ? 0 : stats.CurrentHp;
                snapshot.Mana = stats.CurrentMana;
            }
            if (player.TryGetComponent(out PlayerPvp pvp))
            {
                snapshot.PvpEnabled = pvp.IsPvpEnabled;
                snapshot.HardcoreEnabled = pvp.IsHardcoreEnabled;
            }
            snapshot.Position = CapturePosition(player.transform.position);
            return snapshot;
        }

        /// <summary>
        /// Server: replaces everything <paramref name="player"/> owns by the snapshot. Order:
        /// belongings cleared, progress (base values, passives), bags, inventory, equipment, gold,
        /// health and mana, PvP switches, position. A snapshot saved dead starts alive with full
        /// health and mana at a spawn anchor of its map. Refused as a whole (nothing changes) for a
        /// newer format, an unspawned player or empty catalogs.
        /// </summary>
        /// <param name="player">Spawned, living player object; its identity is already set.</param>
        /// <param name="snapshot">Saved character.</param>
        public static SnapshotApplyResult Apply(GameObject player, CharacterSnapshot snapshot)
        {
            string refusal = RefusalReason(player, snapshot);
            if (refusal != null)
            {
                return SnapshotApplyResult.Refused(refusal);
            }
            SnapshotApplyResult result = new();
            player.TryGetComponent(out PlayerInventory inventory);
            player.TryGetComponent(out PlayerBags bags);
            player.TryGetComponent(out PlayerEquipment equipment);
            // An empty affix catalog (load failure) must not erase the rolls.
            Func<int, bool> affixExists = AffixCatalogLoader.Affixes.Count > 0 ? s_AffixExists : null;

            ClearBelongings(inventory, bags, equipment);
            if (player.TryGetComponent(out PlayerProgression progression))
            {
                progression.ServerRestoreProgress(snapshot, result.Warnings);
            }
            RestoreBags(bags, snapshot, affixExists, result);
            RestoreInventory(inventory, bags, snapshot, affixExists, result);
            RestoreEquipment(equipment, inventory, snapshot, affixExists, result);
            if (player.TryGetComponent(out PlayerWallet wallet))
            {
                wallet.ServerRestore(snapshot.Gold);
            }
            bool wasDead = snapshot.Health == 0;
            if (player.TryGetComponent(out UnitStats stats))
            {
                stats.ServerRestoreVitals(wasDead ? CharacterSnapshot.FullVital : snapshot.Health,
                    wasDead ? CharacterSnapshot.FullVital : snapshot.Mana);
            }
            if (player.TryGetComponent(out PlayerPvp pvp))
            {
                pvp.ServerRestoreSwitches(snapshot.PvpEnabled, snapshot.HardcoreEnabled);
            }
            RestorePosition(player, snapshot.Position, wasDead, result);
            return result;
        }

        /// <summary>True when <paramref name="position"/> names a cell of a map with <paramref name="mapSize"/> cells per side.</summary>
        /// <param name="position">Saved position; may be <c>null</c>.</param>
        /// <param name="mapSize">Cells per side of the map.</param>
        public static bool IsOnMap(SnapshotPosition position, int mapSize)
        {
            return position != null
                && position.X >= 0f && position.X < mapSize
                && position.Y >= 0f && position.Y < mapSize;
        }

        private static string RefusalReason(GameObject player, CharacterSnapshot snapshot)
        {
            if (player == null || snapshot == null)
            {
                return "No player or no snapshot.";
            }
            if (snapshot.Version > CharacterSnapshot.CurrentVersion)
            {
                return $"The snapshot has version {snapshot.Version}; this build applies up to version {CharacterSnapshot.CurrentVersion}.";
            }
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsServer || !player.TryGetComponent(out NetworkObject networkObject) || !networkObject.IsSpawned)
            {
                return "A snapshot is applied on the server to a spawned player only.";
            }
            bool holdsItems = snapshot.Inventory.Count > 0 || snapshot.Equipment.Count > 0 || snapshot.Bags.Count > 0;
            if (holdsItems && ItemCatalogLoader.AllTemplates.Count == 0)
            {
                return "The item catalog is empty; applying would drop every item.";
            }
            if (snapshot.Spells.Count > 0 && SpellCatalogLoader.AllTemplates.Count == 0)
            {
                return "The spell catalog is empty; applying would drop every ability.";
            }
            return null;
        }

        // ---- Capture ----

        private static void CaptureInventory(GameObject player, CharacterSnapshot snapshot)
        {
            if (!player.TryGetComponent(out PlayerInventory inventory))
            {
                return;
            }
            player.TryGetComponent(out PlayerBags bags);
            int[] bagSizes = BagSizes(bags);
            for (int bagSlot = 0; bagSlot < bagSizes.Length; bagSlot++)
            {
                ItemInstance bag = bags.GetBag(bagSlot);
                if (!bag.IsEmpty)
                {
                    snapshot.Bags.Add(new SnapshotSlotItem { Slot = bagSlot, Item = SnapshotItems.FromInstance(bag) });
                }
            }
            InventoryItem[] slots = new InventoryItem[inventory.Count];
            for (int slot = 0; slot < slots.Length; slot++)
            {
                slots[slot] = inventory.GetSlot(slot);
            }
            SnapshotInventory.Capture(slots, InventorySettings.Current.BackpackSlots, bagSizes, snapshot.Inventory);
        }

        private static void CaptureEquipment(GameObject player, CharacterSnapshot snapshot)
        {
            if (!player.TryGetComponent(out PlayerEquipment equipment))
            {
                return;
            }
            for (int slot = 1; slot <= PlayerEquipment.SlotCount; slot++)
            {
                int templateId = equipment.GetEquipped((EquipSlot)slot);
                if (templateId <= 0)
                {
                    continue;
                }
                ItemInstance instance = equipment.GetEquippedInstance((EquipSlot)slot);
                if (instance.IsEmpty)
                {
                    instance = ItemInstance.FromTemplate(templateId);
                }
                snapshot.Equipment.Add(new SnapshotSlotItem { Slot = slot, Item = SnapshotItems.FromInstance(instance) });
            }
        }

        private static SnapshotPosition CapturePosition(Vector3 position)
        {
            WorldMaps maps = Object.FindFirstObjectByType<WorldMaps>();
            WorldMap map = maps != null ? maps.FindAt(position) : null;
            if (map == null)
            {
                return null;
            }
            Vector2 cell = map.WorldToCell(position);
            return new SnapshotPosition { Map = map.MapId, X = cell.x, Y = cell.y };
        }

        // ---- Apply ----

        private static void ClearBelongings(PlayerInventory inventory, PlayerBags bags, PlayerEquipment equipment)
        {
            for (int slot = 0; inventory != null && slot < PlayerInventory.MaxSlots; slot++)
            {
                if (!inventory.GetSlot(slot).IsEmpty)
                {
                    inventory.TrySetSlotServer(slot, InventoryItem.Empty);
                }
            }
            for (int bagSlot = 0; bags != null && bagSlot < bags.BagSlotCount; bagSlot++)
            {
                bags.ServerTake(bagSlot, out ItemInstance _);
            }
            for (int slot = 1; equipment != null && slot <= PlayerEquipment.SlotCount; slot++)
            {
                equipment.TryTakeServer((EquipSlot)slot, out ItemInstance _);
            }
        }

        /// <summary>Equips the saved bags; a bag that cannot be worn any more waits for a free inventory slot.</summary>
        private static void RestoreBags(PlayerBags bags, CharacterSnapshot snapshot, Func<int, bool> affixExists, SnapshotApplyResult result)
        {
            s_LooseBags.Clear();
            for (int index = 0; index < snapshot.Bags.Count; index++)
            {
                SnapshotSlotItem saved = snapshot.Bags[index];
                if (!SnapshotItems.TryToInstance(saved.Item, s_FindTemplate, affixExists, result,
                        out ItemInstance bag, out ItemTemplate _))
                {
                    continue;
                }
                if (bags == null || !bags.ServerEquipNew(bag, saved.Slot))
                {
                    s_LooseBags.Add(bag);
                }
            }
        }

        private static void RestoreInventory(PlayerInventory inventory, PlayerBags bags, CharacterSnapshot snapshot,
            Func<int, bool> affixExists, SnapshotApplyResult result)
        {
            if (inventory != null)
            {
                InventoryItem[] slots = new InventoryItem[PlayerInventory.MaxSlots];
                SnapshotInventory.Restore(snapshot.Inventory, slots, InventorySettings.Current.BackpackSlots, BagSizes(bags),
                    s_FindTemplate, affixExists, result);
                for (int slot = 0; slot < slots.Length; slot++)
                {
                    if (!slots[slot].IsEmpty)
                    {
                        inventory.TrySetSlotServer(slot, slots[slot]);
                    }
                }
            }
            for (int index = 0; index < s_LooseBags.Count; index++)
            {
                StoreLoose(inventory, s_LooseBags[index], "Bag", result);
            }
            s_LooseBags.Clear();
        }

        /// <summary>
        /// Equips the saved items in slot order (main hand before off-hand) through the checks of a
        /// normal equip; an item the character can no longer wear goes to the inventory.
        /// </summary>
        private static void RestoreEquipment(PlayerEquipment equipment, PlayerInventory inventory, CharacterSnapshot snapshot,
            Func<int, bool> affixExists, SnapshotApplyResult result)
        {
            s_Equipment.Clear();
            s_Equipment.AddRange(snapshot.Equipment);
            s_Equipment.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            for (int index = 0; index < s_Equipment.Count; index++)
            {
                if (!SnapshotItems.TryToInstance(s_Equipment[index].Item, s_FindTemplate, affixExists, result,
                        out ItemInstance instance, out ItemTemplate _))
                {
                    continue;
                }
                if (equipment == null || !equipment.TryEquipNewServer(instance))
                {
                    StoreLoose(inventory, instance, "Equipped item", result);
                }
            }
            s_Equipment.Clear();
        }

        private static void StoreLoose(PlayerInventory inventory, ItemInstance instance, string what, SnapshotApplyResult result)
        {
            if (inventory != null && inventory.TryAddInstanceServer(instance))
            {
                result.Warn($"{what} {instance.TemplateId} can no longer be worn and was put into the inventory.");
                return;
            }
            result.Lost($"{what} {instance.TemplateId} can no longer be worn, found no free inventory slot and was lost.");
        }

        /// <summary>
        /// Moves the player to the saved cell when its map is in the scene; a character saved dead
        /// or outside the map's cells goes to a spawn anchor of that map. Without the map the
        /// player keeps the start position.
        /// </summary>
        private static void RestorePosition(GameObject player, SnapshotPosition saved, bool atSpawnAnchor, SnapshotApplyResult result)
        {
            if (saved == null)
            {
                return;
            }
            WorldMaps maps = Object.FindFirstObjectByType<WorldMaps>();
            WorldMap map = maps != null ? maps.Find(saved.Map) : null;
            if (map == null || !player.TryGetComponent(out NetworkObject networkObject))
            {
                result.Warn($"Map {saved.Map} is not in the scene; the character starts at the start position.");
                return;
            }
            if (atSpawnAnchor || !IsOnMap(saved, map.Size))
            {
                maps.ServerPlaceOnMap(networkObject, map);
                return;
            }
            maps.ServerMoveTo(networkObject, map, map.CellToWorld(saved.X, saved.Y));
        }

        private static int[] BagSizes(PlayerBags bags)
        {
            int[] sizes = new int[bags != null ? bags.BagSlotCount : 0];
            for (int bagSlot = 0; bagSlot < sizes.Length; bagSlot++)
            {
                sizes[bagSlot] = bags.GetBagSize(bagSlot);
            }
            return sizes;
        }

        private static bool AffixExists(int affixId) => AffixCatalogLoader.TryGetAffix(affixId, out ItemAffix _);
    }
}
