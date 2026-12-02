using System;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Combat;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private Action<bool> m_ItemCastFinished;
        private int m_ItemCastSpell;

        /// <summary>
        /// Server: wirkt den Spell eines benutzten Items ueber den normalen Cast-Pfad (Caster-Gates,
        /// Cooldown, Cooldown-Kategorie, Cast-Zeit), aber ohne die Pruefung auf gelernte Spells.
        /// Ablehnungen gehen als Cast-Fehler an den Owner.
        /// </summary>
        /// <param name="spellEntry">Spell des Items (<c>spell_1</c>).</param>
        /// <param name="targetNetworkObjectId">Aktuelles Ziel des Owners; 0 ohne Ziel.</param>
        /// <param name="finished">
        /// Wird genau einmal gerufen: <c>true</c>, sobald der Spell gewirkt wurde (das Item ist
        /// verbraucht), <c>false</c> bei Ablehnung oder Abbruch.
        /// </param>
        internal void ServerCastFromItem(int spellEntry, ulong targetNetworkObjectId, Action<bool> finished)
        {
            if (!IsServer)
            {
                finished?.Invoke(false);
                return;
            }
            ServerResolveItemCast(0, false);
            m_ItemCastSpell = spellEntry;
            m_ItemCastFinished = finished;
            ServerBeginSpellCast(spellEntry, targetNetworkObjectId, Vector3.zero, false, OwnerClientId, reportFailures: true);
            // Sofort-Spells sind hier schon aufgeloest; ohne laufenden Cast wurde die Anfrage abgelehnt.
            if (m_CurrentState != CastingState)
            {
                ServerResolveItemCast(0, false);
            }
        }

        /// <summary>
        /// Server: meldet dem wartenden Item das Ende eines Casts. Jeder beendete Cast loest die
        /// Anfrage auf; verbraucht wird nur, wenn genau der Item-Spell gewirkt wurde.
        /// </summary>
        private void ServerResolveItemCast(int spellEntry, bool succeeded)
        {
            Action<bool> finished = m_ItemCastFinished;
            if (finished == null)
            {
                return;
            }
            bool consumed = succeeded && spellEntry == m_ItemCastSpell;
            m_ItemCastFinished = null;
            m_ItemCastSpell = 0;
            finished(consumed);
        }

        /// <summary>
        /// Server: prueft, ob der Kampf ein Item in einem Waffen-Slot nutzen kann. Main-Hand und
        /// Fernkampf brauchen ein Model aus dem WeaponCatalog (Fernkampf eine Fernkampfwaffe), die
        /// Off-Hand eines aus dem OffhandCatalog und keine Zweihandwaffe in der Main-Hand. Alle
        /// anderen Slots sind immer zulaessig.
        /// </summary>
        /// <param name="slot">Ziel-Slot.</param>
        /// <param name="template">Template des Items.</param>
        internal bool ServerAcceptsEquipment(EquipSlot slot, ItemTemplate template)
        {
            if (slot != EquipSlot.MainHand && slot != EquipSlot.Offhand && slot != EquipSlot.Ranged)
            {
                return true;
            }
            if (template == null || string.IsNullOrEmpty(template.Model) || template.Model == "0")
            {
                return false;
            }
            if (slot == EquipSlot.Offhand)
            {
                WeaponDefinition mainHand = ResolveCurrentWeapon();
                if (mainHand != null && mainHand.IsTwoHanded)
                {
                    return false;
                }
                m_OffhandCatalogLoader ??= ServiceLocator.Get<OffhandCatalogLoader>();
                OffhandCatalog offhands = m_OffhandCatalogLoader?.GetCached();
                return offhands != null && offhands.TryGet(template.Model, out OffhandDefinition _);
            }
            m_WeaponCatalogLoader ??= ServiceLocator.Get<WeaponCatalogLoader>();
            WeaponCatalog weapons = m_WeaponCatalogLoader?.GetCached();
            if (weapons == null || !weapons.TryGet(template.Model, out WeaponDefinition weapon))
            {
                return false;
            }
            return slot != EquipSlot.Ranged || weapon.IsRanged;
        }
    }
}
