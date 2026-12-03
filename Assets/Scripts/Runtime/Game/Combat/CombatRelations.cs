using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Pvp;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// The one place that decides how two combat units relate: who may harm whom and who is a
    /// valid friendly target. Server validation, area and projectile filters, the action bar and
    /// Tab targeting all ask here. Two players follow <see cref="PvpRules"/>; a player and an NPC
    /// follow <see cref="IsHostileToPlayers"/>; two NPCs are decided by faction (same faction =
    /// friendly, different = hostile).
    /// </summary>
    public static class CombatRelations
    {
        /// <summary>
        /// The one rule between players and NPCs: an NPC of the player faction or of the friendly
        /// faction (townsfolk, vendors) is no enemy of players; every other faction (neutral
        /// creatures, hostile monsters) is. Such a pair may harm each other exactly when this is true.
        /// </summary>
        /// <param name="npcFactionId">Faction of the NPC (<see cref="UnitFaction"/>).</param>
        public static bool IsHostileToPlayers(int npcFactionId)
        {
            return npcFactionId != (int)UnitFaction.PlayerDefault && npcFactionId != (int)UnitFaction.Friendly;
        }

        /// <summary>
        /// True when <paramref name="attacker"/> may harm <paramref name="target"/> with a deliberate
        /// attack: a flagged player for another player, an NPC that is hostile to players for a
        /// player and the other way round, NPCs of different factions among themselves.
        /// </summary>
        /// <param name="attacker">Unit that attacks.</param>
        /// <param name="target">Unit that would be harmed.</param>
        public static bool MayHarm(ICombatUnit attacker, ICombatUnit target)
        {
            if (attacker == null || target == null || ReferenceEquals(attacker, target))
            {
                return false;
            }
            if (attacker.IsPlayer && target.IsPlayer)
            {
                return PvpRules.MayHarm(false, target.IsPvpFlagged);
            }
            if (attacker.IsPlayer != target.IsPlayer)
            {
                return IsHostileToPlayers(attacker.IsPlayer ? target.FactionId : attacker.FactionId);
            }
            return attacker.FactionId != target.FactionId;
        }

        /// <summary>
        /// True when <paramref name="target"/> is a valid friendly target of <paramref name="source"/>:
        /// the unit itself, a unit of the same faction, or any other player (also a flagged one,
        /// who can be helped as well as attacked). A townsperson of the friendly faction is neither
        /// an enemy nor a friendly target of a player.
        /// </summary>
        /// <param name="source">Unit that helps.</param>
        /// <param name="target">Unit that would be helped.</param>
        public static bool IsFriendlyTarget(ICombatUnit source, ICombatUnit target)
        {
            if (source == null || target == null)
            {
                return false;
            }
            return ReferenceEquals(source, target) || source.FactionId == target.FactionId
                || (source.IsPlayer && target.IsPlayer);
        }

        /// <summary>
        /// <see cref="MayHarm"/> for effects that were not aimed at one chosen unit (hostile areas,
        /// skillshots): between players only a flagged caster hits, so nobody is flagged by accident.
        /// </summary>
        /// <param name="caster">Caster of the effect.</param>
        /// <param name="target">Unit in the area or on the flight path.</param>
        public static bool MayHarmByArea(ICombatUnit caster, ICombatUnit target)
        {
            if (!MayHarm(caster, target))
            {
                return false;
            }
            return !(caster.IsPlayer && target.IsPlayer)
                || PvpRules.MayHarmByArea(false, caster.IsPvpFlagged, target.IsPvpFlagged);
        }

        /// <summary>
        /// <see cref="IsFriendlyTarget"/> for beneficial areas and skillshots: an unflagged player's
        /// skip players whom helping would flag him for.
        /// </summary>
        /// <param name="caster">Caster of the effect.</param>
        /// <param name="target">Unit in the area or on the flight path.</param>
        public static bool MayHelpByArea(ICombatUnit caster, ICombatUnit target)
        {
            if (!IsFriendlyTarget(caster, target))
            {
                return false;
            }
            bool isSelf = ReferenceEquals(caster, target);
            return isSelf || !(caster.IsPlayer && target.IsPlayer)
                || PvpRules.MayHelpByArea(false, caster.IsPvpFlagged, target.IsPvpFlagged, target.IsInCombat, PvpSettings.Current);
        }

        /// <summary>
        /// True when an effect slot acts against <paramref name="target"/> rather than for it. Clear
        /// for pure enemies and pure allies; for a unit that is both (a flagged player) the slot
        /// decides: hostile target types and non-positive effects on undirected types are attacks.
        /// </summary>
        /// <param name="caster">Caster of the effect.</param>
        /// <param name="target">Unit the effect lands on.</param>
        /// <param name="effect">Effect slot.</param>
        public static bool ActsHostile(ICombatUnit caster, ICombatUnit target, in SpellTemplateEffect effect)
        {
            if (!MayHarm(caster, target))
            {
                return false;
            }
            if (!IsFriendlyTarget(caster, target) || SpellTargetResolver.IsHostileTargetType(effect.TargetType))
            {
                return true;
            }
            return !SpellTargetResolver.IsFriendlyTargetType(effect.TargetType) && !effect.Positive;
        }

        /// <summary>
        /// True when a slot can only be an attack: a hostile target type, or a non-positive effect on
        /// a type that names no side. A dispel on such a type is not counted, it serves both sides.
        /// </summary>
        /// <param name="effect">Effect slot.</param>
        public static bool IsHarmfulEffect(in SpellTemplateEffect effect)
        {
            if (SpellTargetResolver.IsHostileTargetType(effect.TargetType))
            {
                return true;
            }
            return !SpellTargetResolver.IsFriendlyTargetType(effect.TargetType) && !effect.Positive
                && effect.Effect != SpellEffect.Dispel;
        }

        /// <summary>
        /// True when <paramref name="spell"/> would attack a player whom <paramref name="caster"/> may not
        /// harm: one of its slots aimed at the chosen unit is an attack. Such a cast is refused.
        /// </summary>
        /// <param name="caster">Casting unit.</param>
        /// <param name="target">Chosen unit.</param>
        /// <param name="spell">Spell to cast.</param>
        public static bool AttacksProtectedPlayer(ICombatUnit caster, ICombatUnit target, SpellTemplate spell)
        {
            if (caster == null || target == null || !caster.IsPlayer || !target.IsPlayer || MayHarm(caster, target)
                || ReferenceEquals(caster, target))
            {
                return false;
            }
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (effect.IsActive && SpellTargetResolver.IsSingleUnitTargetType(effect.TargetType) && IsHarmfulEffect(effect))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Server: last check before an effect slot of <paramref name="caster"/> lands on
        /// <paramref name="target"/>, and the place where PvP actions are counted. Between two
        /// players an attack lands only on a flagged target and flags the attacker; help for a
        /// flagged player in combat flags the helper. Every other pair passes unchanged.
        /// </summary>
        /// <param name="caster">Caster of the effect.</param>
        /// <param name="target">Unit the effect would land on.</param>
        /// <param name="effect">Effect slot.</param>
        /// <returns>False when the slot must be skipped for this target.</returns>
        public static bool ServerAdmitEffect(ICombatUnit caster, ICombatUnit target, in SpellTemplateEffect effect)
        {
            if (caster == null || target == null || ReferenceEquals(caster, target) || !caster.IsPlayer || !target.IsPlayer)
            {
                return true;
            }
            if (IsHarmfulEffect(effect) && !MayHarm(caster, target))
            {
                return false;
            }
            if (ActsHostile(caster, target, effect))
            {
                caster.ServerNotePvpAction();
                return true;
            }
            if (PvpRules.HelpIsPvpAction(false, target.IsPvpFlagged, target.IsInCombat, PvpSettings.Current))
            {
                caster.ServerNotePvpAction();
            }
            return true;
        }

        /// <summary>
        /// True when Tab may select <paramref name="candidate"/> for <paramref name="self"/>: hostile
        /// NPCs, and flagged players while <paramref name="self"/> is flagged himself.
        /// </summary>
        /// <param name="self">Local player.</param>
        /// <param name="candidate">Unit on screen.</param>
        public static bool IsTabTarget(ICombatUnit self, ICombatUnit candidate)
        {
            if (candidate == null || ReferenceEquals(self, candidate))
            {
                return false;
            }
            if (candidate.IsPlayer)
            {
                return self != null && self.IsPvpFlagged && MayHarm(self, candidate);
            }
            return candidate.FactionId == (int)UnitFaction.Hostile;
        }
    }
}
