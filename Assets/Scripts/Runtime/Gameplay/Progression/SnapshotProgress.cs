using System;
using System.Collections.Generic;
using Riftstorm.Core.Characters;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>
    /// Mapping between <see cref="CharacterProgress"/> and the progression part of a
    /// <see cref="CharacterSnapshot"/>: level, experience, points, spent stat points and known
    /// abilities. Pure; data that no longer fits is repaired entry by entry and reported.
    /// </summary>
    public static class SnapshotProgress
    {
        /// <summary>Writes the progress into the progression fields of <paramref name="snapshot"/>.</summary>
        /// <param name="progress">Authoritative progress of the character.</param>
        /// <param name="snapshot">Snapshot to fill.</param>
        public static void Capture(CharacterProgress progress, CharacterSnapshot snapshot)
        {
            snapshot.Level = progress.Level;
            snapshot.Experience = progress.Experience;
            snapshot.StatPoints = progress.StatPoints;
            snapshot.SkillPoints = progress.SkillPoints;
            snapshot.TalentPoints = progress.TalentPoints;
            snapshot.SpentStats.Clear();
            for (int index = 0; index < PrimaryStats.Count; index++)
            {
                int spent = progress.GetSpentPoints((PrimaryStat)index);
                if (spent > 0)
                {
                    snapshot.SpentStats[PrimaryStats.Key((PrimaryStat)index)] = spent;
                }
            }
            snapshot.Spells.Clear();
            foreach (KeyValuePair<int, int> spell in progress.SpellRanks)
            {
                snapshot.Spells.Add(new SnapshotSpell { Entry = spell.Key, Rank = spell.Value });
            }
            snapshot.Spells.Sort((left, right) => left.Entry.CompareTo(right.Entry));
        }

        /// <summary>
        /// Replaces the state of <paramref name="progress"/> by the snapshot. The level is clamped to
        /// the level table and saved experience that now suffices for a level grants it; points
        /// spent on a stat that no longer exists are refunded; abilities that no longer exist are
        /// dropped, ranks above the highest rank are lowered; the always known abilities are added.
        /// </summary>
        /// <param name="snapshot">Saved character.</param>
        /// <param name="progress">Progress to overwrite.</param>
        /// <param name="alwaysKnownSpells">Abilities every character knows; may be <c>null</c>.</param>
        /// <param name="highestRankOf">Highest rank of a spell entry; 0 for a spell that does not exist.</param>
        /// <param name="warnings">Receives one message per repaired entry; may be <c>null</c>.</param>
        public static void Restore(CharacterSnapshot snapshot, CharacterProgress progress, IReadOnlyList<int> alwaysKnownSpells,
            Func<int, int> highestRankOf, ICollection<string> warnings)
        {
            int refundedStatPoints = RestoreSpentPoints(snapshot, progress, warnings);
            progress.RestoreScalars(snapshot.Level, 0, AddCapped(snapshot.StatPoints, refundedStatPoints),
                snapshot.SkillPoints, snapshot.TalentPoints);
            if (progress.Level != snapshot.Level)
            {
                warnings?.Add($"Level {snapshot.Level} is outside the level table; the character is level {progress.Level}.");
            }
            progress.AddExperience(snapshot.Experience);
            RestoreSpells(snapshot, progress, highestRankOf, warnings);
            for (int index = 0; alwaysKnownSpells != null && index < alwaysKnownSpells.Count; index++)
            {
                progress.GrantSpell(alwaysKnownSpells[index]);
            }
        }

        private static int RestoreSpentPoints(CharacterSnapshot snapshot, CharacterProgress progress, ICollection<string> warnings)
        {
            for (int index = 0; index < PrimaryStats.Count; index++)
            {
                progress.RestoreSpentPoints((PrimaryStat)index, 0);
            }
            int refunded = 0;
            foreach (KeyValuePair<string, int> spent in snapshot.SpentStats)
            {
                if (spent.Value <= 0)
                {
                    continue;
                }
                if (PrimaryStats.TryParse(spent.Key, out PrimaryStat stat))
                {
                    progress.RestoreSpentPoints(stat, spent.Value);
                    continue;
                }
                refunded = AddCapped(refunded, spent.Value);
                warnings?.Add($"Stat '{spent.Key}' no longer exists; {spent.Value} spent stat points were refunded.");
            }
            return refunded;
        }

        private static void RestoreSpells(CharacterSnapshot snapshot, CharacterProgress progress, Func<int, int> highestRankOf,
            ICollection<string> warnings)
        {
            progress.ClearSpells();
            for (int index = 0; index < snapshot.Spells.Count; index++)
            {
                SnapshotSpell spell = snapshot.Spells[index];
                int highestRank = spell.Entry > 0 ? highestRankOf(spell.Entry) : 0;
                if (highestRank <= 0)
                {
                    warnings?.Add($"Spell {spell.Entry} no longer exists and was dropped.");
                    continue;
                }
                int rank = Math.Clamp(spell.Rank, 1, highestRank);
                if (rank < spell.Rank)
                {
                    warnings?.Add($"Spell {spell.Entry} was lowered from rank {spell.Rank} to its highest rank {rank}.");
                }
                progress.RestoreSpell(spell.Entry, Math.Max(rank, progress.GetSpellRank(spell.Entry)));
            }
        }

        private static int AddCapped(int left, int right)
        {
            return (int)Math.Min((long)Math.Max(0, left) + Math.Max(0, right), int.MaxValue);
        }
    }
}
