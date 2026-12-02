namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Rules around the threat table of an NPC: when it evades, when it accepts threat, who
    /// answers a call for help and how much threat a heal causes.
    /// </summary>
    public static class NpcThreatRules
    {
        /// <summary>Distance in map cells within which idle allies answer a call for help.</summary>
        public static float CallForHelpRangeCells => NpcTuning.Current.CallForHelpRangeCells;

        /// <summary>
        /// True when an NPC in combat has to give up and walk home: nobody is left to fight, or it
        /// was pulled beyond its leash.
        /// </summary>
        /// <param name="hasValidTarget">Whether a living target is left on the threat table.</param>
        /// <param name="beyondLeash">Whether the NPC is farther from home than its leash range.</param>
        public static bool ShouldEvade(bool hasValidTarget, bool beyondLeash)
        {
            return !hasValidTarget || beyondLeash;
        }

        /// <summary>
        /// Whether damage or threat effects count in <paramref name="state"/>. An evading NPC
        /// ignores them until it is home, a dead one has no threat table.
        /// </summary>
        public static bool AcceptsThreat(NpcAIState state)
        {
            return state == NpcAIState.Idle || state == NpcAIState.Combat;
        }

        /// <summary>Whether an NPC joins an ally that entered combat.</summary>
        /// <param name="state">AI state of the NPC that hears the call.</param>
        /// <param name="callerAllowsHelp">Spawn setting of the calling NPC.</param>
        /// <param name="helperAllowsHelp">Spawn setting of the NPC that hears the call.</param>
        /// <param name="sameFaction">Whether both NPCs belong to the same faction.</param>
        /// <param name="distanceCells">Distance between both NPCs in map cells.</param>
        public static bool AnswersCallForHelp(NpcAIState state, bool callerAllowsHelp, bool helperAllowsHelp,
            bool sameFaction, float distanceCells)
        {
            return state == NpcAIState.Idle && callerAllowsHelp && helperAllowsHelp && sameFaction
                && distanceCells <= CallForHelpRangeCells;
        }

        /// <summary>
        /// Threat a healer gains on an NPC that fights the healed unit: the effective heal divided
        /// by <see cref="NpcTuning.HealPerThreatPoint"/> (default 2, so half of it), rounded up;
        /// nothing for overhealing.
        /// </summary>
        /// <param name="effectiveHeal">Health the heal really restored.</param>
        public static int HealThreat(int effectiveHeal)
        {
            int divisor = NpcTuning.Current.HealPerThreatPoint;
            return effectiveHeal > 0 ? (effectiveHeal + divisor - 1) / divisor : 0;
        }

        /// <summary>
        /// Whether a heal makes an NPC hate the healer: the NPC is in combat and has the healed unit
        /// on its threat table. Heals cast by NPCs cause no threat.
        /// </summary>
        /// <param name="state">AI state of the NPC.</param>
        /// <param name="healedIsOnThreatTable">Whether the healed unit is on the NPC's threat table.</param>
        /// <param name="healerIsNpc">Whether the healer is an NPC.</param>
        public static bool HealAddsThreat(NpcAIState state, bool healedIsOnThreatTable, bool healerIsNpc)
        {
            return state == NpcAIState.Combat && healedIsOnThreatTable && !healerIsNpc;
        }
    }
}
