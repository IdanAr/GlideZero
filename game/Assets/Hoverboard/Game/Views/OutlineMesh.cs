using System.Collections.Generic;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Prepares meshes for the toon outline. It pushes vertices out along their tangent, which
    /// must hold a smoothed normal: along the real normals, hard edges would come apart.
    /// </summary>
    public static class OutlineMesh
    {
        /// <summary>A copy of the mesh with smoothed normals for tangents. The caller owns it.</summary>
        public static Mesh Smooth(Mesh source)
        {
            var mesh = Object.Instantiate(source);
            mesh.name = source.name;
            WriteSmoothNormals(mesh);
            return mesh;
        }

        /// <summary>
        /// Gives all vertices at one place the same tangent: the sum of the directions their
        /// faces look in, each direction counted once however many triangles share it.
        /// </summary>
        public static void WriteSmoothNormals(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var directions = new Dictionary<Vector3, List<Vector3>>();
            for (var i = 0; i < vertices.Length; i++)
            {
                if (!directions.TryGetValue(vertices[i], out var known))
                    directions.Add(vertices[i], known = new List<Vector3>());
                // Vector3's == allows for rounding.
                var isNew = true;
                foreach (var direction in known) isNew &= direction != normals[i];
                if (isNew) known.Add(normals[i]);
            }

            var tangents = new Vector4[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var sum = Vector3.zero;
                foreach (var direction in directions[vertices[i]]) sum += direction;
                // The two sides of a flat sheet cancel out.
                var smooth = sum.sqrMagnitude > 1e-6f ? sum.normalized : normals[i];
                tangents[i] = new Vector4(smooth.x, smooth.y, smooth.z, 1f);
            }
            mesh.tangents = tangents;
        }
    }
}
