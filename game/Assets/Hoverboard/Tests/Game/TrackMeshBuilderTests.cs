using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine.TestTools.Constraints;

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
            foreach (var name in new[] { "Road", "Walls", "Ramps", "BoostPads", "ItemBoxes", "StartLine", "StartTowers", "Shortcuts", "Signs" })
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
                Child(shortcut, "Edges");
                Assert.AreEqual(2, shortcut.childCount, "no walls");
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

        /// <summary>The first row comes again at the end, or the picture would run backwards between them.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Road_HasUvs_ThatMeetAtTheStartLine(string id)
        {
            var track = Track(id);
            var mesh = MeshOf(Build(track), "Road");
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var last = vertices.Length - 2;

            Assert.AreEqual(vertices.Length, uvs.Length);
            Assert.LessOrEqual(track.LapLength / (last / 2), 2f);
            Assert.AreEqual(last / 2 * 6, mesh.triangles.Length);
            for (var side = 0; side < 2; side++)
            {
                Assert.Less(Vector3.Distance(vertices[side], vertices[last + side]), 0.001f);
                Assert.AreEqual(side, uvs[side].x);
                Assert.AreEqual(side, uvs[last + side].x);
                Assert.AreEqual(0f, uvs[side].y);
            }
            Assert.AreEqual(Mathf.Round(uvs[last].y), uvs[last].y, 1e-4f, "a whole number of pictures round the lap");
            Assert.AreEqual(track.LapLength / 8f, uvs[last].y, 0.5f, "eight metres each");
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
                vertices.Where(v => Flat(v, MainPoint(track, 0f, -track.Main.Sample(0f).HalfWidth)) < 0.9f)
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
        public void Signs_NameTheTrackAndAnnounceTheFirstPad_BesideTheRoad(string id)
        {
            var track = Track(id);
            var signs = Child(Build(track), "Signs");
            var pad = track.BoostPads[0].S;
            foreach (var (name, text, at) in new[] { ("TrackName", track.DisplayName, 0f), ("Boost", "BOOST", pad - 8f) })
            {
                var sign = Child(signs, name);
                Assert.AreEqual(text, sign.GetComponentInChildren<TextMesh>().text);
                var away = sign.position - MainPoint(track, at, 0f);
                var frame = track.Main.Sample(at);
                Assert.AreEqual(0f, Vector3.Dot(away, SimToUnity.ToUnity(frame.Forward)), 0.1f, name);
                var halfSign = Child(sign, "Panel").lossyScale.x * 0.5f;
                Assert.Greater(Mathf.Abs(Vector3.Dot(away, SimToUnity.ToUnity(frame.Right))) - halfSign,
                    frame.HalfWidth + 0.5f, $"{name}: nothing hangs over the road");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void SignText_FitsItsPanel(string id)
        {
            foreach (Transform sign in Child(Build(Track(id)), "Signs"))
            {
                sign.rotation = Quaternion.identity;
                var panel = Child(sign, "Panel").GetComponent<MeshRenderer>().bounds;
                var text = sign.GetComponentInChildren<TextMesh>().GetComponent<MeshRenderer>().bounds;
                Assert.Greater(text.size.x, 0.5f * panel.size.x, $"{sign.name}: the text has a size");
                Assert.Less(text.max.x, panel.max.x, sign.name);
                Assert.Greater(text.min.x, panel.min.x, sign.name);
                Assert.Less(text.max.y, panel.max.y, sign.name);
                Assert.Greater(text.min.y, panel.min.y, sign.name);
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void StartTowers_StandOnBothSidesOfTheRoad(string id)
        {
            var track = Track(id);
            var towers = Child(Build(track), "StartTowers");
            Assert.AreEqual(2, towers.childCount);
            var frame = track.Main.Sample(0f);
            var sides = new List<float>();
            foreach (Transform tower in towers)
            {
                foreach (var part in tower.GetComponentsInChildren<Renderer>())
                {
                    var away = part.bounds.center - MainPoint(track, 0f, 0f);
                    var lateral = Vector3.Dot(away, SimToUnity.ToUnity(frame.Right));
                    Assert.Greater(Mathf.Abs(lateral) - part.bounds.extents.x, frame.HalfWidth, "clear of the road");
                    sides.Add(Mathf.Sign(lateral));
                }
            }
            CollectionAssert.IsSupersetOf(sides, new[] { -1f, 1f });
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcut_IsPlanks_WithRaisedLitEdges(string id)
        {
            var track = Track(id);
            var view = Build(track);
            var shortcut = Child(view, "Shortcuts").GetChild(0);
            var planks = Child(shortcut, "Road").GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreNotSame(Child(view, "Road").GetComponent<MeshRenderer>().sharedMaterial, planks);

            var edges = Child(shortcut, "Edges");
            Assert.AreEqual(track.IsNight, edges.GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_EMISSION"));
            var path = track.Shortcuts[0].Path;
            var middle = path.Sample(path.Length * 0.5f);
            var centre = SimToUnity.ToUnity(middle.Position);
            var near = edges.GetComponent<MeshFilter>().sharedMesh.vertices
                .Where(v => Mathf.Abs(Vector3.Dot(v - centre, SimToUnity.ToUnity(middle.Forward))) < 1.1f).ToList();
            foreach (var side in new[] { -1f, 1f })
            {
                var strip = near.Where(v => side * Vector3.Dot(v - centre, SimToUnity.ToUnity(middle.Right)) > 0f).ToList();
                Assert.IsNotEmpty(strip, $"side {side}");
                Assert.Greater(strip.Max(v => v.y), centre.y + 0.08f, "raised");
                Assert.IsTrue(strip.All(v => Mathf.Abs(Mathf.Abs(Vector3.Dot(v - centre,
                    SimToUnity.ToUnity(middle.Right))) - middle.HalfWidth) < 0.4f), "at the edge");
            }
        }

        /// <summary>The two roads slope differently, so where they overlap one must be put under the other.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Planks_StayUnderTheMainRoad(string id)
        {
            var track = Track(id);
            var mesh = MeshOf(Build(track), "Shortcuts/Shortcut0/Road");
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var over = 0;
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var point = (vertices[triangles[t]] + vertices[triangles[t + 1]] + vertices[triangles[t + 2]]) / 3f;
                var nearest = 0f;
                for (var s = 0f; s < track.LapLength; s += 0.5f)
                    if (Flat(point, MainPoint(track, s, 0f)) < Flat(point, MainPoint(track, nearest, 0f))) nearest = s;
                var road = MainPoint(track, nearest, 0f);
                if (Flat(point, road) > track.Main.Sample(nearest).HalfWidth - 0.05f) continue;
                over++;
                Assert.Less(point.y, road.y - 0.02f, $"{point}");
            }
            Assert.Greater(over, 20);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void ShortcutEdges_StayOffTheMainRoad(string id)
        {
            var track = Track(id);
            var vertices = MeshOf(Build(track), "Shortcuts/Shortcut0/Edges").vertices;
            var main = new List<(Vector3 point, float halfWidth)>();
            for (var s = 0f; s < track.LapLength; s += 0.5f)
                main.Add((MainPoint(track, s, 0f), track.Main.Sample(s).HalfWidth));
            foreach (var vertex in vertices)
                Assert.IsTrue(main.All(at => Flat(vertex, at.point) > at.halfWidth - 0.3f), $"{vertex}");
        }

        [Test]
        public void WalledShortcut_IsRefused()
        {
            var track = Track("skypark");
            var open = track.Shortcuts[0];
            var walled = new Shortcut(track.Main, open.Path, open.EntryS, open.ExitS, open.GateLateralMin,
                open.GateLateralMax, hasWalls: true);
            var changed = new TrackDefinition("walled", "Walled", false, track.Main, track.Laps, track.Ramps.ToArray(),
                track.BoostPads.ToArray(), track.ItemBoxes.ToArray(), new[] { walled }, new[] { 1f, 2f, 3f });
            Assert.Throws<System.NotSupportedException>(() => Build(changed));
            Assert.IsNull(GameObject.Find("walled"), "nothing is left behind");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Walls_AreThick_ExceptWhereTheShortcutPasses(string id)
        {
            var track = Track(id);
            var view = Build(track);
            foreach (var side in new[] { -1f, 1f })
            {
                var vertices = MeshOf(view, side < 0f ? "Walls/Left" : "Walls/Right").vertices;
                var frame = track.Main.Sample(0f);
                var middle = MainPoint(track, 0f, 0f);
                var across = vertices.Where(v => Mathf.Abs(Vector3.Dot(v - middle, SimToUnity.ToUnity(frame.Forward))) < 0.1f
                        && Flat(v, middle) < 15f)
                    .Select(v => side * Vector3.Dot(v - middle, SimToUnity.ToUnity(frame.Right))).ToList();
                Assert.AreEqual(frame.HalfWidth, across.Min(), 0.02f, "none of it on the road");
                Assert.AreEqual(frame.HalfWidth + 0.8f, across.Max(), 0.02f);
            }
        }

        [Test]
        public void WallScan_DoesNotAllocate()
        {
            var track = Track("skypark");
            var openings = new WallOpenings(track);
            var near = track.Shortcuts[0].OpeningStartS;
            openings.Blocked(1f, near);
            Assert.That(() =>
            {
                openings.Blocked(1f, near);
                openings.Blocked(-1f, 0f);
            }, Is.Not.AllocatingGCMemory());
        }

        [TestCaseSource(nameof(TrackIds))]
        public void BoostPads_HaveChevrons_ThatRunForwards(string id)
        {
            var pad = Child(Build(Track(id)), "BoostPads/Pad0");
            // The picture moves on when the point it is read from moves back.
            Assert.Less(pad.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_Scroll").y, 0f);
            var uvs = pad.GetComponent<MeshFilter>().sharedMesh.uv;
            Assert.Greater(uvs[uvs.Length - 1].y, uvs[0].y);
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
