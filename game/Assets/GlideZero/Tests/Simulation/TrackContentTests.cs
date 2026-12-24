using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The content rules every classic track keeps, checked per track. StreetTrackTests has those of the street tracks.</summary>
    public class TrackContentTests
    {
        const float MaxHeight = 6f;
        const float MaxGrade = 0.08f;
        const float BridgeClearance = 6f;
        const float MinHalfWidth = 7f;
        const float MaxHalfWidth = 10f;
        /// <summary>Walls re-raise a hit where the width grows, so a walled width stays within ±this.</summary>
        const float MaxWidthDeviation = 0.5f;
        const float LineClearance = 1f;
        const float ShortAirtime = 0.9f;
        const float LongAirtime = 1.4f;
        const float MinShortcutSaving = 0.5f;
        const int BoxesAcross = 4;
        const float SampleStep = 1f;

        static readonly (float angle, float run)[] RequiredRamps = { (15f, 4f), (25f, 6f), (35f, 8f) };

        static IEnumerable<string> TrackIds =>
            ClassicTracks.Ids;

        static TrackDefinition Track(string id) => ClassicTracks.Named(id);

        static (float min, float max) LapLengthRange(string id)
        {
            switch (id)
            {
                case "skypark": return (900f, 1100f);
                case "neon": return (850f, 1050f);
                default: throw new ArgumentException($"No lap length rule for {id}.", nameof(id));
            }
        }

        // Driving is the slow part, so each track's runs are kept for the tests that read them.
        static readonly Dictionary<string, BalanceTests.Run> ReferenceRuns = new Dictionary<string, BalanceTests.Run>();

        static BalanceTests.Run Reference(TrackDefinition t)
        {
            if (!ReferenceRuns.TryGetValue(t.Id, out var run))
                ReferenceRuns[t.Id] = run = BalanceTests.Drive(t, default, Boards.Allround, BalanceTests.ReferenceProfile);
            return run;
        }

        static IEnumerable<float> Samples(TrackPath path)
        {
            var count = (int)MathF.Floor(path.Length / SampleStep);
            for (var i = 0; i <= count; i++) yield return i * SampleStep;
        }

        /// <summary>The angle, + to the right, that to's forward is turned from from's.</summary>
        static float Turn(TrackFrame from, TrackFrame to) =>
            MathF.Atan2(Vector3.Dot(to.Forward, from.Right), Vector3.Dot(to.Forward, from.Forward));

        static float Horizontal(Vector3 a, Vector3 b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        [Test]
        public void SkyParkIsByDay_NeonDistrictByNight()
        {
            Assert.IsFalse(TrackLibrary.SkyPark().IsNight);
            Assert.IsTrue(TrackLibrary.NeonDistrict().IsNight);
            Assert.AreEqual("Sky Park", TrackLibrary.SkyPark().DisplayName);
            Assert.AreEqual("Neon District", TrackLibrary.NeonDistrict().DisplayName);
            Assert.IsTrue(TrackLibrary.SkyPark().Main.Closed);
            Assert.IsTrue(TrackLibrary.NeonDistrict().Main.Closed);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Laps_AreThree(string id) => Assert.AreEqual(3, Track(id).Laps);

        [TestCaseSource(nameof(TrackIds))]
        public void LapLength_InRange(string id)
        {
            var (min, max) = LapLengthRange(id);
            Assert.That(Track(id).LapLength, Is.InRange(min, max));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Height_WithinSixMetres_GradesGentle(string id)
        {
            var main = Track(id).Main;
            var previous = main.Sample(0f).Position;
            foreach (var s in Samples(main).Skip(1).Append(main.Length))
            {
                var p = main.Sample(s).Position;
                Assert.That(p.Y, Is.InRange(-MaxHeight, MaxHeight), $"height at s {s}");
                var run = Horizontal(p, previous);
                if (run > 0.1f) Assert.LessOrEqual(MathF.Abs(p.Y - previous.Y) / run, MaxGrade, $"grade at s {s}");
                previous = p;
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void HalfWidth_SevenToTen_AndNearlyConstant(string id)
        {
            var main = Track(id).Main;
            var widths = Samples(main).Select(s => main.Sample(s).HalfWidth).ToList();
            Assert.That(widths, Has.All.InRange(MinHalfWidth, MaxHalfWidth));
            Assert.LessOrEqual(widths.Max() - widths.Min(), 2f * MaxWidthDeviation);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RampCount_AtLeastThree_WithShortAndLongAirtime(string id)
        {
            var t = Track(id);
            Assert.GreaterOrEqual(t.Ramps.Count, 3);
            foreach (var (angle, run) in RequiredRamps)
                Assert.That(t.Ramps.Any(r => MathF.Abs(r.LaunchAngleDeg - angle) < 0.01f
                    && MathF.Abs(r.SLip - r.SStart - run) < 0.01f), $"no {angle}° ramp with a {run} m run");

            // The airtime at the reference driver's speed at the foot of the ramp, every lap.
            var reference = Reference(t);
            var g = new TuningSet().Gravity;
            var shortest = float.MaxValue;
            var longest = 0f;
            foreach (var ramp in t.Ramps)
            {
                var speeds = reference.SpeedsAtMainS(ramp.SStart);
                Assert.AreEqual(t.Laps, speeds.Count, $"the reference driver rides the {ramp.LaunchAngleDeg}° ramp every lap");
                shortest = MathF.Min(shortest, RampMath.Airtime(speeds.Max(), ramp, g));
                longest = MathF.Max(longest, RampMath.Airtime(speeds.Min(), ramp, g));
            }
            TestContext.WriteLine($"shortest airtime {shortest:F2} s, longest {longest:F2} s");

            Assert.LessOrEqual(shortest, ShortAirtime);
            Assert.GreaterOrEqual(longest, LongAirtime);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Ramps_ClearOfTheStartLine(string id)
        {
            var t = Track(id);
            foreach (var ramp in t.Ramps)
            {
                Assert.Less(ramp.SStart, ramp.SLip);
                Assert.That(ramp.SStart, Is.GreaterThan(0f).And.LessThan(t.LapLength));
                Assert.That(ramp.SLip, Is.GreaterThan(0f).And.LessThan(t.LapLength));
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void BoostPads_AtLeastThree(string id)
        {
            var t = Track(id);
            Assert.GreaterOrEqual(t.BoostPads.Count, 3);
            foreach (var pad in t.BoostPads)
            {
                var limit = t.Main.Sample(pad.S).HalfWidth;
                Assert.Greater(pad.Length, 0f);
                Assert.Less(pad.LateralMin, pad.LateralMax);
                Assert.That(pad.LateralMin, Is.GreaterThanOrEqualTo(-limit));
                Assert.That(pad.LateralMax, Is.LessThanOrEqualTo(limit));
            }
        }

        /// <summary>
        /// Pads fire for airborne riders too, so none lies where a rider can come down: from a
        /// lip to as far as the fastest board flies, boosted, off it.
        /// </summary>
        [TestCaseSource(nameof(TrackIds))]
        public void BoostPads_NotInALandingZone(string id)
        {
            var t = Track(id);
            var tuning = new TuningSet();
            var fastest = tuning.BaseMaxSpeed * (1f + tuning.MaxSpeedBonusAtFullStat)
                * Boards.All.Max(b => b.MaxSpeedMul) * tuning.BoostSpeedMultiplier;
            foreach (var ramp in t.Ramps)
            {
                var zone = fastest * RampMath.Airtime(fastest, ramp, tuning.Gravity);
                foreach (var pad in t.BoostPads)
                {
                    var start = t.Main.Wrap(pad.S - ramp.SLip);
                    var end = start + pad.Length;
                    var overlaps = start <= zone || end >= t.LapLength;
                    Assert.IsFalse(overlaps,
                        $"the pad at s {pad.S} lies within {zone:F0} m after the {ramp.LaunchAngleDeg}° lip at s {ramp.SLip}");
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void ItemBoxRows_AtLeastTwo_FourAcross(string id)
        {
            var t = Track(id);
            var limit = t.Main.Sample(0f).HalfWidth - new TuningSet().RiderHalfWidth;
            var spacing = 2f * new TuningSet().PickupRadius;
            var rows = t.ItemBoxes.GroupBy(b => b.S).Where(row => row.Count() >= BoxesAcross).ToList();
            Assert.GreaterOrEqual(rows.Count, 2);
            foreach (var row in rows)
            {
                var laterals = row.Select(b => b.Lateral).OrderBy(x => x).ToList();
                Assert.That(laterals, Has.All.InRange(-limit, limit), $"row at s {row.Key}");
                for (var k = 1; k < laterals.Count; k++)
                    Assert.GreaterOrEqual(laterals[k] - laterals[k - 1], spacing, $"row at s {row.Key}");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcut_AtLeastOne_WithoutWalls(string id) =>
            Assert.That(Track(id).Shortcuts.Any(s => !s.HasWalls));

        /// <summary>An open path reports half the curvature at its ends, so shortcut curvature is checked away from the ends.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_CurveGently_FromTheGateToTheMainPath(string id)
        {
            var t = Track(id);
            foreach (var shortcut in t.Shortcuts)
            {
                var path = shortcut.Path;
                Assert.IsFalse(path.Closed);
                foreach (var s in Samples(path).Append(path.Length))
                    Assert.Less(MathF.Abs(path.Sample(s).Curvature), 1f / 25f, $"curvature at s {s}");

                // It turns off the main path toward its gate's side, and back onto it, by a
                // little: a rider who slips in along the wall is already nearly lined up.
                var leaves = Turn(t.Main.Sample(shortcut.EntryS), path.Sample(0f)) * shortcut.Side;
                var joins = Turn(t.Main.Sample(shortcut.ExitS), path.Sample(path.Length)) * shortcut.Side;
                Assert.That(leaves * 180f / MathF.PI, Is.InRange(5f, 20f), "leaves at a shallow angle");
                Assert.That(-joins * 180f / MathF.PI, Is.InRange(5f, 20f), "joins at a shallow angle");

                var entry = t.Main.Sample(shortcut.EntryS);
                var gate = entry.Position + entry.Right * (shortcut.GateLateralMin + shortcut.GateLateralMax) * 0.5f;
                Assert.Less(Vector3.Distance(gate, path.Sample(0f).Position), 0.05f, "starts at the gate");
                Assert.Less(Vector3.Distance(t.Main.Sample(shortcut.ExitS).Position, path.Sample(path.Length).Position),
                    0.05f, "ends on the main centreline");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_EnterClearOfTheLine_SpanUnderHalfALap_GateOnOneSide(string id)
        {
            var t = Track(id);
            var riderHalfWidth = new TuningSet().RiderHalfWidth;
            foreach (var shortcut in t.Shortcuts)
            {
                var entry = shortcut.EntryS;
                Assert.That(entry, Is.GreaterThan(LineClearance).And.LessThan(t.LapLength - LineClearance));
                Assert.That(shortcut.ExitS, Is.GreaterThanOrEqualTo(0f).And.LessThan(t.LapLength));
                Assert.Less(t.Main.Wrap(shortcut.ExitS - entry), t.LapLength / 2f, "main-path span");

                var limit = t.Main.Sample(entry).HalfWidth - riderHalfWidth;
                Assert.Less(shortcut.GateLateralMin, shortcut.GateLateralMax);
                Assert.That(shortcut.GateLateralMin, Is.GreaterThanOrEqualTo(-limit));
                Assert.That(shortcut.GateLateralMax, Is.LessThanOrEqualTo(limit));
                Assert.IsTrue(shortcut.GateLateralMin > 0f || shortcut.GateLateralMax < 0f,
                    "the gate keeps to one side of the centreline");
            }
        }

        /// <summary>
        /// Samples further apart along the path than four half widths are at least two half
        /// widths apart across, or a bridge's clearance apart in height. A shortcut keeps clear
        /// of the main path in the same way, away from its two ends.
        /// </summary>
        [TestCaseSource(nameof(TrackIds))]
        public void NoSelfIntersection(string id)
        {
            var t = Track(id);
            var main = t.Main;
            var mainSamples = Samples(main).Where(s => s < main.Length).ToList();
            var points = mainSamples.Select(s => main.Sample(s).Position).ToList();
            var maxHalfWidth = mainSamples.Max(s => main.Sample(s).HalfWidth);
            var near = 4f * maxHalfWidth;
            var apart = 2f * maxHalfWidth;

            for (var i = 0; i < points.Count; i++)
            for (var j = i + 1; j < points.Count; j++)
            {
                var along = MathF.Min(mainSamples[j] - mainSamples[i], main.Length - (mainSamples[j] - mainSamples[i]));
                if (along <= near) continue;
                var clear = Horizontal(points[i], points[j]) >= apart
                    || MathF.Abs(points[i].Y - points[j].Y) >= BridgeClearance;
                Assert.IsTrue(clear, $"s {mainSamples[i]} and s {mainSamples[j]} overlap");
            }

            // A shortcut runs alongside the main path near both its ends, where it leaves and
            // rejoins at a shallow angle; it must stay clear of the rest of the lap.
            foreach (var shortcut in t.Shortcuts)
            {
                var path = shortcut.Path;
                var clearance = maxHalfWidth + path.Sample(0f).HalfWidth;
                var ends = 2f * clearance;
                var span = main.Wrap(shortcut.ExitS - shortcut.EntryS);
                foreach (var s in Samples(path))
                {
                    var p = path.Sample(s).Position;
                    for (var i = 0; i < points.Count; i++)
                        if (main.Wrap(mainSamples[i] - shortcut.EntryS + ends) > span + 2f * ends)
                            Assert.IsTrue(Horizontal(p, points[i]) >= clearance
                                || MathF.Abs(p.Y - points[i].Y) >= BridgeClearance,
                                $"shortcut s {s} overlaps main s {mainSamples[i]}");
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void NormalBot_LapTime_36To44Seconds(string id)
        {
            var t = Track(id);
            var run = BalanceTests.Drive(t, default, Boards.Allround, BotProfile.For(BotDifficulty.Normal));
            var lap2Start = run.Events.Single(x => x.e.Type == SimEventType.LapCompleted && x.e.Value == 2).time;
            var mean = (run.Seconds - lap2Start) / 2f;
            TestContext.WriteLine($"{id}: Normal bot laps 2-3 mean {mean:F2} s, total {run.Seconds:F2} s, " +
                $"{run.Count(SimEventType.EnteredShortcut)} shortcuts");

            Assert.That(mean, Is.InRange(36f, 44f));
        }

        static IEnumerable<TestCaseData> TracksAndLevels =>
            from id in TrackIds
            from d in new[] { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard }
            select new TestCaseData(id, d);

        /// <summary>The bots steer through every corner: a race alone hits no wall and falls off nothing.</summary>
        [TestCaseSource(nameof(TracksAndLevels))]
        public void Bots_SteerThroughEveryCorner_WithoutHittingAWall(string id, BotDifficulty d)
        {
            var t = Track(id);
            var run = BalanceTests.Drive(t, default, Boards.Allround, BotProfile.For(d));
            TestContext.WriteLine($"{id} {d}: {run.Seconds:F2} s, {run.Count(SimEventType.WallHit)} wall hits, " +
                $"{run.Count(SimEventType.EnteredShortcut)} shortcuts");

            Assert.AreEqual(0, run.Count(SimEventType.WallHit));
            Assert.AreEqual(0, run.Count(SimEventType.FellOff));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcut_SavesAtLeastHalfASecond_ForReferenceDriver(string id)
        {
            var t = Track(id);
            var via = Reference(t);
            var around = BalanceTests.Drive(t, default, Boards.Allround, BalanceTests.NoShortcutProfile);
            Assert.AreEqual(t.Laps * t.Shortcuts.Count, via.Count(SimEventType.EnteredShortcut));
            Assert.AreEqual(0, via.Count(SimEventType.FellOff));
            Assert.AreEqual(0, around.Count(SimEventType.EnteredShortcut));

            // Lap 2, from the gate to where the shortcut comes back.
            for (var k = 0; k < t.Shortcuts.Count; k++)
            {
                var shortcut = t.Shortcuts[k];
                var from = t.LapLength + shortcut.EntryS;
                var to = from + t.Main.Wrap(shortcut.ExitS - shortcut.EntryS);
                var viaSeconds = via.TimeAtProgress(to) - via.TimeAtProgress(from);
                var aroundSeconds = around.TimeAtProgress(to) - around.TimeAtProgress(from);
                TestContext.WriteLine($"shortcut {k}: {viaSeconds:F2} s through, {aroundSeconds:F2} s around");

                Assert.GreaterOrEqual(aroundSeconds - viaSeconds, MinShortcutSaving, $"shortcut {k}");
            }
        }

        /// <summary>The medals are the reference driver's time times 1.03, 1.10 and 1.20.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void MedalSeconds_FollowTheReferenceDriversTime(string id)
        {
            var t = Track(id);
            var reference = Reference(t).Seconds;
            var factors = new[] { 1.03f, 1.10f, 1.20f };
            for (var i = 0; i < factors.Length; i++)
            {
                TestContext.WriteLine($"{id} medal {i}: set {t.MedalSeconds[i]:F2} s, reference x {factors[i]} = {reference * factors[i]:F2} s");
                Assert.AreEqual(reference * factors[i], t.MedalSeconds[i], 0.3f, $"medal {i}");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void MedalSeconds_GoldLessThanSilverLessThanBronze(string id)
        {
            var medals = Track(id).MedalSeconds;
            Assert.AreEqual(3, medals.Length);
            Assert.Greater(medals[0], 0f);
            Assert.Less(medals[0], medals[1]);
            Assert.Less(medals[1], medals[2]);
        }

        [Test]
        public void Tracks_GoFromEasyToHard_EachInItsWorld()
        {
            CollectionAssert.AreEqual(
                new[] { (TrackLevel.Easy, TrackWorld.Sky), (TrackLevel.Medium, TrackWorld.Street), (TrackLevel.Hard, TrackWorld.Neon) },
                TrackLibrary.All.Select(track => (track.Level, track.World)));
            var shorter = TrackLibrary.NeonCity().WithLaps(1);
            Assert.AreEqual((TrackLevel.Hard, TrackWorld.Neon), (shorter.Level, shorter.World));
        }
    }
}
