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

        /// <summary>
        /// A surface through cross sections. Seen from above, left to right faces up. The
        /// picture runs from 0 to across, and repeats along with every step of along(s).
        /// </summary>
        public static void AddStrip(Transform parent, string name, GeneratedAssets assets, Material material,
            List<float> rows, CrossSection section, Func<float, float> along, float across = 1f)
        {
            AddMesh(parent, name, assets, material, mesh =>
            {
                foreach (var s in rows)
                {
                    var (left, right) = section(s);
                    mesh.Vertices.Add(left);
                    mesh.Vertices.Add(right);
                    mesh.Uvs.Add(new Vector2(0f, along(s)));
                    mesh.Uvs.Add(new Vector2(across, along(s)));
                }
                for (var a = 0; a < mesh.Vertices.Count - 2; a += 2)
                    mesh.Triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            });
        }

        /// <summary>Repeats per metre, close to one in every so many metres, that end whole after a length.</summary>
        public static float WholeRepeats(float length, float metresEach) =>
            Mathf.Max(1f, Mathf.Round(length / metresEach)) / length;

        public static GameObject AddMesh(Transform parent, string name, GeneratedAssets assets, Material material,
            Action<MeshData> fill)
        {
            var data = new MeshData();
            fill(data);

            var mesh = assets.Own(new Mesh { name = name });
            if (data.Vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.Vertices);
            mesh.SetUVs(0, data.Uvs);
            if (data.Colors.Count > 0) mesh.SetColors(data.Colors);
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

            public readonly List<Vector2> Uvs = new List<Vector2>();
            /// <summary>Only the ground and the water have them.</summary>
            public readonly List<Color> Colors = new List<Color>();

            /// <summary>
            /// A flat-shaded quad from two cross sections: left and right at a, then at b. The
            /// picture's x runs from left to right and its y from a to b.
            /// </summary>
            public void Quad(Vector3 leftA, Vector3 rightA, Vector3 leftB, Vector3 rightB, Rect picture = default)
            {
                var first = Vertices.Count;
                Vertices.Add(leftA);
                Vertices.Add(rightA);
                Vertices.Add(leftB);
                Vertices.Add(rightB);
                Uvs.Add(new Vector2(picture.xMin, picture.yMin));
                Uvs.Add(new Vector2(picture.xMax, picture.yMin));
                Uvs.Add(new Vector2(picture.xMin, picture.yMax));
                Uvs.Add(new Vector2(picture.xMax, picture.yMax));
                Triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }

            /// <summary>An upright box without a bottom. The picture repeats every so many metres.</summary>
            public void Box(Vector3 foot, Quaternion facing, Vector3 size, float pictureMetres = 1f)
            {
                var right = facing * Vector3.right * (size.x * 0.5f);
                var forward = facing * Vector3.forward * (size.z * 0.5f);
                var up = Vector3.up * size.y;
                var tall = size.y / pictureMetres;

                void Side(Vector3 outward, Vector3 along, float width) =>
                    Quad(foot + outward - along, foot + outward + along, foot + outward - along + up,
                        foot + outward + along + up, new Rect(0f, 0f, width / pictureMetres, tall));

                Side(-forward, right, size.x);
                Side(forward, -right, size.x);
                Side(right, forward, size.z);
                Side(-right, -forward, size.z);
                Quad(foot + up - right - forward, foot + up + right - forward, foot + up - right + forward,
                    foot + up + right + forward, new Rect(0f, 0f, size.x / pictureMetres, size.z / pictureMetres));
            }
        }
    }
}
