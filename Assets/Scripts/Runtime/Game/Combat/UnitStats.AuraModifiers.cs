using System;
using System.Collections.Generic;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        /// <summary>
        /// Liefert den Wert eines Stats OHNE Aura-Modifikatoren. Fuer Spieler aus
        /// dem <see cref="PlayerStats"/>-Aggregat (Basis + Item-Boni), fuer NPCs
        /// aus den Raw-Feldern. Dient als Vergleichswert fuer die HUD-Faerbung
        /// (siehe <see cref="GetDisplayStat"/>) und als Eingang fuer
        /// <see cref="ApplyStatAuraModifiers"/>.
        /// </summary>
        /// <param name="stat">Abgefragter Stat.</param>
        /// <returns>Wert vor Aura-Modifikatoren.</returns>
        private int GetUnmodifiedStat(StatId stat)
        {
            return m_PlayerStats != null ? m_PlayerStats.GetTotal(stat) : GetRawStat(stat);
        }

        /// <summary>
        /// Effektiver Wert eines Stats: Basis, Beitrag der Attribute
        /// (<see cref="GetDerivedStatBonus"/>), bei Spielern plus Item-Boni, plus
        /// aktive <see cref="AuraType.ModifyStat"/>-/<see cref="AuraType.ModifyStatPct"/>-Auren.
        /// Alle Kampf-Getter laufen hierueber, damit kein Stat an Ausruestung
        /// oder Auren vorbei ausgewertet wird.
        /// </summary>
        private int GetEffectiveStat(StatId stat)
        {
            return ApplyStatAuraModifiers(stat, GetUnmodifiedStat(stat) + GetDerivedStatBonus(stat, withAuras: true));
        }

        /// <summary>
        /// Roher Inspector-/Template-Wert eines Stats ohne Ausruestung und Auren.
        /// Einzige Zuordnung von <see cref="StatId"/> auf die serialisierten Felder;
        /// <see cref="PlayerStats.GetBase"/> liest sie, um den Zyklus
        /// PlayerStats → UnitStats-Getter → PlayerStats zu vermeiden. Stats ohne
        /// Feld liefern 0.
        /// </summary>
        internal int GetRawStat(StatId stat)
        {
            return stat switch
            {
                StatId.Mana => m_MaxMana,
                StatId.Health => m_MaxHp,
                StatId.ArmorValue => m_Armor,
                StatId.Strength => m_Strength,
                StatId.Agility => m_Agility,
                StatId.Willpower => m_Willpower,
                StatId.Intelligence => m_Intelligence,
                StatId.Courage => m_Courage,
                StatId.Regeneration => m_HpRegen,
                StatId.Meditate => m_ManaRegen,
                StatId.WeaponValue => m_WeaponDamage,
                StatId.RangedWeaponValue => m_RangedWeaponDamage,
                StatId.MeleeCritical => m_MeleeCritChance,
                StatId.RangedCritical => m_RangedCritChance,
                StatId.SpellCritical => m_SpellCritChance,
                StatId.DodgeRating => m_DodgeChance,
                StatId.BlockRating => m_BlockChance,
                StatId.ResistFrost => m_ResistFrost,
                StatId.ResistFire => m_ResistFire,
                StatId.ResistShadow => m_ResistShadow,
                StatId.ResistHoly => m_ResistHoly,
                StatId.ShieldSkill => m_ShieldSkill,
                StatId.NpcMeleeSkill => m_MeleeSkill,
                StatId.NpcRangedSkill => m_RangedSkill,
                StatId.ParryChanceBonus => m_ParryChanceBonus,
                StatId.BlockChanceBonus => m_BlockChanceBonus,
                StatId.ParryRating => m_ParryChance,
                StatId.Fortitude => m_Fortitude,
                _ => 0,
            };
        }

        /// <summary>
        /// Wendet aktive <see cref="AuraType.ModifyStat"/>-/
        /// <see cref="AuraType.ModifyStatPct"/>-Auren auf einen Primaerattribut-
        /// Basiswert an. Reihenfolge nach Source-Konvention:
        /// <c>(Basis + Flat) * (1 + Pct/100)</c>; das Ergebnis wird auf
        /// <c>&gt;= 0</c> geclamped. Greift fuer Spieler (PlayerStats-Aggregat)
        /// wie NPCs (Raw-Felder) gleichermassen, da nur der bereits aufgeloeste
        /// <paramref name="baseValue"/> erweitert wird. Damit wirken z. B. die
        /// Attribut-Reduktionen von <c>Infected Wound</c> (Maske 248 =
        /// Strength|Agility|Willpower|Intelligence) tatsaechlich im Kampf.
        /// </summary>
        /// <param name="stat">Betroffenes Primaerattribut.</param>
        /// <param name="baseValue">Bereits aggregierter Basiswert (Item-Boni
        /// bzw. Raw-Stat), bevor Aura-Modifier angewandt werden.</param>
        /// <returns>Effektiver Attributwert nach Aura-Modifikatoren.</returns>
        private int ApplyStatAuraModifiers(StatId stat, int baseValue)
        {
            GetStatAuraModifiers(stat, out int flat, out int pct);
            int withFlat = baseValue + flat;
            // Prozent-Bonus kaufmaennisch (weg von Null) runden, damit ein
            // +10%-Buff auf kleine Basiswerte (z. B. STR 5 -> +0.5) nicht durch
            // Integer-Division auf +0 verschluckt wird, sondern sichtbar +1
            // ergibt. Debuffs runden symmetrisch (z. B. -10% auf 5 -> -1).
            long scaled = (long)withFlat * pct;
            int pctBonus = (int)((scaled + (scaled >= 0 ? 50L : -50L)) / 100L);
            int effective = withFlat + pctBonus;
            return effective < 0 ? 0 : effective;
        }

        /// <summary>
        /// Ermittelt Flat- und Prozent-Aura-Modifikator fuer ein Attribut
        /// peer-korrekt: Auf dem Server liefert die autoritative
        /// <see cref="AuraManager"/>-Instanz (<see cref="m_Auras"/>) die exakten
        /// Summen. Auf reinen Clients ist <see cref="m_Auras"/> leer (nicht
        /// repliziert) — dort kommen die Betraege aus dem replizierten Aura-Snapshot
        /// (<see cref="ClientAuraModifierSum"/>).
        /// </summary>
        /// <param name="stat">Betroffenes Primaerattribut.</param>
        /// <param name="flat">Summe der Flat-Modifikatoren (ModifyStat).</param>
        /// <param name="pct">Summe der Prozent-Modifikatoren (ModifyStatPct).</param>
        private void GetStatAuraModifiers(StatId stat, out int flat, out int pct)
        {
            // 1L-Shift: hohe StatIds (z. B. ParryChanceBonus = 37 -> Bit 2^36,
            // Blessing of Defense) wuerden bei einem 32-Bit-int-Shift ueberlaufen
            // und die falsche Maske treffen. long haelt alle Stat-Bits (Ids <= 63).
            long statMask = 1L << ((int)stat - 1);
            if (IsServer && m_Auras != null)
            {
                flat = m_Auras.GetStatFlatModifierTotal(statMask);
                pct = m_Auras.GetStatPctModifierTotal(statMask);
                return;
            }
            flat = ClientAuraModifierSum(AuraType.ModifyStat, statMask, 0L);
            pct = ClientAuraModifierSum(AuraType.ModifyStatPct, statMask, 0L);
        }

        /// <summary>
        /// Liefert einen prozentualen Aura-Modifikator (Schaden/Heilung)
        /// peer-korrekt: Server aus <see cref="m_Auras"/>, reine Clients aus
        /// <see cref="ClientAuraModifierSum"/>. Ohne
        /// Stat-Maske, da diese Auren keine Attribut-Maske tragen.
        /// </summary>
        /// <param name="auraType">Gesuchter Modifikator-Aura-Typ.</param>
        /// <returns>Summierter Prozentwert (Vorzeichen-erhaltend).</returns>
        private int GetAuraPctMod(AuraType auraType)
        {
            if (IsServer && m_Auras != null)
            {
                return m_Auras.GetAuraModifierTotal(auraType);
            }
            return ClientAuraModifierSum(auraType, 0L, 0L);
        }

        /// <summary>
        /// Wie <see cref="GetAuraPctMod"/>, aber nur Auren, deren Schul-Maske <paramref name="school"/>
        /// abdeckt (Schadens-Modifikatoren). Server und Clients filtern gleich.
        /// </summary>
        private int GetSchoolAuraPctMod(AuraType auraType, SpellSchool school)
        {
            if (IsServer && m_Auras != null)
            {
                return AuraModifierSums.OfTypeForSchool(m_Auras.All, auraType, school);
            }
            return ClientAuraModifierSum(auraType, 0L, SpellSchools.MaskOf(school));
        }

        /// <summary>
        /// Summe eines Aura-Modifikators auf einem reinen Client. Die Betraege sind die, die der
        /// Server beim Anwenden berechnet und im Snapshot mitgeschickt hat
        /// (<see cref="AuraSnapshot.TryGetEffectValue"/>); das lokale Spell-Template liefert nur Typ
        /// und Maske des Slots. Stacks zaehlen wie auf dem Server linear.
        /// </summary>
        /// <param name="wantType">Gesuchter Aura-Typ.</param>
        /// <param name="statMask">Stat-Maske, von der ein Bit gesetzt sein muss; 0 = kein Stat-Filter.</param>
        /// <param name="schoolBit">Bit der Schadens-Schule; 0 = kein Schul-Filter. Eine Aura ohne Maske gilt fuer jede Schule.</param>
        private int ClientAuraModifierSum(AuraType wantType, long statMask, long schoolBit)
        {
            long sum = 0;
            for (int i = 0; i < m_ClientAuras.Length; i++)
            {
                AuraSnapshot snap = m_ClientAuras[i];
                SpellTemplate tpl = SpellCatalogLoader.GetTemplateOrNull(snap.SpellEntry);
                if (tpl == null)
                {
                    continue;
                }
                int stacks = snap.Stacks < 1 ? 1 : snap.Stacks;
                int effectCount = tpl.EffectCount;
                for (int e = 1; e <= effectCount; e++)
                {
                    SpellTemplateEffect eff = tpl.GetEffect(e);
                    if (!AuraFactory.IsApplyAuraEffect(eff.Effect) || (AuraType)eff.Data1 != wantType)
                    {
                        continue;
                    }
                    // Nur Slots, die der Server auf dieser Einheit haelt (anderes Ziel, Immunitaet).
                    if (!snap.TryGetEffectValue(e, out int value))
                    {
                        continue;
                    }
                    long misc = SpellUtils.GetAuraMiscValue(eff);
                    if (statMask != 0L && (misc & statMask) == 0L)
                    {
                        continue;
                    }
                    if (schoolBit != 0L && misc != 0L && (misc & schoolBit) == 0L)
                    {
                        continue;
                    }
                    sum += (long)value * stacks;
                }
            }
            if (sum > int.MaxValue)
            {
                return int.MaxValue;
            }
            if (sum < int.MinValue)
            {
                return int.MinValue;
            }
            return (int)sum;
        }

        /// <summary>
        /// Liefert fuer die Character-Stats-UI den Basiswert und den effektiven
        /// (Aura-modifizierten) Wert eines Primaerattributs in einem Aufruf —
        /// peer-korrekt auf Server wie Client. Die UI faerbt damit WoW-artig:
        /// rot wenn <paramref name="effectiveValue"/> &lt; <paramref name="baseValue"/>
        /// (Debuff, z. B. Infected Wound), gruen wenn groesser (Selbst-Buff).
        /// </summary>
        /// <param name="stat">Abgefragtes Primaerattribut.</param>
        /// <param name="baseValue">Basiswert ohne Aura-Modifikatoren.</param>
        /// <param name="effectiveValue">Effektivwert nach Aura-Modifikatoren.</param>
        public void GetDisplayStat(StatId stat, out int baseValue, out int effectiveValue)
        {
            baseValue = GetUnmodifiedStat(stat) + GetDerivedStatBonus(stat, withAuras: false);
            effectiveValue = GetEffectiveStat(stat);
        }

        /// <summary>
        /// Radius der Körper-Hitbox in Metern. Die NPC-AI addiert ihn als
        /// Reichweiten-Bonus (siehe <see cref="m_HitRadius"/>).
        /// </summary>
        public float HitRadius => m_HitRadius;

        /// <summary>
        /// Effektiver Maus-Pick-Radius in Metern (LoL-„selectionRadius“). Liegt
        /// per Konvention leicht über <see cref="HitRadius"/>, damit Hovern und
        /// Anklicken klickfreundlich bleiben, ohne dass Skillshots am Modellrand
        /// vorbei zischen. Fällt auf <c>HitRadius * 1.2</c> zurück, wenn der
        /// Inspector-Wert ≤ 0 ist.
        /// </summary>
        public float SelectionRadius => m_SelectionRadius > 0f ? m_SelectionRadius : m_HitRadius * 1.2f;
        /// <summary>Geh-Geschwindigkeit dieser Einheit in m/s. Default 0 ⇒ stationär.</summary>
        public float WalkSpeed => m_WalkSpeed;

        /// <summary>Lauf-Geschwindigkeit dieser Einheit in m/s. Default 0 ⇒ kein Sprint.</summary>
        public float RunSpeed => m_RunSpeed;

        /// <summary>Intrinsische Melee-Reichweite in Metern. Waffen/Abilities können das überschreiben.</summary>
        public float AttackRange => m_AttackRange;

        /// <summary>Intrinsische Projektil-Reichweite in Metern. 0 ⇒ keine Standard-Range-Attacke.</summary>
        public float ProjectileRange => m_ProjectileRange;

        /// <summary>
        /// Anzeigename für Name-Tags und UI. Nie <c>null</c> — leer wenn nicht gesetzt.
        /// </summary>
        public string DisplayName => m_DisplayName ?? "";
        // -------------------------------------------------------------------------
        // IDamageable
        // -------------------------------------------------------------------------

        /// <inheritdoc/>
        public bool IsDead => m_CurrentHp.Value <= 0;

        /// <summary>
        /// Server-Event: wird einmalig ausgelöst, sobald HP auf ≤0 fällt. Parameter
        /// ist die Einheit mit dem tödlichen Treffer (<c>null</c> bei Schaden ohne
        /// Quelle). Wird vom Spawner / Combat-StateMachine benutzt, um in den
        /// Dead-State zu gehen oder Loot zu droppen.
        /// </summary>
        public event Action<UnitStats> OnServerDied;

        /// <summary>
        /// Server-only: feuert nach jedem applizierten Schaden mit
        /// <c>FinalDamage &gt; 0</c>. Liefert den Angreifer (kann <c>null</c>
        /// sein bei Environment-Damage oder DoT ohne Caster-Ref), den
        /// applizierten Schaden und das Hit-Ergebnis. Wird vom
        /// <see cref="ThreatManager"/>-Hook im
        /// <see cref="NpcController"/> konsumiert, um
        /// Threat aufzubauen und Retaliation auszulösen.
        /// </summary>
        public event Action<UnitStats, int, HitResult> OnServerDamaged;

        /// <summary>
        /// Feuert auf jedem Peer, sobald sich die HP aendern (oder beim Spawn
        /// einmal initial). Erster Parameter = aktuelle HP, zweiter = MaxHp.
        /// Listener bauen damit ihre HP-Bar ohne Polling auf.
        /// </summary>
        public event Action<int, int> HpChanged;

        /// <summary>
        /// Feuert auf jedem Peer, sobald sich die Mana aendert (oder beim Spawn
        /// einmal initial). Erster Parameter = aktuelle Mana, zweiter = MaxMana.
        /// Bei <see cref="HasMana"/> == false bleibt der Wert auf 0.
        /// </summary>
        public event Action<int, int> ManaChanged;

    }
}
