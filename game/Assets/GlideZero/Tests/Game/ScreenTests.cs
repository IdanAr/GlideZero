using System;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.Tests
{
    public class ScreenTests
    {
        string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), $"glidezero-screen-{Guid.NewGuid():N}.json");

        [TearDown]
        public void TearDown() => File.Delete(_path);

        static string[] Texts(VisualElement part) =>
            part.Query<Label>().ToList().Select(label => label.text).ToArray();

        [Test]
        public void Title_IsTheGamesName_AndNothingMore()
        {
            var menu = new MainMenu(TrackLibrary.All, new MedalStore(_path), ArtLibrary.Load(), new SoundSettings(_path + ".sound"));
            var title = menu.Root.Q(className: "title").Query<Label>().ToList();
            CollectionAssert.AreEqual(new[] { "GLIDEZERO" }, title.ConvertAll(label => label.text));
            Assert.AreEqual("GlideZero", UnityEngine.Application.productName);
        }

        [Test]
        public void TrackCard_ShowsTheRecord_AfterRefresh()
        {
            var medals = new MedalStore(_path);
            var menu = new MainMenu(TrackLibrary.All, medals, ArtLibrary.Load(), new SoundSettings(_path + ".sound"));
            var card = menu.TrackButton(1);
            CollectionAssert.Contains(Texts(card), TrackLibrary.All[1].DisplayName);
            CollectionAssert.Contains(Texts(card), "No medal yet");

            medals.Record(TrackLibrary.All[1].RecordId, 83.25f, Medal.Silver);
            menu.Refresh();

            CollectionAssert.Contains(Texts(card), "Silver medal");
            CollectionAssert.Contains(Texts(card), HudMath.FormatTime(83.25f));
            CollectionAssert.Contains(Texts(menu.TrackButton(0)), "No medal yet");
        }

        [Test]
        public void Loadout_NamesTheOutfitsAndTheKeysOfPickedTricks()
        {
            var flow = new GameFlow();
            var loadout = new Loadout(flow, ArtLibrary.Load(), null);
            for (var i = 0; i < 3; i++)
                CollectionAssert.Contains(Texts(loadout.OutfitButton(i)), ArtLibrary.Load().Outfit(i).DisplayName);
            for (var i = 0; i < flow.Tricks.All.Count; i++)
            {
                var key = Array.IndexOf(flow.Loadout, i);
                Assert.AreEqual(key >= 0, loadout.TrickButton(i).ClassListContains("picked"), flow.Tricks[i].Name);
                if (key >= 0) CollectionAssert.Contains(Texts(loadout.TrickButton(i)), ControlNames.Tricks[key]);
            }
        }

        [Test]
        public void Menu_SaysHowManyRivalsTheTrackHas()
        {
            var menu = new MainMenu(TrackLibrary.All, new MedalStore(_path), ArtLibrary.Load(), new SoundSettings(_path + ".sound"));
            Assert.AreEqual("Solo vs 5 bots", menu.ModeButton(RaceMode.Solo).text);
            menu.ChooseTrack(2);
            Assert.AreEqual("Solo vs 1 rival", menu.ModeButton(RaceMode.Solo).text);
            menu.ChooseTrack(0);
            Assert.AreEqual("Solo vs 5 bots", menu.ModeButton(RaceMode.Solo).text);
        }

        /// <summary>The street track has one rider in two colours: nothing to choose, so nothing is offered.</summary>
        [Test]
        public void Loadout_OffersOutfits_OnlyWhereTheyAreWorn()
        {
            var flow = new GameFlow { Outfit = 2 };
            flow.ChooseRace(TrackLibrary.BackAlleys(), RaceMode.Solo, BotDifficulty.Normal);
            var loadout = new Loadout(flow, ArtLibrary.Load(), null);
            loadout.Refresh();
            Assert.AreEqual(DisplayStyle.None, loadout.Outfits.style.display.value);

            flow.BackToMenu();
            flow.ChooseRace(TrackLibrary.SkyPark(), RaceMode.Solo, BotDifficulty.Normal);
            loadout.Refresh();
            Assert.AreEqual(DisplayStyle.Flex, loadout.Outfits.style.display.value);
            Assert.IsTrue(loadout.OutfitButton(2).ClassListContains("picked"));
        }

        [Test]
        public void EveryTrack_HasItsPictures()
        {
            foreach (var track in TrackLibrary.All)
                foreach (var id in new[] { MainMenu.CardPicture(track), MainMenu.Backdrop(track) })
                {
                    var picture = ArtLibrary.Load().Picture(id);
                    Assert.IsNotNull(picture, id);
                    Assert.AreEqual(16f / 9f, (float)picture.width / picture.height, 0.01f, id);
                    Assert.AreEqual(TextureWrapMode.Clamp, picture.wrapMode, id);
                }
        }

        [Test]
        public void Signs_UseTheGamesFont()
        {
            var sign = SignFactory.Create("FINISH", Color.red, false);
            try
            {
                var font = ArtLibrary.Load().Font(SignFactory.FontId);
                Assert.IsNotNull(font);
                Assert.AreSame(font, sign.GetComponentInChildren<TextMesh>().font);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sign);
            }
        }
    }
}
