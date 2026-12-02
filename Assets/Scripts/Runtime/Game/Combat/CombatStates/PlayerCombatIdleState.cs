using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Combat.CombatStates
{
    /// <summary>
    /// Default-State: bereit, einen Cast zu starten. Reagiert auf
    /// <see cref="OnCastRequested"/>; der Auto-Attack kommt als Cast des Basis-Spells an.
    /// </summary>
    public sealed class PlayerCombatIdleState : PlayerCombatState
    {
        /// <inheritdoc/>
        public override void OnCastRequested(int spellEntry, SpellTemplate spell, ulong targetNetId, ICombatUnit primaryTarget, CastDestination destination)
        {
            // Server-autoritativ: Cast-Time entscheidet, ob direkt ausgeführt oder
            // in den CastingState transitioniert wird (siehe PlayerCombat.BeginCast).
            Manager.BeginCast(spellEntry, spell, targetNetId, primaryTarget, destination);
        }

        /// <inheritdoc/>
        public override void OnDeath()
        {
            Manager.ChangeState(Manager.DeadState);
        }
    }
}
