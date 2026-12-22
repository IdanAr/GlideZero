using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// Run with the steering assist off and at its default: the riding model holds either way.
    /// The assist's own promises are in SteerAssistTests.
    /// </summary>
    [TestFixture(false)]
    [TestFixture(true)]
    public class RiderMotorTests
    {
        const float Dt = 1f / 60f;

        readonly bool _assist;
        TuningSet _t;
        RiderTuning _tune;
        TrackDefinition _oval;

        public RiderMotorTests(bool assist) => _assist = assist;

        [SetUp]
        public void SetUp()
        {
            _t = new TuningSet();
            if (!_assist) _t.SteerAssist = 0f;
            _tune = StatModel.Derive(default(RiderStats), Boards.Allround, _t);
            _oval = TrackFixtures.TestOval();
        }

        static RiderInput Input(float steer = 0f, float throttle = 0f, float brake = 0f)
        {
            var input = RiderInput.Neutral;
            input.Steer = steer;
            input.Throttle = throttle;
            input.Brake = brake;
            return input;
        }

        static RiderState Rider(float s = 20f, float lateral = 0f, float speed = 0f) =>
            new RiderState { S = s, Lateral = lateral, Speed = speed, Progress = s, FinishTick = -1 };

        MotorEvents Step(ref RiderState r, TrackDefinition track, RiderInput input) =>
            RiderMotor.Step(ref r, in input, in _tune, _t, track, Dt);

        MotorEvents Run(ref RiderState r, TrackDefinition track, RiderInput input, float seconds)
        {
            var events = MotorEvents.None;
            var ticks = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < ticks; i++) events |= Step(ref r, track, input);
            return events;
        }

        /// <summary>Toward the centreline: the heading that reaches it 10 m on.</summary>
        float SteerToCentre(in RiderState r, TrackDefinition track)
        {
            var turn = (MathF.Atan2(-r.Lateral, 10f) - r.Heading) * 4f;
            var full = RiderMotor.FullSteerRate(in r, in _tune, _t);
            return full != 0f ? Math.Clamp(turn / full, -1f, 1f) : 0f;
        }

        static TrackDefinition ArcTrack(float radius)
        {
            return new TrackDefinition("arc", "Arc", false, TrackFixtures.Arc(radius, true), 1,
                new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0],
                new[] { 1f, 2f, 3f });
        }

        [Test]
        public void FullThrottle_FromRest_ReachesTopSpeedInAbout3_1s()
        {
            var r = Rider();

            Run(ref r, _oval, Input(throttle: 1f), 2.5f);
            TestContext.WriteLine($"speed after 2.5 s: {r.Speed}");
            Assert.Less(r.Speed, 27f);
            Run(ref r, _oval, Input(throttle: 1f), 0.7f);
            TestContext.WriteLine($"speed after 3.2 s: {r.Speed}");
            Assert.GreaterOrEqual(r.Speed, 27.9f);
        }

        [Test]
        public void NoInput_CoastsToStop()
        {
            var r = Rider(speed: 28f);

            Run(ref r, _oval, RiderInput.Neutral, 10f);

            TestContext.WriteLine($"speed after 10 s: {r.Speed}");
            Assert.Less(MathF.Abs(r.Speed), 0.05f);
        }

        [Test]
        public void Brake_HeldFromRest_ReversesTo8()
        {
            var r = Rider();

            Run(ref r, _oval, Input(brake: 1f), 2f);

            TestContext.WriteLine($"speed after 2 s of brake: {r.Speed}");
            Assert.AreEqual(-8f, r.Speed, 0.01f);
        }

        [Test]
        public void HoldingSteerRight_OnStraight_ClampsAtWall()
        {
            var r = Rider(speed: 20f);
            var hits = 0;

            for (var i = 0; i < 120; i++)
            {
                if ((Step(ref r, _oval, Input(steer: 1f, throttle: 1f)) & MotorEvents.WallHit) != 0) hits++;
                Assert.LessOrEqual(r.Lateral, 7.5f);
            }

            Assert.AreEqual(1, hits);
            Assert.AreEqual(7.5f, r.Lateral, 0.01f);
            Assert.IsTrue(r.WallContact);
            TestContext.WriteLine($"speed after 2 s against the wall: {r.Speed}");
        }

        /// <summary>Under throttle the scrape eats into the acceleration: 0.8 s on the wall, before either reaches top speed.</summary>
        [Test]
        public void ScrapingAlongTheWall_SlowsTheRider()
        {
            const int ticks = 48;
            RiderState OnTheWall()
            {
                var r = Rider(lateral: 7.5f, speed: 20f);
                r.WallContact = true;
                return r;
            }

            _t.WallScrapeDecel = 0f;
            var free = OnTheWall();
            for (var i = 0; i < ticks; i++) Step(ref free, _oval, Input(steer: 1f, throttle: 1f));

            _t.WallScrapeDecel = new TuningSet().WallScrapeDecel;
            var scraped = OnTheWall();
            var hits = 0;
            for (var i = 0; i < ticks; i++)
                if ((Step(ref scraped, _oval, Input(steer: 1f, throttle: 1f)) & MotorEvents.WallHit) != 0) hits++;

            TestContext.WriteLine($"after 0.8 s on the wall: {free.Speed} m/s free, {scraped.Speed} m/s scraping");
            Assert.IsTrue(scraped.WallContact);
            Assert.AreEqual(0, hits, "already leaning on it");
            Assert.Less(scraped.Speed, free.Speed - 2f);
        }

        [Test]
        public void WallScrape_NeverTakesSpeedBelowZero()
        {
            _t.WallScrapeDecel = 20f;
            var r = Rider(lateral: 7.5f, speed: 3f);

            for (var i = 0; i < 120; i++)
            {
                Step(ref r, _oval, Input(steer: 1f));
                Assert.GreaterOrEqual(r.Speed, 0f);
            }

            Assert.IsTrue(r.WallContact);
            Assert.AreEqual(0f, r.Speed);
        }

        [Test]
        public void WallScrape_IsAbout4ByDefault() => Assert.AreEqual(4f, new TuningSet().WallScrapeDecel);

        [TestCase(10f, 0.02f)]
        [TestCase(45f, 0.30f)]
        [TestCase(75f, 0.90f)]
        [TestCase(90f, 0.90f)]
        public void WallHitLoss_FollowsTheAngle(float degrees, float about)
        {
            var loss = RiderMotor.WallHitLoss(degrees * MathF.PI / 180f, _t);
            TestContext.WriteLine($"{degrees}°: {loss:P1}");
            Assert.AreEqual(about, loss, 0.25f * about);
        }

        [Test]
        public void WallHitLoss_HeadOn_IsAtLeast80Percent() =>
            Assert.GreaterOrEqual(RiderMotor.WallHitLoss(MathF.PI / 2f, _t), 0.8f);

        [Test]
        public void WallHitLoss_AtTheMaxHeading_CountsAsHeadOn() =>
            Assert.AreEqual(RiderMotor.WallHitLoss(MathF.PI / 2f, _t),
                RiderMotor.WallHitLoss(_t.MaxHeadingDegrees * MathF.PI / 180f, _t), 1e-6f);

        /// <summary>Speed lost by one hit at the given angle, starting a tick away from the wall.</summary>
        float HitAt(float degrees)
        {
            const float speed = 10f;
            var r = Rider(lateral: 7.49f, speed: speed);
            // With no steer the board keeps pointing at the wall at this angle.
            r.Heading = degrees * MathF.PI / 180f;
            var events = Step(ref r, _oval, Input());

            Assert.AreEqual(MotorEvents.WallHit, events);
            Assert.AreEqual(7.5f, r.Lateral, "held at the wall");
            Assert.AreEqual(0f, r.LateralVelocity, "slides along it");
            return 1f - r.Speed / speed;
        }

        [Test]
        public void HitAtTheMaxHeading_LosesAtLeast80Percent()
        {
            var lost = HitAt(_t.MaxHeadingDegrees);
            TestContext.WriteLine($"lost {lost:P1} at {_t.MaxHeadingDegrees}°");
            Assert.GreaterOrEqual(lost, 0.8f);
        }

        [Test]
        public void ShallowHit_LosesLessThanSteep()
        {
            var shallow = HitAt(10f);
            var steep = HitAt(45f);
            TestContext.WriteLine($"lost {shallow:P1} at 10°, {steep:P1} at 45°");
            Assert.Less(shallow, 0.05f);
            Assert.Greater(steep, 0.2f);
            Assert.Less(shallow, steep);
        }

        [Test]
        public void InsideLine_OnRightCurve_AdvancesFaster()
        {
            var track = ArcTrack(40f);
            var inside = Rider(s: 5f, lateral: 5f, speed: 20f);
            var outside = Rider(s: 5f, lateral: -5f, speed: 20f);

            Run(ref inside, track, Input(throttle: 1f), 1f);
            Run(ref outside, track, Input(throttle: 1f), 1f);

            TestContext.WriteLine($"inside S {inside.S}, outside S {outside.S}");
            Assert.Greater(inside.S, outside.S);
        }

        [Test]
        public void NoSteer_OnACurve_DriftsOutward_IntoTheOutsideWall()
        {
            // A right turn: the outside is to the left. The board keeps its heading, the road turns.
            var r = Rider(s: 5f, speed: 28f);
            var events = MotorEvents.None;
            var ticks = 0;
            for (; ticks < 120 && (events & MotorEvents.WallHit) == 0; ticks++)
                events |= Step(ref r, ArcTrack(40f), Input(throttle: 1f));

            TestContext.WriteLine($"hit the wall after {ticks * Dt:F2} s at lateral {r.Lateral}, heading {r.Heading}");
            Assert.AreNotEqual(MotorEvents.None, events & MotorEvents.WallHit);
            Assert.AreEqual(-7.5f, r.Lateral, 0.01f, "the outside wall");
        }

        [Test]
        public void NoSteer_OnAStraight_HoldsTheLateral()
        {
            var r = Rider(s: 20f, lateral: 2f, speed: 28f);
            var widest = 0f;
            for (var i = 0; i < 120; i++)
            {
                Step(ref r, _oval, Input(throttle: 1f));
                widest = MathF.Max(widest, MathF.Abs(r.Lateral - 2f));
            }

            TestContext.WriteLine($"lateral moved at most {widest} m over 2 s, S {r.S}");
            Assert.Less(r.S, 200f, "still on the straight");
            Assert.LessOrEqual(widest, 0.1f);
            Assert.AreEqual(0f, r.Heading, 1e-6f);
        }

        [Test]
        public void SteeringRight_TurnsAndMovesRight()
        {
            var r = Rider(s: 20f, speed: 20f);

            Run(ref r, _oval, Input(steer: 1f, throttle: 1f), 0.5f);

            TestContext.WriteLine($"after 0.5 s of right steer: lateral {r.Lateral}, heading {r.Heading}");
            Assert.Greater(r.Heading, 0.1f);
            Assert.Greater(r.Lateral, 0.5f);
            Assert.Greater(r.LateralVelocity, 0f);
        }

        [Test]
        public void SteeringLeft_InReverse_MovesLeft()
        {
            var r = Rider(s: 100f, speed: -8f);

            Run(ref r, _oval, Input(steer: -1f, brake: 1f), 0.5f);

            TestContext.WriteLine($"after 0.5 s reversing with left steer: lateral {r.Lateral}");
            Assert.Less(r.Lateral, -0.1f);
        }

        [Test]
        public void TurnRate_IsLimitedByTheGrip_AtSpeed()
        {
            var slow = Rider(s: 20f, speed: 10f);
            var fast = Rider(s: 20f, speed: 28f);
            var slowRate = RiderMotor.FullSteerRate(in slow, in _tune, _t);
            var fastRate = RiderMotor.FullSteerRate(in fast, in _tune, _t);

            TestContext.WriteLine($"full steer turns {slowRate} rad/s at 10 m/s, {fastRate} rad/s at 28 m/s");
            Assert.AreEqual(_t.SteerTurnRate, slowRate, 1e-4f);
            Assert.AreEqual(_tune.MaxLateralAccel / 28f, fastRate, 1e-4f);
        }

        [Test]
        public void Heading_IsClampedToTheMaximum()
        {
            var r = Rider(s: 20f, speed: 6f);

            Run(ref r, _oval, Input(steer: 1f), 1.5f);

            Assert.LessOrEqual(r.Heading, _t.MaxHeadingDegrees * MathF.PI / 180f + 1e-5f);
        }

        [Test]
        public void SkyPark_TightestCorner_IsMakeableAtTopSpeed_WithFullSteer()
        {
            var track = TrackLibrary.SkyPark();
            var tightest = 0f;
            var apex = 0f;
            for (var s = 0f; s < track.LapLength; s += 0.5f)
            {
                var k = MathF.Abs(track.Main.Sample(s).Curvature);
                if (k > tightest) { tightest = k; apex = s; }
            }
            var into = MathF.Sign(track.Main.Sample(apex).Curvature);
            var start = apex;
            while (MathF.Abs(track.Main.Sample(start - 0.5f).Curvature) > tightest * 0.25f) start -= 0.5f;
            var end = apex;
            while (MathF.Abs(track.Main.Sample(end + 0.5f).Curvature) > tightest * 0.25f) end += 0.5f;

            // From the outside of the corner, a metre and a half off the wall, at top speed.
            var r = Rider(s: start - 5f, lateral: -into * 6f, speed: _tune.MaxSpeed);
            var events = MotorEvents.None;
            for (var i = 0; i < 600 && r.S < end; i++)
                events |= Step(ref r, track, Input(steer: into, throttle: 1f));

            TestContext.WriteLine($"corner {start}..{end} m, radius {1f / tightest:F1} m, out at S {r.S}, lateral {r.Lateral}, speed {r.Speed}");
            Assert.GreaterOrEqual(r.S, end);
            Assert.AreEqual(MotorEvents.None, events & (MotorEvents.WallHit | MotorEvents.FellOff));
            Assert.GreaterOrEqual(r.Speed, _tune.MaxSpeed - 0.5f);
        }

        [Test]
        public void Progress_ReversingOverLine_DecreasesContinuously()
        {
            var length = _oval.LapLength;
            var r = Rider(s: 2f, speed: -6f);
            var largest = 0f;

            for (var i = 0; i < 600 && (r.S < length / 2f || r.S > length - 3f); i++)
            {
                var before = r.Progress;
                Step(ref r, _oval, RiderInput.Neutral);
                largest = MathF.Max(largest, MathF.Abs(r.Progress - before));
                Assert.LessOrEqual(r.Progress, before);
            }

            TestContext.WriteLine($"S {r.S} of {length}, progress {r.Progress}, largest tick {largest}");
            Assert.AreEqual(length - 3f, r.S, 0.1f);
            Assert.AreEqual(-3f, r.Progress, 0.1f);
            Assert.LessOrEqual(largest, 1f);
        }

        [Test]
        public void Progress_ForwardLap_EqualsLapLength()
        {
            var r = Rider(s: 0f);
            var previous = 0f;

            for (var i = 0; i < 3600; i++)
            {
                previous = r.S;
                Step(ref r, _oval, Input(throttle: 1f));
                if (r.S < previous) break;
            }

            TestContext.WriteLine($"lap {_oval.LapLength}, progress {r.Progress}, S {r.S}");
            Assert.Less(r.S, previous);
            Assert.AreEqual(_oval.LapLength, r.Progress, 0.5f);
        }

        [Test]
        public void Shortcut_ThroughGate_SwitchesAndExitsAtExitS()
        {
            var track = TrackFixtures.TestOval(withShortcut: true);
            var r = Rider(s: 219f, lateral: 5f, speed: 20f);
            // Pointing along the shortcut, which leaves at a steep angle, so as to ride it to its end.
            var main = track.Main.Sample(220f);
            var along = track.Shortcuts[0].Path.Sample(0f).Forward;
            r.Heading = MathF.Atan2(System.Numerics.Vector3.Dot(along, main.Right), System.Numerics.Vector3.Dot(along, main.Forward));
            r.Lateral = 5f - 1f * MathF.Sin(r.Heading);

            var events = Run(ref r, track, Input(throttle: 1f), 0.1f);
            Assert.AreEqual(MotorEvents.EnteredShortcut, events);
            Assert.AreEqual(1, r.PathId);
            Assert.Less(r.S, 2f);
            // Placed where the move ends, on a road that leaves at a steep angle: still
            // pointing along the main path, the board is carried across the shortcut.
            Assert.LessOrEqual(MathF.Abs(r.Lateral), track.Shortcuts[0].Path.Sample(r.S).HalfWidth - _t.RiderHalfWidth);

            events = MotorEvents.None;
            for (var i = 0; i < 600 && r.PathId == 1; i++)
                events |= Step(ref r, track, Input(steer: SteerToCentre(in r, track), throttle: 1f));

            TestContext.WriteLine($"exit S {r.S}, progress {r.Progress}");
            Assert.AreEqual(MotorEvents.ExitedShortcut, events);
            Assert.AreEqual(0, r.PathId);
            Assert.AreEqual(330f, r.S, 0.5f);
            Assert.AreEqual(r.S, r.Progress, 0.5f);
        }

        [Test]
        public void Shortcut_OutsideGate_StaysOnMain()
        {
            var track = TrackFixtures.TestOval(withShortcut: true);
            var r = Rider(s: 219f, speed: 20f);

            var events = Run(ref r, track, Input(throttle: 1f), 0.2f);

            Assert.Greater(r.S, 220f);
            Assert.AreEqual(0, r.PathId);
            Assert.AreEqual(MotorEvents.None, events);
        }

        [Test]
        public void Shortcut_FallOff_RespawnsOnTheShortcut_AFewMetresBack_After1s()
        {
            var track = TrackFixtures.TestOval(withShortcut: true);
            var r = Rider(speed: 20f);
            r.PathId = 1;
            r.S = 10f;
            r.Progress = track.MainEquivalentS(1, 10f);

            var events = MotorEvents.None;
            for (var i = 0; i < 120 && (events & MotorEvents.FellOff) == 0; i++)
                events = Step(ref r, track, Input(steer: 1f, throttle: 1f));

            Assert.AreEqual(MotorEvents.FellOff, events);
            Assert.AreEqual(1, r.PathId);
            Assert.Greater(r.Lateral, 3f);
            Assert.AreEqual(0f, r.Speed);
            Assert.AreEqual(0f, r.LateralVelocity);
            Assert.AreEqual(_t.FallRespawnSeconds, r.RespawnTimer);
            var progressAtFall = r.Progress;
            var sAtFall = r.S;

            for (var i = 0; i < 59; i++)
                Assert.AreEqual(MotorEvents.None, Step(ref r, track, Input(steer: 1f, throttle: 1f)));
            Assert.AreEqual(sAtFall, r.S);
            Assert.AreEqual(MotorEvents.Respawned, Step(ref r, track, Input(throttle: 1f)));

            TestContext.WriteLine($"progress at fall {progressAtFall}, after respawn {r.Progress}");
            Assert.AreEqual(1, r.PathId);
            Assert.Less(r.S, sAtFall);
            Assert.GreaterOrEqual(r.S, sAtFall - RiderMotor.FallSetBack);
            Assert.AreEqual(0f, r.Lateral);
            Assert.AreEqual(0f, r.Speed);
            Assert.AreEqual(0f, r.Heading);
            Assert.AreEqual(0f, r.RespawnTimer);
            Assert.Less(r.Progress, progressAtFall);
            Assert.GreaterOrEqual(r.Progress, progressAtFall - RiderMotor.FallSetBack - 1e-3f);
            Assert.AreEqual(track.MainEquivalentS(1, r.S), r.Progress, 0.01f);
        }

        [Test]
        public void Shortcut_GateBeyondWallLimit_CanStillBeEntered()
        {
            var baseTrack = TrackFixtures.TestOval(withShortcut: true);
            var source = baseTrack.Shortcuts[0];
            var shortcut = new Shortcut(baseTrack.Main, source.Path, source.EntryS, source.ExitS, 7f, 12f, false);
            var track = new TrackDefinition("gate", "Gate", false, baseTrack.Main, 1,
                new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new[] { shortcut },
                new[] { 1f, 2f, 3f });
            var r = Rider(s: 219.9f, lateral: 7.45f, speed: 20f);
            r.Heading = MathF.Atan2(10f, 20f);

            var events = Step(ref r, track, Input(throttle: 1f));

            Assert.AreEqual(MotorEvents.EnteredShortcut, events);
            Assert.AreEqual(1, r.PathId);
        }

        [Test]
        public void Shortcut_ReversingAtItsStart_StopsAtZero()
        {
            var track = TrackFixtures.TestOval(withShortcut: true);
            var r = Rider(speed: -8f);
            r.PathId = 1;
            r.S = 0.5f;

            Run(ref r, track, Input(brake: 1f), 0.5f);

            Assert.AreEqual(1, r.PathId);
            Assert.AreEqual(0f, r.S);
        }

        [Test]
        public void Timers_CountDownToZero_AndBoostAndShieldAreLeftAlone()
        {
            var r = Rider();
            r.CrashTimer = 0.01f;
            r.WobbleTimer = 0.5f;
            r.SpinTimer = 0.5f;
            r.BoostActiveTimer = 1f;
            r.ShieldTimer = 1f;

            Step(ref r, _oval, RiderInput.Neutral);

            Assert.AreEqual(0f, r.CrashTimer);
            Assert.AreEqual(0.5f - Dt, r.WobbleTimer, 1e-5f);
            Assert.AreEqual(0.5f - Dt, r.SpinTimer, 1e-5f);
            Assert.AreEqual(1f, r.BoostActiveTimer);
            Assert.AreEqual(1f, r.ShieldTimer);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CrashOrSpin_IgnoresInput(bool crash)
        {
            var r = Rider();
            if (crash) r.CrashTimer = 0.5f;
            else r.SpinTimer = 0.5f;

            Run(ref r, _oval, Input(steer: 1f, throttle: 1f), 0.25f);

            Assert.AreEqual(0f, r.Speed);
            Assert.AreEqual(0f, r.Lateral);
        }

        [Test]
        public void BoostAndWobble_ChangeTheSpeedCapAndAcceleration()
        {
            var boosted = Rider();
            boosted.BoostActiveTimer = 100f;
            var wobbling = Rider();
            wobbling.WobbleTimer = 100f;

            Step(ref boosted, _oval, Input(throttle: 1f));
            Assert.AreEqual(9f * 1.5f * Dt, boosted.Speed, 1e-4f);

            Run(ref boosted, _oval, Input(throttle: 1f), 4f);
            Run(ref wobbling, _oval, Input(throttle: 1f), 4f);
            Assert.AreEqual(28f * _t.BoostSpeedMultiplier, boosted.Speed, 1e-3f);
            Assert.AreEqual(28f * 0.6f, wobbling.Speed, 1e-3f);
        }

        [Test]
        public void AtGrid_PlacesRiderBehindTheLine()
        {
            var r = RiderState.AtGrid(_oval, 3);

            Assert.AreEqual(0, r.PathId);
            Assert.AreEqual(_oval.LapLength - 11f, r.S, 1e-3f);
            Assert.AreEqual(2.5f, r.Lateral);
            Assert.AreEqual(-11f, r.Progress);
            Assert.AreEqual(-1, r.FinishTick);
            Assert.AreEqual(0, r.HighestLapIndex);
            Assert.AreEqual(ItemType.None, r.HeldItem);
        }
    }
}
