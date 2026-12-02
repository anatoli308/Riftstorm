namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>How a particle emitter is attached to its anchor and drawn.</summary>
    public struct ParticleEmitterOptions
    {
        /// <summary>Sorting order of emitters above all units (casting, travel and impact kits, <c>aura_kit_ontop</c>).</summary>
        public const int AboveUnitsSortingOrder = 100;

        /// <summary>Sorting order of emitters below all units (<c>aura_kit_below</c>).</summary>
        public const int BelowUnitsSortingOrder = -50;

        /// <summary>
        /// <c>true</c>: live particles move with the anchor (aura on a unit). <c>false</c>: they stay
        /// in the world and a moving emitter leaves a trail (casting, travel, impact, ground).
        /// </summary>
        public bool MoveParticlesWithAnchor;

        /// <summary>Seconds after which emission ends by itself; 0 = until stopped.</summary>
        public float MaxEmitSeconds;

        /// <summary>Sorting order of the renderer on the default sorting layer.</summary>
        public int SortingOrder;
    }
}
