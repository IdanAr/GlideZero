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
using UnityEngine;
using UnityEngine.UIElements;
using Tab = GlideZero.Game.UI.Tab;

namespace GlideZero.Game.Tests
{
    /// <summary>What the Rider tab and its shop say and do, without a window.</summary>
    public class RiderTabTests
    {
        static readonly PieceCatalog Pieces = PieceCatalog.Default;

        string _directory;
        Locker _locker;
        GameFlow _flow;
        Hub _hub;
        RiderTab _tab;
        float _now;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-tab-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _locker = new Locker(null, Pieces);
            var medals = new MedalStore(Path.Combine(_directory, "medals.json"));
            _flow = new GameFlow(medals, EquippedSet.Load(null, _locker));
            _hub = new Hub(_flow, TrackLibrary.All, medals, ArtLibrary.Load(), new SoundSettings(Path.Combine(_directory, "sound.json")), null);
            _tab = _hub.Rider;
            _now = 100f;
            _tab.Clock = () => _now;
            _hub.Show(Tab.Rider);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        static bool IsShown(VisualElement part)
        {
            for (var at = part; at != null; at = at.parent)
                if (at.style.display == DisplayStyle.None) return false;
            return true;
        }

        static string[] Texts(VisualElement part) =>
            part.Query<TextElement>().Where(IsShown).ToList().Select(text => text.text).Where(text => text != "").ToArray();

        string[] Rows() => _tab.Root.Query<Button>(className: "piece").Where(IsShown).ToList()
            .Where(button => _tab.List.Contains(button)).Select(button => Texts(button)[0]).ToArray();

        static Piece PieceOf(string set, Slot slot) => Pieces.Set(set).Pieces[(int)slot];

        [Test]
        public void SixLines_NameWhatIsWorn()
        {
            _locker.EarnRace(400);
            _locker.TryBuy(PieceOf("slipstream", Slot.Top));
            _flow.Equipped.Wear(PieceOf("slipstream", Slot.Top), 1);
            _flow.Equipped.Ride(Boards.Carver);
            StringAssert.Contains("On Sky Park you ride as its old rider.", string.Join("|", Texts(_tab.Root)));
            void Says(RiderLine line, params string[] texts) => CollectionAssert.AreEqual(texts, Texts(_tab.LineButton(line)), line.ToString());
            Says(RiderLine.Head, "Kei", "Head, looks only");
            Says(RiderLine.Top, "Slipstream jacket", "Top, Speed +5");
            Says(RiderLine.Legs, "Kickstart trousers", "Trousers, Acceleration +5");
            Says(RiderLine.Shoes, "Kickstart shoes", "Shoes, Acceleration +5");
            Says(RiderLine.Board, "Carver", "Board");
            Says(RiderLine.Tricks, "Grab, Spin, Kickflip, Backflip", "Tricks");
            _flow.Equipped.ToggleTrick(1);
            Says(RiderLine.Tricks, "Grab, Kickflip, Backflip", "Tricks, 3 of 4 picked");
        }

        [Test]
        public void ALine_OpensItsList_AndOnlyClothesHaveAShop()
        {
            Assert.AreEqual(RiderLine.Top, _tab.Line, "at first");
            Assert.AreSame(_tab.LineButton(RiderLine.Top), _hub.Default);
            foreach (var (line, rows) in new[] { (RiderLine.Head, 4), (RiderLine.Top, 1), (RiderLine.Legs, 1), (RiderLine.Shoes, 1), (RiderLine.Board, 3) })
            {
                _tab.Open(line);
                Assert.AreEqual(rows, Rows().Length, line.ToString());
                var clothes = line == RiderLine.Top || line == RiderLine.Legs || line == RiderLine.Shoes;
                Assert.AreEqual(clothes, IsShown(_tab.ShopButton), line.ToString());
                Assert.AreEqual(line == RiderLine.Top || line == RiderLine.Legs, IsShown(_tab.ColourButton(0)), $"{line}: the shoes look the same in both");
                Assert.AreSame(_tab.RowButton(0), _hub.Default, "what is chosen now is selected");
                foreach (RiderLine other in Enum.GetValues(typeof(RiderLine)))
                    Assert.AreEqual(other == line, _tab.LineButton(other).ClassListContains("picked"), $"{line} {other}");
            }
            _tab.Open(RiderLine.Tricks);
            Assert.AreEqual(8, Enumerable.Range(0, 8).Count(trick => IsShown(_tab.TrickButton(trick))));
            Assert.IsEmpty(Rows());
        }

        [Test]
        public void Heads_AndBoards_AreChosenWithOnePress()
        {
            _tab.Open(RiderLine.Head);
            _tab.Press(2);
            Assert.AreEqual(2, _flow.Equipped.HeadIndex);
            Assert.IsTrue(_tab.RowButton(2).ClassListContains("picked"));
            Assert.AreEqual(PieceOf("kickstart", Slot.Top), _flow.Equipped.Piece(Slot.Top), "the clothes stay");
            _tab.Open(RiderLine.Board);
            _tab.Press(1);
            Assert.AreEqual(Boards.All[1], _flow.Equipped.Board);
            Assert.IsTrue(_tab.RowButton(1).ClassListContains("picked"));
        }

        [Test]
        public void Tricks_ShowTheirKeys()
        {
            _tab.Open(RiderLine.Tricks);
            for (var i = 0; i < _flow.Tricks.All.Count; i++)
            {
                var key = _flow.Equipped.Tricks.ToList().IndexOf(i);
                CollectionAssert.Contains(Texts(_tab.TrickButton(i)), _flow.Tricks[i].Name);
                Assert.AreEqual(key >= 0, _tab.TrickButton(i).ClassListContains("picked"));
                if (key >= 0) CollectionAssert.Contains(Texts(_tab.TrickButton(i)), ControlNames.Tricks[key]);
            }
        }

        [Test]
        public void WithThreeTricks_ItOpensOnTheFirstFreeOne()
        {
            _flow.Equipped.ToggleTrick(0);
            _hub.Show(Tab.Play);
            _hub.Show(Tab.Rider);
            Assert.AreEqual(RiderLine.Tricks, _tab.Line);
            Assert.AreSame(_tab.TrickButton(0), _hub.Default);
        }

        [Test]
        public void Yours_AndTheShop_ShareThePieces()
        {
            foreach (var line in new[] { RiderLine.Top, RiderLine.Legs, RiderLine.Shoes })
            {
                var slot = (Slot)(line - RiderLine.Top);
                _tab.Open(line);
                CollectionAssert.AreEqual(new[] { PieceOf("kickstart", slot).Name }, Rows());
                CollectionAssert.AreEqual(new[] { PieceOf("kickstart", slot).Name, "Acceleration +5", "Worn" }, Texts(_tab.RowButton(0)));
                Assert.AreEqual("Yours, 1", _tab.YoursButton.text);
                Assert.AreEqual("Shop, 3", _tab.ShopButton.text);
                _tab.OpenShop(true);
                CollectionAssert.AreEqual(Pieces.All.Where(piece => piece.Slot == slot && piece.Set.Id != "kickstart").Select(piece => piece.Name), Rows());
                CollectionAssert.AreEqual(new[] { PieceOf("slipstream", slot).Name, "Speed +5", slot == Slot.Top ? "400" : "300" }, Texts(_tab.RowButton(0)));
                var colours = _tab.RowButton(0).Query(className: "dab").Where(IsShown).ToList();
                if (slot == Slot.Legs) Assert.IsEmpty(colours, "they are white in both");
                else CollectionAssert.AreEqual(ArtLibrary.Load().Outfit(1, RidingRules.Street).Colours.Select(way => way.MainColor),
                    colours.Select(dab => dab.style.backgroundColor.value), "it says which colours it comes in");
            }
        }

        [Test]
        public void EveryPieceHeadAndBoard_HasItsPicture()
        {
            var art = ArtLibrary.Load();
            foreach (var piece in Pieces.All)
                for (var colours = 0; colours < 2; colours++) Assert.IsNotNull(PartPictures.Show(art, piece, colours));
            foreach (var (piece, colours) in new[] { ("slipstream-top", 2), ("kickstart-legs", 2), ("switchback-shoes", 2), ("counterweight-shoes", 1), ("slipstream-legs", 1) })
                Assert.AreEqual(colours, PartPictures.Colours(art, Pieces.Find(piece)), piece);
            foreach (var outfit in art.StreetOutfits) Assert.IsNotNull(art.Picture(PartPictures.Head(outfit.Id)));
            foreach (var board in Boards.All) Assert.IsNotNull(art.Picture(PartPictures.Board(board.Id)));
        }

        [Test]
        public void OwnedPieces_AndColours_AreWornWithOnePress()
        {
            _locker.EarnRace(400);
            _locker.TryBuy(PieceOf("slipstream", Slot.Top));
            _tab.Open(RiderLine.Top);
            CollectionAssert.AreEqual(new[] { "Slipstream jacket", "Kickstart jacket" }, Rows());
            _tab.Press(0);
            _tab.ChooseColours(1);
            Assert.AreEqual((PieceOf("slipstream", Slot.Top), 1), (_flow.Equipped.Piece(Slot.Top), _flow.Equipped.Colours(Slot.Top)));
            Assert.IsTrue(_tab.ColourButton(1).ClassListContains("picked"));
            CollectionAssert.AreEqual(new[] { ArtLibrary.Load().Outfit(1, RidingRules.Street).Colours[1].DisplayName }, Texts(_tab.ColourButton(1)));
            Assert.AreEqual(0, _flow.Equipped.Colours(Slot.Legs), "the others keep theirs");
        }

        [Test]
        public void TheShop_TriesOnWhatIsPressed_AndSaysSo()
        {
            _tab.Open(RiderLine.Top);
            Assert.IsFalse(IsShown(_tab.TryingNote));
            _tab.OpenShop(true);
            Assert.AreEqual(PieceOf("slipstream", Slot.Top), _tab.Trying, "the first at once");
            Assert.IsTrue(IsShown(_tab.TryingNote));
            CollectionAssert.AreEqual(new[] { "TRYING ON, NOT YOURS YET" }, Texts(_tab.TryingNote.parent).Where(text => text.StartsWith("TRYING")));
            _tab.Press(1);
            Assert.AreEqual(_flow.Equipped.LookWith(PieceOf("switchback", Slot.Top), 0), _tab.Look);
            Assert.AreEqual(PieceOf("kickstart", Slot.Top), _flow.Equipped.Piece(Slot.Top), "nothing is worn yet");
            CollectionAssert.Contains(Texts(_tab.Root), "IF YOU WEAR IT");
        }

        [Test]
        public void LeavingInAnyWay_TakesItOff()
        {
            foreach (var (name, leave) in new (string, Action)[]
            {
                ("another line", () => _tab.Open(RiderLine.Shoes)), ("the same line", () => _tab.Open(RiderLine.Top)),
                ("yours", () => _tab.OpenShop(false)), ("back", () => _hub.GoBack()), ("another tab", () => _hub.Next()),
                ("the menu comes up again", () => _hub.Show(Tab.Play)), ("the tab again", () => _hub.Show(Tab.Rider)),
            })
            {
                _hub.Show(Tab.Rider);
                _tab.Open(RiderLine.Top);
                _tab.OpenShop(true);
                Assert.IsNotNull(_tab.Trying, name);
                leave();
                Assert.IsNull(_tab.Trying, name);
                Assert.IsFalse(IsShown(_tab.TryingNote), name);
                Assert.AreEqual(_flow.Equipped.Look, _tab.Look, name);
            }
        }

        [Test]
        public void ARaceStartedMeanwhile_HasOnlyWhatIsOwned()
        {
            _tab.OpenShop(true);
            Assert.IsNotNull(_tab.Trying);
            var own = _flow.Start(1).Riders[0];
            Assert.AreEqual(RiderLook.Whole(0), own.Look);
            Assert.AreEqual(1f / 3f, own.Stats.Acceleration, 1e-5f);
            Assert.AreEqual(0f, own.Stats.TopSpeed);
        }

        [Test]
        public void GoBack_StepsOutOneByOne()
        {
            _locker.EarnRace(400);
            _tab.OpenShop(true);
            _tab.PressBuy();
            Assert.IsTrue(_tab.Asking);
            _hub.GoBack();
            Assert.IsFalse(_tab.Asking);
            Assert.IsTrue(_tab.InShop);
            _hub.GoBack();
            Assert.IsFalse(_tab.InShop);
            Assert.AreEqual(Tab.Rider, _hub.Open);
            _hub.GoBack();
            Assert.AreEqual(Tab.Play, _hub.Open);
        }

        [Test]
        public void Buying_AsksFirst_ThenWearsIt()
        {
            _locker.EarnRace(520);
            _tab.OpenShop(true);
            Assert.AreEqual("BUY FOR 400", _tab.BuyButton.text);
            Assert.AreEqual("Leaves you 120 coins", _tab.BuyNote);
            _tab.PressBuy();
            Assert.AreEqual(520, _locker.Coins, "the first press only asks");
            Assert.AreEqual("YES, BUY IT", _tab.BuyButton.text);
            Assert.AreEqual("Buy for 400? Leaves you 120 coins", _tab.BuyNote);
            _now += 0.3f;
            _tab.PressBuy();
            var piece = PieceOf("slipstream", Slot.Top);
            Assert.AreEqual(120, _locker.Coins);
            Assert.IsTrue(_locker.Owns(piece));
            Assert.AreEqual((piece, 0), (_flow.Equipped.Piece(Slot.Top), _flow.Equipped.Colours(Slot.Top)));
            Assert.IsNull(_tab.Trying);
            Assert.IsFalse(_tab.InShop, "it is among the player's own now");
            CollectionAssert.AreEqual(new[] { "Slipstream jacket", "Kickstart jacket" }, Rows());
            Assert.AreSame(_tab.RowButton(0), _hub.Default);
            CollectionAssert.Contains(Texts(_hub.CoinsLabel), "120");
        }

        [Test]
        public void ADoubleClick_BuysNothing_AndTwoPressesOfYesBuyOnce()
        {
            _locker.EarnRace(5000);
            _tab.OpenShop(true);
            _tab.PressBuy();
            _tab.PressBuy();
            _now += 0.1f;
            _tab.PressBuy();
            Assert.AreEqual(5000, _locker.Coins);
            Assert.IsTrue(_tab.Asking);
            _now += 1f;
            _tab.PressBuy();
            _tab.PressBuy();
            _now += 1f;
            _tab.PressBuy();
            Assert.AreEqual(4600, _locker.Coins);
        }

        [Test]
        public void ChoosingAnything_TakesTheQuestionBack()
        {
            _locker.EarnRace(5000);
            foreach (var (name, move) in new (string, Action)[]
                { ("another piece", () => _tab.Press(1)), ("the shop again", () => _tab.OpenShop(true)), ("moving away", () => _tab.StopAsking()) })
            {
                _tab.OpenShop(true);
                _tab.PressBuy();
                Assert.IsTrue(_tab.Asking, name);
                move();
                Assert.IsFalse(_tab.Asking, name);
                _now += 1f;
                _tab.PressBuy();
                Assert.AreEqual(5000, _locker.Coins, name + ": it asks again");
            }
        }

        [Test]
        public void PressingTheChosenPieceAgain_LeadsToTheBuyButton()
        {
            _locker.EarnRace(400);
            _tab.OpenShop(true);
            Assert.AreSame(_tab.RowButton(0), _hub.Default);
            _tab.Press(0);
            Assert.AreSame(_tab.BuyButton, _hub.Default);
            Assert.AreEqual(400, _locker.Coins);
            _tab.Press(1);
            Assert.AreSame(_tab.RowButton(1), _hub.Default);
        }

        [Test]
        public void TooFewCoins_SaysHowManyAreMissing()
        {
            _locker.EarnRace(280);
            _tab.OpenShop(true);
            Assert.AreEqual("120 more coins needed", _tab.BuyButton.text);
            Assert.AreEqual("A race pays 50 to 130", _tab.BuyNote);
            _tab.PressBuy();
            Assert.IsFalse(_tab.Asking);
            _locker.EarnRace(119);
            _tab.OpenShop(true);
            Assert.AreEqual("1 more coin needed", _tab.BuyButton.text);
            _locker.EarnRace(1);
            _tab.OpenShop(true);
            Assert.AreEqual("Leaves you 0 coins", _tab.BuyNote);
            _tab.PressBuy();
            _now += 1f;
            _tab.PressBuy();
            Assert.AreEqual(0, _locker.Coins, "exactly enough is enough");
        }

        [Test]
        public void SoldOut_SaysSo()
        {
            _locker.EarnRace(5000);
            foreach (var piece in Pieces.All.Where(piece => piece.Slot == Slot.Shoes)) _locker.TryBuy(piece);
            _tab.Open(RiderLine.Shoes);
            Assert.AreEqual("Yours, 4", _tab.YoursButton.text);
            _tab.OpenShop(true);
            Assert.AreEqual("Shop, 0", _tab.ShopButton.text);
            CollectionAssert.Contains(Texts(_tab.Root), "You own them all");
            Assert.IsNull(_tab.Trying);
            Assert.IsFalse(IsShown(_tab.BuyButton));
            Assert.AreSame(_tab.ShopButton, _hub.Default);
            _tab.PressBuy();
            Assert.AreEqual(4100, _locker.Coins);
        }

        /// <summary>A press can still come in the frame the race begins.</summary>
        [Test]
        public void InARace_NothingCanBePressed()
        {
            _locker.EarnRace(5000);
            _tab.OpenShop(true);
            _tab.PressBuy();
            _now += 1f;
            _flow.Start(1);
            _tab.PressBuy();
            _tab.Press(1);
            _tab.ChooseColours(1);
            Assert.AreEqual(5000, _locker.Coins);
            Assert.AreEqual(RiderLook.Whole(0), _flow.Equipped.Look);
        }

        [Test]
        public void Coins_AreShownInThisTabOnly()
        {
            foreach (var tab in new[] { Tab.Play, Tab.Rider, Tab.Records, Tab.Settings })
            {
                _hub.Show(tab);
                Assert.AreEqual(tab == Tab.Rider, IsShown(_hub.CoinsLabel), tab.ToString());
            }
        }

        [Test]
        public void Bars_ShowTheRider_AndWhatWouldChange()
        {
            string[] Numbers() => _tab.Bars.Root.Query<Label>(className: "stat-number").ToList().Select(label => label.text).ToArray();
            CollectionAssert.AreEqual(new[] { "0", "+15", "0", "0" }, Numbers());
            _tab.OpenShop(true);
            CollectionAssert.AreEqual(new[] { "+5", "+10", "0", "0" }, Numbers());
            CollectionAssert.AreEqual(new[] { "0 to", "+15 to" },
                _tab.Bars.Root.Query<Label>(className: "stat-before").Where(IsShown).ToList().Select(label => label.text));
            _tab.OpenShop(false);
            Assert.IsEmpty(_tab.Bars.Root.Query<Label>(className: "stat-before").Where(IsShown).ToList());
        }

        [Test]
        public void FiftyRows_ScrollWithTheChosenOneInView()
        {
            var list = new RowList(new VisualElement(), 93f, 4);
            list.Show(Enumerable.Range(0, 50).Select(i => new RowList.Row { Name = $"Piece {i}", Under = "Speed +5" }).ToArray());
            Assert.AreEqual(50, list.Count);
            foreach (var row in new[] { 0, 3, 4, 30, 49, 20, 0 })
            {
                list.Reveal(row);
                Assert.LessOrEqual(list.Offset, row * 93f, row.ToString());
                Assert.GreaterOrEqual(list.Offset + 4 * 93f, (row + 1) * 93f, row.ToString());
            }
            list.Reveal(49);
            list.Show(new[] { new RowList.Row { Name = "Only one", Under = "" } });
            Assert.AreEqual((1, 0f), (list.Count, list.Offset), "a shorter list starts at its top");
            Assert.IsFalse(IsShown(list.Button(1)));
        }
    }
}
