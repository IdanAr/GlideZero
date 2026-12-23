using Hoverboard.Game.Boot;
using Hoverboard.Simulation;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class ShowcaseTests
    {
        [Test]
        public void Folder_OnlyWithTheFlag_DefaultArtifacts()
        {
            Assert.IsNull(Showcase.Folder(new[] { "game", "-smoke" }, "/work"));
            Assert.AreEqual("/work/artifacts", Showcase.Folder(new[] { "game", "-showcase" }, "/work"));
            Assert.AreEqual("/abs/dir", Showcase.Folder(new[] { "game", "-showcase", "/abs/dir" }, "/work"));
        }

        [Test]
        public void Config_HasARiderForEachOutfit()
        {
            var config = Showcase.Config(TrackLibrary.SkyPark(), 2);
            Assert.AreEqual(2, config.Riders.Count);
            Assert.AreEqual(1, config.Riders[1].Outfit);
            Assert.IsTrue(config.Riders[0].IsBot && config.Riders[1].IsBot);
        }
    
        [Test]
        public void Riders_ShowEveryBoard() =>
            CollectionAssert.AreEquivalent(Boards.All,
                System.Linq.Enumerable.Select(Showcase.Config(TrackLibrary.SkyPark(), 3).Riders, rider => rider.Board));
    }
}
