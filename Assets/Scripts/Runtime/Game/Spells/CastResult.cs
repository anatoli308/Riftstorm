namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Ergebnis einer Cast-Validierung. Wird vom server-autoritativen
    /// <c>SpellCaster</c> zurückgegeben, bevor ein Cast tatsächlich startet.
    /// </summary>
    /// <remarks>
    /// Bis 62 1:1 aus <c>source_server/Server/src/Combat/SpellCaster.h::CastResult</c>,
    /// inkl. der Lücken in der Nummerierung (Gruppierung nach Fehlerklasse).
    /// </remarks>
    public enum CastResult : byte
    {
        /// <summary>Cast darf starten.</summary>
        Success = 0,

        // Caster-State
        /// <summary>Caster ist tot.</summary>
        CasterDead = 1,
        /// <summary>Caster ist gestunnt.</summary>
        CasterStunned = 2,
        /// <summary>Caster ist gesilenced und der Spell unterliegt Silence.</summary>
        CasterSilenced = 3,
        /// <summary>Caster bewegt sich (gilt für channeled / cast-time Spells).</summary>
        CasterMoving = 4,
        /// <summary>Caster castet bereits etwas anderes.</summary>
        CasterCasting = 5,

        // Spell
        /// <summary>Spell-Entry existiert nicht im Katalog.</summary>
        UnknownSpell = 10,
        /// <summary>Der Spieler hat diesen Spell nicht gelernt (Progression).</summary>
        SpellNotLearned = 11,
        /// <summary>Spell ist aktuell deaktiviert (Balancing / Patch).</summary>
        SpellDisabled = 12,

        // Resources
        /// <summary>Nicht genug Mana.</summary>
        NotEnoughMana = 20,
        /// <summary>Nicht genug HP (für HP-Cost-Spells).</summary>
        NotEnoughHealth = 21,
        /// <summary>Spell ist auf Cooldown.</summary>
        OnCooldown = 22,
        /// <summary>Global Cooldown läuft noch.</summary>
        OnGlobalCooldown = 23,
        /// <summary>Reagent fehlt im Inventar.</summary>
        MissingReagent = 24,

        // Target
        /// <summary>Kein Ziel ausgewählt.</summary>
        NoTarget = 30,
        /// <summary>Ziel-Typ passt nicht zum Spell.</summary>
        InvalidTarget = 31,
        /// <summary>Ziel ist tot.</summary>
        TargetDead = 32,
        /// <summary>Ziel ist immun gegen den Spell.</summary>
        TargetImmune = 33,
        /// <summary>Friendly-only-Spell auf Feind versucht.</summary>
        TargetFriendly = 34,
        /// <summary>Hostile-only-Spell auf Verbündeten versucht.</summary>
        TargetHostile = 35,
        /// <summary>Spell kann nicht auf den Caster selbst angewandt werden.</summary>
        TargetSelf = 36,

        // Range
        /// <summary>Ziel zu weit weg.</summary>
        OutOfRange = 40,
        /// <summary>Ziel zu nah (Minimum-Range nicht erreicht).</summary>
        TooClose = 41,
        /// <summary>Keine Line-of-Sight zum Ziel.</summary>
        LineOfSight = 42,

        // Equipment
        /// <summary>Falsche oder fehlende Waffe ausgerüstet (Generic-Fallback).</summary>
        WrongEquipment = 50,
        /// <summary>Spell verlangt eine Melee-Waffe, keine equipped.</summary>
        NoMeleeWeapon = 51,
        /// <summary>Spell verlangt ein Schild im Off-Hand, keines equipped.</summary>
        NoShield = 52,
        /// <summary>Spell verlangt eine Ranged-Waffe (Bow/Crossbow/Gun), keine equipped.</summary>
        NoRangedWeapon = 53,

        // Area / Context
        /// <summary>Spell in diesem Gebiet nicht erlaubt (z. B. Stadt).</summary>
        AreaUnavailable = 60,
        /// <summary>Spell verlangt Combat-State, Caster ist out-of-combat.</summary>
        CombatRequired = 61,
        /// <summary>Spell verlangt Out-of-Combat-State, Caster ist im Kampf.</summary>
        OutOfCombat = 62,
        /// <summary>Spell verlangt ein Ziel ausserhalb des Kampfes, Ziel ist im Kampf.</summary>
        TargetInCombat = 63,

        // Crowd Control (Riftstorm-Erweiterung, siehe SpellMechanicRules)
        /// <summary>Caster ist pacified und der Spell unterliegt Pacify.</summary>
        CasterPacified = 70,
        /// <summary>Caster ist gerootet und der Spell unterliegt Root.</summary>
        CasterRooted = 71,
        /// <summary>Caster schlaeft.</summary>
        CasterSleeping = 72,
        /// <summary>Caster ist incapacitated.</summary>
        CasterIncapacitated = 73,
        /// <summary>Caster flieht (Fear).</summary>
        CasterFeared = 74,
        /// <summary>Caster ist verwandelt (Polymorph).</summary>
        CasterPolymorphed = 75,
        /// <summary>Laufender Cast wurde durch erlittenen Schaden abgebrochen.</summary>
        Interrupted = 76,

        // Voraussetzungen des Spells (req_caster_* / req_tar_*) und nicht ausfuehrbare Spells
        /// <summary>Der Caster traegt die verlangte Aura nicht (<c>req_caster_aura</c>).</summary>
        CasterAuraRequired = 80,
        /// <summary>Der Caster ist nicht im verlangten Zustand, z. B. Stealth (<c>req_caster_mechanic</c>).</summary>
        CasterStateRequired = 81,
        /// <summary>Das Ziel traegt die verlangte Aura nicht (<c>req_tar_aura</c>).</summary>
        TargetAuraRequired = 82,
        /// <summary>Das Ziel ist nicht im verlangten Zustand, z. B. Incapacitated (<c>req_tar_mechanic</c>).</summary>
        TargetStateRequired = 83,
        /// <summary>Kein Effekt des Spells ist ausfuehrbar (<see cref="SpellEffectSupport"/>).</summary>
        NotAvailableYet = 84,
        /// <summary>Der Spell ist eine passive Faehigkeit und wird nie gewirkt (<see cref="PassiveAbilities"/>).</summary>
        PassiveSpell = 85,

        /// <summary>Unerwarteter Fehler.</summary>
        InternalError = 255,
    }

    /// <summary>
    /// Konvertiert <see cref="CastResult"/>-Codes in deutsche UI-Strings.
    /// </summary>
    public static class CastResultStrings
    {
        /// <summary>Liefert eine kurze User-facing Fehlermeldung.</summary>
        public static string Get(CastResult r) => r switch
        {
            CastResult.Success            => "OK",
            CastResult.CasterDead         => "You are dead.",
            CastResult.CasterStunned      => "You are stunned.",
            CastResult.CasterSilenced     => "You are silenced.",
            CastResult.CasterMoving       => "You must stand still.",
            CastResult.CasterCasting      => "Already casting.",
            CastResult.UnknownSpell       => "Unknown spell.",
            CastResult.SpellNotLearned    => "You have not learned that ability.",
            CastResult.SpellDisabled      => "Spell is disabled.",
            CastResult.NotEnoughMana      => "Not enough mana.",
            CastResult.NotEnoughHealth    => "Not enough health.",
            CastResult.OnCooldown         => "Spell is on cooldown.",
            CastResult.OnGlobalCooldown   => "Global cooldown.",
            CastResult.MissingReagent     => "Missing reagent.",
            CastResult.NoTarget           => "No target.",
            CastResult.InvalidTarget      => "Invalid target.",
            CastResult.TargetDead         => "Target is dead.",
            CastResult.TargetImmune       => "Target is immune.",
            CastResult.TargetFriendly     => "Can't target friendly.",
            CastResult.TargetHostile      => "Can't target hostile.",
            CastResult.TargetSelf         => "Can't target self.",
            CastResult.OutOfRange         => "Out of range.",
            CastResult.TooClose           => "Target too close.",
            CastResult.LineOfSight        => "No line of sight.",
            CastResult.WrongEquipment     => "Wrong equipment.",
            CastResult.NoMeleeWeapon      => "No melee weapon equipped.",
            CastResult.NoShield           => "No shield equipped.",
            CastResult.NoRangedWeapon     => "No ranged weapon equipped.",
            CastResult.AreaUnavailable    => "Can't do that here.",
            CastResult.CombatRequired     => "Only in combat.",
            CastResult.OutOfCombat        => "You are in combat.",
            CastResult.TargetInCombat     => "Target is in combat.",
            CastResult.CasterPacified     => "You are pacified.",
            CastResult.CasterRooted       => "You are rooted.",
            CastResult.CasterSleeping     => "You are asleep.",
            CastResult.CasterIncapacitated => "You are incapacitated.",
            CastResult.CasterFeared       => "You are fleeing in fear.",
            CastResult.CasterPolymorphed  => "You are polymorphed.",
            CastResult.Interrupted        => "Interrupted.",
            CastResult.CasterAuraRequired => "You lack a required effect.",
            CastResult.CasterStateRequired => "You are not in the required state.",
            CastResult.TargetAuraRequired => "Target lacks a required effect.",
            CastResult.TargetStateRequired => "Target is not in the required state.",
            CastResult.NotAvailableYet    => "Not available yet.",
            CastResult.PassiveSpell       => "That ability is passive.",
            _                             => "Unknown error.",
        };

        /// <summary>
        /// Fehlermeldung zu einem konkreten Spell: nennt bei einer nicht erfuellten Voraussetzung
        /// den verlangten Effekt bzw. Zustand ("Target requires Flame Arrow."). Alle anderen
        /// Ergebnisse liefern <see cref="Get(CastResult)"/>.
        /// </summary>
        /// <param name="r">Ergebnis der Validierung.</param>
        /// <param name="spell">Spell, dessen Cast abgelehnt wurde; darf <c>null</c> sein.</param>
        public static string Get(CastResult r, SpellTemplate spell)
        {
            if (spell == null) { return Get(r); }
            switch (r)
            {
                case CastResult.CasterAuraRequired:
                    return RequirementText("Requires ", SpellName(spell.RequiredCasterAura), r);
                case CastResult.TargetAuraRequired:
                    return RequirementText("Target requires ", SpellName(spell.RequiredTargetAura), r);
                case CastResult.CasterStateRequired:
                    return RequirementText("You must be ", MechanicName(spell.RequiredCasterMechanic), r);
                case CastResult.TargetStateRequired:
                    return RequirementText("Target must be ", MechanicName(spell.RequiredTargetMechanic), r);
                default:
                    return Get(r);
            }
        }

        private static string RequirementText(string prefix, string subject, CastResult fallback)
        {
            return string.IsNullOrEmpty(subject) ? Get(fallback) : prefix + subject + ".";
        }

        private static string SpellName(int spellEntry)
        {
            return SpellCatalogLoader.GetTemplateOrNull(spellEntry)?.Name;
        }

        /// <summary>Name der ersten Mechanik in <paramref name="mechanicMask"/> als Zustandswort, oder <c>null</c>.</summary>
        private static string MechanicName(int mechanicMask)
        {
            for (int index = 1; index <= (int)Mechanic.Stealth; index++)
            {
                Mechanic mechanic = (Mechanic)index;
                if ((mechanicMask & MechanicMasks.Of(mechanic)) == 0) { continue; }
                return mechanic switch
                {
                    Mechanic.Stealth => "stealthed",
                    Mechanic.Incapacitated => "incapacitated",
                    Mechanic.Stun => "stunned",
                    Mechanic.Root => "rooted",
                    Mechanic.Sleep => "asleep",
                    Mechanic.Snare => "slowed",
                    Mechanic.Fear => "feared",
                    Mechanic.Silence => "silenced",
                    Mechanic.Polymorph => "polymorphed",
                    _ => null,
                };
            }
            return null;
        }
    }
}
