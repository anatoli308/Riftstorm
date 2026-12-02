using System;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Spell templates shared by the mechanic and interrupt tests.</summary>
    internal static class MechanicsTestSpells
    {
        /// <summary>Entry of the stealth spell built by <see cref="Stealth"/>.</summary>
        public const int StealthEntry = 52;

        /// <summary>Self-targeted buff with the given <c>prevention_type</c>.</summary>
        public static SpellTemplate SelfSpell(int preventionType)
        {
            return new SpellTemplate
            {
                Entry = 900,
                PreventionType = preventionType,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.ModifyStat,
                Effect1Positive = 1,
            };
        }

        /// <summary>Hostile spell that inflicts <paramref name="mechanic"/> through an aura.</summary>
        public static SpellTemplate MechanicDebuff(int entry, Mechanic mechanic, int auraInterruptFlags = 0)
        {
            return new SpellTemplate
            {
                Entry = entry,
                AuraInterruptFlags = auraInterruptFlags,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.InflictMechanic,
                Effect1Data2 = (long)mechanic,
            };
        }

        /// <summary>Self-cast stealth buff with the given <c>aura_interrupt_flags</c>.</summary>
        public static SpellTemplate Stealth(int auraInterruptFlags)
        {
            return new SpellTemplate
            {
                Entry = StealthEntry,
                AuraInterruptFlags = auraInterruptFlags,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.InflictMechanic,
                Effect1Data2 = (long)Mechanic.Stealth,
                Effect1Positive = 1,
            };
        }
    }

    /// <summary>Combat unit that reports its mechanics from its auras and records damage.</summary>
    internal sealed class MechanicsTestUnit : ICombatUnit
    {
        /// <summary>Creates a unit that owns an empty <see cref="AuraManager"/>.</summary>
        public static MechanicsTestUnit WithAuras()
        {
            MechanicsTestUnit unit = new();
            AuraManager auras = new();
            auras.SetOwner(unit);
            unit.Auras = auras;
            return unit;
        }

        public ulong Guid => 0UL;
        public int Health { get; set; } = 100;
        public int MaxHealth => 100;
        public int Mana { get; set; }
        public int MaxMana => 100;
        public int Level => 1;
        public Vector3 Position => Vector3.zero;
        public Vector3 Forward => Vector3.down;
        public bool IsStunned => Auras != null && Auras.IsStunned;
        public bool IsSilenced => Auras != null && Auras.IsSilenced;
        public bool IsRooted => Auras != null && Auras.IsRooted;
        public bool IsDead => Health <= 0;
        public int MechanicMask => Auras != null ? Auras.MechanicMask : 0;
        public int MechanicImmuneMask { get; set; }
        public bool IsPlayer => false;
        public int FactionId { get; set; }
        public AuraManager Auras { get; set; }
        public CooldownManager Cooldowns => null;
        public IUnitStats Stats => null;
        public bool IsImpulseActive => false;

        /// <summary>Number of damage events received.</summary>
        public int DamageEvents { get; private set; }

        /// <summary>The last damage event received.</summary>
        public DamageInfo LastDamage { get; private set; }

        public void TakeDamage(int amount, ICombatUnit attacker) => DamageEvents++;

        public void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker)
        {
            DamageEvents++;
            LastDamage = info;
        }

        public void Heal(int amount, ICombatUnit source) { }
        public bool ServerRevive(int health, int mana) => false;
        public void SetMana(int amount) => Mana = amount;
        public void ServerTeleportTo(Vector3 position) { }
        public void ServerApplyImpulse(Vector3 direction, float meters, float durationSec) { }
        public void RegisterImpulseCompletion(Action onComplete) { }
        public void ServerInterruptCast() { }
        public void AddIncomingThreat(ICombatUnit source, int amount) { }
    }
}
