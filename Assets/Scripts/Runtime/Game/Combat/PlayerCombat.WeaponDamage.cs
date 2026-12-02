using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private PlayerEquipment m_DamageEquipment;

        /// <summary>
        /// Basisschaden der gefuehrten Main-Hand-Waffe: der Modellwert aus <c>combat/weapons.json</c>,
        /// skaliert mit Item-Level und Qualitaet des ausgeruesteten Items (<see cref="ItemBaseStats"/>).
        /// 0 ohne aufloesbare Waffe.
        /// </summary>
        public int CurrentWeaponBaseDamage => ItemScaledDamage(ResolveCurrentWeapon(), EquipSlot.MainHand);

        /// <summary>Basisschaden der Ranged-Waffe, skaliert wie <see cref="CurrentWeaponBaseDamage"/>; 0 ohne Ranged-Waffe.</summary>
        public int CurrentRangedBaseDamage => ItemScaledDamage(ResolveRangedWeapon(), EquipSlot.Ranged);

        private int ItemScaledDamage(WeaponDefinition weapon, EquipSlot slot)
        {
            if (weapon == null)
            {
                return 0;
            }
            if (m_DamageEquipment == null)
            {
                TryGetComponent(out m_DamageEquipment);
            }
            ItemTemplate template = m_DamageEquipment != null
                ? ItemCatalogLoader.GetTemplateOrNull(m_DamageEquipment.GetEquipped(slot))
                : null;
            // "unarmed" und /weapon fuehren ein Modell ohne Item: dort gilt der Modellwert.
            if (template == null || template.Model != weapon.Id)
            {
                return weapon.BaseDamage;
            }
            return ItemBaseStats.WeaponDamageOf(template, weapon.BaseDamage);
        }
    }
}
