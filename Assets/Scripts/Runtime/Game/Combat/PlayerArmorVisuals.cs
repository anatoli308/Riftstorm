using System.Collections.Generic;
using System.Threading;
using Riftstorm.Game.Items;
using Riftstorm.Game.Sprites;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Shows equipped chest, legs, feet, hands and head items on the FLARE body layers of a
    /// player, on every client that sees the player (the equipment list is public). The item
    /// <c>model</c> picks the atlas through <see cref="ArmorVisuals"/>; an emptied slot or an
    /// unknown model shows the default body layer again. Added by
    /// <see cref="Bootstrap.GamePlayerBootstrap"/> next to <see cref="PlayerEquipmentVisuals"/>,
    /// never on a dedicated server. Atlases come from the loader of the player's gender folder.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerArmorVisuals : MonoBehaviour
    {
        private static readonly EquipSlot[] s_ArmorSlots =
        {
            EquipSlot.Chest, EquipSlot.Legs, EquipSlot.Boots, EquipSlot.Hands, EquipSlot.Helm,
        };

        private static readonly int s_LayerCount = System.Enum.GetValues(typeof(ArmorLayer)).Length;

        /// <summary>Per <see cref="ArmorLayer"/>: default atlas of the layer, which is also the name of its layer object.</summary>
        private readonly string[] m_DefaultAtlas = new string[s_LayerCount];

        /// <summary>Per <see cref="ArmorLayer"/>: atlas the layer shows or is loading.</summary>
        private readonly string[] m_AppliedAtlas = new string[s_LayerCount];

        private FlareCharacter m_Character;
        private FlareAtlasLoader m_Loader;
        private PlayerEquipment m_Equipment;
        private CancellationTokenSource m_Cts;

        /// <summary>
        /// Connects the component once the body layers exist and shows the current equipment.
        /// </summary>
        /// <param name="character">Character with the registered body layers.</param>
        /// <param name="loader">Atlas loader of the player's gender folder.</param>
        /// <param name="equipment">Equipment of the player.</param>
        /// <param name="bodyAtlasIds">Default atlases of the body layers; each layer object carries its atlas name.</param>
        public void Bind(FlareCharacter character, FlareAtlasLoader loader, PlayerEquipment equipment, IReadOnlyList<string> bodyAtlasIds)
        {
            Unbind();
            if (character == null || loader == null || equipment == null || bodyAtlasIds == null)
            {
                return;
            }
            m_Character = character;
            m_Loader = loader;
            m_Equipment = equipment;
            m_Cts = new CancellationTokenSource();

            ArmorVisuals visuals = ArmorVisualsLoader.Current;
            for (int index = 0; index < bodyAtlasIds.Count; index++)
            {
                int layer = (int)visuals.LayerOfBodyAtlas(bodyAtlasIds[index]);
                if (layer != (int)ArmorLayer.None && m_DefaultAtlas[layer] == null)
                {
                    m_DefaultAtlas[layer] = bodyAtlasIds[index];
                    m_AppliedAtlas[layer] = bodyAtlasIds[index];
                }
            }

            m_Equipment.EquipChanged += OnEquipChanged;
            for (int index = 0; index < s_ArmorSlots.Length; index++)
            {
                OnEquipChanged(s_ArmorSlots[index], m_Equipment.GetEquipped(s_ArmorSlots[index]));
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (m_Equipment != null)
            {
                m_Equipment.EquipChanged -= OnEquipChanged;
                m_Equipment = null;
            }
            if (m_Cts != null)
            {
                m_Cts.Cancel();
                m_Cts.Dispose();
                m_Cts = null;
            }
            System.Array.Clear(m_DefaultAtlas, 0, m_DefaultAtlas.Length);
            System.Array.Clear(m_AppliedAtlas, 0, m_AppliedAtlas.Length);
        }

        private void OnEquipChanged(EquipSlot slot, int templateId)
        {
            ArmorLayer layer = ArmorVisuals.LayerOfSlot(slot);
            string defaultAtlas = m_DefaultAtlas[(int)layer];
            if (layer == ArmorLayer.None || defaultAtlas == null)
            {
                return;
            }
            string atlasId = defaultAtlas;
            ItemTemplate template = templateId > 0 ? ItemCatalogLoader.GetTemplateOrNull(templateId) : null;
            if (template != null
                && ArmorVisualsLoader.Current.TryResolve(template.Model, out ArmorLayer modelLayer, out string armorAtlas)
                && modelLayer == layer)
            {
                atlasId = armorAtlas;
            }
            ApplyAsync(layer, atlasId);
        }

        /// <summary>Loads <paramref name="atlasId"/> (cached by the loader) and puts it on the layer, unless the slot changed again meanwhile.</summary>
        private async void ApplyAsync(ArmorLayer layer, string atlasId)
        {
            int index = (int)layer;
            if (m_AppliedAtlas[index] == atlasId)
            {
                return;
            }
            m_AppliedAtlas[index] = atlasId;
            string layerName = m_DefaultAtlas[index];
            CancellationTokenSource cts = m_Cts;

            FlareAtlas atlas;
            try
            {
                atlas = await m_Loader.LoadAsync(atlasId);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[PlayerArmorVisuals] Atlas '{atlasId}' load failed: {exception.Message}");
                return;
            }
            if (cts == null || cts.IsCancellationRequested || m_Character == null || m_AppliedAtlas[index] != atlasId)
            {
                return;
            }
            if (atlas == null)
            {
                Debug.LogWarning($"[PlayerArmorVisuals] No atlas '{atlasId}' for layer {layer}; the layer keeps its last atlas.");
                return;
            }
            m_Character.SetLayerAtlas(layerName, atlas);
        }
    }
}
