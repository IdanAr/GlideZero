using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Hoverboard.Game.Tests
{
    public class RiderViewTests
    {
        const float RideHeight = 0.5f;

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static RiderEntry Entry(int outfit = 0, BoardDefinition board = null) => new RiderEntry
        {
            Name = "rider",
            Board = board ?? Boards.Allround,
            Loadout = new[] { 0, 1, 2, 3 },
            Outfit = outfit,
        };

        RiderView Make(TrackDefinition track, RiderEntry entry, bool night)
        {
            var view = _made.Add(new GameObject("Rider")).AddComponent<RiderView>();
            view.Init(track, entry, 0, night);
            return view;
        }

        static RiderState At(int pathId, float s, float lateral = 0f, float height = 0f) => new RiderState
        {
            PathId = pathId,
            S = s,
            Lateral = lateral,
            Height = height,
            Speed = 20f,
            FinishTick = -1,
            Trick = TrickAttempt.None,
        };

        static Vector3 Expected(TrackDefinition track, in RiderState r)
        {
            var frame = track.SampleRider(r.PathId, r.S);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * r.Lateral
                + SimToUnity.ToUnity(frame.Up) * (r.Height + RideHeight);
        }

        static void AreClose(Vector3 expected, Vector3 actual, float tolerance = 1e-3f) =>
            Assert.Less(Vector3.Distance(expected, actual), tolerance, $"expected {expected}, got {actual}");

        [Test]
        public void Render_PlacesTheRiderAtItsTrackPosition()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 30f, 2f, 1f);
            view.Render(in r, in r, 1f);
            AreClose(Expected(track, in r), view.transform.position);
        }

        [Test]
        public void Render_HalfAlpha_IsHalfwayAlongTheTrack()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var prev = At(0, 30f, 0f);
            var cur = At(0, 31f, 1f);
            view.Render(in prev, in cur, 0.5f);
            var mid = At(0, 30.5f, 0.5f);
            AreClose(Expected(track, in mid), view.transform.position);
        }

        [Test]
        public void Render_AcrossTheStartLine_ShowsCurWithoutLerping()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var prev = At(0, track.LapLength - 0.2f);
            var cur = At(0, 0.2f);
            view.Render(in prev, in cur, 0.5f);
            AreClose(Expected(track, in cur), view.transform.position);
        }

        [Test]
        public void Render_OntoAShortcut_ShowsCurWithoutLerping()
        {
            var track = TrackLibrary.SkyPark();
            Assume.That(track.Shortcuts.Count, Is.GreaterThan(0));
            var view = Make(track, Entry(), false);
            var prev = At(0, track.Shortcuts[0].EntryS);
            var cur = At(1, 0.3f);
            view.Render(in prev, in cur, 0.5f);
            AreClose(Expected(track, in cur), view.transform.position);
        }

        [Test]
        public void Render_FacesAlongTheTrack_TurnedByTheHeading()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 10f);
            r.Speed = 10f;
            r.Heading = Mathf.PI / 4f;
            view.Render(in r, in r, 1f);

            var frame = track.SampleRider(0, 10f);
            var expected = (SimToUnity.ToUnity(frame.Forward) + SimToUnity.ToUnity(frame.Right)).normalized;
            AreClose(expected, view.transform.forward);
            AreClose(SimToUnity.ToUnity(frame.Forward), view.TrackForward);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Render_Exhaust_EmitsExactlyWhileBoosting(bool night)
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), night);
            var r = At(0, 10f);
            r.Speed = 30f;

            view.Render(in r, in r, 1f);
            Assert.IsFalse(view.Exhaust.emitting, "not boosting");

            r.BoostActiveTimer = 1f;
            view.Render(in r, in r, 1f);
            Assert.IsTrue(view.Exhaust.emitting, "boosting");

            r.BoostActiveTimer = 0f;
            view.Render(in r, in r, 1f);
            Assert.IsFalse(view.Exhaust.emitting, "the boost ran out");
        }

        [Test]
        public void Render_Exhaust_StopsAndClears_WhileRespawning()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 10f);
            r.Speed = 30f;
            r.BoostActiveTimer = 1f;
            view.Render(in r, in r, 1f);
            view.Exhaust.AddPosition(view.transform.position);
            view.Exhaust.AddPosition(view.transform.position + Vector3.forward);
            Assert.Greater(view.Exhaust.positionCount, 0, "a trail to clear");

            // Fallen with boost left: no exhaust from a board being set back down.
            r.RespawnTimer = 1f;
            view.Render(in r, in r, 1f);
            Assert.IsFalse(view.Exhaust.emitting, "not while respawning");
            Assert.AreEqual(0, view.Exhaust.positionCount, "the trail is cleared");

            r.RespawnTimer = 0f;
            view.Render(in r, in r, 1f);
            Assert.IsTrue(view.Exhaust.emitting, "back to boosting once down");
        }

        [Test]
        public void Render_Reversing_StillFacesItsHeading()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 10f);
            r.Speed = -5f;
            r.Heading = 0f;
            r.LateralVelocity = 0f;
            view.Render(in r, in r, 1f);

            var frame = track.SampleRider(0, 10f);
            AreClose(SimToUnity.ToUnity(frame.Forward), view.transform.forward);
        }

        [Test]
        public void Outfits_HaveThreeColourSchemes()
        {
            var track = TrackLibrary.SkyPark();
            var colors = new Color[4];
            for (var outfit = 0; outfit < 4; outfit++)
                colors[outfit] = Make(track, Entry(outfit), false).BodyColor;

            Assert.AreNotEqual(colors[0], colors[1]);
            Assert.AreNotEqual(colors[1], colors[2]);
            Assert.AreNotEqual(colors[0], colors[2]);
            Assert.AreEqual(colors[0], colors[3]);
        }

        [Test]
        public void Boards_EachHaveTheirOwnColour()
        {
            var track = TrackLibrary.SkyPark();
            var allround = Make(track, Entry(0, Boards.Allround), false).BoardColor;
            var rocket = Make(track, Entry(0, Boards.Rocket), false).BoardColor;
            var carver = Make(track, Entry(0, Boards.Carver), false).BoardColor;
            Assert.AreNotEqual(allround, rocket);
            Assert.AreNotEqual(rocket, carver);
            Assert.AreNotEqual(allround, carver);
        }

        [Test]
        public void Night_AddsTrailStripAndLight()
        {
            var track = TrackLibrary.NeonDistrict();
            var view = Make(track, Entry(), true);

            Assert.IsNotNull(view.Trail);
            Assert.AreEqual(0.6f, view.Trail.time, 1e-5f);

            var light = view.GetComponentInChildren<Light>();
            Assert.IsNotNull(light);
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(6f, light.range);
            Assert.AreEqual(2f, light.intensity);

            Assert.IsNotNull(view.Strip);
            var emission = view.Strip.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_EmissionColor");
            Assert.AreEqual(2f, ViewTestObjects.MaxChannel(emission) / ViewTestObjects.MaxChannel(view.BodyColor), 1e-3f);
            Assert.Less(view.Strip.GetComponent<MeshRenderer>().bounds.size.x, 0.25f, "wide, it would glare in a flip");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Rider_IsAnimated_WhenItsArtIsThere(bool night)
        {
            var track = night ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();
            var view = Make(track, Entry(), night);
            Assert.IsNotNull(view.Model);
            Assert.AreEqual(4, view.Pose.GetComponentsInChildren<SkinnedMeshRenderer>().Length);
            Assert.IsNull(view.Pose.Find("Body"), "no stand-in as well");
            if (night) Assert.AreSame(view.Model.Board, view.Strip.parent);
        }

        [Test]
        public void Rider_WithoutItsArt_IsAStandIn()
        {
            var board = new BoardDefinition("not-made-yet", "None", 1f, 1f, 1f, 1f);
            var view = Make(TrackLibrary.NeonDistrict(), Entry(0, board), true);
            Assert.IsNull(view.Model);
            Assert.IsNotNull(view.Pose.Find("Body"));
            Assert.IsNotNull(view.Strip);
        }

        [Test]
        public void Rider_StandsAboveTheRoad()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 30f);
            view.Render(in r, in r, 1f);
            var road = SimToUnity.ToUnity(track.SampleRider(0, 30f).Position).y;
            var lowest = view.Model.Board.GetComponentInChildren<Renderer>().bounds.min.y;
            Assert.That(lowest - road, Is.InRange(0.03f, 0.25f));
        }

        [Test]
        public void Models_AreDarkByDay_AndLitALittleAtNight()
        {
            foreach (var night in new[] { false, true })
            {
                var view = Make(night ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark(), Entry(), night);
                foreach (var part in view.Pose.GetComponentsInChildren<SkinnedMeshRenderer>())
                    Assert.AreEqual(night, part.sharedMaterial.IsKeywordEnabled("_EMISSION"), part.name);
            }
        }

        [Test]
        public void NightTrail_IsTheRidersColour()
        {
            var track = TrackLibrary.NeonDistrict();
            for (var outfit = 0; outfit < 3; outfit++)
            {
                var view = Make(track, Entry(outfit), true);
                Color.RGBToHSV(view.BodyColor.linear, out var body, out _, out _);
                Color.RGBToHSV(view.Trail.sharedMaterial.color.linear, out var trail, out var strength, out _);
                Assert.AreEqual(body, trail, 0.02f, $"outfit {outfit}");
                Assert.Greater(strength, 0.5f, $"outfit {outfit}");
            }
        }

        [Test]
        public void Flips_TurnAroundTheMiddleOfTheBody()
        {
            var view = Make(TrackLibrary.SkyPark(), Entry(), false);
            var backflip = 4;
            Assume.That(TrickCatalog.Default[backflip].Kind, Is.EqualTo(TrickKind.Flip));
            var r = At(0, 10f, 0f, 3f);
            r.Airborne = true;
            r.Trick = new TrickAttempt { Slot = 0, Performing = true, TrickIndex = backflip, Duration = 1f, Elapsed = 0.5f };
            view.Render(in r, in r, 1f);
            Assert.AreEqual(180f, Quaternion.Angle(Quaternion.identity, view.Pose.localRotation), 0.5f);
            Assert.Greater(view.Pose.localPosition.y, 0.5f, "the feet come up instead of the head going into the road");

            r = At(0, 10f);
            view.Render(in r, in r, 1f);
            Assert.AreEqual(Vector3.zero, view.Pose.localPosition);
        }

        [Test]
        public void Day_HasNoNightExtras()
        {
            var view = Make(TrackLibrary.SkyPark(), Entry(), false);
            Assert.IsNull(view.Trail);
            Assert.IsNull(view.GetComponentInChildren<Light>());
            // Only the boost exhaust, which every rider has.
            Assert.AreEqual(1, view.GetComponentsInChildren<TrailRenderer>().Length);
            Assert.AreSame(view.Exhaust, view.GetComponentInChildren<TrailRenderer>());
            Assert.IsNull(view.Strip);
        }

        [Test]
        public void Spin_TurnsThePoseAroundUp_OverTheTricksDuration()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var spin = 1; // TrickCatalog.Default: Spin
            Assume.That(TrickCatalog.Default[spin].Kind, Is.EqualTo(TrickKind.Spin));

            var r = At(0, 10f, 0f, 3f);
            r.Airborne = true;
            r.Trick.Slot = 1;
            r.Trick.Performing = true;
            r.Trick.TrickIndex = spin;
            r.Trick.Duration = TrickCatalog.Default[spin].SmallSeconds;
            r.Trick.Elapsed = r.Trick.Duration / 4f;
            view.Render(in r, in r, 1f);

            var pose = view.Pose;
            Assert.AreEqual(90f, Quaternion.Angle(Quaternion.identity, pose.localRotation), 0.5f);
            AreClose(Vector3.right, pose.localRotation * Vector3.forward, 1e-2f);
        }

        [Test]
        public void Rolling_Backwards_StillFacesForward()
        {
            var track = TrackLibrary.SkyPark();
            var view = Make(track, Entry(), false);
            var r = At(0, 10f);
            r.Speed = -2f;
            view.Render(in r, in r, 1f);
            AreClose(SimToUnity.ToUnity(track.SampleRider(0, 10f).Forward), view.transform.forward);
        }

        [Test]
        public void Render_AllocatesNothing()
        {
            var track = TrackLibrary.NeonDistrict();
            var view = Make(track, Entry(), true);
            var prev = At(0, 30f);
            var cur = At(0, 30.4f, 0.2f);
            cur.Trick.Slot = 0;
            cur.Trick.Performing = true;
            cur.Trick.TrickIndex = 2;
            cur.Trick.Duration = 0.5f;
            cur.Trick.Elapsed = 0.1f;
            view.Render(in prev, in cur, 0.5f);

            Assert.That(() => view.Render(in prev, in cur, 0.5f), Is.Not.AllocatingGCMemory());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Shield_BubbleShowsExactlyWhileTheShieldIsUp(bool night)
        {
            var track = night ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();
            var view = Make(track, Entry(), night);
            var bubble = view.Shield;
            Assert.IsNotNull(bubble);
            Assert.IsFalse(bubble.activeSelf, "hidden before the first render");

            var r = At(0, 10f);
            view.Render(in r, in r, 1f);
            Assert.IsFalse(bubble.activeSelf);

            r.ShieldUp = true;
            r.ShieldTimer = 12f;
            view.Render(in r, in r, 1f);
            Assert.IsTrue(bubble.activeSelf);
            Assert.AreSame(view.transform, bubble.transform.parent, "on the root, so tricks don't turn it");
            var material = bubble.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.Less(material.color.a, 1f);
            Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue);
            Assert.IsTrue(material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));

            // The same bubble every time: shown and hidden, never made again.
            r.ShieldUp = false;
            r.ShieldTimer = 0f;
            view.Render(in r, in r, 1f);
            Assert.IsFalse(bubble.activeSelf);
            r.ShieldUp = true;
            view.Render(in r, in r, 1f);
            Assert.AreSame(bubble, view.Shield);
            Assert.IsTrue(bubble.activeSelf);
            Assert.IsNull(bubble.GetComponent<Collider>());
        }

        [Test]
        public void Shield_TogglingAllocatesNothing()
        {
            var view = Make(TrackLibrary.SkyPark(), Entry(), false);
            var off = At(0, 10f);
            var on = off;
            on.ShieldUp = true;
            view.Render(in on, in on, 1f);
            view.Render(in off, in off, 1f);

            Assert.That(() =>
            {
                view.Render(in on, in on, 1f);
                view.Render(in off, in off, 1f);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void NoTrick_PoseIsUpright()
        {
            var view = Make(TrackLibrary.SkyPark(), Entry(), false);
            var r = At(0, 10f);
            view.Render(in r, in r, 1f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, view.Pose.localRotation), 1e-3f);
        }
    }
}
