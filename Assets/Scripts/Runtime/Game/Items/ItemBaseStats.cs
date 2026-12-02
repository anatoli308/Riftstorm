using System.Collections.Generic;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Base stats of a concrete item template: the one place that combines
    /// <see cref="ItemBaseStatRules"/> with the armour models, the shield materials and the
    /// template's level and quality. Stat aggregation, combat and tooltips all ask here.
    /// </summary>
    public static class ItemBaseStats
    {
        private static Dictionary<int, int> s_ChestArmorByMaterial;

        /// <summary>
        /// Base armour of <paramref name="template"/>: armour pieces by their model, shields like
        /// a chest piece of their material (<c>armor_type</c>); 0 for everything else.
        /// </summary>
        /// <param name="template">Item template; <c>null</c> gives 0.</param>
        public static int ArmorOf(ItemTemplate template)
        {
            ItemBaseStatRules rules = ItemBaseStatRules.Current;
            if (template == null || rules.SlotWeight(template.EquipType) <= 0f)
            {
                return 0;
            }
            int modelArmor = template.EquipType == EquipType.Shield
                ? ChestArmorOfMaterial(template.ArmorType, rules)
                : ModelArmor(template.Model, rules);
            return rules.Armor(modelArmor, template.EquipType, ItemBaseStatRules.ItemLevel(template), template.Quality);
        }

        /// <summary>Base damage of the weapon item <paramref name="template"/> whose model deals <paramref name="modelDamage"/>.</summary>
        /// <param name="template">Weapon template; <c>null</c> gives the model damage.</param>
        /// <param name="modelDamage">Base damage of the model in <c>combat/weapons.json</c>.</param>
        public static int WeaponDamageOf(ItemTemplate template, int modelDamage)
        {
            if (template == null)
            {
                return modelDamage;
            }
            return ItemBaseStatRules.Current.WeaponDamage(modelDamage, ItemBaseStatRules.ItemLevel(template), template.Quality);
        }

        /// <summary>Forgets the shield materials derived from the item catalog. For tests.</summary>
        public static void ResetCacheForTesting()
        {
            s_ChestArmorByMaterial = null;
        }

        private static int ModelArmor(string model, ItemBaseStatRules rules)
        {
            return ArmorModelCatalog.Current.TryGetArmor(model, out int armor) ? armor : rules.UnlistedModelArmor;
        }

        /// <summary>Model armour of the chest pieces that share the material of a shield.</summary>
        private static int ChestArmorOfMaterial(int armorType, ItemBaseStatRules rules)
        {
            Dictionary<int, int> byMaterial = s_ChestArmorByMaterial ?? BuildChestArmorByMaterial();
            // Erst merken, wenn die Ruestungsmodelle lesbar waren.
            if (ArmorModelCatalog.Current.Count > 0)
            {
                s_ChestArmorByMaterial = byMaterial;
            }
            return byMaterial.TryGetValue(armorType, out int armor) ? armor : rules.UnlistedModelArmor;
        }

        private static Dictionary<int, int> BuildChestArmorByMaterial()
        {
            Dictionary<int, int> byMaterial = new();
            ArmorModelCatalog models = ArmorModelCatalog.Current;
            foreach (ItemTemplate template in ItemCatalogLoader.AllTemplates.Values)
            {
                if (template.EquipType != EquipType.Chest || template.ArmorType <= 0 || byMaterial.ContainsKey(template.ArmorType))
                {
                    continue;
                }
                if (models.TryGetArmor(template.Model, out int armor))
                {
                    byMaterial.Add(template.ArmorType, armor);
                }
            }
            return byMaterial;
        }
    }
}
