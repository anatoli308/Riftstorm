using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Picking loot up with the mouse on the local client. A left click on a loot sprite or its
    /// label asks the server for the pickup when the player stands within the pickup range. From
    /// further away the player walks there first (right-click-move scheme) and the request follows
    /// on arrival, unless another command replaced the walk; the keyboard scheme never walks on its
    /// own and answers with a message. All rules stay on the server.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundLootPickupInput : MonoBehaviour
    {
        /// <summary>The walk stops short by the configured margin, but never by more than this share of the range.</summary>
        private const float MinArrivalRangeShare = 0.5f;

        private GroundLootView m_View;
        private Camera m_Camera;
        private NetworkObject m_Player;
        private PlayerItemActions m_Actions;
        private MobaCommandController m_Commands;
        private GroundTargetPicker m_GroundPicker;
        private UnitStats m_Stats;
        private uint m_PendingId;
        private Vector2 m_PendingPosition;

        /// <summary>Id of the loot entry under the mouse; 0 when there is none.</summary>
        public uint HoveredId { get; private set; }

        /// <summary>Connects the input with the view whose loot can be clicked.</summary>
        /// <param name="view">View with the visible loot.</param>
        internal void Bind(GroundLootView view)
        {
            m_View = view;
        }

        /// <summary>Picks loot up the way a left click on it does: at once within range, else after walking there.</summary>
        /// <param name="lootId">Id of the entry in <see cref="GroundLoot"/>.</param>
        internal void Interact(uint lootId)
        {
            if (m_View != null && m_Player != null && lootId != 0)
            {
                HandleClick(lootId);
            }
        }

        /// <summary>Nearest visible loot within the pickup range that the player may pick up.</summary>
        /// <param name="lootId">Id of the entry; 0 when there is none.</param>
        /// <param name="distanceCells">Its distance in map cells.</param>
        internal bool TryFindNearestInRange(out uint lootId, out float distanceCells)
        {
            lootId = 0;
            distanceCells = float.MaxValue;
            if (m_View == null || m_Player == null)
            {
                return false;
            }
            IReadOnlyList<GroundLootVisual> visible = m_View.Visible;
            float range = DropRules.Current.PickupRangeCells;
            for (int index = 0; index < visible.Count; index++)
            {
                GroundLootVisual visual = visible[index];
                float distance = DistanceCells(visual.Entry.Position);
                if (visual.IsResting && distance <= range && distance < distanceCells
                    && m_View.Loot.MayPickUp(visual.Entry, m_Player.OwnerClientId))
                {
                    lootId = visual.Id;
                    distanceCells = distance;
                }
            }
            return lootId != 0;
        }

        private void OnDisable()
        {
            HoveredId = 0;
            m_PendingId = 0;
            WorldPointerClaim.Set(this, false);
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (m_View == null || mouse == null || !TryResolvePlayer() || !TryResolveCamera())
            {
                HoveredId = 0;
                WorldPointerClaim.Set(this, false);
                return;
            }
            // Waehrend ein Bodenziel gewaehlt wird, gehoert der Linksklick dem Zauber.
            bool aiming = m_GroundPicker != null && m_GroundPicker.IsActive;
            HoveredId = aiming || WorldPointerClaim.IsOverHud ? 0u : FindHovered(mouse.position.ReadValue());
            WorldPointerClaim.Set(this, HoveredId != 0);
            if (HoveredId != 0 && GameInput.WasPressed(GameActions.WorldSelect))
            {
                HandleClick(HoveredId);
            }
            UpdatePendingPickup();
        }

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
            m_Commands = player.GetComponentInChildren<MobaCommandController>();
            m_GroundPicker = player.GetComponentInChildren<GroundTargetPicker>();
            m_Stats = player.GetComponent<UnitStats>();
            m_PendingId = 0;
            return true;
        }

        private bool TryResolveCamera()
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }
            return m_Camera != null;
        }

        /// <summary>The entry whose label, else whose sprite, lies under the mouse.</summary>
        private uint FindHovered(Vector2 mouseScreen)
        {
            IReadOnlyList<GroundLootVisual> visible = m_View.Visible;
            Vector2 mouseGui = new(mouseScreen.x, Screen.height - mouseScreen.y);
            for (int index = 0; index < visible.Count; index++)
            {
                GroundLootVisual visual = visible[index];
                if (visual.IsResting && visual.LabelShown && visual.LabelRect.Contains(mouseGui))
                {
                    return visual.Id;
                }
            }

            Vector2 mouseWorld = m_Camera.ScreenToWorldPoint(mouseScreen);
            float padding = m_View.Config.spritePickPadding;
            uint best = 0;
            float bestDistance = float.MaxValue;
            for (int index = 0; index < visible.Count; index++)
            {
                GroundLootVisual visual = visible[index];
                if (!visual.IsResting || visual.Renderer.sprite == null)
                {
                    continue;
                }
                Bounds bounds = visual.Renderer.bounds;
                Vector2 offset = mouseWorld - (Vector2)bounds.center;
                if (Mathf.Abs(offset.x) > bounds.extents.x + padding || Mathf.Abs(offset.y) > bounds.extents.y + padding)
                {
                    continue;
                }
                float distance = offset.sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = visual.Id;
                }
            }
            return best;
        }

        private void HandleClick(uint lootId)
        {
            GroundLoot loot = m_View.Loot;
            if (!loot.TryGet(lootId, out GroundLootEntry entry) || (m_Stats != null && m_Stats.IsDead))
            {
                return;
            }
            m_PendingId = 0;
            if (!loot.MayPickUp(entry, m_Player.OwnerClientId))
            {
                m_Actions.ShowOwnerMessage(GroundLootRules.ReservedMessage);
                return;
            }
            if (DistanceCells(entry.Position) <= DropRules.Current.PickupRangeCells)
            {
                m_Actions.RequestPickup(lootId);
                return;
            }
            if (m_Commands == null || !m_Commands.CommandMoveTo(entry.Position))
            {
                m_Actions.ShowOwnerMessage(GroundLootRules.TooFarMessage);
                return;
            }
            m_PendingId = lootId;
            m_PendingPosition = entry.Position;
        }

        /// <summary>Sends the pickup once the walk brought the player into range; drops it when the walk was replaced.</summary>
        private void UpdatePendingPickup()
        {
            if (m_PendingId == 0)
            {
                return;
            }
            if (m_Commands == null || !m_Commands.IsMovingToPoint(m_PendingPosition)
                || !m_View.Loot.TryGet(m_PendingId, out GroundLootEntry entry))
            {
                m_PendingId = 0;
                return;
            }
            float range = DropRules.Current.PickupRangeCells;
            float arrivalRange = Mathf.Max(range - m_View.Config.pickupRangeMarginCells, range * MinArrivalRangeShare);
            if (DistanceCells(entry.Position) <= arrivalRange)
            {
                m_Actions.RequestPickup(m_PendingId);
                m_PendingId = 0;
            }
        }

        private float DistanceCells(Vector2 lootPosition)
        {
            return CellMapSpace.CellDistance(m_Player.transform.position - (Vector3)lootPosition);
        }
    }
}
