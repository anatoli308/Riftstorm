using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Npc;
using Riftstorm.Game.UI;
using Riftstorm.Game.Vendors;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Interaction of the local player with the world: chooses the hardware cursor from what lies
    /// under the mouse and runs the Interact key (<see cref="GameActions.Interact"/>) and the left
    /// click on an NPC that offers an interaction. Order of the key: the thing under the cursor,
    /// else the current target, else the nearest vendor or loot in reach. Lives next to the loot
    /// input on clients; all rules stay on the server.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldInteractInput : MonoBehaviour
    {
        private GroundLootPickupInput m_Loot;
        private NetworkObject m_Player;
        private UnitStats m_PlayerStats;
        private PlayerItemActions m_Actions;
        private PlayerVendor m_Vendor;
        private PlayerTargetingInput m_Targeting;
        private TargetSelection m_TargetSelection;
        private GroundTargetPicker m_GroundPicker;
        private ulong m_HoveredId = TargetSelection.NoTarget;
        private NetworkObject m_Hovered;
        private UnitStats m_HoveredStats;

        /// <summary>Connects the input with the loot input whose hover and pickup it uses.</summary>
        /// <param name="loot">Pickup input of the loot view.</param>
        internal void Bind(GroundLootPickupInput loot)
        {
            m_Loot = loot;
        }

        private void OnDisable()
        {
            SetHovered(TargetSelection.NoTarget);
            if (m_Player != null)
            {
                CursorService.Set(CursorKind.Default);
            }
            m_Player = null;
        }

        private void Update()
        {
            if (!TryResolvePlayer())
            {
                return;
            }
            SetHovered(m_Targeting != null ? m_Targeting.CurrentHoveredTargetId : TargetSelection.NoTarget);
            bool friendlyNpc = NpcInteractions.IsFriendlyNpc(m_HoveredStats);
            bool hostile = m_HoveredStats != null && CombatRelations.MayHarm(m_PlayerStats, m_HoveredStats);
            bool interactable = friendlyNpc && NpcInteractions.IsInteractable(m_Hovered);
            bool lootHovered = m_Loot != null && m_Loot.HoveredId != 0;
            CursorService.Set(CursorRules.Choose(hostile, interactable, lootHovered));

            if (m_PlayerStats != null && m_PlayerStats.IsDead)
            {
                return;
            }
            if (GameInput.WasPressed(GameActions.Interact))
            {
                Interact(interactable, lootHovered);
            }
            else if (interactable && !IsAiming && GameInput.WasPressed(GameActions.WorldSelect))
            {
                // Der Klick waehlt das Ziel bereits ueber PlayerTargetingInput.
                InteractWithNpc(m_Hovered, selectTarget: false);
            }
        }

        private bool IsAiming => m_GroundPicker != null && m_GroundPicker.IsActive;

        private bool TryResolvePlayer()
        {
            if (m_Player != null && m_Player.IsSpawned)
            {
                return true;
            }
            m_Player = null;
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject player = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            if (player == null || !player.TryGetComponent(out m_Actions))
            {
                return false;
            }
            m_Player = player;
            m_Vendor = player.GetComponent<PlayerVendor>();
            m_PlayerStats = player.GetComponent<UnitStats>();
            m_Targeting = player.GetComponentInChildren<PlayerTargetingInput>();
            m_TargetSelection = player.GetComponentInChildren<TargetSelection>();
            m_GroundPicker = player.GetComponentInChildren<GroundTargetPicker>();
            return true;
        }

        /// <summary>Resolves the hovered unit once per change of the hover id.</summary>
        private void SetHovered(ulong hoveredId)
        {
            if (hoveredId == m_HoveredId && (hoveredId == TargetSelection.NoTarget || m_Hovered != null))
            {
                return;
            }
            m_HoveredId = hoveredId;
            m_Hovered = FindSpawned(hoveredId);
            m_HoveredStats = m_Hovered != null ? m_Hovered.GetComponent<UnitStats>() : null;
        }

        private static NetworkObject FindSpawned(ulong networkObjectId)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (networkObjectId == TargetSelection.NoTarget || network == null || network.SpawnManager == null)
            {
                return null;
            }
            return network.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject found) ? found : null;
        }

        private void Interact(bool hoveredIsInteractable, bool lootHovered)
        {
            if (hoveredIsInteractable)
            {
                InteractWithNpc(m_Hovered, selectTarget: true);
                return;
            }
            if (lootHovered)
            {
                m_Loot.Interact(m_Loot.HoveredId);
                return;
            }
            NetworkObject target = FindSpawned(m_TargetSelection != null ? m_TargetSelection.CurrentTargetId : TargetSelection.NoTarget);
            if (NpcInteractions.IsInteractable(target))
            {
                InteractWithNpc(target, selectTarget: false);
                return;
            }
            InteractWithNearest();
        }

        /// <summary>The nearest vendor within the interaction range or loot within the pickup range, whichever is closer.</summary>
        private void InteractWithNearest()
        {
            NetworkObject nearestNpc = FindNearestNpc(out float npcDistance);
            uint lootId = 0;
            float lootDistance = float.MaxValue;
            bool hasLoot = m_Loot != null && m_Loot.TryFindNearestInRange(out lootId, out lootDistance);
            if (nearestNpc != null && (!hasLoot || npcDistance <= lootDistance))
            {
                InteractWithNpc(nearestNpc, selectTarget: true);
            }
            else if (hasLoot)
            {
                m_Loot.Interact(lootId);
            }
        }

        private NetworkObject FindNearestNpc(out float distanceCells)
        {
            distanceCells = VendorSettings.Current.InteractRangeCells;
            NetworkObject nearest = null;
            Vector3 origin = m_Player.transform.position;
            FlareNpcSpawner[] spawners = FindObjectsByType<FlareNpcSpawner>(FindObjectsSortMode.None);
            for (int index = 0; index < spawners.Length; index++)
            {
                FlareNpcSpawner spawner = spawners[index];
                if (!NpcInteractions.Offers(spawner.Template))
                {
                    continue;
                }
                float distance = NpcInteractions.DistanceCells(origin, spawner.transform.position);
                if (distance <= distanceCells && spawner.TryGetComponent(out NetworkObject npc) && NpcInteractions.IsInteractable(npc))
                {
                    nearest = npc;
                    distanceCells = distance;
                }
            }
            return nearest;
        }

        /// <summary>Opens the interaction of the NPC when the player stands within range; optionally selects it first.</summary>
        private void InteractWithNpc(NetworkObject npc, bool selectTarget)
        {
            if (npc == null)
            {
                return;
            }
            if (selectTarget && m_TargetSelection != null && m_TargetSelection.CurrentTargetId != npc.NetworkObjectId)
            {
                m_TargetSelection.RequestSelectTargetServerRpc(npc.NetworkObjectId);
            }
            float distance = NpcInteractions.DistanceCells(m_Player.transform.position, npc.transform.position);
            if (distance > VendorSettings.Current.InteractRangeCells)
            {
                m_Actions.ShowOwnerMessage(NpcInteractions.TooFarMessage);
                return;
            }
            if (m_Vendor != null)
            {
                m_Vendor.RequestOpen(npc.NetworkObjectId);
            }
        }
    }
}
