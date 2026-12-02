using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Verwaltet alle aktiven <see cref="Aura"/>n einer einzelnen
    /// <see cref="ICombatUnit"/>. Server-authoritative.
    /// </summary>
    /// <remarks>
    /// Auren werden direkt aus <see cref="SpellTemplate"/>-Effekt-Slots
    /// instanziiert (<see cref="AuraFactory"/>, kein separater Aura-Katalog).
    /// Effekt-Slot-Konvention fuer <see cref="SpellEffect.ApplyAura"/>:
    /// <c>Data1 = AuraType</c>; welches der Felder <c>Data2</c>/<c>Data3</c> den
    /// Betrag und welches den Misc-Wert (Stat-/School-/Mechanic-Maske) traegt,
    /// kapselt <see cref="SpellUtils"/>. Duration, Stacks, Tick-Interval
    /// kommen vom Spell-Template selbst. Der finale Per-Tick-/Modifier-Wert
    /// wird beim Apply einmal ueber <see cref="SpellUtils.CalculateEffectValue"/>
    /// (inkl. <c>scale_formula</c>) berechnet und in
    /// <see cref="AuraEffect.BaseValue"/> persistiert. Alle Aura-Slots eines
    /// Spells bilden am Traeger eine einzige <see cref="Aura"/>.
    /// </remarks>
    public sealed class AuraManager
    {
        /// <summary>Max-Buffs (positive Auren).</summary>
        public const int MaxBuffs = 32;
        /// <summary>Max-Debuffs (negative Auren).</summary>
        public const int MaxDebuffs = 16;

        readonly List<Aura> m_Auras = new();
        ICombatUnit m_Owner;
        bool m_Dirty;
        // In MarkDirty neu gebildet, damit CC-Abfragen und Interrupts nicht alle Auren ablaufen.
        int m_MechanicMask;
        AuraInterruptFlag m_InterruptMask;

        /// <summary>Setzt den Owner (genau einmal nach Konstruktion).</summary>
        public void SetOwner(ICombatUnit owner) => m_Owner = owner;
        /// <summary>Aktuell besitzende Unit.</summary>
        public ICombatUnit Owner => m_Owner;

        /// <summary>Alle aktiven Auren (read-only).</summary>
        public IReadOnlyList<Aura> All => m_Auras;
        /// <summary>Anzahl aktiver Auren.</summary>
        public int Count => m_Auras.Count;

        /// <summary>True, wenn seit dem letzten Broadcast eine Aura geaendert wurde.</summary>
        public bool IsDirty => m_Dirty;
        /// <summary>Markiert die Aura-Liste als dirty.</summary>
        public void MarkDirty()
        {
            m_MechanicMask = MechanicMasks.OfAuras(m_Auras);
            m_InterruptMask = AuraInterruptRules.CombinedFlags(m_Auras);
            m_Dirty = true;
            try
            {
                OnChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
        /// <summary>Resettet das Dirty-Flag.</summary>
        public void ClearDirty() => m_Dirty = false;

        /// <summary>
        /// Server-seitiges Event: feuert genau dann, wenn sich die Aura-Liste
        /// strukturell aendert (Apply / Refresh / Stack / Remove / Expire).
        /// Wird von <see cref="UnitStats"/> abonniert, um einen Aura-Snapshot
        /// an alle Clients zu broadcasten. Periodische Tick-Updates loesen
        /// das Event NICHT aus.
        /// </summary>
        public event Action OnChanged;

        // =====================================================================
        // Application
        // =====================================================================

        /// <summary>
        /// Wendet eine Aura aus einem Spell-Effect-Slot an. Slot muss
        /// <see cref="SpellEffect.ApplyAura"/> oder <see cref="SpellEffect.ApplyAreaAura"/>
        /// sein. Jeder Aura-Slot eines Casts wird einzeln angewandt; die Slots desselben
        /// Spells landen in einer gemeinsamen Aura.
        /// </summary>
        public bool ApplyAuraFromSpell(ICombatUnit caster, SpellTemplate spell, int oneBasedEffectIndex)
        {
            if (spell == null || m_Owner == null)
            {
                return false;
            }
            Aura aura = AuraFactory.Create(caster, spell, oneBasedEffectIndex);
            return aura != null && ApplyAura(aura);
        }

        /// <summary>
        /// Wendet eine fertig gebaute Aura an. Traegt der Besitzer bereits eine Aura
        /// desselben Spells, kommen neue Effekt-Slots zu ihr hinzu; ein Slot, den sie
        /// schon haelt, erneuert die Dauer, und der niedrigste Slot erhoeht dabei die
        /// Stacks (einmal pro Cast).
        /// </summary>
        /// <returns>True, wenn mindestens ein Effekt angewandt oder erneuert wurde.</returns>
        public bool ApplyAura(Aura newAura)
        {
            if (m_Owner == null || newAura == null || newAura.SourceSpellEntry <= 0)
            {
                return false;
            }

            Aura existing = FindStackableAura(newAura.SourceSpellEntry, newAura.CasterGuid);
            if (existing != null)
            {
                return MergeInto(existing, newAura);
            }
            if (!CanApplyAura(newAura))
            {
                return false;
            }

            m_Auras.Add(newAura);
            for (int i = 0; i < newAura.Effects.Count; i++)
            {
                RemoveMechanicsCleansedBy(newAura.Effects[i], newAura);
            }
            MarkDirty();
            return true;
        }

        bool MergeInto(Aura existing, Aura incoming)
        {
            bool applied = false;
            bool changed = false;
            for (int i = 0; i < incoming.Effects.Count; i++)
            {
                AuraEffect effect = incoming.Effects[i];
                if (existing.FindEffect(effect.Slot) != null)
                {
                    changed |= Refresh(existing, effect.Slot);
                    applied = true;
                    continue;
                }
                if (!existing.IsPositive && IsImmuneToMechanicOf(effect))
                {
                    continue;
                }
                existing.Effects.Add(effect);
                existing.InterruptFlags |= incoming.InterruptFlags;
                RemoveMechanicsCleansedBy(effect, existing);
                applied = true;
                changed = true;
            }
            // Ein erneut angewandter Schild steht wieder mit voller Kapazitaet.
            if (applied) { AuraAbsorbPool.Refill(existing); }
            if (changed) { MarkDirty(); }
            return applied;
        }

        /// <summary>Erneuert die Dauer; der niedrigste Slot der Aura stackt, damit ein Cast genau einen Stack ergibt.</summary>
        static bool Refresh(Aura aura, int reappliedSlot)
        {
            bool changed = aura.ElapsedMs != 0;
            aura.ElapsedMs = 0;
            if (reappliedSlot == aura.LowestSlot && aura.Stacks < aura.MaxStacks)
            {
                aura.Stacks++;
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Entfernt die negativen Auren, deren Mechanik ein frisch angewandter
        /// Immunitaets-Effekt laut <see cref="MechanicMasks.CleansedBy"/> aufhebt.
        /// </summary>
        void RemoveMechanicsCleansedBy(AuraEffect effect, Aura source)
        {
            int cleansedMask = MechanicMasks.CleansedBy(effect);
            if (cleansedMask == 0)
            {
                return;
            }
            for (int i = m_Auras.Count - 1; i >= 0; i--)
            {
                Aura aura = m_Auras[i];
                if (aura != source && !aura.IsPositive && (MechanicMasks.OfAura(aura) & cleansedMask) != 0)
                {
                    m_Auras.RemoveAt(i);
                }
            }
        }

        /// <summary>Entfernt Auren nach Quell-Spell-Entry.</summary>
        public void RemoveAura(int sourceSpellEntry, ulong casterGuid = 0UL)
        {
            int removed = m_Auras.RemoveAll(a =>
                a.SourceSpellEntry == sourceSpellEntry
                && (casterGuid == 0UL || a.CasterGuid == casterGuid));
            if (removed > 0) { MarkDirty(); }
        }

        /// <summary>Entfernt alle Auren eines bestimmten Casters.</summary>
        public void RemoveAurasFromCaster(ulong casterGuid)
        {
            int removed = m_Auras.RemoveAll(a => a.CasterGuid == casterGuid);
            if (removed > 0) { MarkDirty(); }
        }

        /// <summary>
        /// Entfernt alle Auren, die <paramref name="cause"/> laut
        /// <see cref="AuraInterruptRules"/> bricht (z. B. "until struck by damage" bei
        /// Bind Spirit, Stealth beim naechsten Cast).
        /// </summary>
        /// <param name="cause">Ereignis am Traeger.</param>
        /// <param name="exceptSpellEntry">
        /// Auren dieses Spells bleiben erhalten; bei <see cref="AuraInterruptCause.CastStart"/>
        /// der Spell, der gerade gecastet wird.
        /// </param>
        public void RemoveInterruptedBy(AuraInterruptCause cause, int exceptSpellEntry = 0)
        {
            if (!AuraInterruptRules.Breaks(m_InterruptMask, cause))
            {
                return;
            }
            bool anyRemoved = false;
            for (int i = m_Auras.Count - 1; i >= 0; i--)
            {
                Aura aura = m_Auras[i];
                if (aura.SourceSpellEntry != exceptSpellEntry && AuraInterruptRules.Breaks(aura.InterruptFlags, cause))
                {
                    m_Auras.RemoveAt(i);
                    anyRemoved = true;
                }
            }
            if (anyRemoved) { MarkDirty(); }
        }

        /// <summary>
        /// Entfernt dispellbare Auren des angegebenen Vorzeichens. Optional
        /// kann auf bestimmte <see cref="DispelType"/>-Kategorien gefiltert werden.
        /// </summary>
        /// <param name="removePositive">
        /// <c>true</c> &#8212; entferne Buffs vom Gegner; <c>false</c> &#8212;
        /// entferne Debuffs vom Verbuendeten/Self.
        /// </param>
        /// <param name="dispelMask">
        /// Bitmaske der erlaubten <see cref="DispelType"/>-Kategorien.
        /// 0 oder kleiner = jede Kategorie zulassen.
        /// </param>
        /// <param name="maxCount">
        /// Maximale Anzahl entfernter Auren (0 oder negativ = unbegrenzt).
        /// </param>
        /// <returns>Anzahl tatsaechlich entfernter Auren.</returns>
        public int RemoveDispellable(bool removePositive, int dispelMask = 0, int maxCount = 0)
        {
            int removed = 0;
            for (int i = m_Auras.Count - 1; i >= 0; i--)
            {
                if (maxCount > 0 && removed >= maxCount) { break; }
                Aura aura = m_Auras[i];
                if (aura.IsPositive != removePositive) { continue; }
                if ((aura.Flags & AuraFlags.CannotDispel) != 0) { continue; }
                if (!MatchesDispelMask(aura.DispelType, dispelMask)) { continue; }
                m_Auras.RemoveAt(i);
                removed++;
            }
            if (removed > 0) { MarkDirty(); }
            return removed;
        }

        /// <summary>
        /// Leert die Auren. Ohne <paramref name="includePersistent"/> (Tod) bleiben
        /// die Auren aus <see cref="AuraDeathRules.SurvivesDeath"/> erhalten; mit
        /// (NPC-Evade) wird alles entfernt.
        /// </summary>
        public void ClearAll(bool includePersistent = false)
        {
            int before = m_Auras.Count;
            if (includePersistent)
            {
                m_Auras.Clear();
            }
            else
            {
                m_Auras.RemoveAll(a => !AuraDeathRules.SurvivesDeath(a));
            }
            if (m_Auras.Count != before) { MarkDirty(); }
        }

        private static bool MatchesDispelMask(DispelType dispelType, int dispelMask)
        {
            if (dispelMask <= 0)
            {
                return true;
            }

            if (dispelType == DispelType.None)
            {
                return false;
            }

            int bit = 1 << ((int)dispelType - 1);
            return (dispelMask & bit) != 0;
        }

        // =====================================================================
        // Queries
        // =====================================================================

        /// <summary>True, wenn die Unit eine Aura aus dem genannten Spell traegt.</summary>
        public bool HasAura(int sourceSpellEntry)
        {
            foreach (Aura a in m_Auras)
            {
                if (a.SourceSpellEntry == sourceSpellEntry) { return true; }
            }
            return false;
        }

        /// <summary>True, wenn mindestens eine Aura einen Effekt-Subtyp dieses <see cref="AuraType"/> traegt.</summary>
        public bool HasAuraType(AuraType auraType)
        {
            foreach (Aura a in m_Auras)
            {
                foreach (AuraEffect e in a.Effects)
                {
                    if (e.AuraType == auraType) { return true; }
                }
            }
            return false;
        }

        /// <summary>Erste Aura mit passender Quell-Spell-Entry oder null.</summary>
        public Aura GetAura(int sourceSpellEntry)
        {
            foreach (Aura a in m_Auras)
            {
                if (a.SourceSpellEntry == sourceSpellEntry) { return a; }
            }
            return null;
        }

        /// <summary>Anzahl aktiver Buffs.</summary>
        public int BuffCount
        {
            get
            {
                int n = 0;
                foreach (Aura a in m_Auras) { if (a.IsPositive) { n++; } }
                return n;
            }
        }

        /// <summary>Anzahl aktiver Debuffs.</summary>
        public int DebuffCount => m_Auras.Count - BuffCount;

        /// <summary>
        /// Aktive Mechaniken als Bitmaske (<see cref="MechanicMasks"/>): alle
        /// <see cref="AuraType.InflictMechanic"/>-Auren plus die dedizierten Typen
        /// Stun/Root/Silence.
        /// </summary>
        public int MechanicMask => m_MechanicMask;

        /// <summary>
        /// True, wenn die Unit weder handeln noch sich bewegen kann: Stun, Sleep,
        /// Incapacitated oder Polymorph.
        /// </summary>
        public bool IsStunned => (m_MechanicMask & MechanicMasks.Incapacitating) != 0;
        /// <summary>True bei Silence, Incapacitated oder Polymorph.</summary>
        public bool IsSilenced => (m_MechanicMask & MechanicMasks.Silencing) != 0;
        /// <summary>True bei Root, Incapacitated oder Polymorph.</summary>
        public bool IsRooted => (m_MechanicMask & MechanicMasks.Rooting) != 0;
        /// <summary>True bei Pacify: keine Auto-Attacks und keine Spells, die Pacify unterliegen.</summary>
        public bool IsPacified => (m_MechanicMask & MechanicMasks.Pacify) != 0;
        /// <summary>True bei Stealth: NPCs nehmen die Unit nicht ueber Naehe ins Ziel.</summary>
        public bool IsStealthed => (m_MechanicMask & MechanicMasks.Stealth) != 0;

        /// <summary>True, wenn eine Aura mit <paramref name="mechanic"/> aktiv ist.</summary>
        public bool HasMechanic(Mechanic mechanic)
        {
            return (m_MechanicMask & MechanicMasks.Of(mechanic)) != 0;
        }

        /// <summary>
        /// True, wenn mindestens eine <see cref="AuraType.SchoolImmunity"/>-Aura
        /// aktiv ist, deren <see cref="AuraEffect.MiscValue"/> die angefragte
        /// <paramref name="school"/> abdeckt. Wird vom <c>SpellExecutor</c> vor
        /// dem Anwenden von Damage-Effekten geprueft, damit Spells der gleichen
        /// Schule am Ziel komplett verpuffen (z. B. Ice-Block).
        /// </summary>
        public bool HasSchoolImmunity(SpellSchool school)
        {
            foreach (Aura a in m_Auras)
            {
                foreach (AuraEffect e in a.Effects)
                {
                    if (e.AuraType == AuraType.SchoolImmunity && (e.MiscValue & SpellSchools.MaskOf(school)) != 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Loest die <see cref="ProcFlags.HolderWasImmune"/>-Procs aus: wird
        /// gerufen, nachdem eine Immunitaet (z. B. physische
        /// <see cref="AuraType.SchoolImmunity"/>) einen Angriff geschluckt hat.
        /// Jede <see cref="AuraType.Proc"/>-Aura, deren
        /// <see cref="AuraEffect.MiscValue"/> das HolderWasImmune-Bit traegt,
        /// verbraucht eine Ladung (<see cref="ProcType.RemoveCharge"/>) und wird
        /// damit entfernt — exakt die Focused-Evasion-Mechanik "evade next
        /// physical attack, then drop". Die Ladungszahl ist im Datenstand 1,
        /// daher entfernt RemoveCharge die gesamte Quell-Aura.
        /// </summary>
        public void TriggerImmuneProc()
        {
            // Erst sammeln, dann entfernen — RemoveAura mutiert m_Auras.
            List<(int spellEntry, ulong casterGuid)> consumed = null;
            foreach (Aura a in m_Auras)
            {
                foreach (AuraEffect e in a.Effects)
                {
                    if (e.AuraType != AuraType.Proc
                        || (e.MiscValue & (long)ProcFlags.HolderWasImmune) == 0)
                    {
                        continue;
                    }
                    consumed ??= new List<(int, ulong)>();
                    consumed.Add((a.SourceSpellEntry, a.CasterGuid));
                    break;
                }
            }

            if (consumed == null) { return; }
            foreach ((int spellEntry, ulong casterGuid) in consumed)
            {
                RemoveAura(spellEntry, casterGuid);
            }
        }

        /// <summary>
        /// True, wenn mindestens eine <see cref="AuraType.MechanicImmunity"/>-Aura
        /// aktiv ist, deren Maske in <see cref="AuraEffect.MiscValue"/>
        /// (<see cref="MechanicMasks"/>) die angefragte <paramref name="mechanic"/> abdeckt.
        /// Wird vor dem Anwenden einer <see cref="AuraType.InflictMechanic"/>-Aura geprueft,
        /// damit z. B. ein Mechanic-Immunity-Buff den Stun komplett verschluckt.
        /// </summary>
        public bool HasMechanicImmunity(Mechanic mechanic)
        {
            long mechanicMask = MechanicMasks.Of(mechanic);
            if (mechanicMask == 0L)
            {
                return false;
            }
            foreach (Aura a in m_Auras)
            {
                foreach (AuraEffect e in a.Effects)
                {
                    if (e.AuraType == AuraType.MechanicImmunity && (e.MiscValue & mechanicMask) != 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
        /// <summary>True, wenn Stun/Sleep/Incapacitated/Polymorph ODER Root aktiv ist (Bewegung verboten).</summary>
        public bool IsImmobilized => IsStunned || IsRooted;

        /// <summary>
        /// True, wenn eine <see cref="AuraType.InflictMechanic"/>-Aura mit
        /// <see cref="Mechanic.Fear"/> aktiv ist. Server-seitig von der NPC-AI
        /// (<c>NpcController</c>) konsumiert, um vom Fear-Verursacher wegzulaufen
        /// ("Fleeing in terror"). Ein zusaetzlicher Stun/Root hat Vorrang und
        /// friert die Flucht ein (Bewegungs-Gate greift dort separat).
        /// </summary>
        public bool IsFeared => (m_MechanicMask & MechanicMasks.Fear) != 0;

        /// <summary>
        /// Liefert die Weltposition des Verursachers der aktuell aktiven
        /// <see cref="Mechanic.Fear"/>-Aura ueber den gecachten Caster. Gibt
        /// <c>false</c>, wenn keine Fear-Aura aktiv ist oder ihr Caster nicht
        /// mehr existiert &#8212; die AI behaelt dann ihre letzte Fluchtrichtung.
        /// </summary>
        /// <param name="position">Ausgabe: Weltposition des Fear-Casters.</param>
        public bool TryGetFearSourcePosition(out Vector3 position)
        {
            foreach (Aura a in m_Auras)
            {
                foreach (AuraEffect e in a.Effects)
                {
                    if (e.AuraType != AuraType.InflictMechanic
                        || e.MiscValue != (long)Mechanic.Fear)
                    {
                        continue;
                    }
                    UnitStats caster = a.CachedCaster;
                    if (caster != null)
                    {
                        position = caster.transform.position;
                        return true;
                    }
                }
            }
            position = Vector3.zero;
            return false;
        }

        /// <summary>
        /// Aggregierter Move-Speed-Multiplikator aus allen aktiven
        /// <see cref="AuraType.ModifyMoveSpeedPct"/>-Effekten sowie
        /// <see cref="AuraType.InflictMechanic"/>-Auren mit
        /// <see cref="Mechanic.Snare"/> (BaseValue = Speed-Delta in %).
        /// Additive Summation (SoF-/WoW-Style):
        /// <c>multiplier = 1 + sum(BaseValue + PerStackValue*(Stacks-1)) / 100</c>.
        /// Negative <c>BaseValue</c> = Snare/Slow, positive = Haste. Clamped auf
        /// <c>[0, 5]</c> &#8212; 0 ergibt zwar einen vollstaendigen Stop (gleichwertig zu
        /// Root), 5x ist die obere Schranke gegen kaputte Datenwerte.
        /// </summary>
        public float MoveSpeedMultiplier
        {
            get
            {
                long sumPct = 0;
                foreach (Aura a in m_Auras)
                {
                    foreach (AuraEffect e in a.Effects)
                    {
                        bool isMoveSpeedMod = e.AuraType == AuraType.ModifyMoveSpeedPct
                            || (e.AuraType == AuraType.InflictMechanic
                                && e.MiscValue == (long)Mechanic.Snare);
                        if (isMoveSpeedMod)
                        {
                            sumPct += e.BaseValue + e.PerStackValue * (a.Stacks - 1);
                        }
                    }
                }
                float mult = 1f + sumPct / 100f;
                if (mult < 0f) { mult = 0f; }
                if (mult > 5f) { mult = 5f; }
                return mult;
            }
        }

        // =====================================================================
        // Modifier-Aggregation (Damage / Healing / Stat / Absorb)
        // =====================================================================

        /// <summary>
        /// Summe aller aktiven Effekte vom Typ <paramref name="auraType"/> ohne Schul- oder
        /// Stat-Filter (<see cref="AuraModifierSums"/>), z. B. fuer
        /// <see cref="AuraType.ModifyHealingDealtPct"/>, <see cref="AuraType.ModifyHealingRecvPct"/>
        /// und <see cref="AuraType.ModifyMeleeSpeedPct"/>.
        /// </summary>
        public int GetAuraModifierTotal(AuraType auraType) => AuraModifierSums.OfType(m_Auras, auraType);

        /// <summary>
        /// Summe der <see cref="AuraType.ModifyDamageReceivedPct"/>-Auren, deren Schul-Maske
        /// <paramref name="school"/> abdeckt (Maske 0 = alle Schulen; Fortification Aura mit Maske 1
        /// mindert nur physischen Schaden).
        /// </summary>
        public int GetDamageReceivedPctMod(SpellSchool school)
            => AuraModifierSums.OfTypeForSchool(m_Auras, AuraType.ModifyDamageReceivedPct, school);

        /// <summary>
        /// Summe der <see cref="AuraType.ModifyDamageDealtPct"/>-Auren, deren Schul-Maske
        /// <paramref name="school"/> abdeckt (Warmth mit Maske 4 erhoeht nur Feuerschaden).
        /// </summary>
        public int GetDamageDealtPctMod(SpellSchool school)
            => AuraModifierSums.OfTypeForSchool(m_Auras, AuraType.ModifyDamageDealtPct, school);

        /// <summary>
        /// Summiert <see cref="AuraType.ModifyStat"/>-/
        /// <see cref="AuraType.ModifyStatPct"/>-Effekte, deren
        /// <see cref="AuraEffect.MiscValue"/> die angefragte
        /// <paramref name="statMask"/> per Bitwise-AND abdeckt. <c>Data2</c>
        /// im Source-Format ist eine Stat-Bitmask (z. B. <c>8192</c> =
        /// Cooldown-Reduktion, <c>1</c> = Strength). Wird vom Stat-Lookup
        /// (z. B. <c>PlayerCombat.GetSpellCooldownMultiplier</c>) aufgerufen.
        /// </summary>
        /// <remarks>
        /// Source-Aequivalent: <c>AuraSystem::getStatModifier</c>
        /// (<c>source_server/Server/src/Combat/AuraSystem.cpp</c>).
        /// </remarks>
        public int GetStatModifierTotal(long statMask)
        {
            return AuraModifierSums.OfStat(m_Auras, statMask, includeFlat: true, includePct: true);
        }

        /// <summary>
        /// Summiert ausschliesslich <b>flache</b>
        /// <see cref="AuraType.ModifyStat"/>-Effekte (additive Punkte, z. B.
        /// <c>-1 Strength</c>), deren <see cref="AuraEffect.MiscValue"/> die
        /// angefragte <paramref name="statMask"/> abdeckt. Wird vom
        /// effektiven Attribut-Lookup in <see cref="UnitStats"/> getrennt von
        /// den prozentualen Modifikatoren konsumiert, damit die Reihenfolge
        /// <c>(Basis + Flat) * (1 + Pct/100)</c> sauber eingehalten wird.
        /// </summary>
        public int GetStatFlatModifierTotal(long statMask)
        {
            return AuraModifierSums.OfStat(m_Auras, statMask, includeFlat: true, includePct: false);
        }

        /// <summary>
        /// Summiert ausschliesslich <b>prozentuale</b>
        /// <see cref="AuraType.ModifyStatPct"/>-Effekte (z. B. <c>-2 %</c> auf
        /// alle Primaerattribute), deren <see cref="AuraEffect.MiscValue"/> die
        /// angefragte <paramref name="statMask"/> abdeckt. Gegenstueck zu
        /// <see cref="GetStatFlatModifierTotal"/>.
        /// </summary>
        public int GetStatPctModifierTotal(long statMask)
        {
            return AuraModifierSums.OfStat(m_Auras, statMask, includeFlat: false, includePct: true);
        }

        /// <summary>
        /// Verbraucht aus den Absorb-Schilden (<see cref="AuraAbsorbPool"/>), die
        /// <paramref name="school"/> abdecken, bis zu <paramref name="incomingDamage"/> Punkte und
        /// gibt die absorbierte Menge zurueck. Ein leerer Schild entfernt seine Aura.
        /// Wird von <see cref="UnitStats.ApplyDamage"/> vor der HP-Reduktion aufgerufen.
        /// </summary>
        public int ConsumeAbsorbShield(int incomingDamage, SpellSchool school = SpellSchool.Physical)
        {
            if (incomingDamage <= 0 || m_Auras.Count == 0) { return 0; }
            int absorbed = AuraAbsorbPool.Consume(m_Auras, incomingDamage, school, out bool anyDepleted);
            if (anyDepleted)
            {
                m_Auras.RemoveAll(AuraAbsorbPool.IsDepleted);
                MarkDirty();
            }
            return absorbed;
        }

        // =====================================================================
        // Update (Server-Tick)
        // =====================================================================

        /// <summary>Treibt alle Auren um <paramref name="deltaTimeMs"/> ms weiter.</summary>
        public void Update(int deltaTimeMs)
        {
            if (m_Auras.Count == 0) { return; }

            bool anyExpired = false;
            for (int i = 0; i < m_Auras.Count; i++)
            {
                Aura a = m_Auras[i];
                int periodicDeltaMs = deltaTimeMs;
                if (a.MaxDurationMs > 0)
                {
                    int remainingMs = Math.Max(0, a.MaxDurationMs - a.ElapsedMs);
                    periodicDeltaMs = Math.Min(periodicDeltaMs, remainingMs);
                }

                if (periodicDeltaMs > 0)
                {
                    ProcessPeriodicEffects(a, periodicDeltaMs);
                }

                if (a.MaxDurationMs > 0)
                {
                    a.ElapsedMs += deltaTimeMs;
                    if (a.IsExpired)
                    {
                        anyExpired = true;
                    }
                }
            }

            if (anyExpired)
            {
                m_Auras.RemoveAll(a => a.IsExpired);
                MarkDirty();
            }
        }

        // =====================================================================
        // Internals
        // =====================================================================

        bool CanApplyAura(Aura aura)
        {
            if (!aura.IsPositive)
            {
                for (int i = 0; i < aura.Effects.Count; i++)
                {
                    if (IsImmuneToMechanicOf(aura.Effects[i])) { return false; }
                }
            }
            int buffs = BuffCount;
            int debuffs = m_Auras.Count - buffs;
            return aura.IsPositive ? buffs < MaxBuffs : debuffs < MaxDebuffs;
        }

        /// <summary>
        /// True, wenn der Besitzer per <see cref="ICombatUnit.MechanicImmuneMask"/> gegen die
        /// Mechanik von <paramref name="effect"/> immun ist (<see cref="MechanicMasks.MechanicOf"/>).
        /// Der Aufrufer prueft das nur fuer negative Auren.
        /// </summary>
        bool IsImmuneToMechanicOf(AuraEffect effect)
        {
            int immuneMask = m_Owner.MechanicImmuneMask;
            return immuneMask != 0 && (immuneMask & MechanicMasks.Of(MechanicMasks.MechanicOf(effect))) != 0;
        }

        Aura FindStackableAura(int sourceSpellEntry, ulong casterGuid)
        {
            foreach (Aura a in m_Auras)
            {
                if (a.SourceSpellEntry != sourceSpellEntry) { continue; }
                if (a.MaxStacks <= 1 || a.CasterGuid == casterGuid)
                {
                    return a;
                }
            }
            return null;
        }

        void ProcessPeriodicEffects(Aura aura, int deltaTimeMs)
        {
            if (m_Owner == null) { return; }
            for (int i = 0; i < aura.Effects.Count; i++)
            {
                AuraEffect e = aura.Effects[i];
                if (e.PeriodicIntervalMs <= 0) { continue; }

                e.PeriodicTimer += deltaTimeMs;
                while (e.PeriodicTimer >= e.PeriodicIntervalMs)
                {
                    e.PeriodicTimer -= e.PeriodicIntervalMs;
                    ApplyPeriodicTick(aura, i);
                    // Ein toedlicher Tick hat die Auren des Traegers bereits geleert.
                    if (m_Owner.IsDead) { return; }
                }
            }
        }

        void ApplyPeriodicTick(Aura aura, int effectIdx)
        {
            AuraEffect e = aura.Effects[effectIdx];
            long value = aura.GetEffectValue(effectIdx);
            if (value <= 0) { return; }

            switch (e.AuraType)
            {
                case AuraType.PeriodicDamage:
                case AuraType.PeriodicMeleeDamage:
                    ApplyPeriodicDamage(aura, e, (int)value);
                    break;
                case AuraType.PeriodicHeal:
                    ApplyPeriodicHeal(aura, (int)value, percentOfMaxHealth: false);
                    break;
                case AuraType.PeriodicHealPct:
                    ApplyPeriodicHeal(aura, (int)value, percentOfMaxHealth: true);
                    break;
                case AuraType.PeriodicRestoreMana:
                    m_Owner.SetMana(Mathf.Min(m_Owner.MaxMana, m_Owner.Mana + (int)value));
                    break;
                case AuraType.PeriodicRestoreManaPct:
                    m_Owner.SetMana(Mathf.Min(m_Owner.MaxMana, m_Owner.Mana + (int)(m_Owner.MaxMana * value / 100)));
                    break;
                case AuraType.PeriodicBurnMana:
                    m_Owner.SetMana(Mathf.Max(0, m_Owner.Mana - (int)value));
                    break;
            }
        }

        void ApplyPeriodicDamage(Aura aura, AuraEffect effect, int baseValue)
        {
            if (m_Owner == null || baseValue <= 0)
            {
                return;
            }

            ICombatUnit caster = ResolveAuraCaster(aura);
            // Ueber den zentralen Schadenspfad (ApplyDamageInfo -> ApplyDamage)
            // statt TakeDamage: so greift das SchoolImmunity-Gate in
            // <see cref="UnitStats.ApplyDamage"/> auch fuer DoT-Ticks. Der
            // Schul-Index kommt aus <see cref="Aura.School"/>.
            DamageInfo info = new()
            {
                BaseDamage = baseValue,
                FinalDamage = baseValue,
                HitResult = HitResult.Hit,
                School = (int)aura.School,
                IsPeriodic = true,
            };
            m_Owner.ApplyDamageInfo(in info, caster);
        }

        /// <summary>
        /// Heil-Tick mit denselben Heil-Auren wie eine direkte Heilung: ein flacher Tick mit denen
        /// des Heilers und des Ziels, ein Prozent-Tick (Anteil am maximalen Leben) nur mit denen des Ziels.
        /// </summary>
        void ApplyPeriodicHeal(Aura aura, int value, bool percentOfMaxHealth)
        {
            if (m_Owner == null || value <= 0)
            {
                return;
            }

            ICombatUnit caster = ResolveAuraCaster(aura);
            int amount = percentOfMaxHealth
                ? SpellRestoreEffects.PercentHealAmount(m_Owner.MaxHealth, value, m_Owner.Stats)
                : CombatFormulas.ApplyHealingAuraModifiers(value, caster?.Stats, m_Owner.Stats);
            if (amount > 0)
            {
                m_Owner.Heal(amount, caster);
            }
        }

        static ICombatUnit ResolveAuraCaster(Aura aura)
        {
            if (aura == null || aura.CasterGuid == 0UL)
            {
                return null;
            }

            if (aura.CachedCaster != null)
            {
                UnityEngine.Object cachedObject = aura.CachedCaster;
                if (cachedObject != null)
                {
                    return aura.CachedCaster;
                }

                aura.CachedCaster = null;
            }

            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                return null;
            }

            if (!network.SpawnManager.SpawnedObjects.TryGetValue(aura.CasterGuid, out NetworkObject sourceObject)
                || sourceObject == null)
            {
                return null;
            }

            UnitStats resolved = sourceObject.GetComponent<UnitStats>()
                ?? sourceObject.GetComponentInChildren<UnitStats>();
            aura.CachedCaster = resolved;
            return resolved;
        }
    }
}
