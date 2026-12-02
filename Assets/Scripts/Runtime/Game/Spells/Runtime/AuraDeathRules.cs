namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Entscheidet, welche Auren den Tod ihres Traegers ueberstehen. Alle anderen
    /// entfernt <see cref="AuraManager.ClearAll"/> beim Tod.
    /// </summary>
    public static class AuraDeathRules
    {
        /// <summary>
        /// True fuer Auren, die beim Tod erhalten bleiben: Spells mit
        /// <see cref="SpellAttributes.PersistsThroughDeath"/>, passive Auren
        /// (<see cref="SpellAttributes.Passive"/>) und
        /// <see cref="AuraType.RepopOntopOfSelf"/> (Reincarnation), das erst durch
        /// den Tod ausgeloest wird.
        /// </summary>
        /// <param name="aura">Aktive Aura des gestorbenen Traegers.</param>
        public static bool SurvivesDeath(Aura aura)
        {
            if (aura == null)
            {
                return false;
            }
            if ((aura.Flags & (AuraFlags.Persistent | AuraFlags.Passive)) != 0)
            {
                return true;
            }
            for (int i = 0; i < aura.Effects.Count; i++)
            {
                if (aura.Effects[i].AuraType == AuraType.RepopOntopOfSelf)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
