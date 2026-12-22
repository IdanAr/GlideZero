using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class TrackMeshBuilderTests
    {
        static readonly string[] TrackIds = { "skypark", "neon" };

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static TrackDefinition Track(string id) =>
            id == "neon" ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();

        TrackView Build(TrackDefinition track)
        {
            var look = _made.Add(track.IsNight ? WorldLook.Night() : WorldLook.Day());
            var view = TrackMeshBuilder.Build(track, look);
            _made.Add(view.gameObject);
            return view;
        }

        static Transform Child(Component parent, string path)
        {
            var child = parent.transform.Find(path);
            Assert.IsNotNull(child, path);
            return child;
        }

        static Mesh MeshOf(Component parent, string path) =>
            Child(parent, path).GetComponent<MeshFilter>().sharedMesh;

        static Vector3 MainPoint(TrackDefinition track, float s, float lateral)
        {
            var frame = track.Main.Sample(s);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * lateral;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>The distances along the main path of the vertices on one edge, near s.</summary>
        static List<float> EdgeDistancesNear(TrackDefinition track, Mesh mesh, float side, float s)
        {
            var found = new List<float>();
            foreach (var vertex in mesh.vertices)
                for (var d = -30f; d <= 30f; d += 0.05f)
                {
                    var edge = MainPoint(track, s + d, side * track.Main.Sample(s + d).HalfWidth);
                    if (Flat(vertex, edge) > 0.04f) continue;
                    found.Add(s + d);
                    break;
                }
            return found;
        }

        [Test]
        public void SimToUnity_CopiesEachComponent()
        {
            var converted = SimToUnity.ToUnity(new System.Numerics.Vector3(1f, 2f, 3f));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), converted);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Build_HasAllChildren_WithFeatureCounts(string id)
        {
            var track = Track(id);
            var view = Build(track);

            Assert.AreEqual(track.Id, view.gameObject.name);
            foreach (var name in new[] { "Road", "Walls", "Ramps", "BoostPads", "ItemBoxes", "StartLine", "Shortcuts", "Signs" })
                Child(view, name);
            Assert.AreEqual(2, Child(view, "Walls").childCount);
            Assert.AreEqual(track.Ramps.Count, Child(view, "Ramps").childCount);
            Assert.AreEqual(track.BoostPads.Count, Child(view, "BoostPads").childCount);
            Assert.AreEqual(track.ItemBoxes.Count, Child(view, "ItemBoxes").childCount);
            Assert.AreEqual(track.Shortcuts.Count, Child(view, "Shortcuts").childCount);
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = Child(view, "Shortcuts").GetChild(i);
                Child(shortcut, "Road");
                Assert.AreEqual(1, shortcut.childCount, "A wall-less shortcut is only road.");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RoadMesh_WidthMatchesHalfWidth(string id)
        {
            var track = Track(id);
            var vertices = MeshOf(Build(track), "Road").vertices;
            var rows = vertices.Length / 2;

            for (var k = 0; k < 10; k++)
            {
                var row = k * rows / 10;
                var s = row * track.LapLength / rows;
                var width = Vector3.Distance(vertices[2 * row], vertices[2 * row + 1]);
                Assert.AreEqual(2f * track.Main.Sample(s).HalfWidth, width, 0.05f, $"row {row}");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RoadMesh_ClosesAtTheStartLine_WithoutDuplicateRows(string id)
        {
            var track = Track(id);
            var mesh = MeshOf(Build(track), "Road");
            var vertices = mesh.vertices;
            var rows = vertices.Length / 2;

            Assert.LessOrEqual(track.LapLength / rows, 2f);
            Assert.AreEqual(rows * 6, mesh.triangles.Length, "one quad per row, the last one back to the first");
            Assert.Greater(Vector3.Distance(vertices[0], vertices[2 * rows - 2]), 1f);
            CollectionAssert.Contains(mesh.triangles, 2 * rows - 2);
            foreach (var normal in mesh.normals) Assert.Greater(normal.y, 0.9f, "the road faces up");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Walls_HaveGapAtShortcutGate(string id)
        {
            var track = Track(id);
            var view = Build(track);
            var shortcut = track.Shortcuts[0];
            var side = Mathf.Sign(shortcut.GateLateralMin + shortcut.GateLateralMax);
            var gateSide = side > 0f ? "Right" : "Left";
            var otherSide = side > 0f ? "Left" : "Right";
            var entry = shortcut.EntryS;
            var end = shortcut.OpeningStartS + shortcut.OpeningLength;

            var gate = EdgeDistancesNear(track, MeshOf(view, "Walls/" + gateSide), side, entry);
            CollectionAssert.IsEmpty(gate.Where(s => s > entry - 0.5f && s < entry + 6f).ToList());
            Assert.IsTrue(gate.Any(s => s > entry - 4f && s < entry - 0.5f), "wall up to the opening");
            Assert.IsTrue(gate.Any(s => s > end - 0.1f && s < end + 5f), "wall again after the mouth");

            var other = EdgeDistancesNear(track, MeshOf(view, "Walls/" + otherSide), -side, entry);
            Assert.IsTrue(other.Any(s => Mathf.Abs(s - entry) <= 1f), "no gap on the far side");
        }

        /// <summary>The wall's gap at the mouth is the simulation's opening, to the scan's quarter metre.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Walls_GapAtTheMouth_IsTheShortcutsOpening(string id)
        {
            var track = Track(id);
            var shortcut = track.Shortcuts[0];
            var gateSide = shortcut.Side > 0f ? "Right" : "Left";
            var start = shortcut.OpeningStartS;
            var end = start + shortcut.OpeningLength;

            var wall = EdgeDistancesNear(track, MeshOf(Build(track), "Walls/" + gateSide), shortcut.Side, start + 10f);
            CollectionAssert.IsEmpty(wall.Where(s => s > start + 0.05f && s < end - 0.05f).ToList(), "no wall in the opening");
            Assert.IsTrue(wall.Any(s => s <= start + 0.05f && s > start - 0.4f), "the wall stops at its start");
            Assert.IsTrue(wall.Any(s => s >= end - 0.05f && s < end + 0.4f), "and starts again at its end");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Walls_DoNotCrossTheShortcutRoad(string id)
        {
            var track = Track(id);
            var view = Build(track);
            var path = track.Shortcuts[0].Path;
            var halfWidth = path.Sample(0f).HalfWidth;
            // The centreline, finely: the shortcut may curve.
            var centreline = new List<Vector3>();
            for (var s = 0f; s < path.Length; s += 0.25f) centreline.Add(SimToUnity.ToUnity(path.Sample(s).Position));
            centreline.Add(SimToUnity.ToUnity(path.Sample(path.Length).Position));

            foreach (var side in new[] { "Left", "Right" })
            {
                var mesh = MeshOf(view, "Walls/" + side);
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                for (var i = 0; i < triangles.Length; i += 3)
                {
                    var centre = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                    // Most of the lap is nowhere near it.
                    if (Flat(centre, centreline[centreline.Count / 2]) > path.Length) continue;
                    var nearest = 0;
                    for (var k = 1; k < centreline.Count; k++)
                        if (Flat(centre, centreline[k]) < Flat(centre, centreline[nearest])) nearest = k;
                    // Off either end of the road is not on it.
                    if (nearest == 0 || nearest == centreline.Count - 1) continue;
                    Assert.Greater(Flat(centre, centreline[nearest]), halfWidth - 0.1f, $"{side} wall at {centre}");
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Walls_AreOneMetreHigh(string id)
        {
            var track = Track(id);
            var vertices = MeshOf(Build(track), "Walls/Left").vertices;
            var lowest = vertices.Min(v => v.y);
            Assert.AreEqual(SimToUnity.ToUnity(track.Main.Sample(0f).Position).y + 1f,
                vertices.Where(v => Flat(v, MainPoint(track, 0f, -track.Main.Sample(0f).HalfWidth)) < 0.05f)
                    .Max(v => v.y), 0.02f);
            Assert.GreaterOrEqual(lowest, -3.1f);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RampWedge_TopMatchesLipHeight(string id)
        {
            var track = Track(id);
            var view = Build(track);

            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ramp = track.Ramps[i];
                var lip = MainPoint(track, ramp.SLip, 0f);
                var forward = SimToUnity.ToUnity(track.Main.Sample(ramp.SLip).Forward);
                var vertices = Child(view, "Ramps").GetChild(i).GetComponent<MeshFilter>().sharedMesh.vertices;
                var atLip = vertices.Where(v => Mathf.Abs(Vector3.Dot(v - lip, forward)) < 0.1f).ToList();

                Assert.IsNotEmpty(atLip);
                Assert.AreEqual(ramp.LipHeight, atLip.Max(v => v.y) - lip.y, 0.02f, $"ramp {i}");
                Assert.AreEqual(2f * track.Main.Sample(ramp.SLip).HalfWidth,
                    atLip.Max(a => atLip.Max(b => Flat(a, b))), 0.05f, "spans the road");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RampWedge_FacesPointOutward(string id)
        {
            var track = Track(id);
            var view = Build(track);

            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ramp = track.Ramps[i];
                var lip = MainPoint(track, ramp.SLip, 0f);
                var forward = SimToUnity.ToUnity(track.Main.Sample(ramp.SLip).Forward);
                var mesh = Child(view, "Ramps").GetChild(i).GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                var centroid = vertices.Aggregate(Vector3.zero, (sum, v) => sum + v) / vertices.Length;
                var lipTriangles = 0;

                for (var t = 0; t < triangles.Length; t += 3)
                {
                    var a = vertices[triangles[t]];
                    var b = vertices[triangles[t + 1]];
                    var c = vertices[triangles[t + 2]];
                    var area = Vector3.Cross(b - a, c - a);
                    // The sides taper to nothing at the foot of the ramp.
                    if (area.magnitude < 0.001f) continue;

                    var normal = area.normalized;
                    Assert.Greater(Vector3.Dot(normal, (a + b + c) / 3f - centroid), 0f,
                        $"ramp {i}, triangle {t / 3} faces inward");

                    if (new[] { a, b, c }.Any(v => Mathf.Abs(Vector3.Dot(v - lip, forward)) > 0.1f)) continue;
                    lipTriangles++;
                    Assert.Greater(Vector3.Dot(normal, forward), 0.9f, $"ramp {i} lip face");
                }

                Assert.AreEqual(2, lipTriangles, $"ramp {i} lip face");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void SetBoxActive_TogglesOnlyThatSlot(string id)
        {
            var track = Track(id);
            var view = Build(track);
            var boxes = Child(view, "ItemBoxes");
            for (var i = 0; i < track.ItemBoxes.Count; i++)
            {
                var slot = track.ItemBoxes[i];
                var expected = MainPoint(track, slot.S, slot.Lateral) + Vector3.up;
                Assert.Less(Vector3.Distance(expected, boxes.GetChild(i).position), 0.05f, $"slot {i}");
            }

            view.SetBoxActive(2, false);
            for (var i = 0; i < boxes.childCount; i++)
                Assert.AreEqual(i != 2, boxes.GetChild(i).gameObject.activeSelf, $"slot {i}");

            view.SetBoxActive(2, true);
            Assert.IsTrue(boxes.GetChild(2).gameObject.activeSelf);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Signs_NameTheTrackAndAnnounceTheFirstPad(string id)
        {
            var track = Track(id);
            var signs = Child(Build(track), "Signs");

            var name = Child(signs, "TrackName");
            Assert.AreEqual(track.DisplayName, name.GetComponentInChildren<TextMesh>().text);
            var start = MainPoint(track, 0f, 0f);
            Assert.Less(Flat(name.position, start), 0.1f);
            Assert.Greater(name.position.y, start.y + 3f);

            var boost = Child(signs, "Boost");
            Assert.AreEqual("BOOST", boost.GetComponentInChildren<TextMesh>().text);
            var pad = track.BoostPads[0].S;
            var before = MainPoint(track, pad - 8f, 0f);
            Assert.Less(Flat(boost.position, before), track.Main.Sample(pad).HalfWidth + 3f);
        }

        [Test]
        public void NeonEdges_AreOnlyAtNight()
        {
            var night = Build(TrackLibrary.NeonDistrict());
            foreach (var side in new[] { "Left", "Right" })
            {
                var edge = Child(night, $"Walls/{side}/NeonEdge").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.IsTrue(edge.IsKeywordEnabled("_EMISSION"));
                Assert.Greater(ViewTestObjects.MaxChannel(edge.GetColor("_EmissionColor")), 1f);
            }

            var day = Build(TrackLibrary.SkyPark());
            Assert.IsNull(day.transform.Find("Walls/Left/NeonEdge"));
            Assert.IsNull(day.transform.Find("Walls/Right/NeonEdge"));
        }

        [Test]
        public void DestroyingTheTrack_DestroysItsMeshes()
        {
            var view = Build(TrackLibrary.SkyPark());
            var road = MeshOf(view, "Road");

            Object.DestroyImmediate(view.gameObject);

            Assert.IsTrue(road == null);
        }
    }
}
