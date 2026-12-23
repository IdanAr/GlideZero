using Hoverboard.Game.Cameras;
using Hoverboard.Game.UI;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class CameraModesTests
    {
        const float Dt = 1f / 60f;

        /// <summary>Degrees between where the camera looks and the direction to a point.</summary>
        static float OffCentre(Vector3 position, Quaternion rotation, Vector3 point) =>
            Vector3.Angle(rotation * Vector3.forward, point - position);

        static float Pitch(Quaternion rotation)
        {
            var forward = rotation * Vector3.forward;
            return Mathf.Atan2(-forward.y, new Vector2(forward.x, forward.z).magnitude) * Mathf.Rad2Deg;
        }

        [Test]
        public void Default_IsB_AndTheKeyCyclesAThroughC()
        {
            Assert.AreEqual(CameraMode.RaisedChase, CameraModes.Default);
            Assert.AreEqual(CameraMode.Chase, CameraModes.Next(CameraMode.RaisedChase));
            Assert.AreEqual(CameraMode.QuarterView, CameraModes.Next(CameraMode.Chase));
            Assert.AreEqual(CameraMode.RaisedChase, CameraModes.Next(CameraMode.QuarterView));
            StringAssert.StartsWith("Camera A", CameraModes.Name(CameraMode.QuarterView));
            StringAssert.StartsWith("Camera B", CameraModes.Name(CameraMode.RaisedChase));
            StringAssert.StartsWith("Camera C", CameraModes.Name(CameraMode.Chase));
            Assert.AreEqual(ChaseSettings.Default.Back, CameraModes.Settings(CameraMode.Chase).Back, "C is the first chase camera");
        }

        /// <summary>From 1.5 s earlier at the street top speed, wherever across the road the rider is.</summary>
        [Test]
        public void B_ShowsEveryObstacle_InGoodTime()
        {
            const float seconds = 1.5f;
            const float aspect = 16f / 9f;
            var track = TrackLibrary.BackAlleys();
            var speed = TuningSet.Street().BaseMaxSpeed;
            var s = CameraModes.RaisedChase;
            var tan = Mathf.Tan(s.FovDeg / 2f * Mathf.Deg2Rad);
            foreach (var o in track.Obstacles)
            {
                var there = track.Main.Sample(o.S);
                var point = SimToUnity.ToUnity(there.Position + there.Right * o.Lateral);
                foreach (var lateral in new[] { -6f, 0f, 6f })
                {
                    // Four seconds of riding up to there turn the camera as in a race.
                    var from = o.S - (seconds + 4f) * speed;
                    var heading = ChaseCameraMath.HeadingOf(SimToUnity.ToUnity(track.Main.Sample(from).Forward));
                    var pose = (position: Vector3.zero, rotation: Quaternion.identity);
                    for (var t = 0f; t <= 4f; t += Dt)
                    {
                        var frame = track.Main.Sample(from + t * speed);
                        pose = ChaseCameraMath.Compute(SimToUnity.ToUnity(frame.Position + frame.Right * lateral),
                            SimToUnity.ToUnity(frame.Forward), ref heading, Dt, in s);
                    }
                    var local = Quaternion.Inverse(pose.rotation) * (point - pose.position);
                    var x = local.x / (local.z * tan * aspect);
                    var y = local.y / (local.z * tan);
                    Assert.IsTrue(local.z > 0f && Mathf.Abs(x) <= 1f && Mathf.Abs(y) <= 1f,
                        $"{o.Kind} at {o.S:F0} m from {lateral} m across: {x:F2}, {y:F2}");
                }
            }
        }

        [Test]
        public void A_KeepsOneYaw_WhileTheRiderTurns_LookingDownAbout55Degrees()
        {
            var s = CameraModes.QuarterView;
            const float yaw = 30f;
            var follow = Vector3.zero;
            var rider = Vector3.zero;
            // A rider going round a circle of 40 m: their heading turns all the way round.
            for (var i = 0; i < 600; i++)
            {
                var a = i * Dt * 0.7f;
                rider = new Vector3(40f * Mathf.Sin(a), 0f, 40f * (1f - Mathf.Cos(a)));
                var (_, rotation) = ChaseCameraMath.QuarterView(rider, ref follow, yaw, Dt, in s,
                    CameraModes.QuarterFollowPer60Hz);
                Assert.AreEqual(yaw, rotation.eulerAngles.y, 1e-2f, $"frame {i}");
                Assert.AreEqual(55f, Pitch(rotation), 1.5f, $"frame {i}");
            }
            Assert.AreEqual(28f, s.Up, 2f);
            Assert.AreEqual(20f, s.Back, 2f);
        }

        [Test]
        public void A_FollowsSmoothly_ThenHasTheRiderAtTheCentre()
        {
            var s = CameraModes.QuarterView;
            var follow = Vector3.zero;
            var rider = new Vector3(0f, 0f, 10f);

            var (position, rotation) = ChaseCameraMath.QuarterView(rider, ref follow, 0f, Dt, in s,
                CameraModes.QuarterFollowPer60Hz);
            Assert.Greater(Vector3.Distance(follow, rider), 5f, "glides, doesn't jump");
            Assert.Greater(Vector3.Distance(follow, Vector3.zero), 0.5f);

            for (var i = 0; i < 120; i++)
                (position, rotation) = ChaseCameraMath.QuarterView(rider, ref follow, 0f, Dt, in s,
                    CameraModes.QuarterFollowPer60Hz);
            Assert.Less(OffCentre(position, rotation, rider), 0.5f);
        }

        [Test]
        public void A_FollowIsFrameRateIndependent()
        {
            var s = CameraModes.QuarterView;
            var rider = new Vector3(5f, 0f, 10f);
            var once = Vector3.zero;
            ChaseCameraMath.QuarterView(rider, ref once, 0f, 1f / 30f, in s, CameraModes.QuarterFollowPer60Hz);
            var twice = Vector3.zero;
            ChaseCameraMath.QuarterView(rider, ref twice, 0f, 1f / 60f, in s, CameraModes.QuarterFollowPer60Hz);
            ChaseCameraMath.QuarterView(rider, ref twice, 0f, 1f / 60f, in s, CameraModes.QuarterFollowPer60Hz);
            Assert.Less(Vector3.Distance(once, twice), 1e-4f);
        }

        [Test]
        public void B_TurnsWithTheTrack_HigherThanC_RiderAtTheCentre_About15mOfRoadBehind()
        {
            var s = CameraModes.RaisedChase;
            var rider = new Vector3(4f, 2f, 50f);
            var heading = 0f;
            (Vector3 position, Quaternion rotation) pose = default;
            for (var i = 0; i < 600; i++)
                pose = ChaseCameraMath.Compute(rider, Vector3.right, ref heading, Dt, in s);

            Assert.AreEqual(90f, heading, 1e-2f, "turned with the track");
            Assert.Less(OffCentre(pose.position, pose.rotation, rider), 0.5f);
            Assert.GreaterOrEqual(s.Up, ChaseSettings.Default.Up + 5f, "much higher");
            Assert.Greater(Pitch(pose.rotation), 45f, "tilted down");
            var behind = ChaseCameraMath.GroundVisibleBehind(in s);
            TestContext.WriteLine($"B shows {behind:F1} m of road behind the rider");
            Assert.AreEqual(15f, behind, 2f);
        }

        [Test]
        public void C_LookBack_FacesBackwards_FromInFrontOfTheRider()
        {
            var s = ChaseSettings.Default;
            var rider = new Vector3(0f, 0f, 100f);
            var heading = 0f;
            var ahead = 0f;

            var (forwardPos, forwardRot) = ChaseCameraMath.Compute(rider, Vector3.forward, ref ahead, Dt, in s);
            var (position, rotation) = ChaseCameraMath.Compute(rider, Vector3.forward, ref heading, Dt, in s,
                lookBack: true);

            Assert.Greater(Vector3.Dot(forwardRot * Vector3.forward, Vector3.forward), 0.5f);
            Assert.Less(Vector3.Dot(rotation * Vector3.forward, Vector3.forward), -0.5f, "faces back");
            Assert.Greater(position.z, rider.z, "in front of the rider");
            Assert.AreEqual(Vector3.Distance(forwardPos, rider), Vector3.Distance(position, rider), 1e-3f);
            Assert.AreEqual(ahead, heading, "the heading it follows is the same");
        }

        [Test]
        public void B_LookBack_FacesBackwards_FromItsRaisedPosition()
        {
            var s = CameraModes.RaisedChase;
            var rider = new Vector3(0f, 0f, 100f);
            var heading = 0f;

            var (position, rotation) = ChaseCameraMath.Compute(rider, Vector3.forward, ref heading, Dt, in s,
                lookBack: true);

            Assert.Less(Vector3.Dot(rotation * Vector3.forward, Vector3.forward), -0.5f, "faces back");
            Assert.AreEqual(rider.z + s.Back, position.z, 1e-3f, "as far in front as it sits behind");
            Assert.AreEqual(rider.y + s.Up, position.y, 1e-3f, "as high");
            Assert.Less(OffCentre(position, rotation, rider), 0.5f);
        }

        [Test]
        public void Boost_WidensTheViewInEveryMode()
        {
            var b = BoostLook.Default;
            foreach (CameraMode mode in System.Enum.GetValues(typeof(CameraMode)))
            {
                var s = CameraModes.Settings(mode);
                var boosted = ChaseCameraMath.WithBoost(in s, 1f, in b);
                Assert.AreEqual(s.FovDeg + b.WidenDeg, boosted.FovDeg, 1e-4f, mode.ToString());
                Assert.Greater(boosted.Back, s.Back, mode.ToString());
            }
        }

        [Test]
        public void Markers_OnlyForRidersBehind_Within20m()
        {
            Assert.IsTrue(RearMarkerMath.Behind(500f, 480f, out var metres));
            Assert.AreEqual(20f, metres, 1e-4f);
            Assert.IsFalse(RearMarkerMath.Behind(500f, 479f, out _), "too far back");
            Assert.IsFalse(RearMarkerMath.Behind(500f, 510f, out _), "ahead");
            Assert.IsFalse(RearMarkerMath.Behind(500f, 500f, out _), "level");
            Assert.AreEqual(20f, RearMarkerMath.Range);
        }

        [Test]
        public void Markers_OnlyTheTwoNearestRidersBehind()
        {
            var riders = new int[RearMarkerMath.MaxMarkers];
            var gaps = new float[RearMarkerMath.MaxMarkers];
            var count = 0;
            Assert.AreEqual(2, RearMarkerMath.MaxMarkers);

            RearMarkerMath.Keep(1, 15f, riders, gaps, ref count);
            Assert.AreEqual(1, count);
            RearMarkerMath.Keep(2, 18f, riders, gaps, ref count);
            RearMarkerMath.Keep(3, 4f, riders, gaps, ref count);
            RearMarkerMath.Keep(4, 19f, riders, gaps, ref count);
            RearMarkerMath.Keep(5, 9f, riders, gaps, ref count);

            Assert.AreEqual(2, count);
            CollectionAssert.AreEqual(new[] { 3, 5 }, riders, "nearest first");
            CollectionAssert.AreEqual(new[] { 4f, 9f }, gaps);
        }

        [Test]
        public void Markers_SitAcrossTheScreen_ByBearing_InFrontOfTheCameraOrBehindIt()
        {
            Assert.AreEqual(0.5f, RearMarkerMath.ScreenX(new Vector3(0f, -10f, -5f)), 1e-4f);
            Assert.Greater(RearMarkerMath.ScreenX(new Vector3(3f, 0f, 10f)), 0.5f);
            Assert.Greater(RearMarkerMath.ScreenX(new Vector3(3f, 0f, -10f)), 0.5f, "behind the camera, to the right");
            Assert.Less(RearMarkerMath.ScreenX(new Vector3(-3f, 0f, -10f)), 0.5f);
            Assert.AreEqual(1f, RearMarkerMath.ScreenX(new Vector3(100f, 0f, 1f)));
        }

        [Test]
        public void Markers_NotForRidersAlreadyOnScreen()
        {
            Assert.IsTrue(RearMarkerMath.OnScreen(new Vector3(0.5f, 0.2f, 12f)));
            Assert.IsTrue(RearMarkerMath.OnScreen(new Vector3(0f, 1f, 0.5f)));
            Assert.IsFalse(RearMarkerMath.OnScreen(new Vector3(0.5f, -0.1f, 12f)), "below the screen");
            Assert.IsFalse(RearMarkerMath.OnScreen(new Vector3(1.2f, 0.5f, 12f)), "off to the side");
            Assert.IsFalse(RearMarkerMath.OnScreen(new Vector3(0.5f, 0.5f, -3f)), "behind the camera");
        }

        [TestCase(900f, 1200f, 900f)]
        [TestCase(1010f, 1000f, 1100f)]
        [TestCase(1000f, 1000f, 1100f)]
        [TestCase(990f, 1000f, 900f)]
        [TestCase(70f, 80f, 180f)]
        [TestCase(1850f, 1840f, 1740f)]
        public void RearMarkers_CloseTogether_StandSideBySide(float x, float other, float expected) =>
            Assert.AreEqual(expected, RearMarkerMath.Beside(x, other, 100f, 60f, 1860f));

        [Test]
        public void ChaseCamera_StartsOnB_KeyCycles_AndShowsTheName()
        {
            var go = new GameObject("Camera", typeof(Camera));
            try
            {
                var chase = go.AddComponent<ChaseCamera>();
                Assert.AreEqual(CameraMode.RaisedChase, chase.Mode);
                Assert.IsNull(chase.ShownName);

                chase.LookBack = true;
                Assert.IsTrue(chase.LookingBack, "B looks back");
                chase.LookBack = false;
                Assert.IsFalse(chase.LookingBack);

                chase.NextMode();
                Assert.AreEqual(CameraMode.Chase, chase.Mode);
                Assert.AreEqual(CameraModes.Name(CameraMode.Chase), chase.ShownName);
                chase.LookBack = true;
                Assert.IsTrue(chase.LookingBack);

                chase.NextMode();
                Assert.AreEqual(CameraMode.QuarterView, chase.Mode);
                Assert.IsFalse(chase.LookingBack, "camera A has no look back");
                Assert.AreEqual(2f, ChaseCamera.NameSeconds, 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Markers_InCamerasBAndC_NotAOrWhileLookingBack()
        {
            Assert.IsTrue(RearMarkerMath.Shown(CameraMode.RaisedChase, false));
            Assert.IsTrue(RearMarkerMath.Shown(CameraMode.Chase, false));
            Assert.IsFalse(RearMarkerMath.Shown(CameraMode.QuarterView, false));
            Assert.IsFalse(RearMarkerMath.Shown(CameraMode.RaisedChase, true));
            Assert.IsFalse(RearMarkerMath.Shown(CameraMode.Chase, true));
        }

        [Test]
        public void ControlNames_ShowTheCameraAndLookBackKeys()
        {
            StringAssert.StartsWith("C ", ControlNames.Camera);
            StringAssert.StartsWith("B ", ControlNames.LookBack);
        }
    }
}
