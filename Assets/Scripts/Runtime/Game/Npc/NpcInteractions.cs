using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Decides which NPCs a player can interact with. Implemented interaction: trade
    /// (<see cref="NpcFlagsMask.Vendor"/>, or goods in the vendor data). Server and clients ask
    /// here, so the cursor, the Interact key and the server's check agree.
    /// </summary>
    public static class NpcInteractions
    {
        /// <summary>Message for an interaction from beyond the interaction range.</summary>
        public const string TooFarMessage = Loot.GroundLootRules.TooFarMessage;

        /// <summary>True when <paramref name="template"/> offers an interaction the game implements.</summary>
        /// <param name="template">Template of the NPC; may be <c>null</c>.</param>
        public static bool Offers(NpcTemplate template)
        {
            if (template == null)
            {
                return false;
            }
            return (template.NpcFlags & NpcFlagsMask.Vendor) != 0 || Vendors.VendorCatalogLoader.Current.HasGoods(template.Entry);
        }

        /// <summary>True for an NPC that is no enemy of players (<see cref="CombatRelations.IsHostileToPlayers"/>); only those trade.</summary>
        /// <param name="unit">Unit to check; may be <c>null</c>.</param>
        public static bool IsFriendlyNpc(ICombatUnit unit)
        {
            return unit != null && !unit.IsPlayer && !CombatRelations.IsHostileToPlayers(unit.FactionId);
        }

        /// <summary>
        /// True when a unit can be interacted with: a living friendly NPC whose template offers an
        /// interaction.
        /// </summary>
        /// <param name="isFriendlyNpc">Result of <see cref="IsFriendlyNpc"/>.</param>
        /// <param name="isDead">The unit is dead.</param>
        /// <param name="template">Template of the NPC; may be <c>null</c>.</param>
        public static bool IsInteractable(bool isFriendlyNpc, bool isDead, NpcTemplate template)
        {
            return isFriendlyNpc && !isDead && Offers(template);
        }

        /// <summary>Template of a spawned NPC object, read from its spawner.</summary>
        /// <param name="npc">Network object of the NPC; may be <c>null</c>.</param>
        /// <param name="template">Its template, or <c>null</c>.</param>
        public static bool TryGetTemplate(NetworkObject npc, out NpcTemplate template)
        {
            template = npc != null && npc.TryGetComponent(out FlareNpcSpawner spawner) ? spawner.Template : null;
            return template != null;
        }

        /// <summary>True when the NPC object is a living friendly NPC that offers an interaction.</summary>
        /// <param name="npc">Network object of the NPC; may be <c>null</c>.</param>
        public static bool IsInteractable(NetworkObject npc)
        {
            if (npc == null || !npc.IsSpawned || !npc.TryGetComponent(out UnitStats stats))
            {
                return false;
            }
            TryGetTemplate(npc, out NpcTemplate template);
            return IsInteractable(IsFriendlyNpc(stats), stats.IsDead, template);
        }

        /// <summary>Distance between two world positions in map cells.</summary>
        /// <param name="from">World position of the player.</param>
        /// <param name="to">World position of the NPC.</param>
        public static float DistanceCells(Vector3 from, Vector3 to)
        {
            return CellMapSpace.CellDistance(to - from);
        }
    }
}
