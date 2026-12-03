using System;

namespace Riftstorm.Gameplay.Pvp
{
    /// <summary>What observers see of a player's PvP state.</summary>
    public enum PvpMode : byte
    {
        /// <summary>Not attackable by players.</summary>
        None = 0,
        /// <summary>Flagged: attackable by players.</summary>
        Pvp = 1,
        /// <summary>Flagged and hardcore: loses what he carries on death.</summary>
        Hardcore = 2,
    }

    /// <summary>Outcome of a request to change the PvP or hardcore switch.</summary>
    public enum PvpRequestResult
    {
        /// <summary>The switch changed (or a pending switch-off started or was cancelled).</summary>
        Ok = 0,
        /// <summary>The switch already had the requested position.</summary>
        Unchanged = 1,
        /// <summary>Less than <see cref="PvpRules.MinSecondsBetweenChanges"/> since the last request.</summary>
        TooFast = 2,
        /// <summary>Dead players cannot switch PvP or hardcore on.</summary>
        Dead = 3,
        /// <summary>Hardcore cannot be switched off while in combat.</summary>
        InCombat = 4,
    }

    /// <summary>
    /// PvP state of one player as the server keeps it. Immutable; <see cref="PvpRules"/> derives
    /// the next state. Times are server seconds; 0 means "not running".
    /// </summary>
    public readonly struct PvpState : IEquatable<PvpState>
    {
        /// <summary>The player switched PvP on himself.</summary>
        public readonly bool PvpEnabled;

        /// <summary>Hardcore is on; it stays on while a switch-off is pending (<see cref="HardcoreEndsAt"/>).</summary>
        public readonly bool HardcoreEnabled;

        /// <summary>Server time at which the temporary flag ends.</summary>
        public readonly double FlaggedUntil;

        /// <summary>Server time at which a requested hardcore switch-off takes effect.</summary>
        public readonly double HardcoreEndsAt;

        /// <summary>Server time of the last accepted request, for the rate limit; negative = never.</summary>
        public readonly double LastRequestAt;

        /// <summary>Creates a state.</summary>
        public PvpState(bool pvpEnabled, bool hardcoreEnabled, double flaggedUntil, double hardcoreEndsAt, double lastRequestAt)
        {
            PvpEnabled = pvpEnabled;
            HardcoreEnabled = hardcoreEnabled;
            FlaggedUntil = flaggedUntil;
            HardcoreEndsAt = hardcoreEndsAt;
            LastRequestAt = lastRequestAt;
        }

        /// <summary>State of a player who never touched PvP.</summary>
        public static PvpState Initial => new(false, false, 0.0, 0.0, double.NegativeInfinity);

        /// <inheritdoc/>
        public bool Equals(PvpState other)
        {
            return PvpEnabled == other.PvpEnabled
                && HardcoreEnabled == other.HardcoreEnabled
                && FlaggedUntil.Equals(other.FlaggedUntil)
                && HardcoreEndsAt.Equals(other.HardcoreEndsAt)
                && LastRequestAt.Equals(other.LastRequestAt);
        }

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is PvpState other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(PvpEnabled, HardcoreEnabled, FlaggedUntil, HardcoreEndsAt);
    }

    /// <summary>
    /// Pure rules of open-world PvP: who is flagged, who may harm whom, what a PvP action does
    /// and how the switches change. The caller supplies the clock (server seconds).
    /// </summary>
    public static class PvpRules
    {
        /// <summary>Shortest time between two switch requests of one player.</summary>
        public const double MinSecondsBetweenChanges = 1.0;

        /// <summary>Refusal text: requests come too fast.</summary>
        public const string TooFastMessage = "You cannot change PvP that quickly.";

        /// <summary>Refusal text: the player is dead.</summary>
        public const string DeadMessage = "You cannot do that while dead.";

        /// <summary>Refusal text: hardcore cannot be left in combat.</summary>
        public const string InCombatMessage = "You cannot leave hardcore PvP while in combat.";

        /// <summary>Text for a player who died in hardcore and dropped his belongings.</summary>
        public const string HardcoreDeathMessage = "You died in hardcore PvP and lost everything.";

        /// <summary>Text for a player whose death in hardcore dropped his belongings and switched hardcore off.</summary>
        public const string HardcoreEndedByDeathMessage = "You died in hardcore PvP and lost everything. Hardcore PvP is now off.";

        /// <summary>True while hardcore is active, including a pending switch-off that has not ended.</summary>
        public static bool IsHardcore(in PvpState state, double now)
        {
            return state.HardcoreEnabled && (state.HardcoreEndsAt <= 0.0 || now < state.HardcoreEndsAt);
        }

        /// <summary>True when other players may attack: PvP on, hardcore active or a temporary flag running.</summary>
        public static bool IsFlagged(in PvpState state, double now)
        {
            return state.PvpEnabled || IsHardcore(state, now) || now < state.FlaggedUntil;
        }

        /// <summary>What observers see at <paramref name="now"/>.</summary>
        public static PvpMode ModeOf(in PvpState state, double now)
        {
            if (IsHardcore(state, now))
            {
                return PvpMode.Hardcore;
            }
            return IsFlagged(state, now) ? PvpMode.Pvp : PvpMode.None;
        }

        /// <summary>Server time at which the flag ends by itself; 0 while a switch keeps it or no flag runs.</summary>
        public static double FlagEndsAt(in PvpState state, double now)
        {
            if (state.PvpEnabled || (state.HardcoreEnabled && state.HardcoreEndsAt <= 0.0))
            {
                return 0.0;
            }
            double end = Math.Max(state.FlaggedUntil, state.HardcoreEnabled ? state.HardcoreEndsAt : 0.0);
            return end > now ? end : 0.0;
        }

        /// <summary>State with ended timers cleared: an ended temporary flag and a hardcore switch-off that took effect.</summary>
        public static PvpState Expire(in PvpState state, double now)
        {
            bool hardcoreEnded = state.HardcoreEnabled && state.HardcoreEndsAt > 0.0 && now >= state.HardcoreEndsAt;
            bool hardcore = state.HardcoreEnabled && !hardcoreEnded;
            double flaggedUntil = now < state.FlaggedUntil ? state.FlaggedUntil : 0.0;
            return new PvpState(state.PvpEnabled, hardcore, flaggedUntil, hardcore ? state.HardcoreEndsAt : 0.0, state.LastRequestAt);
        }

        /// <summary>
        /// A PvP action of the player: the temporary flag runs anew for the full time and a pending
        /// hardcore switch-off is pushed back by the same time.
        /// </summary>
        public static PvpState NotePvpAction(in PvpState state, double now, PvpSettings settings)
        {
            double until = now + settings.FlagSecondsAfterAction;
            double hardcoreEndsAt = state.HardcoreEnabled && state.HardcoreEndsAt > 0.0 ? until : state.HardcoreEndsAt;
            return new PvpState(state.PvpEnabled, state.HardcoreEnabled, Math.Max(state.FlaggedUntil, until), hardcoreEndsAt,
                state.LastRequestAt);
        }

        /// <summary>
        /// Request to switch PvP on or off. On: at once, not while dead. Off: the switch goes off
        /// at once, the flag stays for the flag time from now or from the last PvP action,
        /// whichever ends later.
        /// </summary>
        /// <param name="state">Current state.</param>
        /// <param name="enable">Requested position.</param>
        /// <param name="now">Server time in seconds.</param>
        /// <param name="isDead">True when the player is dead.</param>
        /// <param name="settings">PvP settings.</param>
        /// <param name="result">Outcome of the request.</param>
        /// <returns>The next state; unchanged on a refusal.</returns>
        public static PvpState RequestSetPvp(in PvpState state, bool enable, double now, bool isDead, PvpSettings settings,
            out PvpRequestResult result)
        {
            if (IsTooFast(state, now))
            {
                result = PvpRequestResult.TooFast;
                return state;
            }
            if (enable == state.PvpEnabled)
            {
                result = PvpRequestResult.Unchanged;
                return state;
            }
            if (enable && isDead)
            {
                result = PvpRequestResult.Dead;
                return state;
            }
            result = PvpRequestResult.Ok;
            double flaggedUntil = enable ? state.FlaggedUntil : Math.Max(state.FlaggedUntil, now + settings.FlagSecondsAfterAction);
            return new PvpState(enable, state.HardcoreEnabled, flaggedUntil, state.HardcoreEndsAt, now);
        }

        /// <summary>
        /// Request to switch hardcore on or off. On: at once, not while dead; cancels a pending
        /// switch-off. Off: refused in combat (unless the settings allow it); otherwise hardcore
        /// ends after the flag time has passed without a PvP action.
        /// </summary>
        /// <param name="state">Current state.</param>
        /// <param name="enable">Requested position.</param>
        /// <param name="now">Server time in seconds.</param>
        /// <param name="isDead">True when the player is dead.</param>
        /// <param name="inCombat">True when the player is in combat.</param>
        /// <param name="settings">PvP settings.</param>
        /// <param name="result">Outcome of the request.</param>
        /// <returns>The next state; unchanged on a refusal.</returns>
        public static PvpState RequestSetHardcore(in PvpState state, bool enable, double now, bool isDead, bool inCombat,
            PvpSettings settings, out PvpRequestResult result)
        {
            if (IsTooFast(state, now))
            {
                result = PvpRequestResult.TooFast;
                return state;
            }
            bool active = IsHardcore(state, now);
            bool endPending = active && state.HardcoreEndsAt > 0.0;
            if (enable ? active && !endPending : !active || endPending)
            {
                result = PvpRequestResult.Unchanged;
                return state;
            }
            if (enable && isDead)
            {
                result = PvpRequestResult.Dead;
                return state;
            }
            if (!enable && inCombat && !settings.CanDisableHardcoreInCombat)
            {
                result = PvpRequestResult.InCombat;
                return state;
            }
            result = PvpRequestResult.Ok;
            double endsAt = enable ? 0.0 : Math.Max(state.FlaggedUntil, now + settings.FlagSecondsAfterAction);
            return new PvpState(state.PvpEnabled, true, state.FlaggedUntil, endsAt, now);
        }

        /// <summary>Text for the player after a refused request; <c>null</c> when nothing should be shown.</summary>
        public static string Message(PvpRequestResult result) => result switch
        {
            PvpRequestResult.TooFast => TooFastMessage,
            PvpRequestResult.Dead => DeadMessage,
            PvpRequestResult.InCombat => InCombatMessage,
            _ => null,
        };

        /// <summary>A player may harm another player only when that player is flagged; never himself.</summary>
        /// <param name="isSelf">True when attacker and target are the same player.</param>
        /// <param name="targetFlagged">True when the target is flagged.</param>
        public static bool MayHarm(bool isSelf, bool targetFlagged) => !isSelf && targetFlagged;

        /// <summary>
        /// Hostile area effects and skillshots: an unflagged caster's ignore other players
        /// entirely (no accidental flag), a flagged caster's hit flagged players.
        /// </summary>
        /// <param name="isSelf">True when caster and target are the same player.</param>
        /// <param name="casterFlagged">True when the caster is flagged.</param>
        /// <param name="targetFlagged">True when the target is flagged.</param>
        public static bool MayHarmByArea(bool isSelf, bool casterFlagged, bool targetFlagged)
        {
            return casterFlagged && MayHarm(isSelf, targetFlagged);
        }

        /// <summary>True when a beneficial spell on another player is a PvP action of the helper.</summary>
        /// <param name="isSelf">True when helper and target are the same player.</param>
        /// <param name="targetFlagged">True when the target is flagged.</param>
        /// <param name="targetInCombat">True when the target is in combat.</param>
        /// <param name="settings">PvP settings.</param>
        public static bool HelpIsPvpAction(bool isSelf, bool targetFlagged, bool targetInCombat, PvpSettings settings)
        {
            return !isSelf && settings.HelpFlagsHelper && targetFlagged && targetInCombat;
        }

        /// <summary>
        /// Beneficial area effects: an unflagged caster's skip players whom helping would flag
        /// him for; everybody else is reached.
        /// </summary>
        /// <param name="isSelf">True when caster and target are the same player.</param>
        /// <param name="casterFlagged">True when the caster is flagged.</param>
        /// <param name="targetFlagged">True when the target is flagged.</param>
        /// <param name="targetInCombat">True when the target is in combat.</param>
        /// <param name="settings">PvP settings.</param>
        public static bool MayHelpByArea(bool isSelf, bool casterFlagged, bool targetFlagged, bool targetInCombat,
            PvpSettings settings)
        {
            return casterFlagged || !HelpIsPvpAction(isSelf, targetFlagged, targetInCombat, settings);
        }

        /// <summary>True when a death makes the player drop what he carries.</summary>
        /// <param name="hardcoreActive">Hardcore was active at the moment of death.</param>
        /// <param name="killedByPlayer">The killing blow came from another player.</param>
        /// <param name="settings">PvP settings.</param>
        public static bool DropsBelongingsOnDeath(bool hardcoreActive, bool killedByPlayer, PvpSettings settings)
        {
            return hardcoreActive && (settings.DropOnAnyDeath || killedByPlayer);
        }

        /// <summary>
        /// State after a death that applied the hardcore rule: hardcore and a pending switch-off
        /// end at once when the settings say so. The PvP switch and a temporary flag stay.
        /// </summary>
        /// <param name="state">State at the moment of death.</param>
        /// <param name="settings">PvP settings.</param>
        public static PvpState AfterHardcoreDeath(in PvpState state, PvpSettings settings)
        {
            if (!settings.EndHardcoreOnDeath)
            {
                return state;
            }
            return new PvpState(state.PvpEnabled, false, state.FlaggedUntil, 0.0, state.LastRequestAt);
        }

        /// <summary>Text for the player after a death that applied the hardcore rule.</summary>
        /// <param name="settings">PvP settings.</param>
        public static string HardcoreDeathText(PvpSettings settings)
        {
            return settings.EndHardcoreOnDeath ? HardcoreEndedByDeathMessage : HardcoreDeathMessage;
        }

        private static bool IsTooFast(in PvpState state, double now)
        {
            return now - state.LastRequestAt < MinSecondsBetweenChanges;
        }
    }
}
