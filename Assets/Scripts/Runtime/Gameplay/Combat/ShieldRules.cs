namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Entscheidet, ob eine Einheit ein Schild traegt und was es zur Block-Chance beitraegt.
    /// Spieler blocken mit der ausgeruesteten Offhand, NPCs ueber ihren Schild-Skill.
    /// </summary>
    public static class ShieldRules
    {
        /// <summary>
        /// True, wenn die Einheit blocken und Schild-Spells wirken kann.
        /// </summary>
        /// <param name="usesEquipment">True fuer Spieler: dann zaehlt nur die Offhand.</param>
        /// <param name="offhand">Ausgeruestete Offhand oder <c>null</c>.</param>
        /// <param name="shieldSkill">Schild-Skill; fuer NPCs das Signal "hat Schild".</param>
        public static bool HasShield(bool usesEquipment, OffhandDefinition offhand, int shieldSkill)
        {
            return usesEquipment ? offhand != null && offhand.CanBlock : shieldSkill > 0;
        }

        /// <summary>
        /// Block-Rating in Prozent, das die ausgeruestete Offhand beitraegt; 0 ohne
        /// blockfaehige Offhand.
        /// </summary>
        /// <param name="offhand">Ausgeruestete Offhand oder <c>null</c>.</param>
        public static int EquipmentBlockRating(OffhandDefinition offhand)
        {
            return offhand != null && offhand.CanBlock && offhand.BlockChance > 0 ? offhand.BlockChance : 0;
        }
    }
}
