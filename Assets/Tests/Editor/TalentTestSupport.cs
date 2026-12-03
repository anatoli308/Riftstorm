using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Spell templates shared by the passive, proc and talent tests.</summary>
    internal static class TalentTestSpells
    {
        /// <summary>Entry of the hostile damage spell built by <see cref="Strike"/>.</summary>
        public const int StrikeEntry = 9100;

        /// <summary>Entry of the self buff built by <see cref="SelfBuff"/>.</summary>
        public const int SelfBuffEntry = 9101;

        /// <summary>Entry of the heal built by <see cref="SelfHeal"/>.</summary>
        public const int SelfHealEntry = 9102;

        /// <summary>Stat mask of Strength (stat id 4).</summary>
        public const long StrengthMask = 1L << 3;

        /// <summary>Proc aura on its caster that casts <paramref name="procSpell"/> when one of <paramref name="events"/> happens.</summary>
        /// <param name="extraFields">Further JSON fields of the spell, e.g. <c>"rank_proc_cooldown_pct": -10</c>.</param>
        public static SpellTemplate ProcAura(
            int entry, ProcFlags events, int procSpell, int chance = 100, int cooldownMs = 0,
            ProcTarget target = ProcTarget.Other, string chanceFormula = null, bool passive = false, string extraFields = null)
        {
            string formula = chanceFormula != null ? $"\"effect1_scale_formula\": \"{chanceFormula}\"," : string.Empty;
            string extra = extraFields != null ? $", {extraFields}" : string.Empty;
            string json = $"{{ \"{entry}\": {{ \"entry\": {entry}, \"effect1\": 3, \"effect1_data1\": 21, \"effect1_data2\": {(int)events},"
                + $" \"effect1_data3\": 2, \"effect1_targetType\": 1, \"effect1_positive\": 1, {formula}"
                + $" \"effect1_proc_spell\": {procSpell}, \"effect1_proc_chance\": {chance},"
                + $" \"effect1_proc_cooldown\": {cooldownMs}, \"effect1_proc_target\": {(int)target},"
                + $" \"passive\": {(passive ? 1 : 0)}{extra} }} }}";
            return SpellDataOverlay.ParseMerged<SpellTemplate>(json, null)[entry.ToString()];
        }

        /// <summary>Hostile single-target fire damage that cannot miss or crit.</summary>
        public static SpellTemplate Strike()
        {
            return new SpellTemplate
            {
                Entry = StrikeEntry,
                MagicRollSchool = SpellSchool.Fire,
                Attributes = SpellAttributes.ImpossibleMiss | SpellAttributes.CantCrit | SpellAttributes.IgnoreResistances,
                Effect1 = SpellEffect.SchoolDamage,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)SpellSchool.Fire,
                Effect1Data2 = 20,
            };
        }

        /// <summary>Buff on the caster: +5 Strength for 5 s.</summary>
        public static SpellTemplate SelfBuff()
        {
            return new SpellTemplate
            {
                Entry = SelfBuffEntry,
                Duration = 5000,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyStat,
                Effect1Data2 = StrengthMask,
                Effect1Data3 = 5,
                Effect1Positive = 1,
            };
        }

        /// <summary>Heal of 10 on the caster.</summary>
        public static SpellTemplate SelfHeal()
        {
            return new SpellTemplate
            {
                Entry = SelfHealEntry,
                Effect1 = SpellEffect.Heal,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = 10,
                Effect1Positive = 1,
            };
        }

        /// <summary>Passive ability: +<c>3 x rank</c> Strength.</summary>
        public static SpellTemplate PassiveStrength(int entry)
        {
            return new SpellTemplate
            {
                Entry = entry,
                PassiveFlag = 1,
                Duration = 30000,
                Dispel = DispelType.Magic,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyStat,
                Effect1Data2 = StrengthMask,
                Effect1Data3 = 3,
                Effect1ScaleFormula = "value*splvl",
            };
        }
    }

    /// <summary>
    /// Combat unit for the proc tests: takes damage and heals like the server unit does and reports
    /// the same events to <see cref="ProcEvents"/>; records the spells its procs cast.
    /// </summary>
    internal sealed class TalentTestUnit : ICombatUnit, IUnitStats
    {
        /// <summary>Creates a living unit with 1000 health that owns an empty <see cref="AuraManager"/>.</summary>
        public TalentTestUnit(int factionId = 1, bool isPlayer = false)
        {
            FactionId = factionId;
            IsPlayer = isPlayer;
            AuraManager auras = new();
            auras.SetOwner(this);
            Auras = auras;
        }

        /// <summary>Rank reported for every spell without an own rank in <see cref="SpellRanks"/>.</summary>
        public int Rank { get; set; } = SpellRankRules.DefaultRank;

        /// <summary>Ranks of single spells (entry to rank); they win over <see cref="Rank"/>.</summary>
        public Dictionary<int, int> SpellRanks { get; } = new();

        /// <summary>Entries of the spells procs of this unit cast, in order.</summary>
        public List<int> ProcCasts { get; } = new();

        /// <summary>Target of the last spell a proc of this unit cast.</summary>
        public ICombatUnit LastProcTarget { get; private set; }

        /// <summary>Number of hits that removed health.</summary>
        public int DamagingHits { get; private set; }

        /// <summary>When set, every hit on this unit throws an <see cref="InvalidOperationException"/>.</summary>
        public bool ThrowsWhenHit { get; set; }

        public int Level => 1;
        public int Strength => 10;
        public int Armor => 0;
        public int CurrentHp => Health;
        public int MaxHp => MaxHealth;
        public float HitRadius => 0.2f;

        public ulong Guid { get; set; }
        public int Health { get; set; } = 1000;
        public int MaxHealth => 1000;
        public int Mana { get; set; } = 100;
        public int MaxMana => 100;
        public Vector3 Position => Vector3.zero;
        public Vector3 Forward => Vector3.down;
        public bool IsStunned => Auras.IsStunned;
        public bool IsSilenced => Auras.IsSilenced;
        public bool IsRooted => Auras.IsRooted;
        public bool IsDead => Health <= 0;
        public bool IsPlayer { get; set; }
        public int FactionId { get; set; }
        public bool IsPvpFlagged { get; set; }
        public AuraManager Auras { get; }
        public CooldownManager Cooldowns => null;
        public IUnitStats Stats => this;
        public bool IsImpulseActive => false;

        public int GetSpellRank(int spellEntry) => SpellRanks.TryGetValue(spellEntry, out int rank) ? rank : Rank;

        public void ServerShowTriggeredSpell(SpellTemplate spell, ICombatUnit target)
        {
            ProcCasts.Add(spell.Entry);
            LastProcTarget = target;
        }

        public void TakeDamage(int amount, ICombatUnit attacker)
        {
            ApplyDamageInfo(new DamageInfo { FinalDamage = amount, HitResult = HitResult.Hit }, attacker);
        }

        public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker)
        {
            if (ThrowsWhenHit)
            {
                throw new InvalidOperationException("Hit on a unit that throws when hit.");
            }
            if (IsDead)
            {
                return;
            }
            int landed = Math.Max(0, info.FinalDamage);
            if (landed > 0)
            {
                Health = Math.Max(0, Health - landed);
                DamagingHits++;
            }
            ProcEvents.AttackResolved(this, attacker, in info, landed);
            if (IsDead)
            {
                ProcEvents.UnitKilled(attacker, this);
            }
        }

        public void Heal(int amount, ICombatUnit source)
        {
            Health += amount;
            ProcEvents.UnitHealed(source, this);
        }

        public bool ServerRevive(int health, int mana) => false;
        public void SetMana(int amount) => Mana = amount;
        public void ServerTeleportTo(Vector3 position) { }
        public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
        public void RegisterImpulseCompletion(Action onComplete) { }
        public void ServerInterruptCast() { }
        public void AddIncomingThreat(ICombatUnit source, int amount) { }
    }
}
