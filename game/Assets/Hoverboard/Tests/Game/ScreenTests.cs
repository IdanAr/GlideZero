using System;
using System.IO;
using System.Linq;
using Hoverboard.Game.Art;
using Hoverboard.Game.Audio;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Persistence;
using Hoverboard.Game.UI;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hoverboard.Game.Tests
{
    public class ScreenTests
    {
        string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), $"hoverboard-screen-{Guid.NewGuid():N}.json");

        [TearDown]
        public void TearDown() => File.Delete(_path);

        static string[] Texts(VisualElement part) =>
            part.Query<Label>().ToList().Select(label => label.text).ToArray();

        [Test]
        public void TrackCard_ShowsTheRecord_AfterRefresh()
        {
            var medals = new MedalStore(_path);
            var menu = new MainMenu(TrackLibrary.All, medals, ArtLibrary.Load(), new SoundSettings(_path + ".sound"));
            var card = menu.TrackButton(1);
            CollectionAssert.Contains(Texts(card), TrackLibrary.All[1].DisplayName);
            CollectionAssert.Contains(Texts(card), "No medal yet");

            medals.Record(TrackLibrary.All[1].Id, 83.25f, Medal.Silver);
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
