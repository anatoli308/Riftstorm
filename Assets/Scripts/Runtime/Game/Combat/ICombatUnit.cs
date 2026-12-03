using System;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Abstraktion über jede kampffähige Einheit (Player, NPC, Pet). Wird von
    /// <c>SpellCaster</c>, <c>AuraManager</c>, <c>CooldownManager</c> konsumiert,
    /// damit diese Pure-Services keine direkte Abhängigkeit auf eine konkrete
    /// <see cref="MonoBehaviour"/>/NetworkBehaviour-Klasse haben.
    /// </summary>
    /// <remarks>
    /// 1:1-Spiegel der lesenden + schreibenden Aufrufe, die im C++-Source auf
    /// <c>Entity*</c> gemacht werden (<c>getVariable / setVariable / takeDamage /
    /// heal / isStunned / isSilenced / getGuid</c>). Die konkrete Unit-Klasse
    /// liefert diese Werte aus ihren NetworkVariables.
    /// </remarks>
    public interface ICombatUnit
    {
        /// <summary>Stabile Netzwerk-Id (entspricht <c>Entity::getGuid</c>).</summary>
        ulong Guid { get; }

        /// <summary>Aktuelle HP. 0 = tot.</summary>
        int Health { get; }
        /// <summary>HP-Cap inkl. Stat-/Aura-Boni.</summary>
        int MaxHealth { get; }
        /// <summary>Aktuelles Mana.</summary>
        int Mana { get; }
        /// <summary>Mana-Cap inkl. Stat-/Aura-Boni.</summary>
        int MaxMana { get; }
        /// <summary>Charakter-Level (für Formel-Auswertung wie <c>clvl*20</c>).</summary>
        int Level { get; }

        /// <summary>Server-authoritative Welt-Position für Range-/LoS-Checks.</summary>
        Vector3 Position { get; }

        /// <summary>
        /// Server-authoritative Blickrichtung (XZ-Plane, normalisiert). Wird vom
        /// <see cref="Spells.Runtime.SpellExecutor"/> für richtungs-
        /// abhängige Movement-Effekte konsumiert (<c>TeleportForward</c>, <c>Charge</c>,
        /// <c>SlideFrom</c>). Implementierungen liefern typischerweise eine projizierte
        /// Variante von <c>transform.forward</c>; fallen auf <c>Vector3.forward</c>
        /// zurück, falls keine sinnvolle Richtung verfügbar ist.
        /// </summary>
        Vector3 Forward { get; }

        /// <summary>True, wenn die Unit nicht handeln kann (Stun-Aura aktiv).</summary>
        bool IsStunned { get; }
        /// <summary>True, wenn die Unit nicht casten kann (Silence-Aura aktiv).</summary>
        bool IsSilenced { get; }
        /// <summary>True, wenn die Unit sich nicht bewegen kann (Root-Aura aktiv).</summary>
        bool IsRooted { get; }
        /// <summary>True, wenn die Unit gerade tot ist (<see cref="Health"/> &lt;= 0).</summary>
        bool IsDead { get; }

        /// <summary>
        /// Aktive Crowd-Control-Mechaniken als Bitmaske (<see cref="MechanicMasks"/>). Der
        /// Default bildet sie aus <see cref="IsStunned"/>, <see cref="IsSilenced"/> und
        /// <see cref="IsRooted"/>; Einheiten mit Auren liefern die vollstaendige Maske.
        /// </summary>
        int MechanicMask => MechanicMasks.FromFlags(IsStunned, IsSilenced, IsRooted);

        /// <summary>
        /// Mechaniken, gegen die die Unit von sich aus immun ist (<see cref="MechanicMasks"/>).
        /// Der <see cref="AuraManager"/> verwirft negative Auren mit einer dieser Mechaniken.
        /// </summary>
        int MechanicImmuneMask => 0;

        /// <summary>
        /// Server-autoritativer Kampf-Zustand: Spieler nach einer Kampfhandlung fuer
        /// <see cref="CombatStateTimer.CombatDurationSeconds"/>, NPCs solange ihre AI
        /// kaempft. Default <c>false</c> fuer Einheiten ohne Kampf-Zustand.
        /// </summary>
        bool IsInCombat => false;

        /// <summary>
        /// Rang, den die Unit in Spell <paramref name="spellEntry"/> hat (Formel-Token <c>splvl</c>,
        /// <see cref="SpellRankRules"/>). Default und alle NPCs: <see cref="SpellRankRules.DefaultRank"/>.
        /// </summary>
        /// <param name="spellEntry">Entry des Spells.</param>
        int GetSpellRank(int spellEntry) => SpellRankRules.DefaultRank;

        /// <summary>
        /// True, wenn <paramref name="spellEntry"/> gerade der Grundangriff der Unit ist und deshalb
        /// kein Mana kostet (Fernangriff eines NPCs). Default <c>false</c>.
        /// </summary>
        /// <param name="spellEntry">Entry des Spells.</param>
        bool IsFreeBasicAttack(int spellEntry) => false;

        /// <summary>True, wenn diese Unit ein menschlicher Spieler ist (für Cooldown-Send-Path).</summary>
        bool IsPlayer { get; }

        /// <summary>Faction-Id für friendly/hostile-Auflösung.</summary>
        int FactionId { get; }

        /// <summary>
        /// True, wenn die Unit ein Spieler ist, den andere Spieler angreifen duerfen (PvP-Flag,
        /// auf jedem Peer lesbar). Default <c>false</c>; die Regel steht in <see cref="CombatRelations"/>.
        /// </summary>
        bool IsPvpFlagged => false;

        /// <summary>
        /// Server-only: die Unit hat eine PvP-Handlung ausgefuehrt und wird dafuer selbst
        /// angreifbar. Default: nichts (NPCs).
        /// </summary>
        void ServerNotePvpAction() { }

        /// <summary>
        /// Server-only: zeigt allen Peers das Visual eines Spells, den ein Proc dieser Unit gewirkt hat
        /// (<see cref="ProcEngine"/>). Default: nichts (Einheiten ohne Netzwerk-Darstellung).
        /// </summary>
        /// <param name="spell">Der gewirkte Spell.</param>
        /// <param name="target">Sein Ziel; die Unit selbst bei einem Spell auf sich.</param>
        void ServerShowTriggeredSpell(SpellTemplate spell, ICombatUnit target) { }

        /// <summary>Aura-Container der Unit (jede Unit besitzt genau einen).</summary>
        AuraManager Auras { get; }
        /// <summary>Cooldown-Container der Unit (Players haben Inhalte, Mobs typischerweise leer).</summary>
        CooldownManager Cooldowns { get; }

        /// <summary>
        /// Lese-Schnittstelle auf die Stats der Unit. Wird von der Formel-Schicht
        /// (<see cref="CombatFormulas"/>) konsumiert, damit diese keinen direkten
        /// Zugriff auf eine konkrete NetworkBehaviour-Klasse braucht.
        /// </summary>
        IUnitStats Stats { get; }

        /// <summary>
        /// Wendet Schaden an (mit Tod-Handling, Threat, Combat-Log).
        /// <paramref name="attacker"/> darf null sein bei DoT ohne Caster-Ref.
        /// </summary>
        /// <remarks>
        /// Bequemer Pfad fuer Quellen ohne Hit-Klassifikation (DoT, Environment,
        /// Reflect): klassifiziert intern als <see cref="HitResult.Hit"/> und
        /// verwirft Treffer mit <paramref name="amount"/> &lt;= 0. Wer die
        /// Hit-Klasse (Crit/Block/Dodge/Parry/Miss/Immune) erhalten und auch
        /// ausgewichene Treffer als Floating-Text fanouten will, nutzt
        /// <see cref="ApplyDamageInfo"/>.
        /// </remarks>
        void TakeDamage(int amount, ICombatUnit attacker);

        /// <summary>
        /// Wendet einen vollstaendig vom <see cref="CombatFormulas"/>
        /// klassifizierten Treffer an. Im Gegensatz zu <see cref="TakeDamage"/>
        /// bleibt die <see cref="DamageInfo.HitResult"/>-Klassifikation erhalten
        /// (Crit/Block) UND ausgewichene Treffer mit <c>FinalDamage == 0</c>
        /// (Miss/Dodge/Parry/Immune/Resist/Absorb) werden weiterhin an alle
        /// Clients fanout, damit der <c>FloatingCombatText</c> "Dodge"/"Parry"/
        /// "Immune"/… anzeigen kann. Server-only; auf Clients ein No-Op.
        /// </summary>
        /// <param name="info">Vom <see cref="CombatFormulas"/> vorbereiteter Treffer.</param>
        /// <param name="attacker">Angreifer-Unit oder <c>null</c> (Environment/DoT).</param>
        void ApplyDamageInfo(in DamageInfo info, ICombatUnit attacker);

        /// <summary>Heilt um <paramref name="amount"/> (gecappt auf <see cref="MaxHealth"/>).</summary>
        void Heal(int amount, ICombatUnit source);

        /// <summary>
        /// Server-only: belebt eine tote Unit an Ort und Stelle wieder und setzt
        /// ihren Dead-State in den zugehoerigen Runtime-Komponenten zurueck.
        /// </summary>
        /// <param name="health">Absolute HP nach dem Revive.</param>
        /// <param name="mana">Absolute Mana nach dem Revive.</param>
        /// <returns><c>true</c>, wenn die Wiederbelebung erfolgreich war.</returns>
        bool ServerRevive(int health, int mana);

        /// <summary>Setzt Mana direkt (für RestoreMana / BurnMana).</summary>
        void SetMana(int amount);

        /// <summary>
        /// Server-only: harte Reposition der Unit (Blink/Teleport/Charge-Landung).
        /// Auf Clients ein No-Op. Implementierungen müssen die replizierte
        /// Server-Position aktualisieren und sicherstellen, dass die Owner-
        /// Prediction (falls vorhanden) auf die neue Pose snappt &#8212; siehe
        /// <see cref="Movement.PlayerMovement.ServerTeleportTo"/>.
        /// </summary>
        void ServerTeleportTo(Vector3 position);

        /// <summary>
        /// Server-only: wendet eine externe Bewegung ueber <paramref name="durationSec"/>
        /// Sekunden an (KnockBack/PullTo/Charge/SlideFrom). Die Unit bewegt sich
        /// mit <c>direction.normalized * meters / durationSec</c> m/s. Während
        /// der Dauer wird Eigen-Input ignoriert. Auf Clients ein No-Op.
        /// </summary>
        void ServerApplyImpulse(Vector3 direction, float meters, float durationSec);

        /// <summary>
        /// True, solange eine externe Bewegung (<see cref="ServerApplyImpulse"/>)
        /// laeuft. Wird vom <see cref="Spells.Runtime.SpellExecutor"/> genutzt,
        /// um Charge-Debuffs (Stun) erst bei der Landung statt beim Cast-Start
        /// zu applizieren. Auf Clients typischerweise <c>false</c> (server-only
        /// State fuer Effekt-Timing).
        /// </summary>
        bool IsImpulseActive { get; }

        /// <summary>
        /// Server-only: registriert einen einmaligen Callback, der feuert, sobald
        /// die aktuell laufende externe Bewegung (<see cref="ServerApplyImpulse"/>)
        /// endet (Impact/Landung). Mehrfach-Registrierungen werden verkettet und
        /// nach dem Feuern verworfen. Ohne aktiven Impuls ist der Aufruf ein
        /// No-Op (der Callback wird verworfen).
        /// </summary>
        /// <param name="onComplete">Beim Impuls-Ende ausgefuehrte Aktion.</param>
        void RegisterImpulseCompletion(Action onComplete);

        /// <summary>
        /// Server-only: bricht einen aktiven Cast hart ab (Kick/Counterspell).
        /// Spiegelt <c>SpellCaster::interruptCast</c>: nur Cast-State wird
        /// beendet, evtl. anliegende Silence-Auren werden separat per
        /// <see cref="SpellEffect.ApplyAura"/>-Eintrag im selben Spell
        /// appliziert. No-op, wenn die Unit gerade nichts castet oder keine
        /// Cast-Komponente besitzt (NPCs ohne PlayerCombat).
        /// </summary>
        void ServerInterruptCast();

        /// <summary>
        /// Server-only: legt Threat auf diese Unit fuer das angegebene Quell-
        /// Subjekt an (typischerweise der Caster eines Threat-Spells). Spiegelt
        /// <c>NpcAI::addThreat</c>: nur NPCs verwalten ThreatTables, fuer
        /// Spieler-Targets ist der Call ein No-op. Negative <paramref name="amount"/>
        /// reduziert Threat.
        /// </summary>
        void AddIncomingThreat(ICombatUnit source, int amount);
    }
}
