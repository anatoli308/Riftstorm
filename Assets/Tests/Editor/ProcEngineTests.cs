using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Proc engine: which event reaches which proc aura, chance, internal cooldown, target choice and
    /// the rules of the triggered spell (no chain, no DoT procs, PvP, NPC holders).
    /// </summary>
    public sealed class ProcEngineTests
    {
        private const int ProcAuraEntry = 9001;
        private const int OtherFaction = 2;

        private readonly Dictionary<int, SpellTemplate> m_Spells = new();
        private int m_Roll;
        private double m_Time;

        [SetUp]
        public void InjectSources()
        {
            m_Spells.Clear();
            Register(TalentTestSpells.Strike());
            Register(TalentTestSpells.SelfBuff());
            Register(TalentTestSpells.SelfHeal());
            m_Roll = 0;
            m_Time = 100.0;
            ProcEngine.RollSource = () => m_Roll;
            ProcEngine.TimeSource = () => m_Time;
            ProcEngine.SpellSource = entry => m_Spells.TryGetValue(entry, out SpellTemplate spell) ? spell : null;
        }

        [TearDown]
        public void RestoreSources()
        {
            ProcEngine.ResetSources();
        }

        // ---- events ----

        [TestCase(HitResult.Dodge, 0, ProcFlags.HolderDodged)]
        [TestCase(HitResult.Parry, 0, ProcFlags.HolderParried)]
        [TestCase(HitResult.Block, 0, ProcFlags.HolderBlocked)]
        [TestCase(HitResult.Block, 5, ProcFlags.HolderBlocked | ProcFlags.HolderTookDamage)]
        [TestCase(HitResult.Hit, 5, ProcFlags.HolderTookDamage)]
        [TestCase(HitResult.Crit, 5, ProcFlags.HolderTookDamage | ProcFlags.HolderTookCrit)]
        [TestCase(HitResult.Miss, 0, ProcFlags.None)]
        [TestCase(HitResult.Hit, 0, ProcFlags.None)]
        public void VictimEvents_FollowTheHitResult(HitResult result, int landed, ProcFlags expected)
        {
            DamageInfo info = new() { HitResult = result, FinalDamage = landed };

            Assert.That(ProcEvents.OfVictim(in info, landed), Is.EqualTo(expected));
        }

        [TestCase(DamageKind.Melee, HitResult.Hit, ProcFlags.HolderDealtDamage | ProcFlags.HolderDealtMeleeDamage)]
        [TestCase(DamageKind.Ranged, HitResult.Hit, ProcFlags.HolderDealtDamage | ProcFlags.HolderDealtRangedDamage)]
        [TestCase(DamageKind.Spell, HitResult.Crit,
            ProcFlags.HolderDealtDamage | ProcFlags.HolderDealtSpellDamage | ProcFlags.HolderDealtCrit)]
        [TestCase(DamageKind.Unspecified, HitResult.Hit, ProcFlags.HolderDealtDamage)]
        public void AttackerEvents_FollowKindAndCrit(DamageKind kind, HitResult result, ProcFlags expected)
        {
            DamageInfo info = new() { HitResult = result, FinalDamage = 5, Kind = kind };

            Assert.That(ProcEvents.OfAttacker(in info, 5), Is.EqualTo(expected));
            Assert.That(ProcEvents.OfAttacker(in info, 0), Is.EqualTo(ProcFlags.None), "an avoided attack deals nothing");
        }

        [Test]
        public void PeriodicTicks_RaiseNoDamageEvents()
        {
            DamageInfo tick = new() { HitResult = HitResult.Hit, FinalDamage = 5, IsPeriodic = true };

            Assert.That(ProcEvents.OfVictim(in tick, 5), Is.EqualTo(ProcFlags.None));
            Assert.That(ProcEvents.OfAttacker(in tick, 5), Is.EqualTo(ProcFlags.None));
        }

        [Test]
        public void OriginalFlagBitsKeepTheirValues()
        {
            Assert.That((int)ProcFlags.HolderTookDamage, Is.EqualTo(1));
            Assert.That((int)ProcFlags.HolderDealtDamage, Is.EqualTo(2));
            Assert.That((int)ProcFlags.HolderWasImmune, Is.EqualTo(4));
            Assert.That((int)ProcFlags.HolderDodged, Is.EqualTo(8));
            Assert.That((int)ProcFlags.HolderParried, Is.EqualTo(16));
            Assert.That((int)ProcFlags.HolderBlocked, Is.EqualTo(32));
            Assert.That((int)ProcFlags.HolderDealtCrit, Is.EqualTo(64));
            Assert.That((int)ProcFlags.HolderTookCrit, Is.EqualTo(128));
            Assert.That((int)ProcFlags.HolderKilledUnit, Is.EqualTo(256));
            Assert.That((int)ProcFlags.HolderDealtMeleeDamage, Is.EqualTo(512));
            Assert.That((int)ProcFlags.HolderDealtRangedDamage, Is.EqualTo(1024));
            Assert.That((int)ProcFlags.HolderDealtSpellDamage, Is.EqualTo(2048));
            Assert.That((int)ProcFlags.HolderHealedUnit, Is.EqualTo(4096));
            Assert.That((int)ProcType.RemoveCharge, Is.EqualTo(1));
            Assert.That((int)ProcType.CastSpell, Is.EqualTo(2));
        }

        // ---- matching ----

        [Test]
        public void Proc_FiresOnlyForItsEvent()
        {
            TalentTestUnit holder = HolderWith(ProcFlags.HolderDealtMeleeDamage, TalentTestSpells.StrikeEntry);
            TalentTestUnit enemy = new(OtherFaction);

            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtSpellDamage | ProcFlags.HolderDealtDamage, enemy);
            Assert.That(holder.ProcCasts, Is.Empty);

            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtMeleeDamage | ProcFlags.HolderDealtDamage, enemy);
            Assert.That(holder.ProcCasts, Is.EqualTo(new[] { TalentTestSpells.StrikeEntry }));
            Assert.That(enemy.DamagingHits, Is.EqualTo(1));
        }

        [Test]
        public void UnitWithoutProcAura_HasAnEmptyEventMask()
        {
            TalentTestUnit unit = new();
            unit.Auras.ApplyAuraFromSpell(unit, TalentTestSpells.SelfBuff(), 1);
            Assert.That(unit.Auras.ProcEventMask, Is.EqualTo(0));

            unit.Auras.ApplyAuraFromSpell(unit, Proc(ProcFlags.HolderKilledUnit | ProcFlags.HolderDodged, TalentTestSpells.SelfBuffEntry), 1);
            Assert.That(unit.Auras.ProcEventMask, Is.EqualTo((int)(ProcFlags.HolderKilledUnit | ProcFlags.HolderDodged)));

            unit.Auras.RemoveAura(ProcAuraEntry);
            Assert.That(unit.Auras.ProcEventMask, Is.EqualTo(0));
        }

        [Test]
        public void RemoveChargeProc_StillDropsItsAuraWhenTheHolderWasImmune()
        {
            SpellTemplate evasion = new()
            {
                Entry = 48,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitCaster,
                Effect1Data1 = (long)AuraType.Proc,
                Effect1Data2 = (long)ProcFlags.HolderWasImmune,
                Effect1Data3 = (long)ProcType.RemoveCharge,
                Effect1Positive = 1,
            };
            TalentTestUnit holder = new();
            holder.Auras.ApplyAuraFromSpell(holder, evasion, 1);

            ProcEvents.AttackResolved(holder, new TalentTestUnit(OtherFaction), new DamageInfo { HitResult = HitResult.Dodge }, 0);
            Assert.That(holder.Auras.HasAura(48), Is.True, "a dodge is not the event of this proc");

            ProcEvents.AttackAbsorbedByImmunity(holder, null);
            Assert.That(holder.Auras.HasAura(48), Is.False);
        }

        // ---- chance and cooldown ----

        [Test]
        public void Chance_HitsBelowAndMissesAtTheRolledValue()
        {
            TalentTestUnit holder = HolderWith(ProcFlags.HolderKilledUnit, TalentTestSpells.SelfBuffEntry, chance: 10, target: ProcTarget.Holder);

            m_Roll = 10;
            ProcEngine.Dispatch(holder, ProcFlags.HolderKilledUnit, null);
            Assert.That(holder.ProcCasts, Is.Empty);

            m_Roll = 9;
            ProcEngine.Dispatch(holder, ProcFlags.HolderKilledUnit, null);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(1));
            Assert.That(holder.Auras.HasAura(TalentTestSpells.SelfBuffEntry), Is.True);
        }

        [TestCase(1, 6)]
        [TestCase(3, 10)]
        [TestCase(5, 14)]
        public void Chance_ScalesWithTheRankThroughTheScaleFormula(int rank, int expectedChance)
        {
            SpellTemplate aura = TalentTestSpells.ProcAura(
                ProcAuraEntry, ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry, chance: 4, chanceFormula: "value+(splvl*2)");
            TalentTestUnit holder = new() { Rank = rank };

            holder.Auras.ApplyAuraFromSpell(holder, aura, 1);

            Assert.That(holder.Auras.GetAura(ProcAuraEntry).Effects[0].BaseValue, Is.EqualTo(expectedChance));
            Assert.That(SpellUtils.CalculateEffectValue(aura.GetEffect(1), holder), Is.EqualTo(expectedChance));
        }

        [Test]
        public void ProcData_DefaultsToAlwaysOnTheHolderWithoutCooldown()
        {
            SpellTemplate plain = TalentTestSpells.SelfBuff();
            SpellProcData read = TalentTestSpells.ProcAura(ProcAuraEntry, ProcFlags.HolderDodged, 77, 35, 1500).GetProc(1);

            Assert.That(plain.GetProc(1).SpellEntry, Is.EqualTo(0));
            Assert.That(plain.GetProc(1).ChancePercent, Is.EqualTo(SpellProcData.DefaultChancePercent));
            Assert.That(plain.GetProc(1).Target, Is.EqualTo(ProcTarget.Holder));
            Assert.That(plain.GetProc(9).CooldownMs, Is.EqualTo(0));
            Assert.That(read.SpellEntry, Is.EqualTo(77));
            Assert.That(read.ChancePercent, Is.EqualTo(35));
            Assert.That(read.CooldownMs, Is.EqualTo(1500));
            Assert.That(read.Target, Is.EqualTo(ProcTarget.Other));
        }

        [Test]
        public void InternalCooldown_BlocksUntilItHasPassed()
        {
            TalentTestUnit holder = HolderWith(ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry, cooldownMs: 3000);
            TalentTestUnit enemy = new(OtherFaction);

            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, enemy);
            m_Time = 102.9;
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, enemy);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(1));

            m_Time = 103.0;
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, enemy);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(2));
        }

        [Test]
        public void RefusedCast_DoesNotStartTheCooldown()
        {
            TalentTestUnit holder = HolderWith(ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry, cooldownMs: 3000);
            TalentTestUnit dead = new(OtherFaction) { Health = 0 };

            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, dead);
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, new TalentTestUnit(OtherFaction));

            Assert.That(holder.ProcCasts.Count, Is.EqualTo(1));
        }

        // ---- target ----

        [Test]
        public void Target_IsTheHolderOrTheOtherUnitOfTheEvent()
        {
            TalentTestUnit attacker = new(OtherFaction);
            TalentTestUnit onSelf = HolderWith(ProcFlags.HolderTookDamage, TalentTestSpells.SelfBuffEntry, target: ProcTarget.Holder);
            TalentTestUnit onAttacker = HolderWith(ProcFlags.HolderTookDamage, TalentTestSpells.StrikeEntry, target: ProcTarget.Other);

            onSelf.TakeDamage(5, attacker);
            onAttacker.TakeDamage(5, attacker);

            Assert.That(onSelf.LastProcTarget, Is.SameAs(onSelf));
            Assert.That(onSelf.Auras.HasAura(TalentTestSpells.SelfBuffEntry), Is.True);
            Assert.That(onAttacker.LastProcTarget, Is.SameAs(attacker));
            Assert.That(attacker.DamagingHits, Is.EqualTo(1));
        }

        [Test]
        public void DeadTargetAndDeadHolder_CastNothing()
        {
            TalentTestUnit holder = HolderWith(ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry);
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, new TalentTestUnit(OtherFaction) { Health = 0 });
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, null);
            Assert.That(holder.ProcCasts, Is.Empty);

            holder.Health = 0;
            ProcEngine.Dispatch(holder, ProcFlags.HolderDealtDamage, new TalentTestUnit(OtherFaction));
            Assert.That(holder.ProcCasts, Is.Empty);
        }

        // ---- no chains ----

        [Test]
        public void DamageOfAProcSpell_FiresNoFurtherProcs()
        {
            TalentTestUnit attacker = HolderWith(ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry);
            TalentTestUnit victim = new(OtherFaction);
            victim.Auras.ApplyAuraFromSpell(victim, Proc(ProcFlags.HolderTookDamage, TalentTestSpells.StrikeEntry), 1);

            victim.TakeDamage(5, attacker);

            Assert.That(victim.ProcCasts.Count, Is.EqualTo(1), "the victim answers the first hit only");
            Assert.That(attacker.ProcCasts.Count, Is.EqualTo(1), "the attacker procs on the first hit only");
            Assert.That(victim.DamagingHits, Is.EqualTo(2));
            Assert.That(attacker.DamagingHits, Is.EqualTo(1));
            Assert.That(ProcEngine.IsSuppressed, Is.False);
        }

        [Test]
        public void HealOfAProcSpell_FiresNoFurtherProcs()
        {
            TalentTestUnit healer = HolderWith(ProcFlags.HolderHealedUnit, TalentTestSpells.SelfHealEntry, target: ProcTarget.Holder);

            healer.Heal(1, healer);

            Assert.That(healer.ProcCasts.Count, Is.EqualTo(1));
            Assert.That(healer.Health, Is.GreaterThan(1001));
        }

        [Test]
        public void DamageOverTimeTicks_FireNoProc()
        {
            SpellTemplate dot = new()
            {
                Entry = 9200,
                Duration = 3000,
                Interval = 1000,
                MagicRollSchool = SpellSchool.Fire,
                Effect1 = SpellEffect.ApplyAura,
                Effect1TargetType = SpellTargetType.UnitHostile,
                Effect1Data1 = (long)AuraType.PeriodicDamage,
                Effect1Data2 = 7,
            };
            TalentTestUnit caster = HolderWith(ProcFlags.HolderDealtDamage, TalentTestSpells.StrikeEntry);
            TalentTestUnit victim = new(OtherFaction);
            victim.Auras.ApplyAuraFromSpell(victim, Proc(ProcFlags.HolderTookDamage, TalentTestSpells.StrikeEntry), 1);
            victim.Auras.ApplyAuraFromSpell(caster, dot, 1);

            victim.Auras.Update(2000);
            // Ohne Netzwerk kennt der Tick seinen Caster nicht; der dritte Tick nennt ihn ausdruecklich.
            victim.ApplyDamageInfo(new DamageInfo { FinalDamage = 7, HitResult = HitResult.Hit, IsPeriodic = true }, caster);

            Assert.That(victim.DamagingHits, Is.EqualTo(3), "three ticks landed");
            Assert.That(caster.ProcCasts, Is.Empty);
            Assert.That(victim.ProcCasts, Is.Empty);
        }

        [Test]
        public void KillByADamageOverTimeTick_CountsAsAKill()
        {
            TalentTestUnit killer = HolderWith(ProcFlags.HolderKilledUnit, TalentTestSpells.SelfBuffEntry, target: ProcTarget.Holder);
            TalentTestUnit victim = new(OtherFaction) { Health = 3 };

            victim.ApplyDamageInfo(new DamageInfo { FinalDamage = 5, HitResult = HitResult.Hit, IsPeriodic = true }, killer);

            Assert.That(killer.ProcCasts, Is.EqualTo(new[] { TalentTestSpells.SelfBuffEntry }));
        }

        // ---- PvP and NPC holders ----

        [Test]
        public void HostileProcSpell_RespectsThePvpRuleBetweenPlayers()
        {
            TalentTestUnit holder = new(isPlayer: true);
            holder.Auras.ApplyAuraFromSpell(holder, Proc(ProcFlags.HolderTookDamage, TalentTestSpells.StrikeEntry), 1);
            TalentTestUnit otherPlayer = new(isPlayer: true);

            holder.TakeDamage(5, otherPlayer);
            Assert.That(holder.ProcCasts, Is.Empty, "an unflagged player may not be harmed");
            Assert.That(otherPlayer.DamagingHits, Is.EqualTo(0));

            otherPlayer.IsPvpFlagged = true;
            holder.TakeDamage(5, otherPlayer);
            Assert.That(holder.ProcCasts.Count, Is.EqualTo(1));
            Assert.That(otherPlayer.DamagingHits, Is.EqualTo(1));
        }

        [Test]
        public void ProcAuraOnAnNpc_CastByAnotherUnit_WorksForTheNpc()
        {
            const int monsterFaction = (int)UnitFaction.Hostile;
            TalentTestUnit buffer = new(monsterFaction, isPlayer: false);
            TalentTestUnit npc = new(monsterFaction, isPlayer: false);
            TalentTestUnit player = new(OtherFaction, isPlayer: true);
            npc.Auras.ApplyAuraFromSpell(buffer, Proc(ProcFlags.HolderTookDamage, TalentTestSpells.StrikeEntry), 1);

            npc.TakeDamage(5, player);

            Assert.That(npc.ProcCasts, Is.EqualTo(new[] { TalentTestSpells.StrikeEntry }));
            Assert.That(npc.LastProcTarget, Is.SameAs(player));
            Assert.That(player.DamagingHits, Is.EqualTo(1));
        }

        // ---- helpers ----

        private void Register(SpellTemplate spell) => m_Spells[spell.Entry] = spell;

        private static SpellTemplate Proc(
            ProcFlags events, int procSpell, int chance = 100, int cooldownMs = 0, ProcTarget target = ProcTarget.Other)
        {
            return TalentTestSpells.ProcAura(ProcAuraEntry, events, procSpell, chance, cooldownMs, target);
        }

        private static TalentTestUnit HolderWith(
            ProcFlags events, int procSpell, int chance = 100, int cooldownMs = 0, ProcTarget target = ProcTarget.Other)
        {
            TalentTestUnit holder = new();
            holder.Auras.ApplyAuraFromSpell(holder, Proc(events, procSpell, chance, cooldownMs, target), 1);
            return holder;
        }
    }
}
