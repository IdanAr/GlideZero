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
        public void Menu_SaysRivals()
        {
            var menu = new MainMenu(TrackLibrary.All, new MedalStore(_path), ArtLibrary.Load(), new SoundSettings(_path + ".sound"));
            for (var i = 0; i < TrackLibrary.All.Count; i++)
            {
                menu.ChooseTrack(i);
                Assert.AreEqual("Solo vs 5 rivals", menu.ModeButton(RaceMode.Solo).text);
                CollectionAssert.Contains(Texts(menu.Root), "Rival level");
            }
        }

        /// <summary>Each kind of track offers its own riders, and keeps its own choice.</summary>
        [Test]
        public void Loadout_OnAStreetTrack_OffersEveryCharacterAndBothColours()
        {
            var art = ArtLibrary.Load();
            var flow = new GameFlow(null, art.StreetOutfits.Count) { Outfit = 2, StreetOutfit = 1, StreetColours = 1 };
            flow.ChooseRace(TrackLibrary.BackAlleys(), RaceMode.Solo, BotDifficulty.Normal);
            var loadout = new Loadout(flow, art, null);
            loadout.Refresh();
            Assert.AreEqual(DisplayStyle.None, loadout.Outfits.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, loadout.StreetRiders.style.display.value);
            for (var i = 0; i < art.StreetOutfits.Count; i++)
            {
                CollectionAssert.Contains(Texts(loadout.CharacterButton(i)), art.StreetOutfits[i].DisplayName);
                Assert.AreEqual(i == 1, loadout.CharacterButton(i).ClassListContains("picked"));
            }
            for (var i = 0; i < 2; i++)
            {
                CollectionAssert.Contains(Texts(loadout.ColourButton(i)), art.StreetOutfits[1].Colours[i].DisplayName);
                Assert.AreEqual(i == 1, loadout.ColourButton(i).ClassListContains("picked"));
            }

            flow.BackToMenu();
            flow.ChooseRace(TrackLibrary.SkyPark(), RaceMode.Solo, BotDifficulty.Normal);
            loadout.Refresh();
            Assert.AreEqual(DisplayStyle.Flex, loadout.Outfits.style.display.value);
            Assert.AreEqual(DisplayStyle.None, loadout.StreetRiders.style.display.value);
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
