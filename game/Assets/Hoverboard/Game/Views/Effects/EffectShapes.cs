using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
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
