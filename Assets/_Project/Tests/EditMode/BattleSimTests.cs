using System;
using System.Collections.Generic;
using NUnit.Framework;
using WhereAreU.Gameplay.Backdrop;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Deterministic EditMode test suite for <see cref="BattleSim"/>, <see cref="BattleRandom"/>,
    /// and combat frame math helpers in <see cref="ParallaxMath"/>.
    /// </summary>
    public sealed class BattleSimTests
    {
        private const int DefaultSeed = 1431;
        private const float DefaultDt = 1f / 60f;
        private const float SimDurationSeconds = 300f;

        private static BattleSim.SoldierDescriptor[] CreateDefaultRoster()
        {
            return new[]
            {
                new BattleSim.SoldierDescriptor(BattleSide.Siam, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Siam, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Siam, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Siam, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Khmer, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Khmer, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Khmer, 0),
                new BattleSim.SoldierDescriptor(BattleSide.Khmer, 0),
            };
        }

        private static bool IsOutOfFight(SoldierBehaviorState state)
        {
            return state == SoldierBehaviorState.Dying ||
                   state == SoldierBehaviorState.Down ||
                   state == SoldierBehaviorState.Fading ||
                   state == SoldierBehaviorState.Respawn;
        }

        [Test]
        public void Determinism_SameSeedMatchesExactlyAndDifferentSeedDiverges()
        {
            var simA = new BattleSim(BattleSim.Config.CreateDefault(DefaultSeed), CreateDefaultRoster());
            var simB = new BattleSim(BattleSim.Config.CreateDefault(DefaultSeed), CreateDefaultRoster());
            var simOther = new BattleSim(BattleSim.Config.CreateDefault(DefaultSeed + 1), CreateDefaultRoster());

            var totalSteps = (int)(SimDurationSeconds / DefaultDt);
            for (var step = 0; step < totalSteps; step++)
            {
                simA.Step(DefaultDt);
                simB.Step(DefaultDt);
                simOther.Step(DefaultDt);
            }

            Assert.That(simA.KillsOf(BattleSide.Siam), Is.EqualTo(simB.KillsOf(BattleSide.Siam)));
            Assert.That(simA.KillsOf(BattleSide.Khmer), Is.EqualTo(simB.KillsOf(BattleSide.Khmer)));
            Assert.That(simA.EventCount, Is.EqualTo(simB.EventCount));
            Assert.That(simA.TotalEventsRecorded, Is.EqualTo(simB.TotalEventsRecorded));

            for (var i = 0; i < simA.EventCount; i++)
            {
                ref readonly var evA = ref simA.GetEvent(i);
                ref readonly var evB = ref simB.GetEvent(i);
                Assert.That(evA.Kind, Is.EqualTo(evB.Kind), $"Event {i} kind mismatch.");
                Assert.That(evA.SoldierIndex, Is.EqualTo(evB.SoldierIndex), $"Event {i} soldier mismatch.");
                Assert.That(evA.Time, Is.EqualTo(evB.Time).Within(1e-5f), $"Event {i} time mismatch.");
            }

            for (var i = 0; i < simA.Count; i++)
            {
                ref readonly var a = ref simA.Get(i);
                ref readonly var b = ref simB.Get(i);
                Assert.That(a.State, Is.EqualTo(b.State), $"Soldier {i} state mismatch.");
                Assert.That(a.X, Is.EqualTo(b.X).Within(1e-6f), $"Soldier {i} X mismatch.");
                Assert.That(a.Y, Is.EqualTo(b.Y).Within(1e-6f), $"Soldier {i} Y mismatch.");
                Assert.That(a.Lane, Is.EqualTo(b.Lane), $"Soldier {i} lane mismatch.");
            }

            var differsFromOther =
                simA.KillsOf(BattleSide.Siam) != simOther.KillsOf(BattleSide.Siam) ||
                simA.KillsOf(BattleSide.Khmer) != simOther.KillsOf(BattleSide.Khmer) ||
                simA.TotalEventsRecorded != simOther.TotalEventsRecorded;

            if (!differsFromOther)
            {
                for (var i = 0; i < simA.Count; i++)
                {
                    if (Math.Abs(simA.Get(i).X - simOther.Get(i).X) > 1e-4f || simA.Get(i).State != simOther.Get(i).State)
                    {
                        differsFromOther = true;
                        break;
                    }
                }
            }

            Assert.That(differsFromOther, Is.True, "A different seed must produce a different battle.");
        }

        [Test]
        public void Invariants_NoCrossingPopulationKillsRhythmAndRecoveryOver300Seconds()
        {
            RunInvariantCheck(BattleSim.Config.CreateDefault(DefaultSeed), DefaultDt, (int)(SimDurationSeconds / DefaultDt));
        }

        [Test]
        public void Hitches_LargeHalfSecondStepsPreserveEveryInvariant()
        {
            RunInvariantCheck(BattleSim.Config.CreateDefault(DefaultSeed), 0.5f, 600);
        }

        [Test]
        public void ZeroAllocation_TenThousandStepsAllocateZeroBytes()
        {
            var sim = new BattleSim(BattleSim.Config.CreateDefault(DefaultSeed), CreateDefaultRoster());

            // Warm-up so JIT and thread buffers settle.
            for (var i = 0; i < 600; i++)
            {
                sim.Step(DefaultDt);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 10000; i++)
            {
                sim.Step(DefaultDt);
            }

            var after = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(after - before, Is.EqualTo(0L), "BattleSim.Step must allocate 0 bytes per frame.");
        }

        [Test]
        public void FrameMath_OneShotClampsAndVolleyShootWrapsAroundLoopStart()
        {
            Assert.That(ParallaxMath.OneShotFrame(0f, 10f, 4), Is.EqualTo(0));
            Assert.That(ParallaxMath.OneShotFrame(0.2f, 10f, 4), Is.EqualTo(2));
            Assert.That(ParallaxMath.OneShotFrame(5f, 10f, 4), Is.EqualTo(3));

            // Standard Siam volley: duration 4.5 s, burst at 0.5 s.
            Assert.That(ParallaxMath.VolleyShootFrame(0.5f, 0.5f, 4.5f, 0f), Is.EqualTo(2));
            Assert.That(ParallaxMath.VolleyShootFrame(0.5f + DefaultDt, 0.5f, 4.5f, 0f), Is.EqualTo(2));
            Assert.That(ParallaxMath.VolleyShootFrame(0.25f, 0.5f, 4.5f, 0f), Is.EqualTo(1));
            Assert.That(ParallaxMath.VolleyShootFrame(0.8f, 0.5f, 4.5f, 0f), Is.EqualTo(3));
            Assert.That(ParallaxMath.VolleyShootFrame(2.5f, 0.5f, 4.5f, 0f), Is.EqualTo(0));

            // Wrap-around case: burst at 0.1 s in a 4.5 s loop -> full draw begins at 4.25 s.
            Assert.That(ParallaxMath.VolleyShootFrame(4.3f, 0.1f, 4.5f, 0f), Is.EqualTo(1));
            Assert.That(ParallaxMath.VolleyShootFrame(0.05f, 0.1f, 4.5f, 0f), Is.EqualTo(1));
            Assert.That(ParallaxMath.VolleyShootFrame(0.1f, 0.1f, 4.5f, 0f), Is.EqualTo(2));
            Assert.That(ParallaxMath.VolleyShootFrame(0.4f, 0.1f, 4.5f, 0f), Is.EqualTo(3));
            Assert.That(ParallaxMath.VolleyShootFrame(2.0f, 0.1f, 4.5f, 0f), Is.EqualTo(0));
        }

        private static void RunInvariantCheck(BattleSim.Config config, float dt, int totalSteps)
        {
            var roster = CreateDefaultRoster();
            var sim = new BattleSim(config, roster);

            var initialSiam = 0;
            var initialKhmer = 0;
            for (var i = 0; i < roster.Length; i++)
            {
                if (roster[i].Side == BattleSide.Siam) initialSiam++;
                else initialKhmer++;
            }

            var deathStartTimes = new float[sim.Count];
            for (var i = 0; i < deathStartTimes.Length; i++)
            {
                deathStartTimes[i] = -1f;
            }

            var maxRecoveryLimit = (config.DieFrameCount / config.DieFps) + config.DownSeconds + config.FadeSeconds + 8f;
            var killTimes = new List<float>(128);
            var processedEventTotal = sim.TotalEventsRecorded;

            // Compute widest front stand point per side (for range checks when Lane == -1).
            var siamFrontLimit = float.NegativeInfinity;
            var khmerFrontLimit = float.PositiveInfinity;
            for (var l = 0; l < sim.LaneCount; l++)
            {
                var sx = sim.GetStandPointX(0, l, BattleSide.Siam);
                var kx = sim.GetStandPointX(0, l, BattleSide.Khmer);
                if (sx > siamFrontLimit) siamFrontLimit = sx;
                if (kx < khmerFrontLimit) khmerFrontLimit = kx;
            }

            var siamRearLimit = sim.GetRearSpawnExtremeX(0, BattleSide.Siam);
            var khmerRearLimit = sim.GetRearSpawnExtremeX(0, BattleSide.Khmer);

            for (var step = 0; step < totalSteps; step++)
            {
                sim.Step(dt);

                // Consume all events emitted during this step (including across sub-steps on hitches).
                var newEvents = sim.TotalEventsRecorded - processedEventTotal;
                var startIdx = Math.Max(0, sim.EventCount - newEvents);
                for (var e = startIdx; e < sim.EventCount; e++)
                {
                    ref readonly var ev = ref sim.GetEvent(e);
                    if (ev.Kind == BattleEventKind.Kill)
                    {
                        killTimes.Add(ev.Time);
                        deathStartTimes[ev.SoldierIndex] = ev.Time;
                    }
                    else if ((ev.Kind == BattleEventKind.Reserve || ev.Kind == BattleEventKind.DuelStart) &&
                             deathStartTimes[ev.SoldierIndex] >= 0f)
                    {
                        var elapsed = ev.Time - deathStartTimes[ev.SoldierIndex];
                        Assert.That(
                            elapsed,
                            Is.LessThanOrEqualTo(maxRecoveryLimit),
                            $"Soldier {ev.SoldierIndex} took {elapsed:F2}s to recover (limit {maxRecoveryLimit:F2}s).");
                        deathStartTimes[ev.SoldierIndex] = -1f;
                    }
                }

                processedEventTotal = sim.TotalEventsRecorded;

                var siamCount = 0;
                var khmerCount = 0;
                var siamOut = 0;
                var khmerOut = 0;

                for (var i = 0; i < sim.Count; i++)
                {
                    ref readonly var s = ref sim.Get(i);
                    if (s.Side == BattleSide.Siam)
                    {
                        siamCount++;
                        if (IsOutOfFight(s.State)) siamOut++;

                        var maxAllowedX = s.Lane >= 0 ? sim.GetStandPointX(s.Zone, s.Lane, BattleSide.Siam) : siamFrontLimit;
                        Assert.That(s.X, Is.GreaterThanOrEqualTo(siamRearLimit - 1e-4f), $"Step {step} Siam {i} behind rear spawn.");
                        Assert.That(s.X, Is.LessThanOrEqualTo(maxAllowedX + 1e-4f), $"Step {step} Siam {i} past stand point.");
                        if (s.Lane >= 0)
                        {
                            Assert.That(s.X, Is.LessThan(sim.GetLaneCenterX(s.Zone, s.Lane)), $"Step {step} Siam {i} crossed lane centre.");
                        }
                    }
                    else
                    {
                        khmerCount++;
                        if (IsOutOfFight(s.State)) khmerOut++;

                        var minAllowedX = s.Lane >= 0 ? sim.GetStandPointX(s.Zone, s.Lane, BattleSide.Khmer) : khmerFrontLimit;
                        Assert.That(s.X, Is.LessThanOrEqualTo(khmerRearLimit + 1e-4f), $"Step {step} Khmer {i} behind rear spawn.");
                        Assert.That(s.X, Is.GreaterThanOrEqualTo(minAllowedX - 1e-4f), $"Step {step} Khmer {i} past stand point.");
                        if (s.Lane >= 0)
                        {
                            Assert.That(s.X, Is.GreaterThan(sim.GetLaneCenterX(s.Zone, s.Lane)), $"Step {step} Khmer {i} crossed lane centre.");
                        }
                    }

                    if (deathStartTimes[i] >= 0f)
                    {
                        var elapsed = sim.ElapsedTime - deathStartTimes[i];
                        Assert.That(
                            elapsed,
                            Is.LessThanOrEqualTo(maxRecoveryLimit),
                            $"Soldier {i} still in {s.State} {elapsed:F2}s after dying (limit {maxRecoveryLimit:F2}s).");
                    }
                }

                // Population invariant (Test 3).
                Assert.That(siamCount, Is.EqualTo(initialSiam), "Siamese soldier count changed.");
                Assert.That(khmerCount, Is.EqualTo(initialKhmer), "Khmer soldier count changed.");
                Assert.That(siamOut, Is.LessThanOrEqualTo(1), $"Step {step}: more than 1 Siamese soldier out of fight ({siamOut}).");
                Assert.That(khmerOut, Is.LessThanOrEqualTo(1), $"Step {step}: more than 1 Khmer soldier out of fight ({khmerOut}).");
            }

            // Both sides kill & K3 even ratio (Test 4).
            var siamKills = sim.KillsOf(BattleSide.Siam);
            var khmerKills = sim.KillsOf(BattleSide.Khmer);
            Assert.That(siamKills, Is.GreaterThanOrEqualTo(20), $"Expected >= 20 Siam kills in 300s, got {siamKills}.");
            Assert.That(khmerKills, Is.GreaterThanOrEqualTo(20), $"Expected >= 20 Khmer kills in 300s, got {khmerKills}.");

            var ratio = siamKills / (float)khmerKills;
            Assert.That(ratio, Is.InRange(0.75f, 1.33f), $"Even K3 kill ratio out of range: {siamKills}/{khmerKills} = {ratio:F2}.");

            // Rhythm: mean gap 3-6 s, longest gap < 15 s (Test 5).
            Assert.That(killTimes.Count, Is.GreaterThanOrEqualTo(2));
            var totalGap = 0f;
            var maxGap = 0f;
            for (var i = 1; i < killTimes.Count; i++)
            {
                var gap = killTimes[i] - killTimes[i - 1];
                totalGap += gap;
                if (gap > maxGap)
                {
                    maxGap = gap;
                }
            }

            var meanGap = totalGap / (killTimes.Count - 1);
            TestContext.WriteLine(
                $"BattleSim (dt={dt:F4}): kills Siam={siamKills} / Khmer={khmerKills}, meanGap={meanGap:F2}s, maxGap={maxGap:F2}s");
            Assert.That(meanGap, Is.InRange(3f, 6f), $"Mean gap between kills {meanGap:F2}s outside [3, 6]s (kills={siamKills}/{khmerKills}).");
            Assert.That(maxGap, Is.LessThan(15f), $"Longest gap between kills {maxGap:F2}s exceeded 15s.");
        }
    }
}
