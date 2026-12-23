using System;
using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>What the parts of a track are measured and put together with.</summary>
    static class TrackShapes
    {
        public const float RowSpacing = 2f;
        public const float FineSpacing = 1f;

        /// <summary>Two points across the track at one distance along it.</summary>
        public delegate (Vector3 left, Vector3 right) CrossSection(float s);

        public static Vector3 Point(TrackPath path, float s, float lateral)
        {
            var frame = path.Sample(s);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * lateral;
        }

        /// <summary>A road edge: side is -1 for left and 1 for right.</summary>
        public static Vector3 Edge(TrackPath path, float s, float side) => Point(path, s, side * path.Sample(s).HalfWidth);

        public static (Vector3 left, Vector3 right) Across(TrackPath path, float s, float lift)
        {
            var up = Vector3.up * lift;
            return (Edge(path, s, -1f) + up, Edge(path, s, 1f) + up);
        }

        public static Quaternion Facing(TrackPath path, float s)
        {
            var forward = SimToUnity.ToUnity(path.Sample(s).Forward);
            forward.y = 0f;
            return Quaternion.LookRotation(forward);
        }

        /// <summary>Even steps from start to end, both included, none longer than spacing.</summary>
        public static List<float> Steps(float start, float end, float spacing)
        {
            var count = Math.Max(1, Mathf.CeilToInt((end - start) / spacing));
            var steps = new List<float>(count + 1);
            for (var i = 0; i < count; i++) steps.Add(start + (end - start) * i / count);
            // Exactly, because GroundHeight drops to zero just past a ramp's lip.
            steps.Add(end);
            return steps;
        }

        public static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>A surface through cross sections. Seen from above, left to right faces up.</summary>
        public static void AddStrip(Transform parent, string name, GeneratedAssets assets, Material material,
            List<float> rows, CrossSection section, bool loop = false)
        {
            AddMesh(parent, name, assets, material, mesh =>
            {
                foreach (var s in rows)
                {
                    var (left, right) = section(s);
                    mesh.Vertices.Add(left);
                    mesh.Vertices.Add(right);
                }
                var spans = loop ? rows.Count : rows.Count - 1;
                for (var i = 0; i < spans; i++)
                {
                    var a = 2 * i;
                    var b = 2 * ((i + 1) % rows.Count);
                    mesh.Triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            });
        }

        public static GameObject AddMesh(Transform parent, string name, GeneratedAssets assets, Material material,
            Action<MeshData> fill)
        {
            var data = new MeshData();
            fill(data);

            var mesh = assets.Own(new Mesh { name = name });
            if (data.Vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.Vertices);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        public sealed class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A flat-shaded quad from two cross sections: left and right at a, then at b.</summary>
            public void Quad(Vector3 leftA, Vector3 rightA, Vector3 leftB, Vector3 rightB)
            {
                var first = Vertices.Count;
                Vertices.Add(leftA);
                Vertices.Add(rightA);
                Vertices.Add(leftB);
                Vertices.Add(rightB);
                Triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }
    }
}
