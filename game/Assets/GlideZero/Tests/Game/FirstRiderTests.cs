using System;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine.UIElements;
using Tab = GlideZero.Game.UI.Tab;

namespace GlideZero.Game.Tests
{
    /// <summary>The first start: a head and the free set, chosen once.</summary>
    public class FirstRiderTests
    {
        string _directory;
        MedalStore _medals;
        GameFlow _flow;

        string File(string name) => Path.Combine(_directory, name);

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-first-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        Hub Start()
        {
            _medals = new MedalStore(File("medals.json"));
            _flow = new GameFlow(_medals, EquippedSet.Load(File("equipped.json"), new Locker(File("locker.json"), PieceCatalog.Default)));
            return new Hub(_flow, TrackLibrary.All, _medals, ArtLibrary.Load(), new SoundSettings(File("sound.json")), null);
        }

        static bool IsShown(VisualElement part)
        {
            for (var at = part; at != null; at = at.parent)
                if (at.style.display == DisplayStyle.None) return false;
            return true;
        }

        static string AllText(VisualElement part) => string.Join("|",
            part.Query<TextElement>().Where(IsShown).ToList().Select(text => text.text).Where(text => text != ""));

        [Test]
        public void ADamagedFile_IsNoSilentNewStart()
        {
            StringAssert.DoesNotContain("damaged", AllText(Start().First.Root));
            System.IO.File.WriteAllText(File("locker.json"), "{half a fi");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("corrupt"));
            StringAssert.Contains("Your coins and clothes could not be loaded: their file is damaged. It is kept beside the new one.", AllText(Start().First.Root));
        }

        [Test]
        public void ItLiesOverTheMenu_AndNothingSkipsIt()
        {
            var hub = Start();
            var raced = false;
            hub.StartPressed += () => raced = true;
            foreach (var skip in new Action[] { () => { }, hub.GoBack, hub.Next, hub.Previous, () => hub.Show(Tab.Settings), () => hub.Show(Tab.Play) })
            {
                skip();
                Assert.IsTrue(IsShown(hub.First.Root));
                Assert.IsTrue(hub.ShowsRider);
                Assert.IsTrue(hub.First.Root.Contains(hub.Default));
                foreach (var tab in new[] { Tab.Play, Tab.Rider, Tab.Records, Tab.Settings })
                {
                    Assert.IsFalse(IsShown(hub.Page(tab).Root), tab.ToString());
                    Assert.IsFalse(IsShown(hub.TabButton(tab)), tab.ToString());
                }
            }
            Assert.IsFalse(raced);
        }

        [Test]
        public void ANewPlayer_ChoosesAnyHeadAndAnySet()
        {
            var hub = Start();
            var first = hub.First;
            Assert.IsTrue(first.HeadButton(0).ClassListContains("picked"));
            Assert.IsTrue(first.SetButton(1).ClassListContains("picked"), "Kei's own clothes are the Kickstart set");
            StringAssert.Contains("Speed +15", AllText(first.SetButton(0)));
            StringAssert.DoesNotContain("medals", AllText(first.Root).ToLowerInvariant());
            first.ChooseHead(3);
            first.ChooseSet(2);
            Assert.AreEqual(new RiderLook(3, new Worn(2, 0), new Worn(2, 0), new Worn(2, 0)), first.Look);
            Assert.IsFalse(_flow.Locker.Started, "nothing is settled before the button");
            first.Confirm();

            Assert.AreEqual("switchback", _flow.Locker.FreeSet.Id);
            Assert.AreEqual(new RiderLook(3, new Worn(2, 0), new Worn(2, 0), new Worn(2, 0)), _flow.Equipped.Look);
            Assert.IsFalse(IsShown(first.Root));
            Assert.AreEqual(Tab.Play, hub.Open);
            Assert.AreSame(hub.Play.StartButton, hub.Default);
            Assert.IsTrue(IsShown(hub.TabButton(Tab.Rider)));
        }

        [Test]
        public void ItNeverComesBack()
        {
            Start().First.Confirm();
            var hub = Start();
            Assert.IsFalse(IsShown(hub.First.Root));
            hub.First.ChooseSet(3);
            hub.First.Confirm();
            Assert.AreEqual("kickstart", _flow.Locker.FreeSet.Id, "a second press changes nothing");
        }

        /// <summary>The same button is where Start will be, for a finger that presses twice.</summary>
        [Test]
        public void PressingTwice_DoesNotStartARace()
        {
            var hub = Start();
            var now = 50f;
            hub.Clock = () => now;
            var races = 0;
            hub.StartPressed += () => races++;
            hub.First.Confirm();
            now += 0.2f;
            hub.PressStart();
            Assert.AreEqual(0, races);
            now += 1f;
            hub.PressStart();
            Assert.AreEqual(1, races);
        }

        [Test]
        public void AnOldPlayer_KeepsRiderColoursBoardAndTricks_AndIsPaidForMedals()
        {
            System.IO.File.WriteAllText(File("equipped.json"),
                "{\"character\":\"outfit-street-green\",\"colours\":1,\"board\":\"carver\",\"tricks\":[\"spin\",\"tailwhip\",\"superman\"]}");
            new MedalStore(File("medals.json")).Record(TrackLibrary.All[1].RecordId, 1f, Medal.Silver);
            var hub = Start();
            var first = hub.First;
            Assert.IsTrue(first.HeadButton(2).ClassListContains("picked"));
            Assert.IsTrue(first.SetButton(2).ClassListContains("picked"));
            Assert.AreEqual(RiderLook.Whole(2, 1), first.Look);
            StringAssert.Contains("The medals you already have paid 150 coins", AllText(first.Root));
            first.Confirm();
            Assert.AreEqual(RiderLook.Whole(2, 1), _flow.Equipped.Look);
            Assert.AreEqual(Boards.Carver, _flow.Equipped.Board);
            Assert.AreEqual(3, _flow.Equipped.Tricks.Count);
            Assert.AreEqual(150, _flow.Locker.Coins);
        }

        [Test]
        public void AnotherHead_KeepsTheColoursThatWereShown()
        {
            System.IO.File.WriteAllText(File("equipped.json"), "{\"character\":\"outfit-street-green\",\"colours\":1}");
            var hub = Start();
            hub.First.ChooseHead(0);
            var shown = hub.First.Look;
            hub.First.Confirm();
            Assert.AreEqual(shown, _flow.Equipped.Look, "what was on the screen is what is worn");
        }

        [Test]
        public void Bars_ShowTheChosenSet()
        {
            var first = Start().First;
            first.ChooseSet(3);
            CollectionAssert.AreEqual(new[] { "0", "0", "0", "+15" },
                first.Bars.Root.Query<Label>(className: "stat-number").ToList().Select(label => label.text));
        }
    }
}
