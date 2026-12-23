using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>Builds a track from its simulation definition.</summary>
    public static class TrackMeshBuilder
    {
        const float BoxHeight = 1f;
        const float BoxSize = 1f;

        public static TrackView Build(TrackDefinition track, WorldLook look)
        {
            var root = new GameObject(track.Id);
            var assets = root.AddComponent<GeneratedAssets>();
            var view = root.AddComponent<TrackView>();
            var parent = root.transform;

            TrackSurface.Road(parent, assets, track, look);
            TrackWalls.Build(Group(parent, "Walls"), assets, track, look);
            TrackSurface.Ramps(Group(parent, "Ramps"), assets, track, look);
            TrackSurface.Pads(Group(parent, "BoostPads"), assets, track, look);
            view.Init(BuildBoxes(Group(parent, "ItemBoxes"), assets, track, look));
            TrackSurface.StartLine(parent, assets, track, look);
            TrackSurface.Shortcuts(Group(parent, "Shortcuts"), assets, track, look);
            TrackSigns.Build(Group(parent, "Signs"), track, look);
            return view;
        }

        static GameObject[] BuildBoxes(Transform parent, GeneratedAssets assets, TrackDefinition track,
            WorldLook look)
        {
            var boxes = new GameObject[track.ItemBoxes.Count];
            var cube = assets.Own(OutlineMesh.Smooth(Resources.GetBuiltinResource<Mesh>("Cube.fbx")));
            for (var i = 0; i < boxes.Length; i++)
            {
                var slot = track.ItemBoxes[i];
                var box = new GameObject("Box" + i);
                box.transform.SetParent(parent, false);
                box.transform.position = Point(track.Main, slot.S, slot.Lateral) + Vector3.up * BoxHeight;
                box.transform.rotation = Facing(track.Main, slot.S);
                box.transform.localScale = Vector3.one * BoxSize;
                box.AddComponent<MeshFilter>().sharedMesh = cube;
                box.AddComponent<MeshRenderer>().sharedMaterial = look.Box;
                boxes[i] = box;
            }
            return boxes;
        }
    }
}
