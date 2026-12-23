using System;
using System.Collections.Generic;
using System.Numerics;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// A closed lap described as pieces (straights and arcs, each easing to a height at its
    /// end) and turned into dense control points for a TrackPath. Two of the straights stretch
    /// to whatever length closes the loop. The lap starts at the origin heading +Z.
    /// </summary>
    internal sealed class TrackLayout
    {
        const float PointSpacing = 4f;
        /// <summary>Metres over which the road changes width.</summary>
        const float WidthEase = 12f;
        const float ClosureTolerance = 0.01f;

        struct Piece
        {
            public float Length;
            /// <summary>0 for a straight.</summary>
            public float Radius;
            /// <summary>Positive turns right.</summary>
            public float Radians;
            public float EndHeight;
            public bool Stretches;
            /// <summary>0 keeps the width of the piece before.</summary>
            public float HalfWidth;
        }

        readonly List<Piece> _pieces = new List<Piece>();
        readonly List<float> _starts = new List<float>();
        float _height;
        bool _solved;

        /// <summary>Adds a straight and returns its index. height is the height at its end.</summary>
        public int Straight(float length, float height = float.NaN) =>
            Add(new Piece { Length = length, EndHeight = Height(height) });

        /// <summary>Adds a straight whose length closes the loop. Exactly two are needed.</summary>
        public int Stretch(float height = float.NaN) =>
            Add(new Piece { Stretches = true, EndHeight = Height(height) });

        /// <summary>Adds an arc turning right for positive degrees, left for negative ones.</summary>
        public int Turn(float radius, float degrees, float height = float.NaN)
        {
            var radians = degrees * MathF.PI / 180f;
            return Add(new Piece
            {
                Length = radius * MathF.Abs(radians),
                Radius = radius,
                Radians = radians,
                EndHeight = Height(height),
            });
        }

        /// <summary>From this piece on the road is that wide, easing to it over the piece's first metres.</summary>
        public void HalfWidth(int index, float halfWidth)
        {
            var piece = _pieces[index];
            piece.HalfWidth = halfWidth;
            _pieces[index] = piece;
        }

        /// <summary>
        /// Distance along the lap at the start of a piece, plus an offset into it, as laid out
        /// in plan. Height changes make the built path slightly longer, by well under 1%.
        /// </summary>
        public float At(int piece, float offset = 0f)
        {
            Solve();
            return _starts[piece] + offset;
        }

        /// <summary>The length of a piece; for a stretch, as solved.</summary>
        public float LengthOf(int piece)
        {
            Solve();
            return _pieces[piece].Length;
        }

        public TrackPath Build(float halfWidth)
        {
            Solve();
            var points = new List<Vector3>();
            var widths = new List<float>();
            var width = halfWidth;
            foreach (var piece in _pieces) if (piece.HalfWidth > 0f) width = piece.HalfWidth;
            var heading = 0f;
            var position = Vector2.Zero;
            var height = _pieces[_pieces.Count - 1].EndHeight;

            foreach (var piece in _pieces)
            {
                var endWidth = piece.HalfWidth > 0f ? piece.HalfWidth : width;
                var steps = Math.Max(1, (int)MathF.Ceiling(piece.Length / PointSpacing));
                // Each piece leaves out its end point, which the next one starts with.
                for (var k = 0; k < steps; k++)
                {
                    var f = (float)k / steps;
                    var p = position + Displacement(piece, heading, f);
                    var eased = (1f - MathF.Cos(MathF.PI * f)) * 0.5f;
                    points.Add(new Vector3(p.X, height + (piece.EndHeight - height) * eased, p.Y));
                    widths.Add(width + (endWidth - width) * MathF.Min(1f, f * piece.Length / WidthEase));
                }
                position += Displacement(piece, heading, 1f);
                heading += piece.Radians;
                height = piece.EndHeight;
                width = endWidth;
            }

            if (position.Length() > ClosureTolerance)
                throw new InvalidOperationException($"The lap ends {position.Length()} m from its start.");

            return new TrackPath(points, widths, closed: true);
        }

        float Height(float height) => _height = float.IsNaN(height) ? _height : height;

        int Add(Piece piece)
        {
            if (_solved) throw new InvalidOperationException("The layout is already solved.");
            _pieces.Add(piece);
            return _pieces.Count - 1;
        }

        /// <summary>Sets the two stretches' lengths so that the lap ends where it started.</summary>
        void Solve()
        {
            if (_solved) return;
            _solved = true;

            var stretches = new List<int>();
            var headings = new float[_pieces.Count];
            var heading = 0f;
            var end = Vector2.Zero;
            for (var i = 0; i < _pieces.Count; i++)
            {
                headings[i] = heading;
                if (_pieces[i].Stretches) stretches.Add(i);
                else end += Displacement(_pieces[i], heading, 1f);
                heading += _pieces[i].Radians;
            }

            var turns = heading / (2f * MathF.PI);
            if (MathF.Abs(turns - MathF.Round(turns)) > 1e-4f || MathF.Round(turns) == 0f)
                throw new InvalidOperationException($"The lap turns {heading * 180f / MathF.PI}°, not a whole loop.");
            if (stretches.Count != 2)
                throw new InvalidOperationException("A lap needs exactly two stretches.");

            // a·d1 + b·d2 = −end, by Cramer's rule.
            var d1 = Direction(headings[stretches[0]]);
            var d2 = Direction(headings[stretches[1]]);
            var det = d1.X * d2.Y - d1.Y * d2.X;
            if (MathF.Abs(det) < 0.1f) throw new InvalidOperationException("The stretches are nearly parallel.");
            var a = (-end.X * d2.Y + end.Y * d2.X) / det;
            var b = (-d1.X * end.Y + d1.Y * end.X) / det;
            if (a <= 0f || b <= 0f)
                throw new InvalidOperationException($"The stretches would be {a} m and {b} m long.");

            SetLength(stretches[0], a);
            SetLength(stretches[1], b);

            var s = 0f;
            for (var i = 0; i < _pieces.Count; i++)
            {
                _starts.Add(s);
                s += _pieces[i].Length;
            }
        }

        void SetLength(int i, float length)
        {
            var piece = _pieces[i];
            piece.Length = length;
            _pieces[i] = piece;
        }

        /// <summary>Heading 0 is +Z and grows turning right, toward +X. Returned as (x, z).</summary>
        static Vector2 Direction(float heading) => new Vector2(MathF.Sin(heading), MathF.Cos(heading));

        static Vector2 RightOf(float heading) => new Vector2(MathF.Cos(heading), -MathF.Sin(heading));

        /// <summary>Where a fraction f of the piece leads from its start, as (x, z).</summary>
        static Vector2 Displacement(Piece piece, float heading, float f)
        {
            if (piece.Radius == 0f) return Direction(heading) * (piece.Length * f);
            var side = MathF.Sign(piece.Radians);
            return side * piece.Radius * (RightOf(heading) - RightOf(heading + piece.Radians * f));
        }
    }
}
