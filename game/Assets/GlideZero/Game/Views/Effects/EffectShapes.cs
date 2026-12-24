using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Views
{
    /// <summary>Flat and round shapes the effects are put together from.</summary>
    static class EffectShapes
    {
        /// <summary>A flat shape on the ground round its middle, whose edge is this far at each angle.</summary>
        public static Mesh Splat(string name, int steps, Func<float, float> edge)
        {
            var points = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (var i = 0; i < steps; i++)
            {
                var turn = i * 2f * Mathf.PI / steps;
                points.Add(new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * edge(turn));
                triangles.AddRange(new[] { 0, i + 1, (i + 1) % steps + 1 });
            }
            return Finish(name, points, triangles);
        }

        /// <summary>A flat ring on the ground, and an arrowhead ahead of it.</summary>
        public static Mesh Ring(string name, int steps, float inside, float outside, float arrow)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i <= steps; i++)
            {
                var turn = i * 2f * Mathf.PI / steps;
                var direction = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                points.Add(direction * inside);
                points.Add(direction * outside);
                var first = 2 * i;
                if (i < steps) triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
            var tip = points.Count;
            points.Add(new Vector3(-arrow, 0f, outside + 0.12f));
            points.Add(new Vector3(0f, 0f, outside + 0.12f + arrow));
            points.Add(new Vector3(arrow, 0f, outside + 0.12f));
            triangles.AddRange(new[] { tip, tip + 1, tip + 2 });
            return Finish(name, points, triangles);
        }

        /// <summary>A smooth ball one unit across. The one built into Unity is coarse, and two across.</summary>
        public static Mesh Ball(string name, int around = 40)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var rows = around / 2;
            for (var row = 0; row <= rows; row++)
                for (var i = 0; i <= around; i++)
                {
                    float turn = i * 2f * Mathf.PI / around, down = row * Mathf.PI / rows;
                    points.Add(new Vector3(Mathf.Cos(turn) * Mathf.Sin(down), Mathf.Cos(down), Mathf.Sin(turn) * Mathf.Sin(down)) * 0.5f);
                    if (row == rows || i == around) continue;
                    int a = row * (around + 1) + i, b = a + around + 1;
                    triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            var mesh = Finish(name, points, triangles);
            // Straight out, so that no seam shows.
            mesh.SetNormals(points.ConvertAll(point => point.normalized));
            return mesh;
        }

        /// <summary>A flat band on the ground round its middle, whole or in so many dashes.</summary>
        public static Mesh Band(string name, int steps, float inside, float outside, int dashes = 0)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (var i = 0; i <= steps; i++)
            {
                var turn = i * 2f * Mathf.PI / steps;
                var direction = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                points.Add(direction * inside);
                points.Add(direction * outside);
                // Three parts of paint to one of road.
                if (i == steps || (dashes > 0 && i * dashes * 4 / steps % 4 == 3)) continue;
                var first = 2 * i;
                triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
            return Finish(name, points, triangles);
        }

        /// <summary>
        /// Jagged bolts from the middle out to one unit, each of two ribbons across each other so
        /// that it is seen from any side. Draw it from both sides.
        /// </summary>
        public static Mesh Bolts(string name, int count, float inside, float width)
        {
            const int joints = 4;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (var b = 0; b < count; b++)
            {
                // The golden angle spreads any number of them evenly over a ball.
                var turn = b * 2.39996f;
                var up = 1f - 2f * (b + 0.5f) / count;
                var flat = Mathf.Sqrt(1f - up * up);
                var outwards = new Vector3(Mathf.Cos(turn) * flat, up, Mathf.Sin(turn) * flat);
                var side = Vector3.Cross(outwards, Mathf.Abs(up) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var other = Vector3.Cross(outwards, side);
                foreach (var across in new[] { side, other })
                {
                    for (var j = 0; j <= joints; j++)
                    {
                        var along = j / (float)joints;
                        var jag = j == 0 || j == joints ? 0f : ((j + b) % 2 == 0 ? 0.13f : -0.13f);
                        var at = outwards * Mathf.Lerp(inside, 1f, along) + (side + other) * jag;
                        points.Add(at - across * (width * (1f - along)));
                        points.Add(at + across * (width * (1f - along)));
                        var first = points.Count - 2;
                        if (j < joints)
                            triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
                    }
                }
            }
            return Finish(name, points, triangles);
        }

        /// <summary>A flame of one unit: round at the front, widest near it and pointed at the back, -z.</summary>
        public static Mesh Flame(string name, int sides)
        {
            var widths = new[] { (0f, 0f), (-0.06f, 0.6f), (-0.2f, 1f), (-0.5f, 0.75f), (-1f, 0f) };
            var points = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var (z, width) in widths)
                for (var i = 0; i < sides; i++)
                {
                    var turn = i * 2f * Mathf.PI / sides;
                    points.Add(new Vector3(Mathf.Cos(turn) * width, Mathf.Sin(turn) * width, z));
                }
            for (var row = 0; row < widths.Length - 1; row++)
                for (var i = 0; i < sides; i++)
                {
                    int a = row * sides + i, b = row * sides + (i + 1) % sides;
                    triangles.AddRange(new[] { a, b, a + sides, b, b + sides, a + sides });
                }
            return Finish(name, points, triangles);
        }

        public static Transform Show(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static Mesh Finish(string name, List<Vector3> points, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
