using System.Collections.Generic;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>Outcome of a progression request.</summary>
    public enum ProgressionResult : byte
    {
        /// <summary>The request was applied (or would be).</summary>
        Ok = 0,
        /// <summary>No unspent stat point.</summary>
        NoStatPoints = 1,
        /// <summary>The stat cannot be raised with stat points.</summary>
        StatNotSpendable = 2,
        /// <summary>No unspent skill point.</summary>
        NoSkillPoints = 3,
        /// <summary>The ability cannot be learned (not a class ability or not usable yet).</summary>
        NotLearnable = 4,
        /// <summary>The ability is already known.</summary>
        AlreadyKnown = 5,
        /// <summary>The ability is not known.</summary>
        NotKnown = 6,
        /// <summary>The ability has no ranks.</summary>
        RankNotRaisable = 7,
        /// <summary>The ability is at its highest rank.</summary>
        RankAtMaximum = 8,
        /// <summary>The next rank needs a higher character level.</summary>
        RankNeedsLevel = 9,
        /// <summary>The character has no progression data yet.</summary>
        NotReady = 10,
        /// <summary>No unspent talent point.</summary>
        NoTalentPoints = 11,
    }

    /// <summary>Point pool that pays for learning an ability and raising its rank.</summary>
    public enum SpellPointPool : byte
    {
        /// <summary>Skill points: active abilities.</summary>
        Skill = 0,
        /// <summary>Talent points: talents (passive abilities).</summary>
        Talent = 1,
    }

    /// <summary>User-facing texts of <see cref="ProgressionResult"/>.</summary>
    public static class ProgressionResultStrings
    {
        /// <summary>Short message for <paramref name="result"/>.</summary>
        /// <param name="result">Outcome of a request.</param>
        public static string Get(ProgressionResult result) => result switch
        {
            ProgressionResult.Ok => "OK",
            ProgressionResult.NoStatPoints => "No stat points left.",
            ProgressionResult.StatNotSpendable => "That stat cannot be raised.",
            ProgressionResult.NoSkillPoints => "No skill points left.",
            ProgressionResult.NotLearnable => "That ability cannot be learned.",
            ProgressionResult.AlreadyKnown => "You already know that ability.",
            ProgressionResult.NotKnown => "You have not learned that ability.",
            ProgressionResult.RankNotRaisable => "That ability has no ranks.",
            ProgressionResult.RankAtMaximum => "That ability is at its highest rank.",
            ProgressionResult.RankNeedsLevel => "Your level is too low for the next rank.",
            ProgressionResult.NoTalentPoints => "No talent points left.",
            _ => "Not available.",
        };
    }

    /// <summary>
    /// Progress of one character: level, experience, unspent and spent points, known abilities
    /// with their rank. Holds the rules of levelling and spending; knows nothing about networking.
    /// </summary>
    public sealed class CharacterProgress
    {
        /// <summary>Cost of learning an ability or raising its rank, in points of its pool.</summary>
        public const int SkillPointCost = 1;

        private readonly ProgressionTables m_Tables;
        private readonly ProgressionRules m_Rules;
        private readonly int[] m_SpentPoints = new int[PrimaryStats.Count];
        private readonly Dictionary<int, int> m_SpellRanks = new();

        /// <summary>Creates a level 1 character without points and abilities.</summary>
        /// <param name="tables">Level table.</param>
        /// <param name="rules">Progression rules.</param>
        public CharacterProgress(ProgressionTables tables, ProgressionRules rules)
        {
            m_Tables = tables;
            m_Rules = rules;
            Level = 1;
        }

        /// <summary>Character level, 1..<see cref="ProgressionTables.MaxLevel"/>.</summary>
        public int Level { get; private set; }

        /// <summary>Experience collected within the current level; 0 at the highest level.</summary>
        public int Experience { get; private set; }

        /// <summary>Unspent stat points.</summary>
        public int StatPoints { get; private set; }

        /// <summary>Unspent skill points.</summary>
        public int SkillPoints { get; private set; }

        /// <summary>Unspent talent points.</summary>
        public int TalentPoints { get; private set; }

        /// <summary>True at the highest level of the table.</summary>
        public bool IsMaxLevel => Level >= m_Tables.MaxLevel;

        /// <summary>Experience the current level needs for the next one; 0 at the highest level.</summary>
        public int ExperienceToNextLevel => IsMaxLevel ? 0 : m_Tables.GetLevel(Level).ExperienceToNext;

        /// <summary>Number of known abilities.</summary>
        public int KnownSpellCount => m_SpellRanks.Count;

        /// <summary>Known abilities with their rank.</summary>
        public IReadOnlyDictionary<int, int> SpellRanks => m_SpellRanks;

        /// <summary>Stat points spent on <paramref name="stat"/>.</summary>
        /// <param name="stat">Primary stat.</param>
        public int GetSpentPoints(PrimaryStat stat)
        {
            return PrimaryStats.IsDefined((int)stat) ? m_SpentPoints[(int)stat] : 0;
        }

        /// <summary>True when the ability <paramref name="spellEntry"/> is known.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public bool IsSpellKnown(int spellEntry) => m_SpellRanks.ContainsKey(spellEntry);

        /// <summary>Rank of <paramref name="spellEntry"/>; 0 when it is not known.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public int GetSpellRank(int spellEntry)
        {
            return m_SpellRanks.TryGetValue(spellEntry, out int rank) ? rank : 0;
        }

        /// <summary>
        /// Starts a new level 1 character: the starting stat and skill points of
        /// <paramref name="start"/>, the starting talent points of the rules, nothing spent, and the
        /// always known abilities plus its starting abilities at rank 1.
        /// </summary>
        /// <param name="start">What a new character starts with.</param>
        public void Reset(CharacterStart start)
        {
            Level = 1;
            Experience = 0;
            StatPoints = start.StartingStatPoints;
            SkillPoints = start.StartingSkillPoints;
            TalentPoints = m_Rules.StartingTalentPoints;
            System.Array.Clear(m_SpentPoints, 0, m_SpentPoints.Length);
            m_SpellRanks.Clear();
            AddAtFirstRank(m_Rules.AlwaysKnownSpells);
            AddAtFirstRank(start.StartingSpells);
        }

        /// <summary>
        /// Adds experience and levels up as often as it suffices: the cost of each level is
        /// subtracted, the rest carries over. At the highest level experience stays at 0.
        /// </summary>
        /// <param name="amount">Experience gained; values below 1 change nothing.</param>
        /// <returns>Number of levels gained.</returns>
        public int AddExperience(int amount)
        {
            if (amount <= 0 || IsMaxLevel)
            {
                return 0;
            }
            long experience = (long)Experience + amount;
            int gained = 0;
            while (!IsMaxLevel && experience >= m_Tables.GetLevel(Level).ExperienceToNext)
            {
                experience -= m_Tables.GetLevel(Level).ExperienceToNext;
                GainLevel();
                gained++;
            }
            Experience = IsMaxLevel ? 0 : (int)experience;
            return gained;
        }

        /// <summary>
        /// Sets the level directly (development command). Every level gained grants its points;
        /// lowering the level takes nothing back. Experience restarts at 0.
        /// </summary>
        /// <param name="level">Wanted level, clamped to the table.</param>
        /// <returns>Number of levels gained (0 when lowered or unchanged).</returns>
        public int SetLevel(int level)
        {
            int target = System.Math.Clamp(level, 1, m_Tables.MaxLevel);
            int gained = 0;
            while (Level < target)
            {
                GainLevel();
                gained++;
            }
            Level = target;
            Experience = 0;
            return gained;
        }

        /// <summary>Adds unspent points (level-up, development command).</summary>
        /// <param name="statPoints">Stat points to add; negative values are ignored.</param>
        /// <param name="skillPoints">Skill points to add; negative values are ignored.</param>
        /// <param name="talentPoints">Talent points to add; negative values are ignored.</param>
        public void GrantPoints(int statPoints, int skillPoints, int talentPoints = 0)
        {
            StatPoints += System.Math.Max(0, statPoints);
            SkillPoints += System.Math.Max(0, skillPoints);
            TalentPoints += System.Math.Max(0, talentPoints);
        }

        /// <summary>Whether one stat point can be spent on <paramref name="stat"/>.</summary>
        /// <param name="stat">Primary stat.</param>
        public ProgressionResult CheckSpendStatPoint(PrimaryStat stat)
        {
            if (!m_Rules.IsSpendable(stat))
            {
                return ProgressionResult.StatNotSpendable;
            }
            return StatPoints > 0 ? ProgressionResult.Ok : ProgressionResult.NoStatPoints;
        }

        /// <summary>Spends one stat point on <paramref name="stat"/> (+1) when <see cref="CheckSpendStatPoint"/> allows it.</summary>
        /// <param name="stat">Primary stat.</param>
        public ProgressionResult SpendStatPoint(PrimaryStat stat)
        {
            ProgressionResult result = CheckSpendStatPoint(stat);
            if (result == ProgressionResult.Ok)
            {
                StatPoints--;
                m_SpentPoints[(int)stat]++;
            }
            return result;
        }

        /// <summary>Whether the ability can be learned for one point of <paramref name="pool"/>.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        /// <param name="isLearnable">Whether the spell is a learnable, usable ability.</param>
        /// <param name="pool">Pool that pays: skill points for abilities, talent points for talents.</param>
        public ProgressionResult CheckLearnSpell(int spellEntry, bool isLearnable, SpellPointPool pool = SpellPointPool.Skill)
        {
            if (IsSpellKnown(spellEntry))
            {
                return ProgressionResult.AlreadyKnown;
            }
            if (!isLearnable)
            {
                return ProgressionResult.NotLearnable;
            }
            return CheckPool(pool);
        }

        /// <summary>Learns the ability at rank 1 for one point of <paramref name="pool"/> when <see cref="CheckLearnSpell"/> allows it.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        /// <param name="isLearnable">Whether the spell is a learnable, usable ability.</param>
        /// <param name="pool">Pool that pays.</param>
        public ProgressionResult LearnSpell(int spellEntry, bool isLearnable, SpellPointPool pool = SpellPointPool.Skill)
        {
            ProgressionResult result = CheckLearnSpell(spellEntry, isLearnable, pool);
            if (result == ProgressionResult.Ok)
            {
                Pay(pool);
                m_SpellRanks[spellEntry] = 1;
            }
            return result;
        }

        /// <summary>
        /// Whether the rank of a known ability can be raised by 1 for one point of <paramref name="pool"/>:
        /// the ability must have ranks and the new rank must not exceed its highest rank or the character level.
        /// </summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        /// <param name="hasRanks">Whether the spell can be levelled up.</param>
        /// <param name="pool">Pool that pays.</param>
        /// <param name="maxRank">Value of <c>max_rank</c> of this spell; 0 = the rules' maximum (<see cref="HighestRank"/>).</param>
        public ProgressionResult CheckRaiseSpellRank(
            int spellEntry, bool hasRanks, SpellPointPool pool = SpellPointPool.Skill, int maxRank = 0)
        {
            int rank = GetSpellRank(spellEntry);
            if (rank <= 0)
            {
                return ProgressionResult.NotKnown;
            }
            if (!hasRanks)
            {
                return ProgressionResult.RankNotRaisable;
            }
            if (rank >= HighestRank(maxRank))
            {
                return ProgressionResult.RankAtMaximum;
            }
            if (rank >= Level)
            {
                return ProgressionResult.RankNeedsLevel;
            }
            return CheckPool(pool);
        }

        /// <summary>Raises the rank by 1 for one point of <paramref name="pool"/> when <see cref="CheckRaiseSpellRank"/> allows it.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        /// <param name="hasRanks">Whether the spell can be levelled up.</param>
        /// <param name="pool">Pool that pays.</param>
        /// <param name="maxRank">Highest rank of this spell; 0 = the rules' maximum.</param>
        public ProgressionResult RaiseSpellRank(
            int spellEntry, bool hasRanks, SpellPointPool pool = SpellPointPool.Skill, int maxRank = 0)
        {
            ProgressionResult result = CheckRaiseSpellRank(spellEntry, hasRanks, pool, maxRank);
            if (result == ProgressionResult.Ok)
            {
                Pay(pool);
                m_SpellRanks[spellEntry]++;
            }
            return result;
        }

        /// <summary>Highest rank of a spell with the template value <paramref name="maxRank"/>, see <see cref="ProgressionRules.HighestRank"/>.</summary>
        /// <param name="maxRank">Value of <c>max_rank</c> of the spell; 0 = the rules' maximum.</param>
        public int HighestRank(int maxRank)
        {
            return m_Rules.HighestRank(maxRank);
        }

        private ProgressionResult CheckPool(SpellPointPool pool)
        {
            if (pool == SpellPointPool.Talent)
            {
                return TalentPoints >= SkillPointCost ? ProgressionResult.Ok : ProgressionResult.NoTalentPoints;
            }
            return SkillPoints >= SkillPointCost ? ProgressionResult.Ok : ProgressionResult.NoSkillPoints;
        }

        private void Pay(SpellPointPool pool)
        {
            if (pool == SpellPointPool.Talent)
            {
                TalentPoints -= SkillPointCost;
            }
            else
            {
                SkillPoints -= SkillPointCost;
            }
        }

        /// <summary>Makes the ability known at rank 1 without cost (starting abilities, development command).</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        /// <returns><c>false</c> when it was known already.</returns>
        public bool GrantSpell(int spellEntry)
        {
            if (spellEntry <= 0 || IsSpellKnown(spellEntry))
            {
                return false;
            }
            m_SpellRanks[spellEntry] = 1;
            return true;
        }

        /// <summary>Overwrites level, experience and points with a replicated or saved state (client mirror, <see cref="SnapshotProgress"/>).</summary>
        public void RestoreScalars(int level, int experience, int statPoints, int skillPoints, int talentPoints = 0)
        {
            Level = System.Math.Clamp(level, 1, m_Tables.MaxLevel);
            Experience = System.Math.Max(0, experience);
            StatPoints = System.Math.Max(0, statPoints);
            SkillPoints = System.Math.Max(0, skillPoints);
            TalentPoints = System.Math.Max(0, talentPoints);
        }

        /// <summary>Overwrites the points spent on <paramref name="stat"/> with a replicated or saved value (client mirror, <see cref="SnapshotProgress"/>).</summary>
        public void RestoreSpentPoints(PrimaryStat stat, int points)
        {
            m_SpentPoints[(int)stat] = System.Math.Max(0, points);
        }

        /// <summary>Forgets all abilities before a replicated or saved list is restored (client mirror, <see cref="SnapshotProgress"/>).</summary>
        public void ClearSpells()
        {
            m_SpellRanks.Clear();
        }

        /// <summary>Sets the rank of an ability from a replicated or saved list (client mirror, <see cref="SnapshotProgress"/>).</summary>
        public void RestoreSpell(int spellEntry, int rank)
        {
            m_SpellRanks[spellEntry] = System.Math.Max(1, rank);
        }

        private void GainLevel()
        {
            Level++;
            GrantPoints(m_Rules.StatPointsPerLevel, m_Rules.SkillPointsPerLevel, m_Rules.TalentPointsPerLevel);
        }

        private void AddAtFirstRank(IReadOnlyList<int> spells)
        {
            for (int index = 0; index < spells.Count; index++)
            {
                GrantSpell(spells[index]);
            }
        }
    }
}
