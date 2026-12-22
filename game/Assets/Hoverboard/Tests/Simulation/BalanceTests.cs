using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// The design's balance promises, measured with a flawless computer rider: full growth is
    /// worth about 2.5% on either track, each driving stat is worth something on its own, and on
    /// Sky Park a missed big trick costs about as much as full growth and no board is strictly best.
    /// </summary>
    public class BalanceTests
    {
        const int MaxTicks = 20000;
        const int BigRampLap = 2;
        const float BigRampAngle = 35f;
        const float CrashTrickSeconds = 99f;

        /// <summary>Full throttle, no wander, quick decisions, full grip, no mistakes, every shortcut.</summary>
        internal static readonly BotProfile ReferenceProfile =
            new BotProfile(1.0f, 0f, 0.1f, 1.0f, 0f, 0f, 0f, 1.0f);

        /// <summary>The reference driver, but it never takes a shortcut.</summary>
        internal static readonly BotProfile NoShortcutProfile =
            new BotProfile(1.0f, 0f, 0.1f, 1.0f, 0f, 0f, 0f, 0f);

        /// <summary>What one race of a computer-driven Time Attack rider did, tick by tick.</summary>
        internal sealed class Run
        {
            public RaceSimulation Sim;
            public float Seconds;
            public readonly List<float> Time = new List<float>();
            public readonly List<float> Progress = new List<float>();
            public readonly List<float> Speed = new List<float>();
            public readonly List<int> PathId = new List<int>();
            public readonly List<float> S = new List<float>();
            public readonly List<(float time, SimEvent e)> Events = new List<(float, SimEvent)>();

            public int Count(SimEventType type) => Events.Count(x => x.e.Type == type);

            /// <summary>Race seconds when Progress first reaches the value, between ticks by interpolation.</summary>
            public float TimeAtProgress(float progress)
            {
                for (var k = 1; k < Progress.Count; k++)
                {
                    if (Progress[k] < progress) continue;
                    var span = Progress[k] - Progress[k - 1];
                    var f = span > 0f ? Math.Clamp((progress - Progress[k - 1]) / span, 0f, 1f) : 1f;
                    return Time[k - 1] + (Time[k] - Time[k - 1]) * f;
                }
                throw new InvalidOperationException($"Progress never reached {progress}.");
            }

            /// <summary>The speed on each tick that carried the rider over s on the main path.</summary>
            public List<float> SpeedsAtMainS(float s)
            {
                var speeds = new List<float>();
                for (var k = 1; k < S.Count; k++)
                    if (PathId[k - 1] == 0 && PathId[k] == 0 && S[k - 1] < s && s <= S[k])
                        speeds.Add(Speed[k - 1]);
                return speeds;
            }
        }

        /// <summary>
        /// Finish time of the reference driver: a BotBrain with ReferenceProfile riding a
        /// single-rider Time Attack race, no items, seed 1. tweak runs after every step.
        /// </summary>
        public static float ReferenceRace(TrackDefinition t, RiderStats s, BoardDefinition b,
            Action<RaceSimulation> tweak = null) =>
            Drive(t, s, b, ReferenceProfile, tweak).Seconds;

        /// <summary>One Time Attack race, its single rider driven by a BotBrain with the profile.</summary>
        internal static Run Drive(TrackDefinition t, RiderStats s, BoardDefinition b, BotProfile profile,
            Action<RaceSimulation> tweak = null, uint seed = 1, TuningSet tuning = null)
        {
            var entry = RaceHarness.Entry();
            entry.Stats = s;
            entry.Board = b;
            var config = new RaceConfig
            {
                Track = t,
                Mode = RaceMode.TimeAttack,
                Riders = new[] { entry },
                Seed = seed,
                Tuning = tuning ?? new TuningSet(),
                Tricks = TrickCatalog.Default,
            };

            var run = new Run { Sim = new RaceSimulation(config) };
            var brain = new BotBrain(0, profile, seed);
            var inputs = new RiderInput[1];
            for (var n = 0; n < MaxTicks && run.Sim.Phase != RacePhase.Finished; n++)
            {
                inputs[0] = brain.Think(run.Sim);
                run.Sim.Step(inputs);
                var time = run.Sim.RaceSeconds;
                foreach (var e in run.Sim.EventsThisTick) run.Events.Add((time, e));
                tweak?.Invoke(run.Sim);

                ref readonly var r = ref run.Sim.Rider(0);
                run.Time.Add(time);
                run.Progress.Add(r.Progress);
                run.Speed.Add(r.Speed);
                run.PathId.Add(r.PathId);
                run.S.Add(r.S);
            }

            Assert.AreEqual(RacePhase.Finished, run.Sim.Phase, $"{t.Id}: the race didn't finish");
            var result = run.Sim.Result.Order[0];
            Assert.IsFalse(result.Dnf, $"{t.Id}: the rider didn't finish");
            run.Seconds = result.Seconds;
            return run;
        }

        static int RampIndex(TrackDefinition t, float angle)
        {
            for (var i = 0; i < t.Ramps.Count; i++)
                if (MathF.Abs(t.Ramps[i].LaunchAngleDeg - angle) < 0.01f) return i;
            throw new InvalidOperationException($"{t.Id} has no {angle}° ramp.");
        }

        /// <summary>True on the tick the rider launches off the ramp on the given lap.</summary>
        static bool LaunchedOff(RaceSimulation sim, Ramp ramp, int lap)
        {
            if (sim.Lap(0) != lap) return false;
            ref readonly var r = ref sim.Rider(0);
            if (r.PathId != 0 || !r.Airborne) return false;
            foreach (var e in sim.EventsThisTick)
                if (e.Type == SimEventType.Launched)
                    return MathF.Abs(sim.Config.Track.Main.Wrap(r.S - ramp.SLip)) < 2f;
            return false;
        }

        static IEnumerable<string> TrackIds => TrackLibrary.All.Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        /// <summary>A rider with one driving stat at full and the rest at zero.</summary>
        static RiderStats OnlyStat(string stat)
        {
            switch (stat)
            {
                case "TopSpeed": return new RiderStats { TopSpeed = 1f };
                case "Acceleration": return new RiderStats { Acceleration = 1f };
                case "Cornering": return new RiderStats { Cornering = 1f };
                default: throw new ArgumentException(stat);
            }
        }

        static float Edge(TrackDefinition t, RiderStats stats)
        {
            var zero = ReferenceRace(t, default, Boards.Allround);
            var grown = ReferenceRace(t, stats, Boards.Allround);
            var edge = (zero - grown) / zero;
            TestContext.WriteLine($"{t.Id}: zero stats {zero:F2} s, grown {grown:F2} s, edge {edge:P2}");
            return edge;
        }

        [TestCaseSource(nameof(TrackIds))]
        public void GearEdge_FullVsZeroStats_IsAbout2_5Percent(string id)
        {
            Assert.That(Edge(Track(id), RiderStats.Full), Is.InRange(0.020f, 0.030f));
        }

        // Balance is left out: it only widens the landing tolerance, which a clean run never needs.
        [TestCase("TopSpeed")]
        [TestCase("Acceleration")]
        [TestCase("Cornering")]
        public void EachDrivingStat_AloneGivesAtLeastHalfAPercent(string stat)
        {
            Assert.GreaterOrEqual(Edge(TrackLibrary.SkyPark(), OnlyStat(stat)), 0.005f);
        }

        [Test]
        public void MissedBigTrick_CostsAboutAsMuchAsTheGearEdge()
        {
            var t = TrackLibrary.SkyPark();
            var ramp = t.Ramps[RampIndex(t, BigRampAngle)];

            // Race A: the big ramp's trick, as the driver picks it, lands every lap.
            var bigLaunches = 0;
            var a = Drive(t, default, Boards.Allround, ReferenceProfile, sim =>
            {
                for (var lap = 1; lap <= t.Laps; lap++)
                {
                    if (!LaunchedOff(sim, ramp, lap)) continue;
                    ref readonly var r = ref sim.Rider(0);
                    Assert.GreaterOrEqual(r.Trick.Slot, 0, $"no trick off the big ramp on lap {lap}");
                    Assert.IsTrue(r.Trick.IsBig, $"a small trick off the big ramp on lap {lap}");
                    bigLaunches++;
                }
            });
            Assert.AreEqual(t.Laps, bigLaunches, "a big trick off the big ramp every lap");
            Assert.AreEqual(0, a.Count(SimEventType.Crashed));

            // Race B: the same, but on lap 2 that trick can't finish before touchdown.
            var forced = 0;
            var b = Drive(t, default, Boards.Allround, ReferenceProfile, sim =>
            {
                if (!LaunchedOff(sim, ramp, BigRampLap)) return;
                sim.EditRider(0).Trick.Duration = CrashTrickSeconds;
                forced++;
            });
            Assert.AreEqual(1, forced);
            Assert.AreEqual(1, b.Count(SimEventType.Crashed));

            var cost = b.Seconds - a.Seconds;
            TestContext.WriteLine($"clean {a.Seconds:F2} s, one crash {b.Seconds:F2} s, cost {cost:F2} s");

            Assert.That(cost, Is.InRange(2.0f, 4.0f));
        }

        [Test]
        public void Boards_ReferenceTimes_WithinOnePointFivePercent()
        {
            var t = TrackLibrary.SkyPark();
            var times = Boards.All.ToDictionary(b => b.Id, b => ReferenceRace(t, default, b));
            foreach (var pair in times) TestContext.WriteLine($"{pair.Key}: {pair.Value:F2} s");

            var spread = (times.Values.Max() - times.Values.Min()) / times.Values.Min();
            TestContext.WriteLine($"spread {spread:P2}");
            Assert.LessOrEqual(spread, 0.015f);
        }

        [Test, Explicit("Prints the numbers the medals and the report are set from")]
        public void PrintReferenceTimes()
        {
            foreach (var t in TrackLibrary.All)
            {
                var run = Drive(t, default, Boards.Allround, ReferenceProfile);
                var r = run.Seconds;
                TestContext.WriteLine(
                    $"{t.Id}: lap {t.LapLength:F1} m, reference {r:F2} s -> medals " +
                    $"gold {MathF.Round(r * 1.03f, 1):F1}, silver {MathF.Round(r * 1.10f, 1):F1}, " +
                    $"bronze {MathF.Round(r * 1.20f, 1):F1} (set: {string.Join(", ", t.MedalSeconds)})");

                foreach (var ramp in t.Ramps)
                {
                    var speeds = run.SpeedsAtMainS(ramp.SStart);
                    var g = new TuningSet().Gravity;
                    TestContext.WriteLine(
                        $"  ramp {ramp.LaunchAngleDeg}° run {ramp.SLip - ramp.SStart:F1} m at s {ramp.SStart}: " +
                        string.Join("; ", speeds.Select(v => $"{v:F2} m/s -> {RampMath.Airtime(v, ramp, g):F2} s")));
                }
            }
        }
    }
}
