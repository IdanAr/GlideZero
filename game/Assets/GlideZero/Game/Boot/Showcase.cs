using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Cameras;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Game.UI;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Boot
{
    /// <summary>
    /// The -showcase [dir] run of a built player: saves pictures of the art library to dir or
    /// ./artifacts, by day and by night, then quits. Each rider is shown from four sides, the
    /// props on a lawn, and then riders and props beside the road from the game's own camera.
    /// </summary>
    public sealed class Showcase : MonoBehaviour
    {
        const string Flag = "-showcase";
        const string MenusOnlyFlag = "-menus";
        const string StreetOnlyFlag = "-street";
        const string StandOnlyFlag = "-stand";
        /// <summary>Every mix of the street riders' clothes: standing, and in every move.</summary>
        const string ClothesOnlyFlag = "-clothes";
        /// <summary>Every head, piece and board by itself, for tools/art/parts.py to cut out.</summary>
        const string PartsOnlyFlag = "-parts";
        /// <summary>The Rider tab, the shop and the first start.</summary>
        const string RiderOnlyFlag = "-rider";
        /// <summary>Moments of a race, to pick the menu's pictures from: on Sky Park, or with -alley or -city there.</summary>
        const string CardsOnlyFlag = "-cards";
        /// <summary>With -cards: one rider alone, for Time Attack.</summary>
        const string AloneFlag = "-alone";
        /// <summary>With -menus: only the menu, or only the race display, pause and results. Side by side they take half the time.</summary>
        const string PagesOnlyFlag = "-pages";
        const string RacingOnlyFlag = "-racing";
        const string AlleyOnlyFlag = "-alley";
        const string CityOnlyFlag = "-city";
        /// <summary>A whole race on Back Alleys, or with -city on Neon city, or with -sky on Sky Park.</summary>
        const string WholeRaceFlag = "-race";
        const string SkyOnlyFlag = "-sky";
        /// <summary>With -race: seen from camera B.</summary>
        const string RaisedFlag = "-raised";
        /// <summary>The perks in use on Back Alleys, or with -city on Neon city.</summary>
        const string PerksOnlyFlag = "-perks";
        const float RacePictureEvery = 0.5f;
        const float AlleyEvery = 32f;
        /// <summary>Race seconds before the road pictures: off the grid and at speed.</summary>
        const float RoadFrom = 5f;
        const float Settle = ChaseCamera.NameSeconds + 0.3f;
        const float TimeoutSeconds = 60f;
        /// <summary>How long to wait for a rider to be in the middle of a trick.</summary>
        const float TrickTimeoutSeconds = 25f;
        static readonly (RiderClip clip, float time)[] Moves =
        {
            (RiderClip.LeanLeft, 0f), (RiderClip.LeanRight, 0f), (RiderClip.Boost, 0f), (RiderClip.Crash, 0f),
            (RiderClip.Grab, 0.5f), (RiderClip.Tailwhip, 0.4f), (RiderClip.Superman, 0.5f), (RiderClip.Corkscrew, 0.35f)
        };
        static readonly (RiderClip clip, float time)[] StreetMoves =
        {
            (RiderClip.Ride, 0f), (RiderClip.Boost, 0f), (RiderClip.Brake, 0f), (RiderClip.Crouch, 1f),
            (RiderClip.LeanLeft, 0f), (RiderClip.LeanRight, 0f), (RiderClip.DriftLeft, 0f), (RiderClip.DriftRight, 0f),
            (RiderClip.StumbleLeft, 0.4f), (RiderClip.StumbleRight, 0.4f), (RiderClip.ShoveLeft, 0.4f), (RiderClip.ShoveRight, 0.4f),
            (RiderClip.Fall, 0.3f), (RiderClip.Fall, 0.62f), (RiderClip.Fall, 1f), (RiderClip.GetUp, 0.5f),
            (RiderClip.Air, 0f), (RiderClip.Grab, 0.5f), (RiderClip.Superman, 0.5f), (RiderClip.Cheer, 0f)
        };
        const float CloseView = 28f;
        const float PlaceBack = 18f;
        const float PlaceUp = 22f;
        const float WindSpeed = 20f;
        static readonly Vector3 Stand = new Vector3(0f, 500f, 0f);

        public GameBootstrap Boot { get; set; }

        /// <summary>Where the pictures go, or null when they weren't asked for.</summary>
        public static string Folder(string[] args, string workingDirectory) =>
            SmokeRun.FolderAfter(Flag, args, workingDirectory);

        /// <summary>Like the smoke run's race, with every board in it.</summary>
        public static RaceConfig Config(TrackDefinition track, int riders)
        {
            var config = SmokeRun.Config(track, riders);
            for (var i = 0; i < riders; i++) config.Riders[i].Board = BoardOf(i);
            return config;
        }

        static BoardDefinition BoardOf(int rider) => Boards.All[rider % Boards.All.Count];

        IEnumerator Start()
        {
            Application.runInBackground = true;
            var folder = Folder(Environment.GetCommandLineArgs(), Directory.GetCurrentDirectory());
            Directory.CreateDirectory(folder);
            var art = ArtLibrary.Load();
            // Pictures of the art, so without the race's markers.
            Camera.main.GetComponent<CameraOverlay>().enabled = false;
            var view = Camera.main.fieldOfView;
            bool Asked(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
            if (Asked(WholeRaceFlag))
            {
                if (Asked(RaisedFlag)) Boot.Chase.SetMode(CameraMode.RaisedChase);
                yield return WholeRace(Asked(CityOnlyFlag) ? TrackLibrary.NeonCity()
                    : Asked(SkyOnlyFlag) ? TrackLibrary.SkyPark() : TrackLibrary.BackAlleys(), folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(StandOnlyFlag))
            {
                yield return Stands(art, folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(PartsOnlyFlag))
            {
                yield return Parts(art, folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(RiderOnlyFlag))
            {
                yield return RiderPages(folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(PerksOnlyFlag))
            {
                var track = Asked(CityOnlyFlag) ? TrackLibrary.NeonCity() : TrackLibrary.BackAlleys();
                yield return PerkPictures.Take(Boot, track, Path.Combine(folder, "perks-" + track.Id), Shoot);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(CardsOnlyFlag))
            {
                var track = Asked(CityOnlyFlag) ? TrackLibrary.NeonCity() : Asked(AlleyOnlyFlag) ? TrackLibrary.BackAlleys() : TrackLibrary.SkyPark();
                yield return Cards(track, Path.Combine(folder, track.Id), Asked(AloneFlag));
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(ClothesOnlyFlag))
            {
                Boot.Spectate(Config(TrackLibrary.SkyPark(), 2));
                yield return new WaitForSecondsRealtime(Settle);
                yield return Clothes(art, Boot.Runner.View(0).gameObject.GetComponent<GeneratedAssets>(), folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (Asked(StreetOnlyFlag))
            {
                Boot.Spectate(Config(TrackLibrary.SkyPark(), 2));
                // The picture comes up out of black when a race begins.
                yield return new WaitForSecondsRealtime(Settle);
                yield return Street(art, Boot.Runner.View(0).gameObject.GetComponent<GeneratedAssets>(), folder);
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            if (!Asked(MenusOnlyFlag) && !Asked(CityOnlyFlag))
            {
                yield return RoundTheStreets(TrackLibrary.BackAlleys(), Path.Combine(folder, "alley"));
                yield return Moments(Path.Combine(folder, "alley"));
            }
            if (!Asked(MenusOnlyFlag) && !Asked(AlleyOnlyFlag))
                yield return RoundTheStreets(TrackLibrary.NeonCity(), Path.Combine(folder, "city"));
            if (Asked(AlleyOnlyFlag) || Asked(CityOnlyFlag))
            {
                Debug.Log("SHOWCASE done");
                Application.Quit(0);
                yield break;
            }
            var tracks = Asked(MenusOnlyFlag)
                ? Array.Empty<TrackDefinition>()
                : new[] { TrackLibrary.SkyPark(), TrackLibrary.NeonDistrict() };
            foreach (var track in tracks)
            {
                Time.timeScale = 1f;
                Boot.Spectate(Config(track, art.Outfits.Count));
                var time = track.IsNight ? "night" : "day";
                var assets = Boot.Runner.View(0).gameObject.GetComponent<GeneratedAssets>();
                Camera.main.fieldOfView = view;
                yield return Road(art, track, assets, Path.Combine(folder, time));
                yield return Close(art, track.IsNight, assets, Path.Combine(folder, time));
                if (!track.IsNight) yield return Street(art, assets, folder);
            }
            yield return Menus(folder, !Asked(RacingOnlyFlag), !Asked(PagesOnlyFlag));
            Debug.Log("SHOWCASE done");
            Application.Quit(0);
        }

        IEnumerator Road(ArtLibrary art, TrackDefinition track, GeneratedAssets assets, string name)
        {
            Boot.Chase.enabled = true;
            Boot.Chase.SetMode(CameraMode.RaisedChase);
            for (var i = 0; i < art.Outfits.Count; i++)
                Boot.Runner.View(i).Shield.GetComponent<Renderer>().enabled = false;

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
            yield return SideBySide(art, track, assets, name);
            yield return Places(track, name);
            yield return Effects(track, name);

            Boot.Chase.enabled = false;
            var rider = Boot.Runner.View(Boot.Chase.Target).transform;
            var cam = Camera.main.transform;
            cam.position = rider.position + rider.rotation * new Vector3(2.6f, 2.2f, -4.2f);
            cam.LookAt(rider.position + Vector3.up * 0.7f);
            yield return Shoot(name + "-road-close.png");
            ViewMaterials.Destroy(roadside.gameObject);
            yield return Postcards(track, name);

            Boot.Chase.enabled = true;
            Time.timeScale = 1f;
            from = Time.realtimeSinceStartup;
            var performing = -1;
            while (performing < 0 && Time.realtimeSinceStartup - from < TrickTimeoutSeconds)
            {
                yield return null;
                for (var i = 0; i < art.Outfits.Count; i++)
                {
                    var trick = sim.Rider(i).Trick;
                    if (trick.Performing && trick.Elapsed > 0.4f * trick.Duration) performing = i;
                }
            }
            Time.timeScale = 0f;
            if (performing < 0) yield break;
            yield return Shoot(name + "-trick.png");
            Boot.Chase.enabled = false;
            rider = Boot.Runner.View(performing).transform;
            cam.position = rider.position + rider.rotation * new Vector3(3.6f, 2.4f, -5.6f);
            cam.LookAt(rider.position + Vector3.up * 0.4f);
            yield return Shoot(name + "-trick-close.png");
        }

        /// <summary>Hard rivals race a street track to the end: a picture every half second, and each hit in the log.</summary>
        IEnumerator WholeRace(TrackDefinition track, string folder)
        {
            const float limit = 300f;
            var config = SmokeRun.Config(track);
            config.Track = track;
            Boot.Spectate(config);
            var sim = Boot.Runner.Sim;
            void Tell(IReadOnlyList<SimEvent> events)
            {
                foreach (var e in events)
                    if (e.Rider >= 0) Debug.Log($"RACE {sim.Tick / 60f:0.00} rider={e.Rider} s={sim.Rider(e.Rider).S:0} {e.Type} {e.Value}");
            }
            Boot.Runner.Ticked += Tell;
            // As fast as it can go, so that the log tells what a camera costs.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var frames = Time.frameCount;
            var from = Time.time;
            var next = 0;
            while (sim.Phase != RacePhase.Finished && Time.time - from < limit)
            {
                if (Time.time - from >= next * RacePictureEvery)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"race-{next++:000}.png"));
                    if (next % 20 == 0) Debug.Log($"RACE {next} pictures, {(Time.frameCount - frames) / (Time.time - from):0} frames a second");
                }
                yield return null;
            }
            Boot.Runner.Ticked -= Tell;
            Debug.Log($"RACE over={sim.Phase == RacePhase.Finished} pictures={next}");
            // The last picture is still being written.
            for (var i = 0; i < 3; i++) yield return null;
        }

        /// <summary>A street track all the way round as the race camera sees it, then what is on its road from near by.</summary>
        IEnumerator RoundTheStreets(TrackDefinition track, string name)
        {
            Time.timeScale = 1f;
            Boot.Spectate(Config(track, 6));
            yield return new WaitForSecondsRealtime(Settle);
            Time.timeScale = 0f;
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            var view = Camera.main.fieldOfView;
            Camera.main.fieldOfView = CameraModes.RaisedChase.FovDeg;
            var stops = Mathf.CeilToInt(track.LapLength / AlleyEvery);
            for (var i = 0; i < stops; i++)
            {
                var frame = track.Main.Sample(i * AlleyEvery);
                var at = SimToUnity.ToUnity(frame.Position);
                var forward = SimToUnity.ToUnity(frame.Forward);
                cam.position = at - forward * CameraModes.RaisedChase.Back + Vector3.up * CameraModes.RaisedChase.Up;
                cam.LookAt(at + forward * CameraModes.RaisedChase.LookAhead);
                yield return Shoot($"{name}-{i:00}.png");
            }
            // The race would draw its own moment over the ones that are wanted here.
            Boot.Runner.enabled = false;
            var shown = FindAnyObjectByType<TrackView>();
            foreach (var (kind, seconds) in track.Obstacles.Select(o => o.Kind).Distinct()
                .SelectMany(kind => kind == ObstacleKind.Laser ? new[] { (kind, 0f), (kind, 1f), (kind, 1.7f), (kind, 2.5f) } : new[] { (kind, 0f) }))
            {
                shown.ShowHazards(seconds);
                var obstacle = track.Obstacles.First(o => o.Kind == kind);
                var frame = track.Main.Sample(obstacle.S);
                var at = SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * obstacle.Lateral;
                cam.position = at - SimToUnity.ToUnity(frame.Forward) * 9f + SimToUnity.ToUnity(frame.Right) * 3f + Vector3.up * 5f;
                cam.LookAt(at + Vector3.up * 0.5f);
                yield return Shoot($"{name}-near-{kind}{(kind == ObstacleKind.Laser ? $"-{seconds}" : "")}.png");
            }
            Boot.Runner.enabled = true;
            Camera.main.fieldOfView = view;
            yield return Postcards(track, name);
        }

        /// <summary>The street race as it is played: a drift at each charge, then the picture a fall makes.</summary>
        IEnumerator Moments(string name)
        {
            var chase = Boot.Chase;
            chase.enabled = true;
            chase.SetMode(CameraMode.RaisedChase);
            var charged = 0;
            void Watch(IReadOnlyList<SimEvent> events)
            {
                foreach (var e in events)
                    if (e.Type == SimEventType.DriftCharged && e.Rider == chase.Target) charged = e.Value;
            }
            Boot.Runner.Ticked += Watch;
            Time.timeScale = 1f;
            var from = Time.realtimeSinceStartup;
            for (var level = 1; level <= 2; level++)
            {
                while (charged < level && Time.realtimeSinceStartup - from < TimeoutSeconds / 2f) yield return null;
                if (charged < level) break;
                yield return new WaitForSeconds(0.15f);
                yield return Shoot($"{name}-drift-{level}.png");
            }
            Boot.Runner.Ticked -= Watch;
            chase.OnEvents(new[] { new SimEvent(SimEventType.Fell, chase.Target) });
            yield return Shoot(name + "-flash.png");
            yield return Slick(ObstacleKind.Ice, SimEventType.SlidOnIce, name);
            yield return Slick(ObstacleKind.Puddle, SimEventType.HitWater, name);
        }

        /// <summary>What ice and water do to a rider, on a patch right across the road, which the rival can't go round.</summary>
        IEnumerator Slick(ObstacleKind kind, SimEventType told, string name)
        {
            var alleys = TrackLibrary.BackAlleys();
            var config = Config(alleys, 2);
            config.Track = new TrackDefinition(alleys.Id, alleys.DisplayName, false, alleys.Main, alleys.Laps, new Ramp[0],
                new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f },
                new[] { new TrackObstacle(kind, 120f, 0f, 7f, 8f, 0f) }, alleys.Rules);
            Boot.Spectate(config);
            Boot.Chase.SetMode(CameraMode.RaisedChase);
            var felt = false;
            void Watch(IReadOnlyList<SimEvent> events)
            {
                foreach (var e in events)
                    if (e.Type == told && e.Rider == Boot.Chase.Target) felt = true;
            }
            Boot.Runner.Ticked += Watch;
            Time.timeScale = 1f;
            var from = Time.realtimeSinceStartup;
            while (!felt && Time.realtimeSinceStartup - from < TimeoutSeconds / 2f) yield return null;
            Boot.Runner.Ticked -= Watch;
            for (var part = 1; part <= 5; part++)
            {
                yield return new WaitForSeconds(0.08f);
                yield return Shoot($"{name}-{kind}-{part}.png");
            }
        }

        /// <summary>The sizes the screens must fit: small, usual and very wide.</summary>
        static readonly (int width, int height)[] Sizes = { (1280, 720), (1920, 1080), (3440, 1440) };

        /// <summary>The menus at every size, with records that aren't the player's.</summary>
        IEnumerator Menus(string folder, bool pages, bool racing)
        {
            var records = Path.Combine(Application.temporaryCachePath, "showcase-medals.json");
            File.Delete(records);
            var medals = new MedalStore(records);
            medals.Record(TrackLibrary.All[0].RecordId, 83.25f, Medal.Gold);
            var flow = new GameFlow();
            var screens = Screens(flow, medals);
            if (pages) yield return MenuPages(screens, flow, folder);
            // The tuning panel goes on top of a menu.
            var tuning = gameObject.AddComponent<StatDebugPanel>();
            tuning.Flow = flow;
            tuning.Toggle();
            yield return Shoot(Path.Combine(folder, "Tuning.png"));
            ViewMaterials.Destroy(tuning);
            if (racing) yield return RaceScreens(screens, flow, folder);
            ViewMaterials.Destroy(screens.gameObject);

            // As it will be with many tracks.
            var many = Screens(new GameFlow(), medals, MadeUp(24));
            many.Menu.Play.PickTrack();
            yield return AtSizes(many, folder, "Tracks-many");
            ViewMaterials.Destroy(many.gameObject);
            File.Delete(records);
        }

        ScreenHost Screens(GameFlow flow, MedalStore medals, IReadOnlyList<TrackDefinition> tracks = null) =>
            ScreenHost.Create(transform, flow, medals, FindAnyObjectByType<Light>(), Boot.Runner, Boot.Chase,
                new SoundSettings(Path.Combine(Application.temporaryCachePath, "unattended-sound.json")), tracks);

        static TrackDefinition[] MadeUp(int count)
        {
            var all = TrackLibrary.All;
            return Enumerable.Range(0, count).Select(i =>
            {
                var like = all[i % all.Count];
                return new TrackDefinition(like.Id, $"{like.DisplayName} {i + 1}", like.IsNight, like.Main, like.Laps, like.Ramps, like.BoostPads,
                    like.ItemBoxes, like.Shortcuts, like.MedalSeconds, like.Obstacles, like.Rules, "made-up-" + i,
                    (TrackLevel)(i / 3 % 3), like.World);
            }).ToArray();
        }

        IEnumerator MenuPages(ScreenHost screens, GameFlow flow, string folder)
        {
            var menu = screens.Menu;
            yield return Pace(menu);
            yield return AtSizes(screens, folder, "Home");
            foreach (var track in TrackLibrary.All)
            {
                menu.Play.Choose(track);
                yield return AtSizes(screens, folder, "Home-" + track.Id);
                menu.Play.PickTrack();
                yield return AtSizes(screens, folder, "Tracks-" + track.Id);
                menu.Show(Tab.Play);
            }
            menu.Play.Choose(RaceMode.TimeAttack);
            yield return AtSizes(screens, folder, "Home-clock");
            menu.Play.PickTrack();
            yield return AtSizes(screens, folder, "Tracks-clock");
            menu.Show(Tab.Play);
            menu.Play.Choose(RaceMode.Solo);

            flow.Equipped.ToggleTrick(flow.Equipped.Tricks[0]);
            yield return AtSizes(screens, folder, "Home-three-tricks");
            menu.Show(Tab.Rider);
            yield return AtSizes(screens, folder, "Rider-three-tricks");
            flow.Equipped.ToggleTrick(7);
            for (var character = 0; character < flow.Equipped.Heads.Count; character++)
                for (var board = 0; board < Boards.All.Count; board++)
                {
                    Dress(flow.Equipped, character, board % 2);
                    flow.Equipped.Ride(Boards.All[board]);
                    menu.Show(Tab.Rider);
                    yield return AtSizes(screens, folder, $"Rider-{character}-{board}");
                }
            // The longest board, in a move that needs little room and in the one that needs the most.
            flow.Equipped.Ride(Boards.Rocket);
            foreach (var trick in new[] { 1, 5 })
            {
                menu.Rider.Open(RiderLine.Tricks);
                menu.Rider.TrickButton(trick).Focus();
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shoot(Path.Combine(folder, $"Rider-trick-{trick}.png"));
                yield return new WaitForSecondsRealtime(2f);
            }

            menu.Show(Tab.Records);
            yield return AtSizes(screens, folder, "Records");
            menu.Show(Tab.Settings);
            yield return AtSizes(screens, folder, "Settings");
            menu.Settings.AskToQuit();
            yield return AtSizes(screens, folder, "Settings-quit");
            menu.Show(Tab.Play);
        }

        /// <summary>Every list of the Rider tab, and the shop from trying on to buying. Then the first start.</summary>
        IEnumerator RiderPages(string folder)
        {
            var file = Path.Combine(Application.temporaryCachePath, "showcase-locker.json");
            File.Delete(file);
            var medals = new MedalStore(file + ".medals");
            var flow = new GameFlow();
            var screens = Screens(flow, medals);
            var (menu, tab) = (screens.Menu, screens.Menu.Rider);
            menu.Show(Tab.Rider);
            foreach (RiderLine line in Enum.GetValues(typeof(RiderLine)))
            {
                tab.Open(line);
                yield return AtSizes(screens, folder, $"Tab-{line}");
            }
            flow.Locker.EarnRace(520);
            foreach (var (line, piece) in new[] { (RiderLine.Top, 1), (RiderLine.Top, 2), (RiderLine.Legs, 2), (RiderLine.Shoes, 0) })
            {
                tab.Open(line);
                tab.OpenShop(true);
                if (piece > 0) tab.Press(piece);
                yield return AtSizes(screens, folder, $"Shop-{line}-{piece}");
            }
            tab.PressBuy();
            yield return AtSizes(screens, folder, "Shop-question");
            yield return new WaitForSecondsRealtime(0.3f);
            tab.PressBuy();
            yield return new WaitForSecondsRealtime(3f);
            yield return AtSizes(screens, folder, "Shop-bought");
            tab.OpenShop(true);
            yield return AtSizes(screens, folder, "Shop-too-few");
            flow.Locker.EarnRace(5000);
            foreach (var piece in flow.Equipped.Pieces.All) flow.Locker.TryBuy(piece);
            tab.OpenShop(true);
            yield return AtSizes(screens, folder, "Shop-sold-out");
            tab.OpenShop(false);
            yield return AtSizes(screens, folder, "Shop-all-yours");
            ViewMaterials.Destroy(screens.gameObject);

            var locker = new Locker(file, PieceCatalog.Default);
            locker.PayMedals("neon-city", Medal.Silver);
            var first = Screens(new GameFlow(null, EquippedSet.Load(null, locker)), medals);
            yield return AtSizes(first, folder, "First-start");
            first.Menu.First.ChooseHead(3);
            first.Menu.First.ChooseSet(2);
            yield return AtSizes(first, folder, "First-start-chosen");
            ViewMaterials.Destroy(first.gameObject);
            File.Delete(file);
        }

        /// <summary>How fast each tab is drawn, with nothing to wait for.</summary>
        static IEnumerator Pace(Hub menu)
        {
            var before = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            foreach (var tab in new[] { Tab.Play, Tab.Rider, Tab.Records, Tab.Settings })
            {
                menu.Show(tab);
                yield return new WaitForSecondsRealtime(0.5f);
                var (from, frames) = (Time.realtimeSinceStartup, 0);
                for (; Time.realtimeSinceStartup - from < 1.5f; frames++) yield return null;
                Debug.Log($"SHOWCASE {tab} {(Time.realtimeSinceStartup - from) * 1000f / frames:0.00} ms a frame");
            }
            QualitySettings.vSyncCount = before;
            menu.Show(Tab.Play);
        }

        /// <summary>One rider as they were made, buying what isn't owned. For pictures and tests: it is no way to play.</summary>
        internal static void Dress(EquippedSet set, int rider, int colours)
        {
            set.WearHead(set.Heads[rider]);
            foreach (var piece in set.Pieces.Sets.Single(made => made.Outfit == set.Head).Pieces)
            {
                if (set.Piece(piece.Slot) != piece && !set.Locker.Owns(piece))
                {
                    set.Locker.EarnRace(piece.Price);
                    set.Locker.TryBuy(piece);
                }
                set.Wear(piece, colours);
            }
        }

        static IEnumerator AtSizes(ScreenHost screens, string folder, string name)
        {
            foreach (var (width, height) in Sizes)
            {
                var target = new RenderTexture(width, height, 24);
                screens.Target = target;
                yield return Save(target, Path.Combine(folder, $"{name}-{width}x{height}.png"));
                screens.Target = null;
                ViewMaterials.Destroy(target);
            }
        }

        /// <summary>The race display by day and night, then pause and both kinds of results.</summary>
        IEnumerator RaceScreens(ScreenHost screens, GameFlow flow, string folder)
        {
            foreach (var track in TrackLibrary.All)
            {
                var street = track.Rules == RidingRules.Street;
                var name = Path.Combine(folder, "Race-" + (street ? track.Id : track.IsNight ? "night" : "day"));
                var config = Config(track, 6);
                Boot.Spectate(config);
                Boot.Chase.enabled = true;
                var sim = Boot.Runner.Sim;
                screens.Hud.Begin(config, Boot.Chase.Target);
                screens.Show(GameScreen.Racing);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shoot(name + "-countdown.png");
                var from = Time.realtimeSinceStartup;
                bool TrickNow() => sim.Rider(Boot.Chase.Target).Trick.WindowOpen && sim.Rider(Boot.Chase.Target).Trick.Slot < 0;
                while (Time.realtimeSinceStartup - from < 15f && (sim.RaceSeconds < 5f || !TrickNow())) yield return null;
                yield return Shoot(name + "-trick.png");
                if (track.ItemBoxes.Count == 0) continue;
                while (Time.realtimeSinceStartup - from < 25f && sim.Rider(Boot.Chase.Target).HeldItem == ItemType.None)
                    yield return null;
                yield return Shoot(name + "-item.png");
                if (!street) continue;
                screens.Hud.enabled = false;
                foreach (ItemType perk in Enum.GetValues(typeof(ItemType)))
                {
                    if (perk == ItemType.None) continue;
                    screens.Hud.ShowItem(perk, perk == ItemType.Slick, 8f, perk == ItemType.Lightning);
                    yield return Shoot($"{name}-{perk}.png");
                }
                screens.Hud.enabled = true;
            }
            Time.timeScale = 0f;
            screens.Show(GameScreen.Paused);
            yield return AtSizes(screens, folder, "Pause");

            foreach (var (track, mode) in new[]
            {
                (TrackLibrary.SkyPark(), RaceMode.Solo), (TrackLibrary.SkyPark(), RaceMode.TimeAttack),
                (TrackLibrary.BackAlleys(), RaceMode.Solo)
            })
            {
                flow.BackToMenu();
                flow.Choose(track, mode, BotDifficulty.Normal);
                var riders = flow.Start(1).Riders;
                var order = new RiderResult[riders.Count];
                for (var i = 0; i < order.Length; i++)
                    order[i] = new RiderResult((i + riders.Count - 1) % riders.Count, i > 4, 75.43f + 1.27f * i, 0f);
                flow.RaceEnded(new RaceResult(order));
                screens.Results.Show(flow, riders, 0);
                screens.Show(GameScreen.Results);
                yield return AtSizes(screens, folder, $"Results-{track.Id}-{mode}");
            }
            Time.timeScale = 1f;
        }

        static IEnumerator Save(RenderTexture from, string path, TextureFormat format = TextureFormat.RGB24)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            var before = RenderTexture.active;
            RenderTexture.active = from;
            var copy = new Texture2D(from.width, from.height, format, false);
            copy.ReadPixels(new Rect(0f, 0f, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(path, copy.EncodeToPNG());
            ViewMaterials.Destroy(copy);
        }

        /// <summary>The leaders with the world behind them, for the menu's track cards.</summary>
        IEnumerator Postcards(TrackDefinition track, string name)
        {
            var cam = Camera.main.transform;
            var leader = Boot.Runner.Sim.Rider(Boot.Chase.Target);
            var frame = track.SampleRider(leader.PathId, leader.S);
            var at = Boot.Runner.View(Boot.Chase.Target).transform.position;
            var turn = Quaternion.LookRotation(SimToUnity.ToUnity(frame.Forward));
            foreach (var (view, from, to) in new[]
            {
                ("back", new Vector3(3.5f, 3.2f, 7f), new Vector3(0f, 1.6f, -6f)),
                ("chase", new Vector3(2.5f, 4.5f, -11f), new Vector3(0f, 1.5f, 6f)),
                ("side", new Vector3(-6f, 3.5f, 5f), new Vector3(1f, 1.5f, -3f))
            })
            {
                cam.position = at + turn * from;
                cam.LookAt(at + turn * to);
                yield return Shoot($"{name}-postcard-{view}.png");
            }

            // The menu's backdrop: the road from behind, with nobody on it.
            cam.position = at + turn * new Vector3(2.5f, 4.5f, -11f);
            cam.LookAt(at + turn * new Vector3(0f, 1.5f, 6f));
            foreach (var view in FindObjectsByType<RiderView>()) view.gameObject.SetActive(false);
            yield return Shoot(name + "-postcard-empty.png");
            foreach (var view in FindObjectsByType<RiderView>(FindObjectsInactive.Include)) view.gameObject.SetActive(true);
        }

        /// <summary>The two riders nearest to each other, every few seconds of a race, from ahead of them.</summary>
        IEnumerator Cards(TrackDefinition track, string name, bool alone)
        {
            const int moments = 12;
            const float from = 7f;
            const float every = 3f;
            var config = Config(track, alone ? 2 : 6);
            // All its laps: one is over too soon.
            config.Track = track;
            Boot.Spectate(config);
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            var sim = Boot.Runner.Sim;
            for (var moment = 0; moment < moments; moment++)
            {
                Time.timeScale = 2f;
                while (sim.RaceSeconds < from + every * moment) yield return null;
                Time.timeScale = 0f;
                Vector3 At(int place) => Boot.Runner.View(sim.Standings[place]).transform.position;
                // Nobody rides by themself in a race: alone is without the other one in the picture.
                if (alone)
                    foreach (var part in Boot.Runner.View(1).GetComponentsInChildren<Renderer>()) part.enabled = false;
                var ahead = alone ? sim.Standings.ToList().IndexOf(0) : Enumerable.Range(0, sim.RiderCount - 1)
                    .OrderBy(place => Vector3.Distance(At(place), At(place + 1))).First();
                var (first, second) = (At(ahead), At(alone ? ahead : ahead + 1));
                var leader = sim.Rider(sim.Standings[ahead]);
                var turn = Quaternion.LookRotation(SimToUnity.ToUnity(track.SampleRider(leader.PathId, leader.S).Forward));
                foreach (var (view, at, to) in new[]
                {
                    ("low", new Vector3(2.4f, 1.5f, 5.5f), new Vector3(-0.4f, 1.3f, -3f)),
                    ("high", new Vector3(-3.5f, 4.2f, 7.5f), new Vector3(0.5f, 0.8f, -3f))
                })
                {
                    // Between the two, if they are near enough to be in one picture.
                    var middle = Vector3.Distance(first, second) < 12f ? Vector3.Lerp(first, second, 0.3f) : first;
                    cam.position = middle + turn * at;
                    cam.LookAt(middle + turn * to);
                    yield return Shoot($"{name}-{moment}-{view}.png");
                }
            }
            Time.timeScale = 1f;
        }

        /// <summary>The parts of the track worth a look, from where the race camera would see them.</summary>
        IEnumerator Places(TrackDefinition track, string name)
        {
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            var pose = (cam.position, cam.rotation);
            var cut = track.Shortcuts[0];
            foreach (var (place, s) in new[]
                { ("start", 2f), ("pad", track.BoostPads[0].S), ("shortcut", cut.EntryS + 8f), ("rejoin", cut.ExitS - 8f) })
            {
                var frame = track.Main.Sample(s);
                var at = SimToUnity.ToUnity(frame.Position);
                cam.position = at - SimToUnity.ToUnity(frame.Forward) * PlaceBack + Vector3.up * PlaceUp;
                cam.LookAt(at);
                yield return Shoot($"{name}-{place}.png");
            }
            (cam.position, cam.rotation) = pose;
        }

        /// <summary>Every effect caught halfway, six to a picture, before a row of item boxes.</summary>
        IEnumerator Effects(TrackDefinition track, string name)
        {
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            var pose = (cam.position, cam.rotation);
            var middle = track.ItemBoxes[0].S - 8f;
            var pictures = new[]
            {
                new[] { SimEventType.BoostStarted, SimEventType.ItemPicked, SimEventType.ItemUsed,
                    SimEventType.ShieldBlocked, SimEventType.Wobbled, SimEventType.SpunOut },
                new[] { SimEventType.Crashed, SimEventType.TrickLanded, SimEventType.TrickLanded,
                    SimEventType.WallHit, SimEventType.FellOff, SimEventType.ItemUsed }
            };
            for (var picture = 0; picture < pictures.Length; picture++)
            {
                var stand = Holder(Vector3.zero);
                var types = pictures[picture];
                var views = new RiderView[types.Length];
                var states = new RiderState[types.Length];
                var inputs = new RiderInput[types.Length];
                var events = new SimEvent[types.Length];
                for (var i = 0; i < types.Length; i++)
                {
                    views[i] = Child(stand, Vector3.zero, 0f).gameObject.AddComponent<RiderView>();
                    views[i].Init(track, Config(track, 3).Riders[i % 3], i, track.IsNight);
                    var state = RiderState.AtGrid(track, 0);
                    state.S = middle + (i / 3 - 0.5f) * 11f;
                    state.Lateral = (i % 3 - 1) * 4.2f;
                    state.Trick.Performing = types[i] == SimEventType.TrickLanded;
                    state.Trick.IsBig = i == 2;
                    state.Trick.Duration = 1f;
                    views[i].Render(in state, in state, 1f);
                    state.Trick = TrickAttempt.None;
                    if (types[i] == SimEventType.BoostStarted) state.BoostActiveTimer = 1f;
                    state.ShieldUp = types[i] == SimEventType.ItemUsed;
                    for (var step = 0; step < 4; step++) views[i].Render(in state, in state, 1f, 0.1f);
                    state.HeldItem = ItemType.Slick;
                    inputs[i].UseItem = i < 3;
                    states[i] = state;
                    events[i] = new SimEvent(types[i], i, -1, (int)(picture == 1 ? ItemType.Shockwave : ItemType.Shield));
                }
                var effects = Child(stand, Vector3.zero, 0f).gameObject.AddComponent<RaceEffects>();
                effects.Init(track, views, track.IsNight, 1);
                var items = new ItemSystem(track, new TuningSet(), true);
                var random = new SimRandom(1);
                var hits = new System.Collections.Generic.List<(ItemHit hit, int rider, int other, ItemType item)>();
                // The slicks go down behind the front three, and nobody has ridden into them yet.
                for (var i = 0; i < states.Length; i++) states[i].S -= 2f;
                items.Step(states, inputs, new[] { 0, 1, 2, 3, 4, 5 }, ref random, 0.01f, hits);
                for (var step = 0; step < 30; step++)
                    items.Step(Array.Empty<RiderState>(), Array.Empty<RiderInput>(), Array.Empty<int>(), ref random, 0.01f, hits);
                effects.OnEvents(events);
                effects.Render(items, 0.16f);

                var frame = track.Main.Sample(middle);
                var at = SimToUnity.ToUnity(frame.Position);
                cam.position = at - SimToUnity.ToUnity(frame.Forward) * PlaceBack + Vector3.up * PlaceUp;
                cam.LookAt(at);
                yield return Shoot($"{name}-effects-{picture + 1}.png");
                cam.position = at + (cam.position - at) * 0.5f;
                yield return Shoot($"{name}-effects-{picture + 1}-close.png");
                ViewMaterials.Destroy(stand.gameObject);
            }
            yield return Splash(track, name);
            (cam.position, cam.rotation) = pose;
        }

        /// <summary>A rider just off the side of the boardwalk.</summary>
        IEnumerator Splash(TrackDefinition track, string name)
        {
            var cam = Camera.main.transform;
            var path = track.Shortcuts[0].Path;
            var frame = path.Sample(path.Length / 2f);
            var stand = Holder(Vector3.zero);
            var view = Child(stand, Vector3.zero, 0f).gameObject.AddComponent<RiderView>();
            view.Init(track, Config(track, 1).Riders[0], 0, track.IsNight);
            var state = RiderState.AtGrid(track, 0);
            state.PathId = 1;
            state.S = path.Length / 2f;
            state.Lateral = frame.HalfWidth;
            state.Height = 0f;
            view.Render(in state, in state, 1f);
            var effects = Child(stand, Vector3.zero, 0f).gameObject.AddComponent<RaceEffects>();
            effects.Init(track, new[] { view }, track.IsNight, 0);
            effects.OnEvents(new[] { new SimEvent(SimEventType.FellOff, 0) });
            effects.Render(new ItemSystem(track, new TuningSet(), true), 0.3f);
            var at = SimToUnity.ToUnity(frame.Position);
            cam.position = at - SimToUnity.ToUnity(frame.Forward) * PlaceBack + Vector3.up * PlaceUp;
            cam.LookAt(at);
            yield return Shoot(name + "-splash.png");
            ViewMaterials.Destroy(stand.gameObject);
        }

        /// <summary>The riders next to each other, as far away and as steep as the race camera has them.</summary>
        IEnumerator SideBySide(ArtLibrary art, TrackDefinition track, GeneratedAssets assets, string name)
        {
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            var target = Boot.Runner.View(Boot.Chase.Target).transform.position;
            var back = Vector3.ProjectOnPlane(cam.position - target, Vector3.up).magnitude;
            var up = cam.position.y - target.y;
            var stand = Holder(Stand);
            var lawn = Lawn(assets, track.IsNight);
            lawn.SetParent(stand, false);
            for (var i = 0; i < art.Outfits.Count; i++)
                Rider(art, i, Child(stand, new Vector3((i - 1) * 1.8f, 0f, 0f), 0f),
                    new RiderPose(RiderClip.Ride, 0f, 0f, true), track.IsNight, assets);
            var pose = (cam.position, cam.rotation);
            cam.position = Stand + new Vector3(0f, up, -back);
            cam.LookAt(Stand);
            yield return Shoot(name + "-boards.png");
            (cam.position, cam.rotation) = pose;
            ViewMaterials.Destroy(stand.gameObject);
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
                    Rider(art, i, place, new RiderPose(RiderClip.Ride, 0f, 0f, true), night, assets);
                }
                cam.position = Stand + new Vector3(0f, 4.2f, -10.5f);
                cam.LookAt(Stand + new Vector3(0f, 1.1f, 0f));
                yield return Shoot($"{name}-{art.Outfits[i].Id}.png");
                ViewMaterials.Destroy(stand.gameObject);
            }

            var moves = Holder(Stand);
            for (var i = 0; i < Moves.Length; i++)
            {
                var (clip, time) = Moves[i];
                var place = Child(moves, new Vector3((i % 4 - 1.5f) * 2.6f, i < 4 ? 1.6f : -1.1f, 0f), 20f);
                Rider(art, i % art.Outfits.Count, place, new RiderPose(clip, time, 1f, i < 4), night, assets);
            }
            cam.position = Stand + new Vector3(0f, 7f, -11f);
            cam.LookAt(Stand + new Vector3(0f, 0.9f, 0f));
            yield return Shoot(name + "-moves.png");
            ViewMaterials.Destroy(moves.gameObject);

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

        /// <summary>The street riders from four sides, and in every move: near, and as the race camera sees them.</summary>
        IEnumerator Street(ArtLibrary art, GeneratedAssets assets, string folder)
        {
            const int columns = 4;
            Boot.Chase.enabled = false;
            var view = Camera.main.fieldOfView;
            var cam = Camera.main.transform;
            for (var i = 0; i < art.StreetOutfits.Count; i++)
            {
                var name = Path.Combine(folder, art.StreetOutfits[i].Id);
                Camera.main.fieldOfView = CloseView;
                cam.position = Stand + new Vector3(0f, 4.2f, -10.5f);
                cam.LookAt(Stand + new Vector3(0f, 1.1f, 0f));
                for (var colours = 0; colours < art.StreetOutfits[i].Colours.Length; colours++)
                {
                    var stand = Holder(Stand);
                    for (var turn = 0; turn < 4; turn++)
                        StreetRider(art, RiderLook.Whole(i, colours), Child(stand, new Vector3((turn - 1.5f) * 2.3f, 0f, 0f), 150f + 90f * turn),
                            new RiderPose(RiderClip.Ride, 0f, 0f, true), turn);
                    yield return Shoot(colours == 0 ? name + ".png" : $"{name}-{colours + 1}.png");
                    ViewMaterials.Destroy(stand.gameObject);
                }

                for (var page = 0; page * columns < StreetMoves.Length; page++)
                {
                    var moves = Holder(Stand);
                    for (var column = 0; column < columns && page * columns + column < StreetMoves.Length; column++)
                    {
                        var (clip, time) = StreetMoves[page * columns + column];
                        StreetRider(art, RiderLook.Whole(i), Child(moves, new Vector3((column - 1.5f) * 2.6f, 0f, 0f), 200f), new RiderPose(clip, time, 1f, false), column);
                    }
                    yield return Shoot($"{name}-moves-{page}.png");
                    ViewMaterials.Destroy(moves.gameObject);
                }

                Camera.main.fieldOfView = CameraModes.RaisedChase.FovDeg;
                var far = Holder(Stand);
                var road = GameObject.CreatePrimitive(PrimitiveType.Quad);
                road.transform.SetParent(far, false);
                road.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                road.transform.localScale = Vector3.one * 80f;
                road.GetComponent<Renderer>().sharedMaterial = assets.Own(ViewMaterials.Toon("Road", ViewMaterials.Hex("#6B7078")));
                for (var move = 0; move < StreetMoves.Length; move++)
                {
                    var (clip, time) = StreetMoves[move];
                    var place = Child(far, new Vector3((move % 5 - 2f) * 5.5f, 0f, (1.5f - move / 5) * 5.5f), 0f);
                    place.localScale = Vector3.one * 2f;
                    StreetRider(art, RiderLook.Whole(i), place, new RiderPose(clip, time, 1f, false), move);
                }
                cam.position = Stand + new Vector3(0f, PlaceUp, -PlaceBack);
                cam.LookAt(Stand);
                yield return Shoot(name + "-race.png");
                ViewMaterials.Destroy(far.gameObject);
            }
            Camera.main.fieldOfView = view;
        }

        /// <summary>
        /// The 64 mixes of tops, trousers and shoes: near, from the front and the back, and all of
        /// them at once in each move from behind and above. The heads change too.
        /// </summary>
        IEnumerator Clothes(ArtLibrary art, GeneratedAssets assets, string folder)
        {
            const int mixes = 64, columns = 8, near = 16;
            Boot.Chase.enabled = false;
            var cam = Camera.main.transform;
            RiderLook Mix(int i) => new RiderLook((i + i / 4 + i / 16) % 4, new Worn(i % 4, 0), new Worn(i / 4 % 4, 0), new Worn(i / 16, 0));

            Camera.main.fieldOfView = CloseView;
            cam.position = Stand + new Vector3(0f, 1.3f, -11f);
            cam.LookAt(Stand + new Vector3(0f, 0.95f, 0f));
            for (var page = 0; page * near < mixes; page++)
                foreach (var (side, yaw) in new[] { ("front", 200f), ("back", 20f) })
                {
                    var stand = Holder(Stand);
                    for (var i = 0; i < near; i++)
                    {
                        var place = Child(stand, new Vector3((i % columns - 3.5f) * 1.15f, i < columns ? 1.2f : -1.35f, 0f), yaw);
                        StreetRider(art, Mix(page * near + i), place, new RiderPose(RiderClip.Stand, 0f, 0f, true), i, 0f);
                    }
                    yield return Shoot(Path.Combine(folder, $"clothes-{page}-{side}.png"));
                    ViewMaterials.Destroy(stand.gameObject);
                }

            var far = Holder(Stand);
            var road = GameObject.CreatePrimitive(PrimitiveType.Quad);
            road.transform.SetParent(far, false);
            road.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            road.transform.localScale = Vector3.one * 120f;
            road.GetComponent<Renderer>().sharedMaterial = assets.Own(ViewMaterials.Toon("Road", ViewMaterials.Hex("#6B7078")));
            var riders = new RiderModel[mixes];
            for (var i = 0; i < mixes; i++)
            {
                var place = Child(far, new Vector3((i % columns - 3.5f) * 5f, 0f, (3.5f - i / columns) * 5f), 0f);
                place.localScale = Vector3.one * 2f;
                riders[i] = RiderModel.Create(place, art, Mix(i), Boards.Allround.Id, RidingRules.Street);
            }
            Camera.main.fieldOfView = CameraModes.RaisedChase.FovDeg;
            cam.position = Stand + new Vector3(0f, 26f, -29f);
            cam.LookAt(Stand + new Vector3(0f, 0f, -1.5f));
            for (var move = 0; move < StreetMoves.Length; move++)
            {
                var (clip, time) = StreetMoves[move];
                foreach (var rider in riders) Ride(rider, new RiderPose(clip, time, 1f, false), WindSpeed);
                yield return Shoot(Path.Combine(folder, $"clothes-move-{move:00}-{clip}.png"));
            }
            ViewMaterials.Destroy(far.gameObject);
        }

        /// <summary>The menu's rider: everybody with every board, in their second colours, and through a trick.</summary>
        IEnumerator Stands(ArtLibrary art, string folder)
        {
            var stage = MenuStage.Create(transform, art, TrickCatalog.Default, FindAnyObjectByType<Light>());
            stage.gameObject.SetActive(true);
            stage.GetComponentInChildren<Camera>().backgroundColor = ViewMaterials.Hex("#39404E");
            IEnumerator Picture(string name)
            {
                for (var i = 0; i < 2; i++) yield return null;
                yield return Save(stage.Picture, Path.Combine(folder, name + ".png"));
            }
            for (var outfit = 0; outfit < art.StreetOutfits.Count; outfit++)
            {
                foreach (var board in Boards.All)
                {
                    stage.Wear(board.Id, RiderLook.Whole(outfit), RidingRules.Street);
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Picture($"stand-{outfit}-{board.Id}");
                }
                stage.Wear(BoardOf(outfit).Id, RiderLook.Whole(outfit, 1), RidingRules.Street);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Picture($"stand-{outfit}-second");
            }
            stage.ShowTrick(2);
            for (var i = 0; !stage.Standing; i++)
            {
                yield return Picture($"trick-{i:00}");
                yield return new WaitForSecondsRealtime(0.12f);
            }
        }

        /// <summary>What the lists of the Rider tab show, each alone on nothing.</summary>
        IEnumerator Parts(ArtLibrary art, string folder)
        {
            var stage = MenuStage.Create(transform, art, TrickCatalog.Default, FindAnyObjectByType<Light>());
            stage.gameObject.SetActive(true);
            stage.transform.Find("Shadow").gameObject.SetActive(false);
            IEnumerator Only(Func<Renderer, bool> part, string id)
            {
                foreach (var renderer in stage.Model.GetComponentsInChildren<Renderer>()) renderer.enabled = part(renderer);
                yield return Save(stage.Picture, Path.Combine(folder, id + ".png"), TextureFormat.RGBA32);
            }
            bool IsBoard(Renderer part) => part.transform.IsChildOf(stage.Model.Board);
            var slots = (Slot[])Enum.GetValues(typeof(Slot));
            for (var i = 0; i < art.StreetOutfits.Count; i++)
                for (var colours = 0; colours < StreetLooks.ColoursEach; colours++)
                {
                    var outfit = art.StreetOutfits[i].Id;
                    stage.Wear(Boards.Allround.Id, RiderLook.Whole(i, colours), RidingRules.Street);
                    foreach (var slot in slots)
                        yield return Only(part => part.name == slot.ToString(), PartPictures.Of(outfit, slot, colours));
                    if (colours == 0)
                        yield return Only(part => !IsBoard(part) && slots.All(slot => part.name != slot.ToString()), PartPictures.Head(outfit));
                }
            foreach (var board in Boards.All)
            {
                stage.Wear(board.Id, RiderLook.Whole(0), RidingRules.Street);
                yield return Only(IsBoard, PartPictures.Board(board.Id));
            }
        }

        /// <summary>Held still in a move, with hair and clothes blown as they are at speed.</summary>
        static void StreetRider(ArtLibrary art, RiderLook look, Transform place, RiderPose move, int board, float speed = WindSpeed)
        {
            var rider = RiderModel.Create(place, art, look, BoardOf(board).Id, RidingRules.Street);
            if (move.Clip == RiderClip.Stand) rider.Hold(1f);
            Ride(rider, move, speed);
        }

        static void Ride(RiderModel rider, RiderPose move, float speed)
        {
            const float step = 1f / 60f;
            var at = new Vector3(0f, move.Clip == RiderClip.Stand ? 0f : RiderView.DeckHeight, 0f);
            for (var left = 45; left >= 0; left--)
            {
                rider.transform.localPosition = at + Vector3.back * (left * step * speed / rider.transform.parent.lossyScale.x);
                rider.Show(in move, step);
            }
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

        /// <summary>A rider held still in a move, the board where it is over a road.</summary>
        static void Rider(ArtLibrary art, int outfit, Transform parent, RiderPose move, bool night, GeneratedAssets assets)
        {
            var rider = RiderModel.Create(parent, art, RiderLook.Whole(outfit), BoardOf(outfit).Id);
            rider.transform.localPosition = new Vector3(0f, RiderView.DeckHeight, 0f);
            if (night) rider.Glow(RiderView.ModelNightGlow, assets);
            rider.Show(in move, 0f);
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
            if (night && SceneryThemes.NeonDistrict.PropIds.Contains(prop.Id))
                foreach (var part in made.GetComponentsInChildren<Renderer>())
                    part.sharedMaterial = assets.Own(SceneryView.AtNight(part.sharedMaterial, SceneryThemes.NeonDistrict.Prop(prop.Id)));
            return made.transform;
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
