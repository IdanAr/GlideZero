using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// The steering assist settles the board's heading back along the road, but too weakly to
    /// take a corner for the rider: let go, and the outside wall still comes, only later.
    /// </summary>
    public class SteerAssistTests
    {
        const float Dt = 1f / 60f;

        static RiderInput FullThrottle()
        {
            var input = RiderInput.Neutral;
            input.Throttle = 1f;
            return input;
        }

        /// <summary>Seconds until a rider at top speed, not steering, first hits a wall; infinity if it never does.</summary>
        static float SecondsToTheWall(TrackDefinition track, float s, float lateral, float assist,
            out RiderState r, int maxTicks = 1200)
        {
            var t = new TuningSet { SteerAssist = assist };
            var tune = StatModel.Derive(default, Boards.Allround, t);
            r = new RiderState { S = s, Lateral = lateral, Speed = tune.MaxSpeed, Progress = s, FinishTick = -1 };
            var input = FullThrottle();
            for (var i = 1; i <= maxTicks; i++)
                if ((RiderMotor.Step(ref r, in input, in tune, t, track, Dt) & MotorEvents.WallHit) != 0)
                    return i * Dt;
            return float.PositiveInfinity;
        }

        /// <summary>The tightest corner of a track: where its curvature is above a quarter of the peak.</summary>
        internal static (float start, float end, float into) TightestCorner(TrackDefinition track)
        {
            var tightest = 0f;
            var apex = 0f;
            for (var s = 0f; s < track.LapLength; s += 0.5f)
            {
                var k = MathF.Abs(track.Main.Sample(s).Curvature);
                if (k > tightest) { tightest = k; apex = s; }
            }
            var start = apex;
            while (MathF.Abs(track.Main.Sample(start - 0.5f).Curvature) > tightest * 0.25f) start -= 0.5f;
            var end = apex;
            while (MathF.Abs(track.Main.Sample(end + 0.5f).Curvature) > tightest * 0.25f) end += 0.5f;
            return (start, end, MathF.Sign(track.Main.Sample(apex).Curvature));
        }

        static TrackDefinition Bend(float radius) =>
            new TrackDefinition("arc", "Arc", false, TrackFixtures.Arc(radius, true), 1,
                new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f });

        [Test]
        public void Default_IsAboutAThird()
        {
            Assert.AreEqual(0.33f, new TuningSet().SteerAssist, 0.03f);
        }

        [Test]
        public void SkyPark_TightestCorner_NoSteerAtTopSpeed_StillReachesTheOutsideWall()
        {
            var track = TrackLibrary.SkyPark();
            var (start, end, into) = TightestCorner(track);

            var seconds = SecondsToTheWall(track, start - 5f, 0f, new TuningSet().SteerAssist, out var r);

            TestContext.WriteLine($"corner {start}..{end} m: hit the wall after {seconds:F2} s at S {r.S:F1}, lateral {r.Lateral:F2}");
            Assert.Less(r.S, end, "within the corner");
            var outside = -into * (track.Main.Sample(r.S).HalfWidth - new TuningSet().RiderHalfWidth);
            Assert.AreEqual(outside, r.Lateral, 0.01f, "the outside wall");
        }

        [TestCase(60f)]
        [TestCase(100f)]
        public void GentleBend_NoSteer_DriftsWideOverSeconds_WhereWithoutTheAssistItHitsAtOnce(float radius)
        {
            var off = SecondsToTheWall(Bend(radius), 5f, 0f, 0f, out _);
            var on = SecondsToTheWall(Bend(radius), 5f, 0f, new TuningSet().SteerAssist, out var r);

            TestContext.WriteLine($"radius {radius} m: the wall after {off:F2} s without the assist, {on:F2} s with it");
            Assert.Greater(on, off);
            Assert.GreaterOrEqual(on, 2f, "a few seconds");
            Assert.Less(on, float.PositiveInfinity, "the wall still comes");
            Assert.Less(r.Lateral, 0f, "on the outside");
        }

        [Test]
        public void OnAStraight_TheHeadingSettlesBackAlongTheRoad()
        {
            var t = new TuningSet();
            var tune = StatModel.Derive(default, Boards.Allround, t);
            var straight = new TrackDefinition("line", "Line", false, TrackFixtures.Straight(500f, 20f), 1,
                new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f });
            var r = new RiderState { S = 10f, Speed = tune.MaxSpeed, Heading = 0.3f, Progress = 10f, FinishTick = -1 };
            var input = FullThrottle();

            for (var i = 0; i < 30; i++) RiderMotor.Step(ref r, in input, in tune, t, straight, Dt);

            TestContext.WriteLine($"heading 0.3 -> {r.Heading:F3} rad after 0.5 s");
            Assert.Greater(r.Heading, 0f);
            Assert.Less(r.Heading, 0.3f * 0.4f);
        }

        [Test]
        public void Off_LeavesTheHeadingAlone()
        {
            var t = new TuningSet { SteerAssist = 0f };
            var tune = StatModel.Derive(default, Boards.Allround, t);
            var straight = new TrackDefinition("line", "Line", false, TrackFixtures.Straight(500f, 20f), 1,
                new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f });
            var r = new RiderState { S = 10f, Speed = tune.MaxSpeed, Heading = 0.3f, Progress = 10f, FinishTick = -1 };
            var input = FullThrottle();

            Assert.AreEqual(0f, RiderMotor.AssistRate(in r, t));
            for (var i = 0; i < 30; i++) RiderMotor.Step(ref r, in input, in tune, t, straight, Dt);

            Assert.AreEqual(0.3f, r.Heading, 1e-6f);
        }

        [Test]
        public void Rate_FollowsTheSteering_LessWhenSlow_AndInTheAir()
        {
            var t = new TuningSet();
            var full = t.SteerAssist * RiderMotor.AssistRateAtFull;
            var fast = new RiderState { Speed = 20f };
            var slow = new RiderState { Speed = RiderMotor.FullSteerSpeed / 2f };
            var air = new RiderState { Speed = 20f, Airborne = true };

            Assert.AreEqual(full, RiderMotor.AssistRate(in fast, t), 1e-5f);
            Assert.AreEqual(full / 2f, RiderMotor.AssistRate(in slow, t), 1e-5f);
            Assert.AreEqual(full * t.AirControl, RiderMotor.AssistRate(in air, t), 1e-5f);
        }
    }
}
