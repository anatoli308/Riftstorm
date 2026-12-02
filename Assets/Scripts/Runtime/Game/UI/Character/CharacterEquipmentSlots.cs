using System.Collections.Generic;
using Riftstorm.Game.Items;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// The equipment slots of the character window: icon and quality border of the equipped
    /// items, the instance tooltip, click to take an item off and dragging it into the inventory.
    /// </summary>
    internal sealed class CharacterEquipmentSlots
    {
        private const string k_SlotClass = "character-slot";

        private readonly Dictionary<EquipSlot, ItemSlotView> m_Views = new();
        private readonly ItemTooltipSource m_TooltipSource = new();
        private readonly ItemDropRouter m_Router = new();
        private readonly TooltipPanel m_Tooltip;
        private PlayerEquipment m_Equipment;
        private EquipSlot m_HoveredSlot = EquipSlot.None;

        /// <summary>Builds one slot per layout entry of <paramref name="config"/> inside <paramref name="panel"/>.</summary>
        /// <param name="panel">Panel of the character window.</param>
        /// <param name="overlayRoot">Full-screen root of the document; carries the drag ghost.</param>
        /// <param name="config">Layout and textures.</param>
        /// <param name="tooltip">Tooltip overlay of the window.</param>
        public CharacterEquipmentSlots(VisualElement panel, VisualElement overlayRoot, CharacterConfig config, TooltipPanel tooltip)
        {
            m_Tooltip = tooltip;
            if (config.slots == null)
            {
                return;
            }
            Texture2D idleFrame = CharacterConfigLoader.LoadTextureOrNull(config.slotIdleTexture);
            Texture2D hoverFrame = CharacterConfigLoader.LoadTextureOrNull(config.slotHoverTexture);
            Texture2D pressFrame = CharacterConfigLoader.LoadTextureOrNull(config.slotPressTexture);
            ItemIconDrag drag = new(overlayRoot, config.slotSize);

            foreach (CharacterSlotLayout layout in config.slots)
            {
                if (layout == null || m_Views.ContainsKey(layout.slot))
                {
                    continue;
                }
                EquipSlot slot = layout.slot;
                VisualElement element = HudStyle.BuildTexturedActionSlot(
                    config.slotSize, keyBind: null, idleFrame, hoverFrame, pressFrame);
                element.name = $"character-slot-{slot}";
                element.AddToClassList(k_SlotClass);
                element.style.position = Position.Absolute;
                element.style.left = layout.x;
                element.style.top = layout.y;

                ItemSlotView view = new(element, config.itemIconKeyPrefix, config.qualityBorderWidth, countFontSize: 0f);
                drag.Register(element, () => view.HasItem, () => view.Icon,
                    () => m_Router.Unequip(slot),
                    onRightClicked: null,
                    (position, _) => m_Router.DropFromEquipment(slot, position));
                element.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(slot));
                element.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip(slot));

                panel.Add(element);
                m_Views[slot] = view;
            }
        }

        /// <summary>Shows the equipment of <paramref name="player"/>; <c>null</c> unbinds.</summary>
        /// <param name="player">Local player object.</param>
        /// <param name="equipment">Its equipment component.</param>
        public void Bind(NetworkObject player, PlayerEquipment equipment)
        {
            m_Equipment = equipment;
            m_TooltipSource.Bind(player);
            m_Router.Bind(player);
            foreach (KeyValuePair<EquipSlot, ItemSlotView> pair in m_Views)
            {
                pair.Value.Render(equipment != null ? equipment.GetEquipped(pair.Key) : 0, 1);
            }
        }

        /// <summary>Redraws <paramref name="slot"/> after its content changed to <paramref name="templateId"/>.</summary>
        /// <param name="slot">Equipment slot.</param>
        /// <param name="templateId">Entry of the equipped template; 0 = empty.</param>
        public void Render(EquipSlot slot, int templateId)
        {
            if (!m_Views.TryGetValue(slot, out ItemSlotView view))
            {
                return;
            }
            view.Render(templateId, 1);
            if (slot == m_HoveredSlot)
            {
                ShowTooltip(slot);
            }
        }

        /// <summary>The slot under a panel position, e.g. the end of a drag.</summary>
        /// <param name="panelPosition">Position in panel coordinates.</param>
        /// <param name="slot">Slot found there.</param>
        public bool TryGetSlotAt(Vector2 panelPosition, out EquipSlot slot)
        {
            foreach (KeyValuePair<EquipSlot, ItemSlotView> pair in m_Views)
            {
                if (pair.Value.Root.worldBound.Contains(panelPosition))
                {
                    slot = pair.Key;
                    return true;
                }
            }
            slot = EquipSlot.None;
            return false;
        }

        /// <summary>Hides the tooltip, e.g. when the window closes.</summary>
        public void HideTooltip()
        {
            m_HoveredSlot = EquipSlot.None;
            m_Tooltip?.Hide();
        }

        private void ShowTooltip(EquipSlot slot)
        {
            m_HoveredSlot = slot;
            if (m_Tooltip == null || m_Equipment == null || !m_Views.TryGetValue(slot, out ItemSlotView view))
            {
                return;
            }
            int templateId = m_Equipment.GetEquipped(slot);
            if (templateId <= 0)
            {
                m_Tooltip.Hide();
                return;
            }
            // Die Instanz-Liste kann auf Clients einen Moment hinter der Template-Liste liegen.
            ItemInstance instance = m_Equipment.GetEquippedInstance(slot);
            if (instance.TemplateId != templateId)
            {
                instance = ItemInstance.FromTemplate(templateId);
            }
            m_TooltipSource.Show(m_Tooltip, instance, 1, view.Root.worldBound);
        }

        private void HideTooltip(EquipSlot slot)
        {
            if (m_HoveredSlot == slot)
            {
                m_HoveredSlot = EquipSlot.None;
            }
            m_Tooltip?.Hide();
        }
    }
}
