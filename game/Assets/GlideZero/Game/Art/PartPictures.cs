using GlideZero.Game.Equipment;
using UnityEngine;

namespace GlideZero.Game.Art
{
    /// <summary>
    /// What the small pictures of heads, clothes and boards are called. A -showcase -parts run
    /// draws them and tools/art/parts.py cuts them out.
    /// </summary>
    public static class PartPictures
    {
        const string Prefix = "part-";

        public static string Head(string outfit) => $"{Prefix}{outfit}-head";
        public static string Of(string outfit, Slot slot, int colours) =>
            $"{Prefix}{outfit}-{slot.ToString().ToLowerInvariant()}-{colours}";
        public static string Of(Piece piece, int colours) => Of(piece.Set.Outfit, piece.Slot, colours);
        /// <summary>How many colours of a piece can be told apart: some look the same in both.</summary>
        public static int Colours(ArtLibrary art, Piece piece) => art.HasPicture(Of(piece, 1)) ? 2 : 1;
        /// <summary>The picture of a piece as it is worn.</summary>
        public static Texture2D Show(ArtLibrary art, Piece piece, int colours) =>
            art.Picture(Of(piece, System.Math.Min(colours, Colours(art, piece) - 1)));

        public static string Board(string board) => $"{Prefix}board-{board}";
    }
}
