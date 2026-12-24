using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>The riders of the street rules: their own skeleton and moves, at twice the size.</summary>
    public class StreetRiderTests
    {
        static readonly TrackDefinition Alleys = TrackLibrary.BackAlleys();
        static readonly TuningSet Street = TuningSet.Street();

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static RiderState Riding(float speed = 20f) =>
            new RiderState { S = 20f, Speed = speed, FinishTick = -1, Trick = TrickAttempt.None };

        static RiderPose Pick(RiderState r, int stumbles = 1, RiderShove shove = default) =>
            RiderPoseMath.Pick(in r, in r, 1f, TrickCatalog.Default, Alleys, stumbles, shove);

        RiderView Make(TrackDefinition track, int outfit = 0, bool night = false, int colours = 0)
        {
            var view = _made.Add(new GameObject("Rider")).AddComponent<RiderView>();
            view.Init(track, new RiderEntry
            {
                Name = "rider", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 }, Look = RiderLook.Whole(outfit, colours)
            }, 0, night);
            return view;
        }

        static Bounds Drawn(Renderer renderer) => renderer.bounds;

        [TestCase(1, RiderClip.StumbleRight)]
        [TestCase(-1, RiderClip.StumbleLeft)]
        public void Ice_ThrowsTheRidersArmsOut(int side, RiderClip expected)
        {
            var r = new RiderState { Speed = 24f, IceTimer = Street.IceSeconds, IceSide = (sbyte)side, Trick = TrickAttempt.None };
            var pose = RiderPoseMath.Pick(in r, in r, 1f, TrickCatalog.Default, TrackLibrary.BackAlleys());
            Assert.AreEqual(expected, pose.Clip);
            Assert.That(pose.Time01, Is.InRange(0.2f, 0.6f));
        }

        [Test]
        public void Library_HasFourStreetRiders_BesideTheOthers()
        {
            var art = ArtLibrary.Load();
            CollectionAssert.AreEqual(new[] { "outfit-street-orange", "outfit-street-blue", "outfit-street-green", "outfit-street-white" },
                art.StreetOutfits.Select(outfit => outfit.Id));
            for (var i = 0; i < art.StreetOutfits.Count; i++)
            {
                var outfit = art.Outfit(i, RidingRules.Street);
                Assert.AreEqual(ArtLibrary.StreetRig, outfit.Rig);
                Assert.IsNotNull(outfit.Model.transform.Find(outfit.Rig), outfit.Id);
                Assert.AreEqual(art.StreetOutfits[i].Id, outfit.Id);
            }
            foreach (var outfit in art.Outfits) Assert.AreEqual(ArtLibrary.ClassicRig, outfit.Rig, outfit.Id);
        }

        [Test]
        public void EveryStreetRider_HasASecondSetOfColours()
        {
            var art = ArtLibrary.Load();
            foreach (var outfit in art.StreetOutfits)
            {
                Assert.AreEqual(2, outfit.Colours.Length, outfit.Id);
                Assert.AreEqual(outfit.MainColor, outfit.Colours[0].MainColor, outfit.Id);
                foreach (var colours in outfit.Colours)
                {
                    Assert.IsNotEmpty(colours.DisplayName, outfit.Id);
                    Assert.IsNotNull(colours.Picture, outfit.Id);
                }
            }
            CollectionAssert.AllItemsAreUnique(art.StreetOutfits.SelectMany(outfit => outfit.Colours).Select(c => c.MainColor));
        }

        [Test]
        public void SecondColours_AreOnTheRider_AndNotOnTheBoard([Values] bool night, [Values(1, 2, 3)] int outfit)
        {
            var art = ArtLibrary.Load();
            var pictures = new List<Texture>();
            for (var colours = 0; colours < 2; colours++)
            {
                var view = Make(Alleys, outfit, night, colours);
                var worn = view.GetComponentsInChildren<SkinnedMeshRenderer>().Where(skin => skin.name != "Head").ToArray();
                Assert.AreEqual(3, worn.Length);
                foreach (var material in worn.SelectMany(skin => skin.sharedMaterials))
                {
                    Assert.AreSame(art.StreetOutfits[outfit].Colours[colours].Picture, material.mainTexture);
                    if (night) Assert.AreSame(material.mainTexture, material.GetTexture("_EmissionMap"));
                }
                Assert.AreEqual(art.StreetOutfits[outfit].Colours[colours].MainColor, view.BodyColor);
                var board = view.Model.Board.GetComponentsInChildren<Renderer>().Single(part => part.name == "board-allround");
                Assert.IsNotNull(board.sharedMaterial.mainTexture);
                pictures.Add(board.sharedMaterial.mainTexture);
            }
            Assert.AreSame(pictures[0], pictures[1]);
            Assert.AreSame(art.StreetOutfits[outfit].Colours[0].Picture, art.StreetOutfits[outfit].Model
                .GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.mainTexture, "the model's own is as it was");
        }

        /// <summary>Whoever rides it, in whichever colours: the board lights up in theirs.</summary>
        [Test]
        public void Board_GlowsInTheWornColour([Values] bool night, [Values(0, 1, 2, 3)] int outfit, [Values(0, 1)] int colours)
        {
            var worn = ArtLibrary.Load().StreetOutfits[outfit].Colours[colours].MainColor;
            var view = Make(Alleys, outfit, night, colours);
            var glow = view.Model.Board.GetComponentsInChildren<Renderer>().Single(part => part.name == RiderModel.GlowPart);
            var colour = glow.sharedMaterial.color;
            // A material keeps its colour a hair off.
            for (var channel = 0; channel < 3; channel++) Assert.AreEqual(view.GlowColor[channel], colour[channel], 0.005f);
            Color.RGBToHSV(colour, out _, out var strong, out var bright);
            Assert.Greater(strong, 0.25f, "never plain white");
            Assert.Greater(bright, 0.75f);
            Color.RGBToHSV(worn, out _, out var wornStrong, out _);
            if (wornStrong > 0.25f)
                for (var channel = 0; channel < 3; channel++) Assert.AreEqual(worn[channel], colour[channel], 0.005f);
            // Next to its own colour: green light is darker than orange, and just as lit.
            var light = ViewTestObjects.MaxChannel(glow.sharedMaterial.GetColor("_EmissionColor")) / ViewTestObjects.MaxChannel(colour);
            Assert.That(light, night ? Is.InRange(1f, 1.2f) : Is.InRange(0.3f, 0.5f));
        }

        [Test]
        public void EveryMove_HasItsOwnClip_ForTheStreetRiders()
        {
            var art = ArtLibrary.Load();
            var clips = new List<AnimationClip>();
            for (var i = 0; i < art.StreetOutfits.Count; i++)
            {
                var rig = art.Outfit(i, RidingRules.Street).Model.transform.Find(ArtLibrary.StreetRig);
                foreach (RiderClip clip in Enum.GetValues(typeof(RiderClip)))
                {
                    var animation = art.Clip(clip, ArtLibrary.StreetRig);
                    if (i == 0) clips.Add(animation);
                    foreach (var path in AnimationUtility.GetCurveBindings(animation).Select(b => b.path).Distinct())
                        Assert.IsNotNull(rig.Find(path), $"{clip}: {path}");
                }
            }
            CollectionAssert.AllItemsAreUnique(clips);
        }

        [TestCase(RiderClip.DriftLeft, RiderClip.LeanLeft)]
        [TestCase(RiderClip.DriftRight, RiderClip.LeanRight)]
        [TestCase(RiderClip.StumbleLeft, RiderClip.Wobble)]
        [TestCase(RiderClip.StumbleRight, RiderClip.Wobble)]
        [TestCase(RiderClip.Fall, RiderClip.Crash)]
        [TestCase(RiderClip.GetUp, RiderClip.Crouch)]
        [TestCase(RiderClip.ShoveLeft, RiderClip.LeanLeft)]
        [TestCase(RiderClip.ShoveRight, RiderClip.LeanRight)]
        [TestCase(RiderClip.Stand, RiderClip.MenuIdle)]
        public void OldRiders_UseTheNearestOldClip(RiderClip clip, RiderClip expected) =>
            Assert.AreSame(ArtLibrary.Load().Clip(expected), ArtLibrary.Load().Clip(clip));

        [TestCase(1, RiderClip.DriftRight)]
        [TestCase(-1, RiderClip.DriftLeft)]
        public void Pick_Drift(int side, RiderClip expected)
        {
            var r = Riding();
            r.DriftSide = (sbyte)side;
            r.BoostActiveTimer = 1f;
            Assert.AreEqual(expected, Pick(r).Clip);
            Assert.IsTrue(Pick(r).Loops);
        }

        [TestCase(1, RiderClip.StumbleRight)]
        [TestCase(-1, RiderClip.StumbleLeft)]
        public void Pick_Stumble_RunsWithTheTimer(int side, RiderClip expected)
        {
            var r = Riding();
            r.DriftSide = 1;
            r.StumbleTimer = Street.StumbleSeconds * 0.25f;
            var pose = Pick(r, side);
            Assert.AreEqual(expected, pose.Clip);
            Assert.IsFalse(pose.Loops);
            Assert.AreEqual(0.75f, pose.Time01, 1e-4f);
        }

        [Test]
        public void Pick_Fall_ThenGetUp()
        {
            var r = Riding(4f);
            r.StumbleTimer = 0.3f;
            r.CrashTimer = Street.CrashSeconds;
            Assert.AreEqual(RiderClip.Fall, Pick(r).Clip);
            Assert.AreEqual(0f, Pick(r).Time01, 1e-4f);

            r.CrashTimer = Street.CrashSeconds * RiderPoseMath.GetUpShare + 0.01f;
            Assert.AreEqual(RiderClip.Fall, Pick(r).Clip);
            Assert.Greater(Pick(r).Time01, 0.95f);

            r.CrashTimer = Street.CrashSeconds * RiderPoseMath.GetUpShare - 0.01f;
            Assert.AreEqual(RiderClip.GetUp, Pick(r).Clip);
            Assert.Less(Pick(r).Time01, 0.05f);
            r.CrashTimer = 0.001f;
            Assert.Greater(Pick(r).Time01, 0.95f);
        }

        /// <summary>Balance makes falls and stumbles shorter: the whole move is shown, only faster.</summary>
        [Test]
        public void Pick_ShorterFallAndStumble_AreStillWhole()
        {
            var r = Riding(4f);
            r.Balance = 1f;
            var falls = HitRules.FallSeconds(in r, Street);
            r.CrashTimer = falls;
            Assert.AreEqual(RiderClip.Fall, Pick(r).Clip);
            Assert.AreEqual(0f, Pick(r).Time01, 1e-4f);
            r.CrashTimer = falls * RiderPoseMath.GetUpShare + 0.001f;
            Assert.AreEqual(RiderClip.Fall, Pick(r).Clip);
            Assert.Greater(Pick(r).Time01, 0.95f);
            r.CrashTimer = falls * RiderPoseMath.GetUpShare - 0.001f;
            Assert.AreEqual(RiderClip.GetUp, Pick(r).Clip);
            Assert.Less(Pick(r).Time01, 0.05f);

            r.CrashTimer = 0f;
            r.StumbleTimer = HitRules.StumbleSeconds(in r, Street);
            Assert.AreEqual(0f, Pick(r).Time01, 1e-4f);
        }

        [TestCase(1, RiderClip.ShoveRight)]
        [TestCase(-1, RiderClip.ShoveLeft)]
        public void Pick_Shove_ButHitsComeFirst(int side, RiderClip expected)
        {
            var shove = new RiderShove(side, 0.5f);
            var r = Riding();
            r.DriftSide = 1;
            Assert.AreEqual(expected, Pick(r, 1, shove).Clip);
            Assert.AreEqual(0.5f, Pick(r, 1, shove).Time01);
            r.StumbleTimer = 0.2f;
            Assert.AreEqual(RiderClip.StumbleRight, Pick(r, 1, shove).Clip);
        }

        [Test]
        public void Rider_IsTwiceAsBig_AndTheClassicOnesAreNot()
        {
            Assert.AreEqual(2f, Alleys.RiderScale);
            Assert.AreEqual(1f, TrackLibrary.SkyPark().RiderScale);

            float BoardLength(TrackDefinition track)
            {
                var view = Make(track);
                var r = Riding();
                view.Render(in r, in r, 1f);
                view.transform.rotation = Quaternion.identity;
                return view.Model.Board.GetComponentInChildren<Renderer>().bounds.size.z;
            }
            Assert.AreEqual(2f, BoardLength(Alleys) / BoardLength(TrackLibrary.SkyPark()), 0.05f);
        }

        [Test]
        public void BigBoard_HoversOverTheRoad()
        {
            var view = Make(Alleys);
            var r = Riding();
            view.Render(in r, in r, 1f);
            var board = Drawn(view.Model.Board.GetComponentInChildren<Renderer>());
            Assert.Greater(board.min.y, view.RoadPoint.y - 0.05f);
            Assert.Less(board.min.y, view.RoadPoint.y + 0.6f);
            Assert.AreEqual(2f * RiderView.RideHeight, view.transform.position.y - view.RoadPoint.y, 0.02f);
        }

        [Test]
        public void OwnRing_GoesRoundTheBigBoard()
        {
            var view = Make(Alleys);
            var r = Riding();
            view.Render(in r, in r, 1f);
            var effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            effects.Init(Alleys, new[] { view }, false, 0);
            Assert.AreEqual(2f, effects.OwnRing.localScale.x);
        }

        [Test]
        public void Trails_AreAsWideAsTheBoard()
        {
            Assert.AreEqual(2f * Make(TrackLibrary.SkyPark()).Exhaust.startWidth, Make(Alleys).Exhaust.startWidth, 1e-4f);
            Assert.AreEqual(2f * Make(TrackLibrary.SkyPark(), night: true).Trail.startWidth,
                Make(Alleys, night: true).Trail.startWidth, 1e-4f);
        }

        [Test]
        public void Board_PointsWhereTheNoseDoes()
        {
            var view = Make(Alleys);
            var r = Riding();
            r.Heading = 0.1f;
            r.Slip = 0.5f;
            view.Render(in r, in r, 1f);
            var frame = Alleys.SampleRider(0, r.S);
            var expected = SimToUnity.ToUnity(frame.Forward) * Mathf.Cos(0.6f) + SimToUnity.ToUnity(frame.Right) * Mathf.Sin(0.6f);
            Assert.Less(Vector3.Angle(expected, view.transform.forward), 0.1f);
        }

        [Test]
        public void Fall_IsTheClip_NotATumble()
        {
            var view = Make(Alleys);
            var r = Riding(4f);
            r.CrashTimer = 0.7f;
            view.Render(in r, in r, 1f);
            Assert.AreEqual(Quaternion.identity, view.Pose.localRotation);
            Assert.AreEqual(RiderClip.Fall, view.Showing.Clip);
        }

        [Test]
        public void Stumble_KeepsToTheSideItBeganOn()
        {
            var view = Make(Alleys);
            var r = Riding();
            r.Lateral = 3f;
            r.StumbleTimer = 0.4f;
            view.Render(in r, in r, 1f, 0.02f);
            Assert.AreEqual(RiderClip.StumbleRight, view.Showing.Clip, "over towards the wall it hit");
            r.Lateral = -1f;
            r.StumbleTimer = 0.2f;
            view.Render(in r, in r, 1f, 0.02f);
            Assert.AreEqual(RiderClip.StumbleRight, view.Showing.Clip);

            r.StumbleTimer = 0f;
            view.Render(in r, in r, 1f, 0.02f);
            r.StumbleTimer = 0.4f;
            r.ShovedTimer = 0.6f;
            r.Lateral = 3f;
            r.LateralVelocity = -4f;
            view.Render(in r, in r, 1f, 0.02f);
            Assert.AreEqual(RiderClip.StumbleLeft, view.Showing.Clip, "the way it was shoved");
        }

        [Test]
        public void ShoveEvent_ThrowsTheShoversArmsAtTheOther()
        {
            var views = new[] { Make(Alleys), Make(Alleys, 1) };
            var shover = Riding();
            shover.Lateral = -1f;
            var other = Riding();
            other.Lateral = 1f;
            views[0].Render(in other, in other, 1f);
            views[1].Render(in shover, in shover, 1f);
            var effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            effects.Init(Alleys, views, false);
            effects.OnEvents(new[] { new SimEvent(SimEventType.Shoved, 0, 1) });

            views[1].Render(in shover, in shover, 1f, 0.05f);
            Assert.AreEqual(RiderClip.ShoveRight, views[1].Showing.Clip);
            views[0].Render(in other, in other, 1f, 0.05f);
            Assert.AreEqual(RiderClip.Ride, views[0].Showing.Clip);
            for (var i = 0; i < 10; i++) views[1].Render(in shover, in shover, 1f, 0.05f);
            Assert.AreEqual(RiderClip.Ride, views[1].Showing.Clip);
        }

        [TestCase(RiderClip.DriftLeft, "RightHand", -1f)]
        [TestCase(RiderClip.DriftRight, "LeftHand", 1f)]
        public void Drift_HasAHandLowOverTheRoad_OnTheInside(RiderClip clip, string hand, float side)
        {
            var model = RiderModel.Create(_made.Add(new GameObject("Place")).transform, ArtLibrary.Load(), RiderLook.Whole(0), "allround",
                RidingRules.Street);
            var pose = new RiderPose(clip, 0f, 0f, true);
            for (var i = 0; i < 30; i++) model.Show(in pose, 0.02f);
            var at = model.GetComponentsInChildren<Transform>().Single(bone => bone.name.EndsWith(hand)).position;
            Assert.Less(at.y + RiderView.DeckHeight, 0.6f, "metres over the road for a rider of 1.8 m");
            Assert.Greater(at.x * side, 0.3f);
        }
    }
}
