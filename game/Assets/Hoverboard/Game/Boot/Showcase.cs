using System;
using System.Collections;
using System.IO;
using System.Linq;
using Hoverboard.Game.Art;
using Hoverboard.Game.Cameras;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Boot
{
    /// <summary>
    /// The -showcase [dir] run of a built player: saves pictures of the art library to dir or
    /// ./artifacts, by day and by night, then quits. Each rider is shown from four sides, the
    /// props on a lawn, and then riders and props beside the road from the game's own camera.
    /// </summary>
    public sealed class Showcase : MonoBehaviour
    {
        const string Flag = "-showcase";
        /// <summary>Race seconds before the road pictures: off the grid and at speed.</summary>
        const float RoadFrom = 5f;
        const float Settle = ChaseCamera.NameSeconds + 0.3f;
        const float TimeoutSeconds = 60f;
        const float DeckHeight = 0.36f;
        const float NightGlow = 1.6f;
        /// <summary>Riders carry a little of their own light at night, so they stand out from the road.</summary>
        const float RiderGlow = 0.45f;
        const float CloseView = 28f;
        static readonly Vector3 Stand = new Vector3(0f, 500f, 0f);

        public GameBootstrap Boot { get; set; }

        /// <summary>Where the pictures go, or null when they weren't asked for.</summary>
        public static string Folder(string[] args, string workingDirectory) =>
            SmokeRun.FolderAfter(Flag, args, workingDirectory);

        public static RaceConfig Config(TrackDefinition track, int riders) => SmokeRun.Config(track, riders);

        IEnumerator Start()
        {
            Application.runInBackground = true;
            var folder = Folder(Environment.GetCommandLineArgs(), Directory.GetCurrentDirectory());
            Directory.CreateDirectory(folder);
            var art = ArtLibrary.Load();
            if (art == null || art.Outfits.Count == 0)
            {
                Debug.LogError("SHOWCASE there are no outfits to show");
                Application.Quit(1);
                yield break;
            }

            // Pictures of the art, so without the race's markers.
            Camera.main.GetComponent<CameraOverlay>().enabled = false;
            var view = Camera.main.fieldOfView;
            foreach (var track in new[] { TrackLibrary.SkyPark(), TrackLibrary.NeonDistrict() })
            {
                Time.timeScale = 1f;
                Boot.Spectate(Config(track, art.Outfits.Count));
                var time = track.IsNight ? "night" : "day";
                var assets = Boot.Runner.View(0).gameObject.GetComponent<GeneratedAssets>();
                Camera.main.fieldOfView = view;
                yield return Road(art, track, assets, Path.Combine(folder, time));
                yield return Close(art, track.IsNight, assets, Path.Combine(folder, time));
            }
            Debug.Log("SHOWCASE done");
            Application.Quit(0);
        }

        IEnumerator Road(ArtLibrary art, TrackDefinition track, GeneratedAssets assets, string name)
        {
            Boot.Chase.enabled = true;
            Boot.Chase.SetMode(CameraMode.RaisedChase);
            for (var i = 0; i < art.Outfits.Count; i++)
            {
                var pose = Boot.Runner.View(i).Pose;
                foreach (var shape in pose.GetComponentsInChildren<Renderer>()) shape.enabled = false;
                Boot.Runner.View(i).Shield.GetComponent<Renderer>().enabled = false;
                // The view's root rides half a metre over the road.
                Rider(art, i, pose, new Vector3(0f, DeckHeight - 0.5f, 0f), track.IsNight, assets);
            }

            var from = Time.realtimeSinceStartup;
            var sim = Boot.Runner.Sim;
            while (Time.realtimeSinceStartup - from < TimeoutSeconds
                   && (sim.RaceSeconds < RoadFrom || Time.realtimeSinceStartup - from < Settle)) yield return null;
            Time.timeScale = 0f;

            var leader = sim.Rider(Boot.Chase.Target);
            var roadside = Holder(Vector3.zero);
            var side = 1f;
            var ahead = 4f;
            foreach (var prop in art.Props)
            {
                var frame = track.SampleRider(leader.PathId, leader.S + ahead);
                var lawn = Lawn(assets, track.IsNight);
                lawn.SetParent(roadside, false);
                lawn.position = SimToUnity.ToUnity(frame.Position)
                    + SimToUnity.ToUnity(frame.Right) * (side * (frame.HalfWidth + 4.5f));
                // Its front to the riders coming towards it.
                Prop(prop, lawn, track.IsNight, assets).rotation =
                    Quaternion.LookRotation(-SimToUnity.ToUnity(frame.Forward), Vector3.up);
                side = -side;
                ahead += 5f;
            }
            yield return Shoot(name + "-road.png");

            Boot.Chase.enabled = false;
            var rider = Boot.Runner.View(Boot.Chase.Target).transform;
            var cam = Camera.main.transform;
            cam.position = rider.position + rider.rotation * new Vector3(2.6f, 2.2f, -4.2f);
            cam.LookAt(rider.position + Vector3.up * 0.7f);
            yield return Shoot(name + "-road-close.png");
            ViewMaterials.Destroy(roadside.gameObject);
        }

        IEnumerator Close(ArtLibrary art, bool night, GeneratedAssets assets, string name)
        {
            Boot.Chase.enabled = false;
            Camera.main.fieldOfView = CloseView;
            var cam = Camera.main.transform;
            for (var i = 0; i < art.Outfits.Count; i++)
            {
                var stand = Holder(Stand);
                for (var turn = 0; turn < 4; turn++)
                {
                    var place = Child(stand, new Vector3((turn - 1.5f) * 2.3f, 0f, 0f), 150f + 90f * turn);
                    Rider(art, i, place, new Vector3(0f, DeckHeight, 0f), night, assets);
                }
                cam.position = Stand + new Vector3(0f, 4.2f, -10.5f);
                cam.LookAt(Stand + new Vector3(0f, 1.1f, 0f));
                yield return Shoot($"{name}-{art.Outfits[i].Id}.png");
                ViewMaterials.Destroy(stand.gameObject);
            }

            var props = Holder(Stand);
            for (var i = 0; i < art.Props.Count; i++)
            {
                var lawn = Lawn(assets, night);
                lawn.SetParent(props, false);
                lawn.localPosition = new Vector3((i - (art.Props.Count - 1) / 2f) * 5.5f, 0f, 0f);
                Prop(art.Props[i], lawn, night, assets).localRotation = Quaternion.Euler(0f, 205f, 0f);
            }
            cam.position = Stand + new Vector3(0f, 6f, -14f);
            cam.LookAt(Stand + new Vector3(0f, 1.5f, 0f));
            yield return Shoot(name + "-props.png");
            ViewMaterials.Destroy(props.gameObject);
        }

        Transform Holder(Vector3 position)
        {
            var holder = new GameObject("Showcase").transform;
            holder.SetParent(Boot.Runner.transform, false);
            holder.position = position;
            return holder;
        }

        static Transform Child(Transform parent, Vector3 position, float yaw)
        {
            var child = new GameObject("Place").transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            child.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return child;
        }

        /// <summary>A rider in a still riding stance on a board, whose deck is at the given place.</summary>
        static void Rider(ArtLibrary art, int outfit, Transform parent, Vector3 deck,
            bool night, GeneratedAssets assets)
        {
            var board = Instantiate(art.Board(Boards.Allround.Id), parent, false).transform;
            board.localPosition = deck;
            var rider = Instantiate(art.Outfit(outfit).Model, parent, false).transform;
            rider.localPosition = deck;
            // Sideways, with the left shoulder to the front.
            rider.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Stance(rider);
            if (!night) return;
            Glow(board, RiderGlow, assets);
            Glow(rider, RiderGlow, assets);
        }

        // Task 6's clips replace this.
        static void Stance(Transform rider)
        {
            var bones = rider.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.Single(bone => bone.name.EndsWith(":" + name));
            void Turn(string bone, Vector3 axis, float degrees) => Bone(bone).rotation =
                Quaternion.AngleAxis(degrees, rider.TransformDirection(axis)) * Bone(bone).rotation;

            var foot = Bone("LeftFoot").position.y;
            foreach (var side in new[] { "Left", "Right" })
            {
                Turn(side + "UpLeg", Vector3.right, -45f);
                Turn(side + "Leg", Vector3.right, 72f);
                Turn(side + "Foot", Vector3.right, -27f);
            }
            Turn("Spine", Vector3.right, 16f);
            Turn("LeftArm", Vector3.forward, -35f);
            Turn("RightArm", Vector3.forward, 35f);
            Turn("Neck", Vector3.up, -25f);
            Turn("Head", Vector3.up, -35f);
            Bone("Hips").position += Vector3.up * (foot - Bone("LeftFoot").position.y);
        }

        static Transform Lawn(GeneratedAssets assets, bool night)
        {
            var lawn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ViewMaterials.Destroy(lawn.GetComponent<Collider>());
            lawn.name = "Lawn";
            lawn.GetComponent<Renderer>().sharedMaterial = assets.Own(
                ViewMaterials.Toon("Lawn", ViewMaterials.Hex(night ? "#1B4A4A" : "#5DB83E")));
            var place = new GameObject("Lawn").transform;
            lawn.transform.SetParent(place, false);
            lawn.transform.localScale = new Vector3(5f, 0.1f, 5f);
            lawn.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            return place;
        }

        static Transform Prop(PropArt prop, Transform parent, bool night, GeneratedAssets assets)
        {
            var made = Instantiate(prop.Model, parent, false);
            if (night && prop.Id.Contains("sign")) Glow(made.transform, NightGlow, assets);
            return made.transform;
        }

        /// <summary>Lit by its own picture: bright tubes glow and a dark panel doesn't.</summary>
        static void Glow(Transform model, float strength, GeneratedAssets assets)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                var material = assets.Own(new Material(part.sharedMaterial));
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", material.mainTexture);
                material.SetColor("_EmissionColor", Color.white * strength);
                part.sharedMaterial = material;
            }
        }

        static IEnumerator Shoot(string path)
        {
            // Two frames to draw what has just been moved, two to write the file.
            for (var i = 0; i < 2; i++) yield return null;
            ScreenCapture.CaptureScreenshot(path);
            for (var i = 0; i < 2; i++) yield return null;
            Debug.Log("SHOWCASE picture " + path);
        }
    }
}
