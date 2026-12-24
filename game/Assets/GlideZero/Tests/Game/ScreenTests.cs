using GlideZero.Game.Art;
using GlideZero.Game.Views;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    public class ScreenTests
    {
        [Test]
        public void TheGame_IsCalledGlideZero() => Assert.AreEqual("GlideZero", Application.productName);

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
