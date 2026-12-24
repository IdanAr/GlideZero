using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Tab = GlideZero.Game.UI.Tab;

namespace GlideZero.Game.Tests
{
    /// <summary>What the pages of the menu say, without a window. Pressing them is in the play mode tests.</summary>
    public class HubTests
    {
        static readonly Tab[] Tabs = { Tab.Play, Tab.Rider, Tab.Records, Tab.Settings };

        string _path;
        MedalStore _medals;
        GameFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), $"glidezero-hub-{Guid.NewGuid():N}.json");
            _medals = new MedalStore(_path);
            _flow = new GameFlow(_medals);
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(_path);
            File.Delete(_path + ".sound");
        }

        Hub Make(IReadOnlyList<TrackDefinition> tracks = null) =>
            new Hub(_flow = new GameFlow(_medals, _flow.Equipped), tracks ?? TrackLibrary.All, _medals, ArtLibrary.Load(), new SoundSettings(_path + ".sound"), null);

        static string[] Texts(VisualElement part) =>
            part.Query<TextElement>().Where(IsShown).ToList().Select(text => text.text).Where(text => text != "").ToArray();

        static bool IsShown(VisualElement part)
        {
            for (var at = part; at != null; at = at.parent)
                if (at.style.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>As many tracks as asked for, with the pictures of the real ones.</summary>
        static TrackDefinition[] Many(int count) => TrackListTests.MadeUp(count).Select((like, i) =>
            new TrackDefinition(TrackLibrary.All[i % 3].Id, like.DisplayName, false, like.Main, like.Laps, like.Ramps, like.BoostPads,
                like.ItemBoxes, like.Shortcuts, like.MedalSeconds, like.Obstacles, like.Rules, "made-up-" + i, like.Level, like.World)).ToArray();

        [Test]
        public void NextAndPrevious_GoRoundTheFourTabs()
        {
            var hub = Make();
            Assert.AreEqual(Tab.Play, hub.Open);
            foreach (var expected in new[] { Tab.Rider, Tab.Records, Tab.Settings, Tab.Play })
            {
                hub.Next();
                Assert.AreEqual(expected, hub.Open);
            }
            foreach (var expected in Tabs.Reverse())
            {
                hub.Previous();
                Assert.AreEqual(expected, hub.Open);
            }
        }

        [Test]
        public void OnlyTheOpenTab_IsShownAndMarked_WithAButtonToSelect()
        {
            var hub = Make();
            foreach (var tab in Tabs)
            {
                hub.Show(tab);
                foreach (var other in Tabs)
                {
                    Assert.AreEqual(other == tab, IsShown(hub.Page(other).Root), $"{other} while {tab} is open");
                    Assert.AreEqual(other == tab, hub.TabButton(other).ClassListContains("picked"));
                }
                Assert.IsTrue(hub.Page(tab).Root.Contains(hub.Default) && IsShown(hub.Default), tab.ToString());
            }
        }

        [Test]
        public void GoBack_LeadsToHome_FromEverywhere()
        {
            var hub = Make();
            foreach (var tab in Tabs)
            {
                hub.Show(tab);
                hub.GoBack();
                Assert.AreEqual(Tab.Play, hub.Open, tab.ToString());
                Assert.IsFalse(hub.Play.Picking);
            }
            hub.Play.PickTrack();
            Assert.IsTrue(hub.Play.Picking);
            Assert.AreSame(hub.Play.Picker.TrackButton(_flow.Track), hub.Default);
            hub.GoBack();
            Assert.IsFalse(hub.Play.Picking);
            Assert.AreSame(hub.Play.TrackCard, hub.Default, "where the player left from");
        }

        [Test]
        public void TheBackdrop_IsTheChosenTrack()
        {
            var hub = Make();
            foreach (var track in TrackLibrary.All)
            {
                hub.Play.Choose(track);
                foreach (var tab in Tabs)
                {
                    hub.Show(tab);
                    Assert.AreEqual("blur-" + track.Id, hub.Backdrop);
                }
                hub.Show(Tab.Play);
                hub.Play.PickTrack();
                Assert.AreEqual("backdrop-" + track.Id, hub.Backdrop, "sharp while a track is picked");
                hub.GoBack();
            }
        }

        [Test]
        public void TheRiderIsShown_AtHomeAndInTheirOwnTab()
        {
            var hub = Make();
            Assert.IsTrue(hub.ShowsRider);
            hub.Play.PickTrack();
            Assert.IsFalse(hub.ShowsRider);
            foreach (var tab in Tabs)
            {
                hub.Show(tab);
                Assert.AreEqual(tab == Tab.Play || tab == Tab.Rider, hub.ShowsRider, tab.ToString());
            }
        }

        [Test]
        public void ItOpensOnAStreetTrack_WithASoloRace()
        {
            var hub = Make();
            Assert.AreEqual(("alleys", RaceMode.Solo, BotDifficulty.Normal), (_flow.Track.Id, _flow.Mode, _flow.BotLevel));
            Assert.AreSame(hub.Play.StartButton, hub.Default);
        }

        [Test]
        public void Home_SaysWhatStartWillStart()
        {
            var hub = Make();
            CollectionAssert.IsSubsetOf(new[] { "BACK ALLEYS", "Medium, 3 laps, rivals: Normal" }, Texts(hub.Play.TrackCard));
            hub.Play.Choose(BotDifficulty.Hard);
            CollectionAssert.Contains(Texts(hub.Play.TrackCard), "Medium, 3 laps, rivals: Hard");
            hub.Play.Choose(RaceMode.TimeAttack);
            CollectionAssert.Contains(Texts(hub.Play.TrackCard), "Medium, 3 laps");
            Assert.IsTrue(hub.Play.TimeAttackCard.ClassListContains("picked"));
            Assert.IsFalse(hub.Play.SoloCard.ClassListContains("picked"));
        }

        /// <summary>The one place where the menu shows another rider than the race has.</summary>
        [Test]
        public void OnlySkyPark_SaysOldVersion()
        {
            var hub = Make();
            foreach (var track in hub.Play.Picker.List.All)
            {
                hub.Show(Tab.Play);
                hub.Play.Choose(track);
                var old = track.Rules == RidingRules.Classic;
                Assert.AreEqual(old, Texts(hub.Play.TrackCard).Any(text => text.Contains("old version")), track.Id);
                hub.Play.PickTrack();
                Assert.AreEqual(old, Texts(hub.Play.Picker.TrackButton(track)).Any(text => text.Contains("old version")), track.Id);
            }
        }

        [Test]
        public void Home_ShowsNoPictureTwice()
        {
            var home = Make().Play;
            foreach (var track in home.Picker.List.All)
            {
                home.Choose(track);
                CollectionAssert.AllItemsAreUnique(new[] { home.SoloCard, home.TimeAttackCard, home.TrackCard }
                    .Select(card => card.Q(className: "card-picture").style.backgroundImage.value.texture), track.Id);
            }
        }

        [Test]
        public void Records_AreNoTallerThanTheirTracks()
        {
            var window = Make().Records.Root.Q(className: "records-window");
            Assert.AreEqual(TrackLibrary.All.Count * RecordsTab.RowHeight, window.style.height.value.value);
        }

        [Test]
        public void Home_NamesTheNextGoal()
        {
            var hub = Make();
            var texts = string.Join("|", Texts(hub.Play.Goal));
            StringAssert.Contains($"Bronze on Sky Park: {HudMath.FormatTime(TrackLibrary.All[0].MedalSeconds[2])}", texts);
            StringAssert.Contains("Medals: 0 of 9", texts);

            var alleys = TrackLibrary.All[1];
            _medals.Record(alleys.RecordId, alleys.MedalSeconds[0] + 0.5f, Medal.Silver);
            hub.Refresh();
            texts = string.Join("|", Texts(hub.Play.Goal));
            StringAssert.Contains($"Gold on Back Alleys: {HudMath.FormatTime(alleys.MedalSeconds[0])}", texts);
            StringAssert.Contains($"Your best: {HudMath.FormatTime(alleys.MedalSeconds[0] + 0.5f)}", texts);
            StringAssert.Contains("Medals: 2 of 9", texts);

            foreach (var track in TrackLibrary.All) _medals.Record(track.RecordId, 10f, Medal.Gold);
            hub.Refresh();
            StringAssert.Contains("Medals: 9 of 9", string.Join("|", Texts(hub.Play.Goal)));
        }

        [Test]
        public void WithThreeTricks_StartSaysSo()
        {
            var hub = Make();
            Assert.AreEqual("START", hub.Play.StartButton.text);
            Assert.AreEqual("RACE", hub.Play.Picker.RaceButton.text);
            _flow.Equipped.ToggleTrick(_flow.Equipped.Tricks[0]);
            Assert.AreEqual("PICK 4 TRICKS", hub.Play.StartButton.text);
            Assert.AreEqual("PICK 4 TRICKS", hub.Play.Picker.RaceButton.text);
            Assert.IsTrue(hub.Play.StartButton.enabledSelf, "it leads to the tricks");
            _flow.Equipped.ToggleTrick(7);
            Assert.AreEqual("START", hub.Play.StartButton.text);
        }

        [Test]
        public void Picker_TellsTheFactsOfEveryTrack()
        {
            var hub = Make();
            var medals = new[] { Medal.Bronze, Medal.Silver, Medal.Gold };
            for (var i = 0; i < 3; i++)
            {
                var track = TrackLibrary.All[i];
                hub.Play.PickTrack();
                hub.Play.Choose(track);
                var texts = string.Join("|", Texts(hub.Play.Picker.Facts));
                StringAssert.Contains(track.DisplayName.ToUpperInvariant(), texts);
                StringAssert.Contains(track.Level.ToString().ToUpperInvariant(), texts);
                StringAssert.Contains($"{track.Laps} laps of {Mathf.RoundToInt(track.LapLength)} m", texts);
                StringAssert.Contains($"{track.Ramps.Count} jump", texts);
                StringAssert.Contains("No time yet", texts);

                var best = track.MedalSeconds[2 - i] - 0.1f;
                _medals.Record(track.RecordId, best, medals[i]);
                hub.Refresh();
                hub.Play.PickTrack();
                StringAssert.Contains($"Your best {HudMath.FormatTime(best)}, {medals[i].ToString().ToLowerInvariant()} medal",
                    string.Join("|", Texts(hub.Play.Picker.Facts)));
            }
        }

        [Test]
        public void Picker_HasFilters_OnlyWhenThereIsMuchToFilter()
        {
            var few = Make().Play;
            few.PickTrack();
            Assert.IsFalse(IsShown(few.Picker.Filters));
            var play = Make(Many(50)).Play;
            play.PickTrack();
            var picker = play.Picker;
            Assert.IsTrue(IsShown(picker.Filters));
            picker.Filter(TrackWorld.Neon);
            picker.Filter(TrackLevel.Hard);
            Assert.IsTrue(picker.List.Shown.All(track => track.World == TrackWorld.Neon && track.Level == TrackLevel.Hard));
            Assert.AreSame(picker.List.Chosen, _flow.Track, "the filter may have changed what is chosen");
            Assert.AreEqual(picker.List.Shown.Count, picker.List.All.Count(track => IsShown(picker.TrackButton(track))));
            CollectionAssert.AreEquivalent(new[] { "Neon", "Hard" },
                picker.Filters.Query<Button>(className: "picked").ToList().Select(chip => chip.text));
        }

        [Test]
        public void EveryTrack_HasItsPictures()
        {
            foreach (var track in TrackLibrary.All)
                foreach (var kind in new[] { "picture-", "clock-", "backdrop-", "blur-" })
                {
                    var picture = ArtLibrary.Load().Picture(kind + track.Id);
                    Assert.AreEqual(16f / 9f, (float)picture.width / picture.height, 0.01f, kind + track.Id);
                    Assert.AreEqual(TextureWrapMode.Clamp, picture.wrapMode, kind + track.Id);
                }
        }

        [Test]
        public void Rider_OffersEveryRiderColourBoardAndTrick_AndMarksWhatIsEquipped()
        {
            var art = ArtLibrary.Load();
            _flow.Equipped.Wear(art.StreetOutfits[2].Id, 1);
            _flow.Equipped.Ride(Boards.All[1]);
            var hub = Make();
            hub.Show(Tab.Rider);
            var rider = hub.Rider;
            for (var i = 0; i < art.StreetOutfits.Count; i++)
            {
                CollectionAssert.Contains(Texts(rider.CharacterButton(i)), art.StreetOutfits[i].DisplayName);
                Assert.AreEqual(i == 2, rider.CharacterButton(i).ClassListContains("picked"));
            }
            for (var i = 0; i < 2; i++)
            {
                CollectionAssert.Contains(Texts(rider.ColourButton(i)), art.StreetOutfits[2].Colours[i].DisplayName);
                Assert.AreEqual(i == 1, rider.ColourButton(i).ClassListContains("picked"));
            }
            for (var i = 0; i < Boards.All.Count; i++)
            {
                Assert.AreEqual(Boards.All[i].Name, rider.BoardButton(i).text);
                Assert.AreEqual(i == 1, rider.BoardButton(i).ClassListContains("picked"));
            }
            for (var i = 0; i < _flow.Tricks.All.Count; i++)
            {
                var key = _flow.Equipped.Tricks.ToList().IndexOf(i);
                CollectionAssert.Contains(Texts(rider.TrickButton(i)), _flow.Tricks[i].Name);
                Assert.AreEqual(key >= 0, rider.TrickButton(i).ClassListContains("picked"));
                if (key >= 0) CollectionAssert.Contains(Texts(rider.TrickButton(i)), ControlNames.Tricks[key]);
            }
        }

        /// <summary>Not from the board alone, so that later equipment shows by itself.</summary>
        [Test]
        public void Rider_BarsShowTheStatsOfTheRace()
        {
            var hub = Make();
            foreach (var stats in new[] { default(RiderStats), new RiderStats { TopSpeed = 0.5f, Cornering = 0.3f } })
                foreach (var board in Boards.All)
                {
                    _flow.PlayerStats = stats;
                    _flow.Equipped.Ride(board);
                    hub.Show(Tab.Rider);
                    var tuning = _flow.Tuning;
                    var derived = StatModel.Derive(stats, board, tuning);
                    var shares = new[]
                    {
                        derived.MaxSpeed / tuning.BaseMaxSpeed, derived.Accel / tuning.BaseAccel, derived.Grip / tuning.BaseGrip,
                        derived.MaxLateralAccel / tuning.BaseMaxLateralAccel
                    };
                    for (var i = 0; i < shares.Length; i++)
                        Assert.AreEqual(Mathf.InverseLerp(0.7f, 1.3f, shares[i]), hub.Rider.BarShare(i), 1e-4f, $"{board.Name} {i}");
                }
        }

        [Test]
        public void Records_ListEveryTrack_WithTimeMedalAndTheNextOne()
        {
            var alleys = TrackLibrary.All[1];
            _medals.Record(alleys.RecordId, alleys.MedalSeconds[1] - 0.1f, Medal.Silver);
            _medals.Record(TrackLibrary.All[2].RecordId, 20f, Medal.Gold);
            var hub = Make();
            hub.Show(Tab.Records);
            var untouched = Texts(hub.Records.Row(0));
            CollectionAssert.IsSubsetOf(new[] { "SKY PARK", "Easy", "No time yet", "No medal",
                $"Bronze: {HudMath.FormatTime(TrackLibrary.All[0].MedalSeconds[2])}" }, untouched);
            CollectionAssert.IsSubsetOf(new[] { "BACK ALLEYS", "Medium", HudMath.FormatTime(alleys.MedalSeconds[1] - 0.1f), "Silver",
                $"Gold: {HudMath.FormatTime(alleys.MedalSeconds[0])}" }, Texts(hub.Records.Row(1)));
            CollectionAssert.IsSubsetOf(new[] { "NEON CITY", "Hard", "Gold", "All medals" }, Texts(hub.Records.Row(2)));
        }

        [Test]
        public void Records_HoldFiftyTracks()
        {
            var records = Make(Many(50)).Records;
            Assert.IsNotNull(records.Row(49));
            records.Reveal(49);
            Assert.Greater(records.Offset, 0f);
            Assert.LessOrEqual((49 + 1) * RecordsTab.RowHeight - records.Offset, RecordsTab.Room + 0.01f);
            records.Reveal(0);
            Assert.AreEqual(0f, records.Offset);
        }

        [Test]
        public void Settings_ListTheControls_ForKeyboardAndController()
        {
            var hub = Make();
            hub.Show(Tab.Settings);
            var texts = Texts(hub.Settings.Root);
            CollectionAssert.DoesNotContain(texts, "QUIT THE GAME?");
            Assert.GreaterOrEqual(ControlNames.All.Count, 10);
            foreach (var (action, key, pad) in ControlNames.All)
                CollectionAssert.IsSubsetOf(new[] { action, key, pad }, texts);
            // The table and the hints in a race can't disagree.
            foreach (var pair in ControlNames.Tricks.Concat(new[] { ControlNames.Boost, ControlNames.Item, ControlNames.Camera, ControlNames.LookBack }))
                Assert.IsTrue(ControlNames.All.Any(row => row.key.Contains(pair.Split('/')[0].Trim())
                    && row.pad.Contains(pair.Split('/')[1].Trim().Replace("Pad ", ""))), pair);
        }

        [Test]
        public void Quit_AsksFirst()
        {
            var hub = Make();
            var quits = 0;
            hub.QuitPressed += () => quits++;
            hub.Show(Tab.Settings);
            hub.Settings.AskToQuit();
            Assert.AreEqual(0, quits);
            Assert.AreSame(hub.Settings.StayButton, hub.Default, "staying is what a hasty press does");
            hub.GoBack();
            Assert.AreEqual(Tab.Settings, hub.Open, "back takes the question away first");
            Assert.AreSame(hub.Settings.QuitButton, hub.Default);

            hub.Settings.AskToQuit();
            hub.Show(Tab.Play);
            hub.Show(Tab.Settings);
            Assert.IsFalse(hub.Settings.Asking, "nor does it wait there");
        }
    }
}
