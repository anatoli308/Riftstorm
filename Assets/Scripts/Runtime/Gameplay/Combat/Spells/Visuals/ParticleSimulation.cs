using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Simulation of one particle system of the source client (<c>ParticleSystem.cpp</c>): emission
    /// with a carried remainder, per-particle start values with variance, gravity, radial and
    /// tangential acceleration around the emitter, and linear size and colour change over the
    /// particle's life. Works in world units (Y up); the conversion happens once per particle at
    /// its start (<see cref="ParticleUnits"/>).
    /// </summary>
    /// <remarks>
    /// Pure logic without scene objects. One instance is reused for many systems
    /// (<see cref="Begin"/>); a step allocates nothing.
    /// </remarks>
    public sealed class ParticleSimulation
    {
        /// <summary>Most particles one system holds at a time, as in the source.</summary>
        public const int MaxParticles = 500;

        private const int k_MinCapacity = 16;

        /// <summary>State of one live particle in world units.</summary>
        public struct Particle
        {
            /// <summary>Centre of the quad.</summary>
            public Vector2 Position;
            /// <summary>Velocity per second.</summary>
            public Vector2 Velocity;
            /// <summary>Acceleration along world Y per second squared (negative = down).</summary>
            public float Gravity;
            /// <summary>Acceleration away from the emitter per second squared.</summary>
            public float RadialAcceleration;
            /// <summary>Acceleration around the emitter (clockwise on screen) per second squared.</summary>
            public float TangentialAcceleration;
            /// <summary>Edge length of the quad.</summary>
            public float Size;
            /// <summary>Change of <see cref="Size"/> per second.</summary>
            public float SizeDelta;
            /// <summary>Seconds lived.</summary>
            public float Age;
            /// <summary>Age at which the particle disappears.</summary>
            public float TerminalAge;
            /// <summary>Current colour, channels 0..1.</summary>
            public Color Color;
            /// <summary>Change of <see cref="Color"/> per second.</summary>
            public Color ColorDelta;
        }

        private readonly System.Random m_Random;
        private Particle[] m_Particles = new Particle[k_MinCapacity];
        private ParticleSystemDefinition m_Definition;
        private Vector2 m_Emitter;
        private Vector2 m_PreviousEmitter;
        private float m_Age;
        private float m_EmissionResidue;
        private int m_Count;
        private bool m_Emitting;

        /// <summary>Creates an idle simulation.</summary>
        /// <param name="seed">Seed of the random start values.</param>
        public ParticleSimulation(int seed)
        {
            m_Random = new System.Random(seed);
        }

        /// <summary>Number of live particles.</summary>
        public int Count => m_Count;

        /// <summary>Seconds since <see cref="Begin"/>.</summary>
        public float Age => m_Age;

        /// <summary>True while new particles are created.</summary>
        public bool IsEmitting => m_Emitting;

        /// <summary>True once emission has ended and the last particle is gone.</summary>
        public bool IsFinished => !m_Emitting && m_Count == 0;

        /// <summary>Current emitter position in world units.</summary>
        public Vector2 Emitter => m_Emitter;

        /// <summary>Live particle at <paramref name="index"/> (0 .. <see cref="Count"/> - 1), oldest first.</summary>
        public ref readonly Particle this[int index] => ref m_Particles[index];

        /// <summary>
        /// Number of particles to create in a step of <paramref name="deltaSeconds"/> at
        /// <paramref name="emissionPerSecond"/>; the fraction is carried in <paramref name="residue"/>.
        /// </summary>
        /// <param name="emissionPerSecond">Field <c>emission</c>.</param>
        /// <param name="deltaSeconds">Length of the step.</param>
        /// <param name="residue">Carried fraction of a particle; updated.</param>
        public static int EmissionCount(float emissionPerSecond, float deltaSeconds, ref float residue)
        {
            float needed = emissionPerSecond * deltaSeconds + residue;
            int created = (int)Mathf.Abs(needed);
            residue = needed - created;
            return created;
        }

        /// <summary>Value at <paramref name="start"/> plus the part <paramref name="variance"/> of the way to <paramref name="end"/>, picked by <paramref name="sample"/> (0..1).</summary>
        public static float StartValue(float start, float end, float variance, float sample)
        {
            return start + (end - start) * variance * sample;
        }

        /// <summary>Change per second that brings <paramref name="startValue"/> to <paramref name="end"/> after <paramref name="lifeSeconds"/>.</summary>
        public static float DeltaPerSecond(float startValue, float end, float lifeSeconds)
        {
            return (end - startValue) / lifeSeconds;
        }

        /// <summary>Starts a new system at <paramref name="emitter"/> and forgets the previous one.</summary>
        /// <param name="definition">Definition of the system.</param>
        /// <param name="emitter">Emitter position in world units.</param>
        public void Begin(ParticleSystemDefinition definition, Vector2 emitter)
        {
            m_Definition = definition;
            m_Emitter = emitter;
            m_PreviousEmitter = emitter;
            m_Age = 0f;
            m_EmissionResidue = 0f;
            m_Count = 0;
            m_Emitting = definition != null;
            EnsureCapacity(definition);
        }

        /// <summary>Ends emission; live particles finish their life.</summary>
        public void Stop()
        {
            m_Emitting = false;
        }

        /// <summary>Continues emission after <see cref="Stop"/>.</summary>
        public void Resume()
        {
            m_Emitting = m_Definition != null;
        }

        /// <summary>Removes all particles and ends emission.</summary>
        public void Clear()
        {
            m_Emitting = false;
            m_Count = 0;
        }

        /// <summary>Moves the emitter.</summary>
        /// <param name="position">New emitter position in world units.</param>
        /// <param name="moveParticles"><c>true</c>: live particles move along (aura on a unit). <c>false</c>: they stay where they are (trail).</param>
        public void MoveEmitter(Vector2 position, bool moveParticles)
        {
            if (position == m_Emitter)
            {
                return;
            }
            if (moveParticles)
            {
                Vector2 delta = position - m_Emitter;
                for (int i = 0; i < m_Count; i++)
                {
                    m_Particles[i].Position += delta;
                }
                m_PreviousEmitter += delta;
            }
            else
            {
                m_PreviousEmitter = m_Age <= 0f ? position : m_Emitter;
            }
            m_Emitter = position;
        }

        /// <summary>Advances the system by <paramref name="deltaSeconds"/>: create, age, move, remove.</summary>
        /// <param name="deltaSeconds">Length of the step in seconds.</param>
        public void Step(float deltaSeconds)
        {
            if (m_Definition == null || deltaSeconds <= 0f)
            {
                return;
            }
            m_Age += deltaSeconds;
            int created = EmissionCount(m_Definition.Emission, deltaSeconds, ref m_EmissionResidue);
            if (m_Definition.HasFiniteLifetime && m_Age >= m_Definition.Lifetime)
            {
                m_Emitting = false;
            }
            if (m_Emitting)
            {
                for (int i = 0; i < created && m_Count < m_Particles.Length; i++)
                {
                    SpawnParticle();
                }
            }
            Advance(deltaSeconds);
        }

        private void Advance(float deltaSeconds)
        {
            int kept = 0;
            for (int i = 0; i < m_Count; i++)
            {
                Particle particle = m_Particles[i];
                particle.Age += deltaSeconds;
                if (particle.Age >= particle.TerminalAge)
                {
                    continue;
                }
                Vector2 radial = particle.Position - m_Emitter;
                float distance = radial.magnitude;
                radial = distance > 1e-6f ? radial / distance : Vector2.zero;
                Vector2 acceleration = radial * particle.RadialAcceleration
                    + ParticleUnits.Tangent(radial) * particle.TangentialAcceleration;
                particle.Velocity += acceleration * deltaSeconds;
                particle.Velocity.y += particle.Gravity * deltaSeconds;
                particle.Position += particle.Velocity * deltaSeconds;
                particle.Size += particle.SizeDelta * deltaSeconds;
                particle.Color += particle.ColorDelta * deltaSeconds;
                m_Particles[kept++] = particle;
            }
            m_Count = kept;
        }

        private void SpawnParticle()
        {
            ParticleSystemDefinition def = m_Definition;
            float life = Range(def.ParticleLifeMin, def.ParticleLifeMax);
            if (life <= 0f)
            {
                return;
            }
            Color start = ParticleUnits.ReadColor(def.ColorStart);
            Color end = ParticleUnits.ReadColor(def.ColorEnd);
            Color color = new(
                StartValue(start.r, end.r, def.ColorVar, Sample()),
                StartValue(start.g, end.g, def.ColorVar, Sample()),
                StartValue(start.b, end.b, def.ColorVar, Sample()),
                StartValue(start.a, end.a, def.AlphaVar, Sample()));

            float angle = ParticleUnits.EmissionAngle(def.Direction, def.Spread, Sample());
            if (def.IsRelative)
            {
                angle += ParticleUnits.RelativeAngle(m_Emitter - m_PreviousEmitter);
            }
            float speed = ParticleUnits.LengthToWorld(Range(def.SpeedMin, def.SpeedMax));
            float jitter = ParticleUnits.LengthToWorld(ParticleUnits.SpawnJitterPixels);
            float size = ParticleUnits.SizeToWorld(StartValue(def.SizeStart, def.SizeEnd, def.SizeVar, Sample()));

            m_Particles[m_Count++] = new Particle
            {
                Position = m_Emitter + new Vector2(Range(-jitter, jitter), Range(-jitter, jitter)),
                Velocity = ParticleUnits.WorldDirection(angle) * speed,
                // Positive Gravitation der Quelle zieht auf dem Bildschirm nach unten.
                Gravity = -ParticleUnits.LengthToWorld(Range(def.GravityMin, def.GravityMax)),
                RadialAcceleration = ParticleUnits.LengthToWorld(Range(def.RadialAccelMin, def.RadialAccelMax)),
                TangentialAcceleration = ParticleUnits.LengthToWorld(Range(def.TangentialAccelMin, def.TangentialAccelMax)),
                Size = size,
                SizeDelta = DeltaPerSecond(size, ParticleUnits.SizeToWorld(def.SizeEnd), life),
                Age = 0f,
                TerminalAge = life,
                Color = color,
                ColorDelta = new Color(
                    DeltaPerSecond(color.r, end.r, life),
                    DeltaPerSecond(color.g, end.g, life),
                    DeltaPerSecond(color.b, end.b, life),
                    DeltaPerSecond(color.a, end.a, life)),
            };
        }

        private void EnsureCapacity(ParticleSystemDefinition definition)
        {
            if (definition == null)
            {
                return;
            }
            float longestLife = Mathf.Max(definition.ParticleLifeMin, definition.ParticleLifeMax);
            int expected = Mathf.CeilToInt(Mathf.Max(0, definition.Emission) * longestLife * 1.25f) + k_MinCapacity;
            int capacity = Mathf.Clamp(expected, k_MinCapacity, MaxParticles);
            if (m_Particles.Length < capacity)
            {
                m_Particles = new Particle[capacity];
            }
        }

        private float Sample()
        {
            return (float)m_Random.NextDouble();
        }

        private float Range(float a, float b)
        {
            return a + (b - a) * Sample();
        }
    }
}
