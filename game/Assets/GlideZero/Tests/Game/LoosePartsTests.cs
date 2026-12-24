using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GlideZero.Game.Tests
{
    /// <summary>Hair, jacket hem and trouser legs, which swing after the body.</summary>
    public class LoosePartsTests
    {
        const float Frame = 1f / 60f;

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        (LooseParts parts, Transform body, Transform bone) Make()
        {
            var body = _made.Add(new GameObject("Body")).transform;
            var bone = new GameObject("Loose_Test").transform;
            bone.SetParent(body, false);
            return (new LooseParts(body), body, bone);
        }

        static float Bend(Transform bone) => Quaternion.Angle(Quaternion.identity, bone.localRotation);

        [Test]
        public void Still_HangsAsItWasMade()
        {
            var (parts, _, bone) = Make();
            for (var i = 0; i < 30; i++) parts.Step(Frame);
            Assert.AreEqual(0f, Bend(bone), 0.05f);
        }

        [Test]
        public void SetOff_LagsBehind_ThenSettlesWithinASecond()
        {
            var (parts, body, bone) = Make();
            parts.Step(Frame);
            var most = 0f;
            for (var i = 0; i < 6; i++)
            {
                body.position += Vector3.right * (6f * Frame);
                parts.Step(Frame);
                most = Mathf.Max(most, Bend(bone));
                Assert.Less(bone.up.x, 0.01f, "behind the body, not ahead");
            }
            Assert.Greater(most, 5f);
            for (var i = 0; i < 60; i++) parts.Step(Frame);
            Assert.Less(Bend(bone), 2f);
        }

        [Test]
        public void Riding_BlowsBackwards()
        {
            var (parts, body, bone) = Make();
            for (var i = 0; i < 180; i++)
            {
                body.position += Vector3.forward * (24f * Frame);
                parts.Step(Frame);
            }
            Assert.Less(bone.up.z, -0.1f);
        }

        [Test]
        public void NeverBendsPast45Degrees_AndStaysFinite()
        {
            var (parts, body, bone) = Make();
            var random = new System.Random(4);
            foreach (var dt in new[] { Frame, 5f, Frame, 0.0001f, 0.3f, Frame, 5f, 1e-6f, Frame })
                for (var i = 0; i < 10; i++)
                {
                    body.position += new Vector3(random.Next(-40, 40), random.Next(-40, 40), random.Next(-40, 40));
                    body.rotation = Random(random);
                    parts.Step(dt);
                    var bend = Bend(bone);
                    Assert.IsFalse(float.IsNaN(bend) || float.IsInfinity(bend));
                    Assert.LessOrEqual(bend, 45.1f);
                }
        }

        static Quaternion Random(System.Random random) =>
            Quaternion.Euler(random.Next(360), random.Next(360), random.Next(360));

        [Test]
        public void Paused_DoesNotMove()
        {
            var (parts, body, bone) = Make();
            parts.Step(Frame);
            body.position += Vector3.right * 0.2f;
            parts.Step(Frame);
            var bent = bone.localRotation;
            Assert.Greater(Bend(bone), 1f);
            for (var i = 0; i < 20; i++) parts.Step(0f);
            Assert.Less(Quaternion.Angle(bent, bone.localRotation), 0.01f);
        }

        [Test]
        public void TheRidersParts_PointToTheirEnds()
        {
            var art = ArtLibrary.Load();
            for (var i = 0; i < 2; i++)
            {
                var bones = art.Outfit(i, RidingRules.Street).Model.GetComponentsInChildren<Transform>()
                    .Where(bone => bone.name.StartsWith(LooseParts.Prefix)).ToDictionary(bone => bone.name);
                Assert.AreEqual(9, bones.Count);
                Assert.Greater(bones["Loose_HairTop"].up.y, 0.3f);
                foreach (var hanging in new[] { "Loose_HemBack", "Loose_HemLeft", "Loose_TrouserLeft", "Loose_TrouserRight" })
                    Assert.Less(bones[hanging].up.y, -0.5f, hanging);
            }
        }

        [Test]
        public void TheRidersHair_SwingsWhenItSetsOff()
        {
            var place = _made.Add(new GameObject("Place")).transform;
            var model = RiderModel.Create(place, ArtLibrary.Load(), RiderLook.Whole(0), "allround", RidingRules.Street);
            var hair = model.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Loose_HairBack");
            var ride = new RiderPose(RiderClip.Ride, 0f, 0f, true);
            for (var i = 0; i < 30; i++) model.Show(in ride, Frame);
            var before = hair.localRotation;
            for (var i = 0; i < 5; i++)
            {
                place.position += Vector3.right * (10f * Frame);
                model.Show(in ride, Frame);
            }
            Assert.Greater(Quaternion.Angle(before, hair.localRotation), 3f);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var (parts, body, _) = Make();
            parts.Step(Frame);
            Assert.That(() =>
            {
                body.position += Vector3.right * 0.1f;
                parts.Step(Frame);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
