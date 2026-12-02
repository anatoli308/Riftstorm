namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Reference to one use of a pooled particle emitter. It stops answering once the emitter has
    /// parked itself, so an owner can keep it past the end of the particles without touching the
    /// next system that reuses the same object.
    /// </summary>
    public readonly struct ParticleEmitterHandle
    {
        private readonly ParticleEmitterView m_View;
        private readonly int m_Generation;

        internal ParticleEmitterHandle(ParticleEmitterView view)
        {
            m_View = view;
            m_Generation = view != null ? view.Generation : 0;
        }

        /// <summary>True while the emitter emits or still shows particles.</summary>
        public bool IsAlive => m_View != null && m_View.Generation == m_Generation && m_View.IsRunning;

        /// <summary>True while the emitter creates new particles.</summary>
        public bool IsEmitting => IsAlive && m_View.IsEmitting;

        /// <summary>Live particles of the emitter.</summary>
        public int ParticleCount => IsAlive ? m_View.ParticleCount : 0;

        /// <summary>Ends emission; live particles finish their life.</summary>
        public void Stop()
        {
            if (IsAlive) { m_View.StopEmitting(); }
        }

        /// <summary>Continues emission of an emitter that is still fading out.</summary>
        public void Resume()
        {
            if (IsAlive) { m_View.ResumeEmitting(); }
        }

        /// <summary>Removes the particles at once.</summary>
        public void Release()
        {
            if (IsAlive) { m_View.Release(); }
        }
    }
}
