namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>Wiederholungs-Art einer <see cref="SpellAnimationPlayer"/>-Wiedergabe.</summary>
    public enum SpellAnimationLoop
    {
        /// <summary>Einmal abspielen.</summary>
        Once = 0,
        /// <summary>Den markierten Bereich (<c>loop_start..loop_end</c>) wiederholen; ohne Markierung einmal abspielen und den letzten Frame halten.</summary>
        Marked = 1,
        /// <summary>Immer wiederholen: den markierten Bereich, sonst die ganze Animation.</summary>
        Whole = 2,
    }
}
