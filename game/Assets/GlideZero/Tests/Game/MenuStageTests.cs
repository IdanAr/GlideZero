using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>The rider in the menu: always the equipped one, standing, unless a trick is shown.</summary>
    public class MenuStageTests
    {
        readonly ViewTestObjects _made = new ViewTestObjects();
        MenuStage _stage;
        EquippedSet _set;

        [SetUp]
        public void SetUp()
        {
            var art = ArtLibrary.Load();
            _set = new EquippedSet(null, art.StreetOutfits.Select(outfit => outfit.Id).ToArray(), TrickCatalog.Default);
            _stage = MenuStage.Create(_made.Add(new GameObject("Menu")).transform, art, TrickCatalog.Default, null);
            _stage.Wear(_set);
        }

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        void Run(float seconds)
        {
            for (var left = seconds; left > 0f; left -= 0.05f) _stage.Step(0.05f);
        }

        void AssertStands(string because)
        {
            Assert.IsTrue(_stage.Standing, because);
            Assert.AreEqual(0.8f, _stage.Model.Board.lossyScale.x, 1e-3f, because);
            Assert.Greater(_stage.Model.Board.forward.y, 0.95f, because + ": the board is upright");
            Assert.Greater(_stage.Model.transform.forward.z, 0.999f, because + ": the rider faces the front");
            Assert.AreEqual(_stage.Floor, _stage.Model.transform.position.y, 1e-3f, because);
        }

        [Test]
        public void Rider_IsTheEquippedOne_AfterEveryChoice()
        {
            AssertStands("at first");
            Assert.AreEqual(("allround", RiderLook.Whole(0, 0), RidingRules.Street), _stage.Wearing);
            _set.Wear(_set.Characters[2], 1);
            _stage.Wear(_set);
            Assert.AreEqual(("allround", RiderLook.Whole(2, 1), RidingRules.Street), _stage.Wearing);
            _set.Ride(Boards.Carver);
            _stage.Wear(_set);
            Assert.AreEqual(("carver", RiderLook.Whole(2, 1), RidingRules.Street), _stage.Wearing);
            AssertStands("after both");
            Assert.AreEqual(1, _stage.GetComponentsInChildren<RiderModel>(true).Length);
        }

        [Test]
        public void TheSameChoice_KeepsTheRider()
        {
            var model = _stage.Model;
            _stage.Wear(_set);
            Assert.AreSame(model, _stage.Model);
        }

        [Test]
        public void Standing_TheRiderNeverTurns()
        {
            for (var i = 0; i < 40; i++)
            {
                Run(0.5f);
                AssertStands($"after {i / 2f} s");
            }
        }

        [Test]
        public void Trick_IsDoneOnTheBoard_ThenTheRiderStandsAgain([Values(0, 3, 7)] int trick)
        {
            _stage.ShowTrick(trick);
            var ridden = false;
            var highest = 0f;
            for (var i = 0; i < 100 && !(ridden && _stage.Standing); i++)
            {
                _stage.Step(0.05f);
                ridden |= _stage.Model.Board.lossyScale.x > 0.999f;
                highest = Mathf.Max(highest, _stage.Model.transform.position.y - _stage.Floor);
            }
            Assert.IsTrue(ridden, "stepped on");
            Assert.That(highest, Is.InRange(0.2f, 0.5f));
            Run(0.5f);
            AssertStands("afterwards");
        }

        [Test]
        public void AChoiceInTheMiddleOfATrick_EndsItAtOnce([Values(0.1f, 0.5f, 1.2f, 2f, 2.4f)] float after)
        {
            _stage.ShowTrick(7);
            Run(after);
            _set.Wear(_set.Characters[1], 0);
            _set.Ride(Boards.Rocket);
            _stage.Wear(_set);
            _stage.Step(0.02f);
            Assert.AreEqual(("rocket", RiderLook.Whole(1, 0), RidingRules.Street), _stage.Wearing);
            AssertStands($"after {after} s");
        }

        [Test]
        public void AnotherTrickInTheMiddleOfOne_IsShownInstead()
        {
            _stage.ShowTrick(0);
            Run(1f);
            _stage.ShowTrick(3);
            Assert.AreEqual(3, _stage.Trick);
            Assert.IsFalse(_stage.Standing);
            Assert.AreEqual(1f, _stage.Model.Board.lossyScale.x, 1e-3f, "stays on the board");
            Run(4f);
            AssertStands("afterwards");
            Assert.AreEqual(-1, _stage.Trick);
        }

        [Test]
        public void TheOldRider_StandsOnTheirBoard_AndCanCheer()
        {
            _stage.Wear("rocket", RiderLook.Whole(1, 0), RidingRules.Classic);
            Run(0.5f);
            Assert.AreEqual(("rocket", RiderLook.Whole(1, 0), RidingRules.Classic), _stage.Wearing);
            Assert.AreEqual(1f, _stage.Model.Board.lossyScale.x, 1e-3f);
            Assert.Greater(_stage.Model.transform.position.y, _stage.Floor + 0.1f, "it hovers");
        }

        [Test]
        public void Hair_MovesWhileTheRiderStands()
        {
            Run(1f);
            var loose = _stage.Model.GetComponentsInChildren<Transform>().First(bone => bone.name.StartsWith("Loose_"));
            var least = 360f;
            var most = 0f;
            var start = loose.localRotation;
            for (var i = 0; i < 80; i++)
            {
                _stage.Step(0.05f);
                var angle = Quaternion.Angle(start, loose.localRotation);
                least = Mathf.Min(least, angle);
                most = Mathf.Max(most, angle);
            }
            Assert.That(most - least, Is.InRange(1f, 25f));
        }
    }
}
