using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private const float MoveSpeedMilli = 1000f;
        private const int MaxMoveSpeedMilli = 5000;

        /// <summary>
        /// Maximum mana of a player as the server computed it. Spent stat points are known only to
        /// server and owner, so other clients cannot derive it; 0 = not published yet.
        /// </summary>
        private readonly NetworkVariable<int> m_NetMaxMana = new(
            value: 0,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <inheritdoc/>
        /// <remarks>
        /// Players: level base value + Fortitude + equipment + auras, then the HealthPercent stat. The
        /// server computes it and publishes it (<see cref="m_NetMaxHp"/>); clients show the published
        /// value because they do not know the spent stat points of other players. NPCs: the value the
        /// server rolled at spawn plus auras.
        /// </remarks>
        public int MaxHp
        {
            get
            {
                if (m_PlayerStats == null)
                {
                    int rolled = m_NetMaxHp.Value > 0 ? m_NetMaxHp.Value : m_MaxHp;
                    return WithPercentStat(ApplyStatAuraModifiers(StatId.Health, rolled), StatId.HealthPercent);
                }
                if (!IsServer && m_NetMaxHp.Value > 0)
                {
                    return m_NetMaxHp.Value;
                }
                return WithPercentStat(GetEffectiveStat(StatId.Health), StatId.HealthPercent);
            }
        }

        /// <summary>
        /// Maximum mana: base value, for players plus Willpower and equipment, plus auras, then the
        /// ManaPercent stat. 0 for a unit without mana. Published for players like <see cref="MaxHp"/>.
        /// </summary>
        public int MaxMana
        {
            get
            {
                if (!HasMana)
                {
                    return 0;
                }
                if (m_PlayerStats != null && !IsServer && m_NetMaxMana.Value > 0)
                {
                    return m_NetMaxMana.Value;
                }
                return WithPercentStat(GetEffectiveStat(StatId.Mana), StatId.ManaPercent);
            }
        }

        /// <summary>Effective value of any stat: base, primary-stat contribution, equipment and auras.</summary>
        /// <param name="stat">Stat to read.</param>
        public int GetStat(StatId stat) => GetEffectiveStat(stat);

        /// <inheritdoc/>
        public int AttackPower => GetEffectiveStat(StatId.AttackPower);

        /// <inheritdoc/>
        public int RangedPower => GetEffectiveStat(StatId.RangedPower);

        /// <inheritdoc/>
        public int SpellPower => GetEffectiveStat(StatId.SpellPower);

        /// <inheritdoc/>
        public int HealingPower => GetEffectiveStat(StatId.HealingPower);

        /// <inheritdoc/>
        public int CriticalDamage => GetEffectiveStat(StatId.CriticalDamage);

        /// <inheritdoc/>
        public int HitRating => GetEffectiveStat(StatId.HitRating);

        /// <inheritdoc/>
        public int CastSpeed => GetEffectiveStat(StatId.CastSpeed);

        /// <inheritdoc/>
        public int CooldownReduction => GetEffectiveStat(StatId.CooldownReduction);

        /// <inheritdoc/>
        public int LifeSteal => GetEffectiveStat(StatId.LifeSteal);

        /// <inheritdoc/>
        public int ManaSteal => GetEffectiveStat(StatId.ManaSteal);

        /// <inheritdoc/>
        public int Thorns => GetEffectiveStat(StatId.Thorns);

        /// <inheritdoc/>
        public int ResistAll => GetEffectiveStat(StatId.ResistAll);

        /// <inheritdoc/>
        public int MagicFind => GetEffectiveStat(StatId.MagicFind);

        /// <inheritdoc/>
        public int GoldFind => GetEffectiveStat(StatId.GoldFind);

        /// <inheritdoc/>
        public int ExperienceBonus => GetEffectiveStat(StatId.ExperienceBonus);

        /// <summary>Chance in percent to resist a hostile crowd-control mechanic outright, from Courage.</summary>
        public int MechanicResistChance => DerivedStatRules.MechanicResistChance(Courage);

        /// <summary>
        /// What the primary stats add to <paramref name="stat"/> (<see cref="DerivedStatRules"/>).
        /// Health and mana per point count for players only; NPC vitals come from their template.
        /// </summary>
        /// <param name="stat">Stat that receives the contribution.</param>
        /// <param name="withAuras">False reads the primary stats without auras (display base value).</param>
        private int GetDerivedStatBonus(StatId stat, bool withAuras)
        {
            switch (stat)
            {
                case StatId.AttackPower:
                    return DerivedStatRules.AttackPower(GetPrimaryStat(StatId.Strength, withAuras));
                case StatId.RangedPower:
                    return DerivedStatRules.RangedPower(GetPrimaryStat(StatId.Agility, withAuras));
                case StatId.SpellPower:
                    return DerivedStatRules.SpellPower(GetPrimaryStat(StatId.Intelligence, withAuras));
                case StatId.HealingPower:
                    return DerivedStatRules.HealingPower(
                        GetPrimaryStat(StatId.Intelligence, withAuras), GetPrimaryStat(StatId.Willpower, withAuras));
                case StatId.Health:
                    return m_IsPlayer ? DerivedStatRules.MaxHealth(GetPrimaryStat(StatId.Fortitude, withAuras)) : 0;
                case StatId.Mana:
                    return m_IsPlayer ? DerivedStatRules.MaxMana(GetPrimaryStat(StatId.Willpower, withAuras)) : 0;
                case StatId.Regeneration:
                    return DerivedStatRules.Regeneration(GetPrimaryStat(StatId.Fortitude, withAuras));
                case StatId.Meditate:
                    return DerivedStatRules.Meditate(GetPrimaryStat(StatId.Willpower, withAuras));
                case StatId.ResistAll:
                    return DerivedStatRules.ResistAll(GetPrimaryStat(StatId.Courage, withAuras));
                default:
                    return 0;
            }
        }

        private int GetPrimaryStat(StatId stat, bool withAuras)
        {
            int unmodified = GetUnmodifiedStat(stat);
            return withAuras ? ApplyStatAuraModifiers(stat, unmodified) : unmodified;
        }

        private int WithPercentStat(int value, StatId percentStat)
        {
            return DerivedStatRules.WithPercentBonus(value, GetEffectiveStat(percentStat));
        }

        /// <summary>
        /// Server: movement speed factor from auras and, for players, the MoveSpeed stat
        /// (<see cref="SpeedRules.MoveSpeedFactor"/>).
        /// </summary>
        private float ServerMoveSpeedMultiplier()
        {
            float auraFactor = m_Auras.MoveSpeedMultiplier;
            return m_IsPlayer ? auraFactor * SpeedRules.MoveSpeedFactor(GetEffectiveStat(StatId.MoveSpeed)) : auraFactor;
        }

        /// <summary>Server: publishes the values clients cannot derive: movement speed factor and player vitals caps.</summary>
        private void ServerPublishDerivedValues(int maxHp, int maxMana)
        {
            int milli = Mathf.Clamp(Mathf.RoundToInt(ServerMoveSpeedMultiplier() * MoveSpeedMilli), 0, MaxMoveSpeedMilli);
            m_MoveSpeedMultiplierMilli.Value = (short)milli;
            if (m_PlayerStats == null)
            {
                return;
            }
            m_NetMaxHp.Value = maxHp;
            m_NetMaxMana.Value = maxMana;
        }

        private void OnNetMaxHpChanged(int previous, int current)
        {
            HpChanged?.Invoke(m_CurrentHp.Value, MaxHp);
        }

        private void OnNetMaxManaChanged(int previous, int current)
        {
            ManaChanged?.Invoke(m_CurrentMana.Value, MaxMana);
        }
    }
}
