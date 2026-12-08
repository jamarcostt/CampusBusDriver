using System.Collections.Generic;
using CampusBusDriver.Core.Pedestrians;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Pedestrians
{
    /// <summary>
    /// Verifica el planificador puro de oleadas de peatones en pasos de cebra.
    /// </summary>
    [TestFixture]
    public sealed class CrosswalkWaveModelTests
    {
        private const double Tolerance = 1e-6;

        [Test]
        public void FullCycle_RestingToActiveWave_AndBackToRestingWithinCooldownRange()
        {
            CrosswalkWaveConfig config = CrosswalkWaveConfig.Default;
            var model = new CrosswalkWaveModel(config, seed: 2028, initialCooldownOverrideSeconds: 2.0);
            var spawns = new List<CrosswalkWaveSpawnDirective>();

            Assert.That(model.IsWaveActive, Is.False);
            Assert.That(model.ActiveSlotCount, Is.EqualTo(0));
            Assert.That(model.CooldownRemainingSeconds, Is.EqualTo(2.0).Within(Tolerance));

            // Avanza en descanso hasta disparar la oleada.
            model.Advance(1.5, activityMultiplier: 1.0, spawns);
            Assert.That(model.IsWaveActive, Is.False);
            Assert.That(spawns, Is.Empty);

            model.Advance(0.5, activityMultiplier: 1.0, spawns);
            Assert.That(model.IsWaveActive, Is.True);

            var emittedSlots = new List<int>();
            for (int i = 0; i < spawns.Count; i++)
            {
                emittedSlots.Add(spawns[i].SlotIndex);
            }

            // Recoger posibles spawns escalonados dentro de MaxStaggerSeconds.
            double staggerElapsed = 0.0;
            while (staggerElapsed < config.MaxStaggerSeconds + 0.1)
            {
                model.Advance(0.1, activityMultiplier: 1.0, spawns);
                staggerElapsed += 0.1;
                for (int i = 0; i < spawns.Count; i++)
                {
                    emittedSlots.Add(spawns[i].SlotIndex);
                }
            }

            Assert.That(emittedSlots.Count, Is.InRange(config.MinWaveSize, config.MaxWaveSize));
            Assert.That(model.ActiveSlotCount, Is.EqualTo(emittedSlots.Count));
            Assert.That(model.IsWaveActive, Is.True);

            // Completar todos los slots activos devuelve el modelo a descanso en [7, 15] s.
            for (int i = 0; i < emittedSlots.Count - 1; i++)
            {
                model.NotifySlotCompleted(emittedSlots[i]);
                Assert.That(model.IsWaveActive, Is.True);
            }

            model.NotifySlotCompleted(emittedSlots[emittedSlots.Count - 1]);
            Assert.That(model.IsWaveActive, Is.False);
            Assert.That(model.ActiveSlotCount, Is.EqualTo(0));
            Assert.That(model.CooldownRemainingSeconds, Is.InRange(config.MinCooldownSeconds, config.MaxCooldownSeconds));
        }

        [Test]
        public void MultipleConsecutiveWaves_WithFixedSeed_RespectWaveSizeAndStaggerBounds()
        {
            CrosswalkWaveConfig config = CrosswalkWaveConfig.Default;
            var model = new CrosswalkWaveModel(config, seed: 4242, initialCooldownOverrideSeconds: 1.0);
            var spawns = new List<CrosswalkWaveSpawnDirective>();

            for (int wave = 0; wave < 5; wave++)
            {
                int guard = 0;
                while (!model.IsWaveActive && guard < 400)
                {
                    model.Advance(0.1, activityMultiplier: 1.0, spawns);
                    guard++;
                }

                Assert.That(model.IsWaveActive, Is.True, $"La oleada {wave} debe iniciarse.");
                var emittedSlots = new List<int>();
                for (int i = 0; i < spawns.Count; i++)
                {
                    emittedSlots.Add(spawns[i].SlotIndex);
                }

                double elapsedInWave = 0.0;
                while (elapsedInWave <= config.MaxStaggerSeconds + 0.2)
                {
                    model.Advance(0.05, activityMultiplier: 1.0, spawns);
                    elapsedInWave += 0.05;
                    for (int i = 0; i < spawns.Count; i++)
                    {
                        Assert.That(
                            elapsedInWave,
                            Is.LessThanOrEqualTo(config.MaxStaggerSeconds + 0.05 + Tolerance),
                            $"El stagger en oleada {wave} no debe superar MaxStaggerSeconds.");
                        emittedSlots.Add(spawns[i].SlotIndex);
                    }
                }

                Assert.That(emittedSlots.Count, Is.InRange(1, 3), $"El tamaño de la oleada {wave} debe estar en [1, 3].");

                for (int i = 0; i < emittedSlots.Count; i++)
                {
                    model.NotifySlotCompleted(emittedSlots[i]);
                }

                Assert.That(model.IsWaveActive, Is.False);
                Assert.That(model.CooldownRemainingSeconds, Is.InRange(config.MinCooldownSeconds, config.MaxCooldownSeconds));
            }
        }

        [Test]
        public void ActivityMultiplier_DoubleSpeedHalvesCooldownWaitDuration()
        {
            CrosswalkWaveConfig config = CrosswalkWaveConfig.Default;
            var normalModel = new CrosswalkWaveModel(config, seed: 1337, initialCooldownOverrideSeconds: 10.0);
            var fastModel = new CrosswalkWaveModel(config, seed: 1337, initialCooldownOverrideSeconds: 10.0);
            var spawns = new List<CrosswalkWaveSpawnDirective>();

            double normalElapsed = 0.0;
            while (!normalModel.IsWaveActive && normalElapsed < 20.0)
            {
                normalModel.Advance(0.1, activityMultiplier: 1.0, spawns);
                normalElapsed += 0.1;
            }

            double fastElapsed = 0.0;
            while (!fastModel.IsWaveActive && fastElapsed < 20.0)
            {
                fastModel.Advance(0.1, activityMultiplier: 2.0, spawns);
                fastElapsed += 0.1;
            }

            Assert.That(normalModel.IsWaveActive, Is.True);
            Assert.That(fastModel.IsWaveActive, Is.True);
            Assert.That(normalElapsed, Is.EqualTo(10.0).Within(0.15));
            Assert.That(fastElapsed, Is.EqualTo(5.0).Within(0.15));
            Assert.That(fastElapsed, Is.EqualTo(normalElapsed * 0.5).Within(0.15));
        }
    }
}
