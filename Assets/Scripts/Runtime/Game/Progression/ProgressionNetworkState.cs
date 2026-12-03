using System;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;
using Unity.Netcode;

namespace Riftstorm.Game.Progression
{
    /// <summary>A known ability with its rank, as replicated to the owning client.</summary>
    public struct KnownSpell : INetworkSerializable, IEquatable<KnownSpell>
    {
        /// <summary>Entry of the spell.</summary>
        public int Entry;

        /// <summary>Rank of the ability, 1..<see cref="SpellRankRules.MaxRank"/>.</summary>
        public byte Rank;

        /// <summary>Creates the entry.</summary>
        public KnownSpell(int entry, int rank)
        {
            Entry = entry;
            Rank = (byte)SpellRankRules.Clamp(rank);
        }

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Entry);
            serializer.SerializeValue(ref Rank);
        }

        /// <inheritdoc/>
        public bool Equals(KnownSpell other) => Entry == other.Entry && Rank == other.Rank;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is KnownSpell other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (Entry * 397) ^ Rank;
    }

    /// <summary>Experience and points of a character, as replicated to the owning client only.</summary>
    public struct OwnerProgressState : INetworkSerializable, IEquatable<OwnerProgressState>
    {
        /// <summary>Experience within the current level.</summary>
        public int Experience;

        /// <summary>Unspent stat points.</summary>
        public ushort StatPoints;

        /// <summary>Unspent skill points.</summary>
        public ushort SkillPoints;

        /// <summary>Unspent talent points.</summary>
        public ushort TalentPoints;

        /// <summary>Points spent on strength.</summary>
        public ushort SpentStrength;

        /// <summary>Points spent on agility.</summary>
        public ushort SpentAgility;

        /// <summary>Points spent on willpower.</summary>
        public ushort SpentWillpower;

        /// <summary>Points spent on intelligence.</summary>
        public ushort SpentIntelligence;

        /// <summary>Points spent on courage.</summary>
        public ushort SpentCourage;

        /// <summary>Points spent on fortitude.</summary>
        public ushort SpentFortitude;

        /// <summary>Snapshot of <paramref name="progress"/> without level and abilities.</summary>
        /// <param name="progress">Authoritative progress on the server.</param>
        public static OwnerProgressState From(CharacterProgress progress)
        {
            return new OwnerProgressState
            {
                Experience = progress.Experience,
                StatPoints = ToUShort(progress.StatPoints),
                SkillPoints = ToUShort(progress.SkillPoints),
                TalentPoints = ToUShort(progress.TalentPoints),
                SpentStrength = ToUShort(progress.GetSpentPoints(PrimaryStat.Strength)),
                SpentAgility = ToUShort(progress.GetSpentPoints(PrimaryStat.Agility)),
                SpentWillpower = ToUShort(progress.GetSpentPoints(PrimaryStat.Willpower)),
                SpentIntelligence = ToUShort(progress.GetSpentPoints(PrimaryStat.Intelligence)),
                SpentCourage = ToUShort(progress.GetSpentPoints(PrimaryStat.Courage)),
                SpentFortitude = ToUShort(progress.GetSpentPoints(PrimaryStat.Fortitude)),
            };
        }

        /// <summary>Writes the snapshot into the owner's mirror <paramref name="progress"/>.</summary>
        /// <param name="progress">Mirror on the owning client.</param>
        /// <param name="level">Replicated level of the character.</param>
        public readonly void CopyTo(CharacterProgress progress, int level)
        {
            progress.RestoreScalars(level, Experience, StatPoints, SkillPoints, TalentPoints);
            progress.RestoreSpentPoints(PrimaryStat.Strength, SpentStrength);
            progress.RestoreSpentPoints(PrimaryStat.Agility, SpentAgility);
            progress.RestoreSpentPoints(PrimaryStat.Willpower, SpentWillpower);
            progress.RestoreSpentPoints(PrimaryStat.Intelligence, SpentIntelligence);
            progress.RestoreSpentPoints(PrimaryStat.Courage, SpentCourage);
            progress.RestoreSpentPoints(PrimaryStat.Fortitude, SpentFortitude);
        }

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Experience);
            serializer.SerializeValue(ref StatPoints);
            serializer.SerializeValue(ref SkillPoints);
            serializer.SerializeValue(ref TalentPoints);
            serializer.SerializeValue(ref SpentStrength);
            serializer.SerializeValue(ref SpentAgility);
            serializer.SerializeValue(ref SpentWillpower);
            serializer.SerializeValue(ref SpentIntelligence);
            serializer.SerializeValue(ref SpentCourage);
            serializer.SerializeValue(ref SpentFortitude);
        }

        /// <inheritdoc/>
        public bool Equals(OwnerProgressState other)
        {
            return Experience == other.Experience
                && StatPoints == other.StatPoints
                && SkillPoints == other.SkillPoints
                && TalentPoints == other.TalentPoints
                && SpentStrength == other.SpentStrength
                && SpentAgility == other.SpentAgility
                && SpentWillpower == other.SpentWillpower
                && SpentIntelligence == other.SpentIntelligence
                && SpentCourage == other.SpentCourage
                && SpentFortitude == other.SpentFortitude;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is OwnerProgressState other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Experience, StatPoints, SkillPoints);

        private static ushort ToUShort(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);
    }

    /// <summary>Which spells a player can learn and rank up, and which point pool pays for them.</summary>
    public static class SpellLearnRules
    {
        /// <summary>Value of <c>abilities_tab</c> for the abilities a character can learn; tab 0 holds the general ones.</summary>
        public const int LearnableAbilitiesTab = 1;

        /// <summary>Value of <c>abilities_tab</c> for talents: passive abilities bought with talent points.</summary>
        public const int TalentsTab = 2;

        /// <summary>True for a learnable ability or talent the server can execute.</summary>
        /// <param name="spell">Spell template; may be <c>null</c>.</param>
        public static bool IsLearnable(SpellTemplate spell)
        {
            return spell != null
                && (spell.AbilitiesTab == LearnableAbilitiesTab || IsTalent(spell))
                && SpellEffectSupport.HasSupportedEffect(spell);
        }

        /// <summary>True for a talent: a passive ability of the talents tab.</summary>
        /// <param name="spell">Spell template; may be <c>null</c>.</param>
        public static bool IsTalent(SpellTemplate spell)
        {
            return spell != null && spell.AbilitiesTab == TalentsTab && spell.IsPassive;
        }

        /// <summary>Pool that pays for learning and ranking <paramref name="spell"/>: talent points for talents, else skill points.</summary>
        /// <param name="spell">Spell template; may be <c>null</c>.</param>
        public static SpellPointPool PoolOf(SpellTemplate spell)
        {
            return IsTalent(spell) ? SpellPointPool.Talent : SpellPointPool.Skill;
        }

        /// <summary>Value of <c>max_rank</c> of the spell; 0 = the maximum of the progression rules.</summary>
        /// <param name="spell">Spell template; may be <c>null</c>.</param>
        public static int MaxRankOf(SpellTemplate spell)
        {
            return spell != null ? spell.MaxRank : 0;
        }

        /// <summary>True when the rank of the spell can be raised (<c>can_level_up</c>).</summary>
        /// <param name="spell">Spell template; may be <c>null</c>.</param>
        public static bool HasRanks(SpellTemplate spell)
        {
            return spell != null && spell.IsLevelUpAble;
        }
    }
}
