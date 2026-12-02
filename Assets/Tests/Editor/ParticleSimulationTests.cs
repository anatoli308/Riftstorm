using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks the unit rules and the simulation step of the particle systems against the source client.</summary>
    public sealed class ParticleSimulationTests
    {
        private const float Tolerance = 1e-4f;
        private const int Seed = 7;

        private static ParticleSystemDefinition Still()
        {
            return new ParticleSystemDefinition
            {
                Emission = 10,
                Lifetime = -1f,
                ParticleLifeMin = 1f,
                ParticleLifeMax = 1f,
                Spread = 0f,
                SizeStart = 1f,
                SizeEnd = 1f,
                ColorStart = new[] { 1f, 1f, 1f, 1f },
                ColorEnd = new[] { 1f, 1f, 1f, 1f },
            };
        }

        /// <summary>Starts <paramref name="definition"/> and returns the simulation after the step that created the first particle.</summary>
        private static ParticleSimulation StartWithOneParticle(ParticleSystemDefinition definition, Vector2 emitter)
        {
            ParticleSimulation simulation = new(Seed);
            simulation.Begin(definition, emitter);
            simulation.Step(1f / definition.Emission);
            Assert.That(simulation.Count, Is.EqualTo(1));
            return simulation;
        }

        // ---- Unit rules ----

        [Test]
        public void SixtyFourSourcePixelsAreOneWorldUnit()
        {
            Assert.That(ParticleUnits.LengthToWorld(64f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void SizeOneIsAThirtyTwoPixelQuad()
        {
            Assert.That(ParticleUnits.SizeToWorld(1f), Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void ScreenDownBecomesWorldDown()
        {
            Assert.That(ParticleUnits.VectorToWorld(new Vector2(32f, 64f)), Is.EqualTo(new Vector2(0.5f, -1f)));
        }

        [TestCase(0f, 0f, 1f)]
        [TestCase(Mathf.PI * 0.5f, 1f, 0f)]
        [TestCase(Mathf.PI, 0f, -1f)]
        public void DirectionZeroPointsUpAndTurnsClockwise(float direction, float expectedX, float expectedY)
        {
            Vector2 world = ParticleUnits.WorldDirection(ParticleUnits.EmissionAngle(direction, 0f, 0.5f));

            Assert.That(world.x, Is.EqualTo(expectedX).Within(Tolerance));
            Assert.That(world.y, Is.EqualTo(expectedY).Within(Tolerance));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void FullSpreadReachesTheOppositeDirectionAtBothEnds(float sample)
        {
            Vector2 world = ParticleUnits.WorldDirection(ParticleUnits.EmissionAngle(0f, Mathf.PI * 2f, sample));

            Assert.That(world.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(world.y, Is.EqualTo(-1f).Within(Tolerance));
        }

        [TestCase(1f, 0f, -1f, 0f)]
        [TestCase(0f, 1f, 0f, -1f)]
        public void RelativeSystemEmitsAgainstTheMotionOfTheEmitter(float motionX, float motionY, float expectedX, float expectedY)
        {
            float angle = ParticleUnits.EmissionAngle(0f, 0f, 0.5f) + ParticleUnits.RelativeAngle(new Vector2(motionX, motionY));
            Vector2 world = ParticleUnits.WorldDirection(angle);

            Assert.That(world.x, Is.EqualTo(expectedX).Within(Tolerance));
            Assert.That(world.y, Is.EqualTo(expectedY).Within(Tolerance));
        }

        [Test]
        public void PositiveTangentTurnsClockwiseOnScreen()
        {
            Assert.That(ParticleUnits.Tangent(Vector2.right), Is.EqualTo(Vector2.down));
        }

        [Test]
        public void ColourChannelsAreClampedAndTruncatedToBytes()
        {
            Color32 color = ParticleUnits.ToColor32(new Color(0.5f, 2f, -1f, 1f));

            Assert.That(color, Is.EqualTo(new Color32(127, 255, 0, 255)));
        }

        [Test]
        public void ColourArrayIsReadAsRedGreenBlueAlpha()
        {
            Color color = ParticleUnits.ReadColor(new[] { 0.1f, 0.2f, 0.3f, 0.4f });

            Assert.That(color, Is.EqualTo(new Color(0.1f, 0.2f, 0.3f, 0.4f)));
            Assert.That(ParticleUnits.ReadColor(null), Is.EqualTo(Color.white));
        }

        [TestCase(96, 0, 0.75f, 0.75f)]
        [TestCase(0, 96, 0f, 0f)]
        [TestCase(32, 32, 0.25f, 0.5f)]
        public void TileIsCountedFromTheTopOfTheAtlas(int tileX, int tileY, float expectedU, float expectedV)
        {
            Rect uv = ParticleUnits.TileUv(tileX, tileY, 4, 4);

            Assert.That(uv.xMin, Is.EqualTo(expectedU).Within(Tolerance));
            Assert.That(uv.yMin, Is.EqualTo(expectedV).Within(Tolerance));
            Assert.That(uv.width, Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(uv.height, Is.EqualTo(0.25f).Within(Tolerance));
        }

        // ---- Emission ----

        [Test]
        public void EmissionCarriesTheFractionToTheNextStep()
        {
            float residue = 0f;

            Assert.That(ParticleSimulation.EmissionCount(6f, 0.1f, ref residue), Is.EqualTo(0));
            Assert.That(residue, Is.EqualTo(0.6f).Within(Tolerance));
            Assert.That(ParticleSimulation.EmissionCount(6f, 0.1f, ref residue), Is.EqualTo(1));
            Assert.That(residue, Is.EqualTo(0.2f).Within(Tolerance));
        }

        [TestCase(0.01f)]
        [TestCase(0.016f)]
        [TestCase(0.05f)]
        public void EmissionPerSecondDoesNotDependOnTheFrameRate(float deltaSeconds)
        {
            float residue = 0f;
            int created = 0;
            int steps = Mathf.RoundToInt(2f / deltaSeconds);
            for (int i = 0; i < steps; i++)
            {
                created += ParticleSimulation.EmissionCount(73f, deltaSeconds, ref residue);
            }

            Assert.That(created, Is.EqualTo(146).Within(1));
        }

        [Test]
        public void SystemNeverHoldsMoreThanTheSourceLimit()
        {
            ParticleSystemDefinition definition = Still();
            definition.Emission = 1000;
            definition.ParticleLifeMin = 5f;
            definition.ParticleLifeMax = 5f;
            ParticleSimulation simulation = new(Seed);
            simulation.Begin(definition, Vector2.zero);

            for (int i = 0; i < 20; i++)
            {
                simulation.Step(0.1f);
            }

            Assert.That(simulation.Count, Is.EqualTo(ParticleSimulation.MaxParticles));
        }

        [Test]
        public void StoppedSystemLetsItsParticlesDieAndResumes()
        {
            ParticleSimulation simulation = StartWithOneParticle(Still(), Vector2.zero);

            simulation.Stop();
            simulation.Step(0.5f);
            Assert.That(simulation.Count, Is.EqualTo(1));
            Assert.That(simulation.IsFinished, Is.False);

            simulation.Resume();
            simulation.Step(0.1f);
            Assert.That(simulation.Count, Is.EqualTo(2));

            simulation.Stop();
            simulation.Step(1f);
            Assert.That(simulation.Count, Is.EqualTo(0));
            Assert.That(simulation.IsFinished, Is.True);
        }

        // ---- Start values and change over life ----

        [TestCase(0f, 1f)]
        [TestCase(0.5f, 2f)]
        [TestCase(1f, 3f)]
        public void VarianceMovesTheStartValueTowardsTheEndValue(float variance, float expectedAtFullSample)
        {
            Assert.That(ParticleSimulation.StartValue(1f, 3f, variance, 1f), Is.EqualTo(expectedAtFullSample).Within(Tolerance));
            Assert.That(ParticleSimulation.StartValue(1f, 3f, variance, 0f), Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void SizeAndColourChangeLinearlyOverTheLifeOfAParticle()
        {
            ParticleSystemDefinition definition = Still();
            definition.SizeEnd = 2f;
            definition.ColorStart = new[] { 1f, 0f, 0f, 1f };
            definition.ColorEnd = new[] { 0f, 0f, 1f, 0f };
            ParticleSimulation simulation = StartWithOneParticle(definition, Vector2.zero);
            simulation.Stop();

            simulation.Step(0.4f);

            ParticleSimulation.Particle halfway = simulation[0];
            Assert.That(halfway.Age, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(halfway.Size, Is.EqualTo(ParticleUnits.SizeToWorld(1.5f)).Within(Tolerance));
            Assert.That(halfway.Color.r, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(halfway.Color.b, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(halfway.Color.a, Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void ColourVarianceStartsEachChannelBetweenStartAndEnd()
        {
            ParticleSystemDefinition definition = Still();
            definition.Emission = 100;
            definition.ColorStart = new[] { 0.2f, 0.8f, 0f, 1f };
            definition.ColorEnd = new[] { 0.6f, 0.4f, 0f, 0f };
            definition.ColorVar = 1f;
            ParticleSimulation simulation = new(Seed);
            simulation.Begin(definition, Vector2.zero);

            simulation.Step(0.5f);

            Assert.That(simulation.Count, Is.EqualTo(50));
            float lowestRed = 1f;
            float highestRed = 0f;
            for (int i = 0; i < simulation.Count; i++)
            {
                // Eine halbe Sekunde alt: die Haelfte des Wegs zur Endfarbe ist zurueckgelegt.
                float red = simulation[i].Color.r;
                Assert.That(red, Is.InRange(0.4f - Tolerance, 0.6f + Tolerance));
                Assert.That(simulation[i].Color.a, Is.EqualTo(0.5f).Within(Tolerance));
                lowestRed = Mathf.Min(lowestRed, red);
                highestRed = Mathf.Max(highestRed, red);
            }
            Assert.That(highestRed - lowestRed, Is.GreaterThan(0.1f));
        }

        // ---- Motion ----

        [Test]
        public void SpeedIsPixelsPerSecondAlongTheEmissionDirection()
        {
            ParticleSystemDefinition definition = Still();
            definition.SpeedMin = 64f;
            definition.SpeedMax = 64f;
            ParticleSimulation simulation = StartWithOneParticle(definition, Vector2.zero);

            Vector2 velocity = simulation[0].Velocity;

            Assert.That(velocity.x, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(velocity.y, Is.EqualTo(1f).Within(Tolerance));
        }

        [TestCase(64f, -1f)]
        [TestCase(-64f, 1f)]
        public void PositiveGravityPullsDownTheScreen(float gravity, float expectedWorldAcceleration)
        {
            ParticleSystemDefinition definition = Still();
            definition.GravityMin = gravity;
            definition.GravityMax = gravity;
            ParticleSimulation simulation = StartWithOneParticle(definition, Vector2.zero);
            float before = simulation[0].Velocity.y;

            simulation.Step(0.25f);

            Assert.That(simulation[0].Velocity.y - before, Is.EqualTo(expectedWorldAcceleration * 0.25f).Within(Tolerance));
        }

        [TestCase(6.4f, true)]
        [TestCase(-6.4f, false)]
        public void RadialAccelerationActsAlongTheLineFromTheEmitter(float radial, bool movesAway)
        {
            ParticleSystemDefinition definition = Still();
            definition.RadialAccelMin = radial;
            definition.RadialAccelMax = radial;
            Vector2 emitter = new(3f, 4f);
            ParticleSimulation simulation = StartWithOneParticle(definition, emitter);
            Vector2 outward = (simulation[0].Position - emitter).normalized;

            simulation.Step(0.01f);

            float alongOutward = Vector2.Dot(simulation[0].Velocity, outward);
            Assert.That(alongOutward > 0f, Is.EqualTo(movesAway));
        }

        [Test]
        public void ParticleStartsWithinTwoPixelsOfTheEmitter()
        {
            Vector2 emitter = new(10f, -5f);
            ParticleSimulation simulation = StartWithOneParticle(Still(), emitter);

            Vector2 offset = simulation[0].Position - emitter;

            float limit = ParticleUnits.LengthToWorld(ParticleUnits.SpawnJitterPixels) + Tolerance;
            Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(limit));
            Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(limit));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyAnAuraEmitterCarriesItsParticlesAlong(bool moveParticles)
        {
            ParticleSimulation simulation = StartWithOneParticle(Still(), Vector2.zero);
            Vector2 before = simulation[0].Position;

            simulation.MoveEmitter(new Vector2(2f, 1f), moveParticles);

            Vector2 expected = moveParticles ? before + new Vector2(2f, 1f) : before;
            Assert.That(simulation[0].Position, Is.EqualTo(expected));
            Assert.That(simulation.Emitter, Is.EqualTo(new Vector2(2f, 1f)));
        }

        // ---- Data ----

        private static Dictionary<string, ParticleSystemDefinition> LoadSystems()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "particles", "_particles.json");
            return SpellDataOverlay.ParseMerged<ParticleSystemDefinition>(File.ReadAllText(path), null);
        }

        [Test]
        public void EveryExportedSystemSimulatesWithFiniteValues()
        {
            Dictionary<string, ParticleSystemDefinition> systems = LoadSystems();
            Assert.That(systems, Is.Not.Empty);

            foreach (KeyValuePair<string, ParticleSystemDefinition> entry in systems)
            {
                ParticleSimulation simulation = new(Seed);
                simulation.Begin(entry.Value, Vector2.zero);
                int mostParticles = 0;
                for (int i = 0; i < 120; i++)
                {
                    simulation.Step(1f / 30f);
                    mostParticles = Mathf.Max(mostParticles, simulation.Count);
                    for (int p = 0; p < simulation.Count; p++)
                    {
                        ParticleSimulation.Particle particle = simulation[p];
                        bool finite = !float.IsNaN(particle.Position.x) && !float.IsInfinity(particle.Position.x)
                            && !float.IsNaN(particle.Position.y) && !float.IsInfinity(particle.Position.y)
                            && !float.IsNaN(particle.Size) && !float.IsNaN(particle.Color.a);
                        Assert.That(finite, Is.True, entry.Key);
                    }
                }
                Assert.That(mostParticles, Is.GreaterThan(0), entry.Key);
                Assert.That(mostParticles, Is.LessThanOrEqualTo(ParticleSimulation.MaxParticles), entry.Key);

                simulation.Stop();
                for (int i = 0; i < 200 && !simulation.IsFinished; i++)
                {
                    simulation.Step(1f / 30f);
                }
                Assert.That(simulation.IsFinished, Is.True, entry.Key);
            }
        }

        [Test]
        public void EveryParticleFileNamedByAKitIsExported()
        {
            ParticleSystemCatalog catalog = new(LoadSystems());
            string path = Path.Combine(Application.streamingAssetsPath, "spells", "_visual_kits.json");
            Dictionary<string, SpellVisualKitDefinition> kits = SpellDataOverlay.ParseMerged<SpellVisualKitDefinition>(
                File.ReadAllText(path), File.ReadAllText(SpellDataOverlay.OverlayPath(path)));

            foreach (KeyValuePair<string, SpellVisualKitDefinition> entry in kits)
            {
                string system = entry.Value?.Psystem;
                if (string.IsNullOrEmpty(system) || !system.EndsWith(".psi"))
                {
                    continue;
                }
                Assert.That(catalog.TryGet(system, out ParticleSystemDefinition _), Is.True, $"kit {entry.Key}: {system}");
            }
        }
    }
}
