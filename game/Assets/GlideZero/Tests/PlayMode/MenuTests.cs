using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Boot;
using GlideZero.Game.Cameras;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;
using Tab = GlideZero.Game.UI.Tab;

namespace GlideZero.Game.PlayTests
{
    public class MenuTests
    {
        static readonly Vector2Int[] Sizes =
            { new Vector2Int(1280, 720), new Vector2Int(1920, 1200), new Vector2Int(2560, 1080), new Vector2Int(3840, 2160) };

        string _directory;
        GameObject _game;
        GameBootstrap _boot;
        RenderTexture _screen;
        Keyboard _keys;
        Gamepad _pad;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editor;

        [SetUp]
        public void SetUp()
        {
            // The tests run with no window in front, which would otherwise mute every device.
            _background = InputSystem.settings.backgroundBehavior;
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keys = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();

            _directory = Path.Combine(Path.GetTempPath(), "glidezero-menu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _game = new GameObject("GameBootstrap");
            _game.SetActive(false);
            _boot = _game.AddComponent<GameBootstrap>();
            _boot.MedalPath = Path.Combine(_directory, "medals.json");
            // Past the first start.
            new Locker(Path.Combine(_directory, "locker.json"), PieceCatalog.Default).Start("kickstart");
            // The longest text there can be: a best time of over an hour, with a medal.
            new MedalStore(_boot.MedalPath).Record(TrackLibrary.All[0].Id, 3725.123f, Medal.Bronze);
            _game.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_game);
            if (_screen != null) Object.DestroyImmediate(_screen);
            _screen = null;
            Time.timeScale = 1f;
            InputSystem.RemoveDevice(_keys);
            if (_pad.added) InputSystem.RemoveDevice(_pad);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
            Directory.Delete(_directory, true);
        }

        static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
            yield return Frames(2);
            InputSystem.QueueStateEvent(_keys, new KeyboardState());
            yield return Frames(2);
        }

        IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(_pad, new GamepadState(button));
            yield return Frames(2);
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            yield return Frames(2);
        }

        static void Submit(VisualElement button)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        static bool IsShown(VisualElement part)
        {
            for (var at = part; at != null; at = at.parent)
                if (at.resolvedStyle.display == DisplayStyle.None || at.resolvedStyle.visibility == Visibility.Hidden)
                    return false;
            return true;
        }

        static void AssertNothingIsCutOff(VisualElement root, string where, int moreThan = 5)
        {
            var screen = root.panel.visualTree.worldBound;
            Assert.GreaterOrEqual(screen.width, 1919f, where);
            Assert.GreaterOrEqual(screen.height, 1079f, where);
            var parts = root.Query<TextElement>().Where(IsShown).ToList();
            Assert.Greater(parts.Count, moreThan, where);
            foreach (var part in parts)
            {
                var name = $"{where}: '{part.text}' {part.name}";
                var area = part.worldBound;
                Assert.Greater(area.width, 1f, name);
                Assert.IsTrue(area.xMin >= -0.5f && area.yMin >= -0.5f && area.xMax <= screen.xMax + 0.5f
                    && area.yMax <= screen.yMax + 0.5f, $"{name} at {area} is outside {screen}");
                if (string.IsNullOrEmpty(part.text)) continue;
                var wraps = part.resolvedStyle.whiteSpace == WhiteSpace.Normal && part.ClassListContains("rider-note");
                var text = part.MeasureTextSize(part.text, part.contentRect.width, wraps ? VisualElement.MeasureMode.AtMost
                    : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                Assert.LessOrEqual(text.x, part.contentRect.width + 1.5f, name + " is wider than its place");
                Assert.LessOrEqual(text.y, part.contentRect.height + 1.5f, name + " is taller than its place");
            }
            for (var i = 0; i < parts.Count; i++)
                for (var k = i + 1; k < parts.Count; k++)
                {
                    if (parts[i].Contains(parts[k]) || parts[k].Contains(parts[i])) continue;
                    var a = parts[i].worldBound;
                    var b = parts[k].worldBound;
                    var across = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var down = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    Assert.IsFalse(across > 1f && down > 1f,
                        $"{where}: '{parts[i].text}' {parts[i].name} {a} overlaps '{parts[k].text}' {parts[k].name} {b}");
                }
        }

        [UnityTest]
        public IEnumerator NothingIsCutOff([Values(0, 1, 2, 3)] int size)
        {
            _screen = new RenderTexture(Sizes[size].x, Sizes[size].y, 24);
            _boot.Screens.Target = _screen;
            yield return Frames(4);
            var menu = _boot.Screens.Menu;
            foreach (var track in TrackLibrary.All)
            {
                menu.Play.Choose(track);
                yield return Frames(2);
                AssertNothingIsCutOff(_boot.Screens.Root, $"home {track.Id} {Sizes[size]}");
                menu.Play.PickTrack();
                yield return Frames(3);
                AssertNothingIsCutOff(_boot.Screens.Root, $"tracks {track.Id} {Sizes[size]}");
                menu.GoBack();
            }
            menu.Show(Tab.Settings);
            menu.Settings.AskToQuit();
            yield return Frames(3);
            AssertNothingIsCutOff(_boot.Screens.Root, $"quit {Sizes[size]}");
            foreach (var tab in new[] { Tab.Rider, Tab.Records, Tab.Settings })
            {
                menu.Show(tab);
                yield return Frames(3);
                AssertNothingIsCutOff(_boot.Screens.Root, $"{tab} {Sizes[size]}");
            }
            foreach (var state in RiderStates())
            {
                state.open();
                yield return Frames(3);
                AssertNothingIsCutOff(_boot.Screens.Root, $"{state.name} {Sizes[size]}");
            }
            // The four longest names.
            foreach (var trick in _boot.Flow.Equipped.Tricks.ToArray()) _boot.Flow.Equipped.ToggleTrick(trick);
            foreach (var trick in _boot.Flow.Tricks.All.Select((one, i) => (one.Name.Length, i)).OrderByDescending(one => one.Length).Take(4))
                _boot.Flow.Equipped.ToggleTrick(trick.i);
            menu.Show(Tab.Rider);
            yield return Frames(3);
            AssertNothingIsCutOff(_boot.Screens.Root, $"long tricks {Sizes[size]}");
            _boot.Flow.Equipped.ToggleTrick(_boot.Flow.Equipped.Tricks[0]);
            menu.Show(Tab.Play);
            yield return Frames(3);
            AssertNothingIsCutOff(_boot.Screens.Root, $"three tricks {Sizes[size]}");
            _boot.Flow.Equipped.ToggleTrick(_boot.Flow.Tricks.All.Select((_, i) => i).First(i => !_boot.Flow.Equipped.Tricks.Contains(i)));

            foreach (var mode in new[] { RaceMode.Solo, RaceMode.TimeAttack })
            {
                Race(mode);
                yield return Frames(4);
                var where = $"{mode} {Sizes[size]}";
                AssertNothingIsCutOff(_boot.Screens.Root, $"race {where}");

                // The widest each part can be.
                var hud = _boot.Screens.Hud;
                hud.enabled = false;
                hud.ShowBanner("LIGHTNING BALL!");
                hud.ShowItem(ItemType.Lightning, true, 8f, nobodyAhead: true);
                hud.ShowEnd(60);
                foreach (var side in new[] { 0f, 0.5f, 1f })
                {
                    hud.ShowMarkers(2, side, side);
                    yield return Frames(3);
                    AssertNothingIsCutOff(_boot.Screens.Root, $"full race {where}, riders behind at {side}");
                }
                hud.enabled = true;

                _boot.TogglePause();
                yield return Frames(4);
                AssertNothingIsCutOff(_boot.Screens.Pause.Root, $"pause {where}", 3);

                _boot.TogglePause();
                EndRace();
                yield return Frames(4);
                // A time and its medal is little to say.
                AssertNothingIsCutOff(_boot.Screens.Results.Root, $"results {where}", 4);
            }
        }

        /// <summary>Everything the Rider tab can show. Each starts by itself, whatever was open before.</summary>
        IEnumerable<(string name, Action open)> RiderStates()
        {
            var tab = _boot.Screens.Menu.Rider;
            void At(RiderLine line)
            {
                _boot.Screens.Menu.Show(Tab.Rider);
                tab.Open(line);
            }
            foreach (RiderLine line in Enum.GetValues(typeof(RiderLine))) yield return ($"rider {line}", () => At(line));
            foreach (var line in new[] { RiderLine.Top, RiderLine.Legs, RiderLine.Shoes })
                yield return ($"shop {line}, too few coins", () =>
                {
                    At(line);
                    tab.OpenShop(true);
                });
            yield return ("the most coins", () =>
            {
                _boot.Flow.Locker.EarnRace(Locker.MostCoins);
                At(RiderLine.Top);
                tab.OpenShop(true);
                tab.Press(2);
            });
            yield return ("the question", () =>
            {
                At(RiderLine.Top);
                tab.OpenShop(true);
                tab.PressBuy();
            });
        }

        static IEnumerable<Vector3> Corners(Bounds box) => Enumerable.Range(0, 8).Select(i =>
            box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));

        /// <summary>Where the rider and the board are on the page: the outermost points of every part.</summary>
        Rect RiderOnThePage()
        {
            var stage = _boot.Screens.Stage;
            var camera = stage.GetComponentInChildren<Camera>(true);
            var picture = _boot.Screens.Menu.Root.Q(className: "hub-rider").worldBound;
            var (from, to) = (Vector2.one * float.MaxValue, Vector2.one * float.MinValue);
            void Take(IEnumerable<Vector3> points, Matrix4x4 place)
            {
                foreach (var point in points)
                {
                    var seen = camera.transform.InverseTransformPoint(place.MultiplyPoint3x4(point));
                    var half = seen.z * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    var at = new Vector2(Mathf.LerpUnclamped(picture.xMin, picture.xMax, seen.x / half * 0.5f + 0.5f),
                        Mathf.LerpUnclamped(picture.yMax, picture.yMin, seen.y / half * 0.5f + 0.5f));
                    (from, to) = (Vector2.Min(from, at), Vector2.Max(to, at));
                }
            }
            foreach (var skin in stage.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                Take(baked.vertices, skin.transform.localToWorldMatrix);
                Object.DestroyImmediate(baked);
            }
            foreach (var part in stage.Model.GetComponentsInChildren<MeshFilter>())
                Take(Corners(part.sharedMesh.bounds), part.transform.localToWorldMatrix);
            return Rect.MinMaxRect(from.x, from.y, to.x, to.y);
        }

        static readonly string[] Pieces = { "bar", "panel", "card", "go", "hint", "track-window", "track-filters", "track-bar", "trying" };

        void AssertNothingOverlaps(string where)
        {
            var root = _boot.Screens.Menu.Root;
            // The outermost ones: a card in the row of tracks belongs to the row.
            bool IsPiece(VisualElement part) => Pieces.Any(part.ClassListContains);
            bool IsOutermost(VisualElement part)
            {
                for (var at = part.parent; at != null; at = at.parent)
                    if (IsPiece(at)) return false;
                return true;
            }
            var pieces = root.Query<VisualElement>().Where(part => IsPiece(part) && IsShown(part) && IsOutermost(part)).ToList();
            Assert.Greater(pieces.Count, 2, where);
            var rider = _boot.Screens.Menu.ShowsRider ? RiderOnThePage() : default;
            if (_boot.Screens.Menu.ShowsRider) Assert.Greater(rider.height, 600f, $"{where}: the rider is large");
            string Name(VisualElement part) => string.Join(".", part.GetClasses());
            for (var i = 0; i < pieces.Count; i++)
            {
                Assert.IsFalse(pieces[i].worldBound.Overlaps(rider), $"{where}: {Name(pieces[i])} {pieces[i].worldBound} covers the rider {rider}");
                for (var k = i + 1; k < pieces.Count; k++)
                    Assert.IsFalse(pieces[i].worldBound.Overlaps(pieces[k].worldBound),
                        $"{where}: {Name(pieces[i])} {pieces[i].worldBound} overlaps {Name(pieces[k])} {pieces[k].worldBound}");
            }
        }

        [UnityTest]
        public IEnumerator PanelsOverlapNothing_AndLeaveTheRiderFree([Values(0, 1, 2, 3)] int size)
        {
            _screen = new RenderTexture(Sizes[size].x, Sizes[size].y, 24);
            _boot.Screens.Target = _screen;
            var menu = _boot.Screens.Menu;
            var equipped = _boot.Flow.Equipped;
            for (var character = 0; character < equipped.Heads.Count; character++)
                foreach (var board in Boards.All)
                {
                    Showcase.Dress(equipped, character, 0);
                    equipped.Ride(board);
                    foreach (var tab in new[] { Tab.Play, Tab.Rider })
                    {
                        menu.Show(tab);
                        yield return Frames(2);
                        AssertNothingOverlaps($"{tab} {character} {board.Id} {Sizes[size]}");
                    }
                }
            menu.Show(Tab.Rider);
            menu.Rider.OpenShop(true);
            for (var i = 0; i < menu.Rider.List.Count; i++)
            {
                menu.Rider.Press(i);
                yield return Frames(2);
                AssertNothingOverlaps($"trying on {i} {Sizes[size]}");
            }
            foreach (var tab in new[] { Tab.Records, Tab.Settings })
            {
                menu.Show(tab);
                yield return Frames(2);
                AssertNothingOverlaps($"{tab} {Sizes[size]}");
            }
            menu.Show(Tab.Play);
            menu.Play.PickTrack();
            yield return Frames(2);
            AssertNothingOverlaps($"tracks {Sizes[size]}");
        }

        static (int textures, int meshes, int materials, int objects) Made() =>
            (Resources.FindObjectsOfTypeAll<Texture>().Length, Resources.FindObjectsOfTypeAll<Mesh>().Length,
                Resources.FindObjectsOfTypeAll<Material>().Length, Resources.FindObjectsOfTypeAll<GameObject>().Length);

        [UnityTest]
        public IEnumerator AHundredRoundsThroughTheTabs_LeaveNothingBehind()
        {
            var menu = _boot.Screens.Menu;
            var equipped = _boot.Flow.Equipped;
            var early = default((int, int, int, int));
            for (var round = 1; round <= 100; round++)
            {
                Showcase.Dress(equipped, round % equipped.Heads.Count, round / 4 % 2);
                equipped.Ride(Boards.All[round % Boards.All.Count]);
                for (var tab = 0; tab < 4; tab++) menu.Next();
                menu.Play.PickTrack();
                menu.GoBack();
                menu.Show(Tab.Rider);
                menu.Rider.OpenShop(true);
                menu.Rider.Open(RiderLine.Tricks);
                menu.Rider.TrickButton(round % 8).Focus();
                yield return null;
                // The same rider and board as in the last round, after each has been up once.
                if (round == 28) early = Made();
            }
            Showcase.Dress(equipped, 28 % equipped.Heads.Count, 28 / 4 % 2);
            equipped.Ride(Boards.All[28 % Boards.All.Count]);
            yield return null;
            Assert.AreEqual(early, Made());
        }

        void Race(RaceMode mode, TrackDefinition track = null)
        {
            _boot.BackToMenu();
            _boot.Flow.Choose(track ?? TrackLibrary.SkyPark(), mode, BotDifficulty.Normal);
            _boot.StartRace();
        }

        /// <summary>The player last, over an hour behind.</summary>
        void EndRace()
        {
            var count = _boot.Runner.Sim.RiderCount;
            var order = new RiderResult[count];
            for (var i = 0; i < count; i++)
                order[i] = new RiderResult(count - 1 - i, i == 1, i == 0 ? 99.5f : 3700f + i, 1000f - i);
            _boot.OnRaceFinished(new RaceResult(order));
        }

        [UnityTest]
        public IEnumerator Hud_KeepsTheMiddleClear([Values(0, 1, 2, 3)] int size)
        {
            _screen = new RenderTexture(Sizes[size].x, Sizes[size].y, 24);
            _boot.Screens.Target = _screen;
            Race(RaceMode.Solo);
            yield return Frames(4);
            var hud = _boot.Screens.Hud;
            hud.enabled = false;
            hud.ShowBanner("LIGHTNING BALL!");
            hud.ShowItem(ItemType.Lightning, true, 8f, nobodyAhead: true);
            hud.ShowMarkers(2, 0.5f, 0.5f);
            yield return Frames(3);

            var screen = hud.Root.panel.visualTree.worldBound;
            var middle = new Rect(screen.width * 0.25f, screen.height * 0.2f, screen.width * 0.5f, screen.height * 0.6f);
            var parts = hud.Root.Query<VisualElement>(className: "hud-part").Where(IsShown).ToList();
            Assert.GreaterOrEqual(parts.Count, 7);
            foreach (var part in parts)
                Assert.IsFalse(part.worldBound.Overlaps(middle), $"{part.name} {part.worldBound} is over the road, {middle}");
            foreach (var text in hud.Root.Query<TextElement>().Where(IsShown).ToList())
                Assert.IsFalse(text.worldBound.Overlaps(middle), $"'{text.text}' {text.worldBound}");
        }

        [UnityTest]
        public IEnumerator Results_IgnoreConfirmAtFirst()
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            EndRace();
            var ended = Time.unscaledTime;
            yield return Frames(3);
            Assert.IsNotNull(_boot.Screens.Focused);
            yield return Press(Key.Enter);
            yield return Press(GamepadButton.South);
            Assert.Less(Time.unscaledTime - ended, 0.75f, "the test itself was too slow");
            Assert.AreEqual(GameScreen.Results, _boot.Flow.Current);

            while (Time.unscaledTime - ended < 0.85f) yield return null;
            yield return Press(GamepadButton.South);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
        }

        [UnityTest]
        public IEnumerator BackToMenu_FromPause_RestoresTime()
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            yield return Press(Key.Escape);
            Assert.AreEqual(GameScreen.Paused, _boot.Flow.Current);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreSame(_boot.Screens.Pause.ResumeButton, _boot.Screens.Focused);

            Submit(_boot.Screens.Pause.MenuButton);
            yield return Frames(3);
            Assert.AreEqual(GameScreen.MainMenu, _boot.Flow.Current);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(IsShown(_boot.Screens.Hud.Root));
        }

        [UnityTest]
        public IEnumerator Volume_ChangesFromPause_AndShowsInTheMenu()
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            _boot.TogglePause();
            yield return Frames(3);
            var settings = _boot.Sounds.Settings;
            Submit(_boot.Screens.Pause.Volume.MusicUp);
            Submit(_boot.Screens.Pause.Volume.EffectsDown);
            Assert.AreEqual(0.6f, settings.Music, 1e-4f);
            Assert.AreEqual(0.7f, settings.Effects, 1e-4f);
            Assert.AreEqual("60%", _boot.Screens.Pause.Volume.MusicText);
            Assert.AreEqual("60%", _boot.Screens.Menu.Settings.Volume.MusicText);

            // It stops at the ends, with a button still selected.
            for (var i = 0; i < 12; i++) Submit(_boot.Screens.Pause.Volume.MusicUp);
            yield return Frames(2);
            Assert.AreEqual(1f, settings.Music);
            Assert.IsNotNull(_boot.Screens.Focused);
        }

        [UnityTest]
        public IEnumerator Pause_OpensAndClosesWithOnePress([Values(false, true)] bool controller)
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            foreach (var expected in new[] { GameScreen.Paused, GameScreen.Racing })
            {
                if (controller) yield return Press(GamepadButton.Start);
                else yield return Press(Key.Escape);
                yield return Frames(2);
                Assert.AreEqual(expected, _boot.Flow.Current);
            }
        }

        [UnityTest]
        public IEnumerator Results_ShowTheWinner_AndTheMenuThePlayer([Values(0, 1)] int track)
        {
            Race(RaceMode.Solo, TrackLibrary.All[track]);
            yield return Frames(3);
            EndRace();
            yield return Frames(3);
            var winner = _boot.Runner.Sim.Config.Riders[5];
            var stage = _boot.Screens.Stage;
            Assert.IsTrue(stage.isActiveAndEnabled);
            Assert.IsTrue(stage.Cheering);
            Assert.AreEqual((winner.Board.Id, winner.Look, TrackLibrary.All[track].Rules), stage.Wearing);

            _boot.BackToMenu();
            yield return Frames(3);
            Assert.IsTrue(stage.isActiveAndEnabled);
            Assert.IsFalse(stage.Cheering);
            Assert.AreEqual((_boot.Flow.Equipped.Board.Id, RiderLook.Whole(0), RidingRules.Street), stage.Wearing);
        }

        [UnityTest]
        public IEnumerator Results_ShowTheCoins_WithRoomForThem([Values(0, 1, 2, 3)] int size, [Values(RaceMode.Solo, RaceMode.TimeAttack)] RaceMode mode)
        {
            _screen = new RenderTexture(Sizes[size].x, Sizes[size].y, 24);
            _boot.Screens.Target = _screen;
            Race(mode);
            yield return Frames(2);
            EndRace();
            yield return Frames(4);
            var root = _boot.Screens.Results.Root;
            var coins = root.Q(className: "results-coins");
            Assert.IsTrue(IsShown(coins));
            var parts = new[] { root.Q(className: "results-title"), root.Q(className: "results-panel"), coins,
                root.Q(className: "results-menu"), root.Q(className: "results-again") };
            for (var i = 0; i < parts.Length; i++)
                for (var j = 0; j < i; j++)
                    Assert.IsFalse(parts[i].worldBound.Overlaps(parts[j].worldBound), $"{i} {parts[i].worldBound} and {j} {parts[j].worldBound}");

            // The same medal again pays nothing, and the place against rivals pays again.
            _boot.Restart();
            yield return Frames(2);
            EndRace();
            yield return Frames(4);
            Assert.AreEqual(mode == RaceMode.Solo, IsShown(coins));
        }

        /// <summary>The owner's rule: the menu never shows another rider or board than the one you race with.</summary>
        [UnityTest]
        public IEnumerator EveryChoice_IsOnTheRiderAtOnce_KeptAndRaced()
        {
            var menu = _boot.Screens.Menu;
            var stage = _boot.Screens.Stage;
            menu.Show(Tab.Rider);
            yield return Frames(3);
            var kick = new Worn(0, 0);
            var look = new RiderLook(1, new Worn(0, 1), kick, kick);
            Submit(menu.Rider.LineButton(RiderLine.Head));
            yield return Frames(2);
            Submit(menu.Rider.RowButton(1));
            Assert.AreEqual(("allround", new RiderLook(1, kick, kick, kick), RidingRules.Street), stage.Wearing);
            Submit(menu.Rider.LineButton(RiderLine.Top));
            yield return Frames(2);
            Submit(menu.Rider.ColourButton(1));
            Assert.AreEqual(("allround", look, RidingRules.Street), stage.Wearing);
            Submit(menu.Rider.LineButton(RiderLine.Board));
            yield return Frames(2);
            Submit(menu.Rider.RowButton(1));
            Assert.AreEqual((Boards.All[1].Id, look, RidingRules.Street), stage.Wearing);
            var kept = EquippedSet.Load(Path.Combine(_directory, "equipped.json"),
                new Locker(Path.Combine(_directory, "locker.json"), PieceCatalog.Default));
            Assert.AreEqual((look, Boards.All[1]), (kept.Look, kept.Board));

            menu.Show(Tab.Play);
            yield return Frames(3);
            Assert.AreEqual((Boards.All[1].Id, look, RidingRules.Street), stage.Wearing);
            Submit(menu.Play.StartButton);
            yield return Frames(3);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.IsFalse(stage.isActiveAndEnabled);
            var own = _boot.Runner.Sim.Config.Riders[0];
            Assert.AreEqual((Boards.All[1], look), (own.Board, own.Look));
            Assert.AreEqual(6, _boot.Runner.Sim.RiderCount);
        }

        [UnityTest]
        public IEnumerator Tricks_AreShownWhenSelected_AndQuickChangesEndOnTheLastChoice()
        {
            var menu = _boot.Screens.Menu;
            var stage = _boot.Screens.Stage;
            menu.Show(Tab.Rider);
            yield return Frames(3);
            menu.Rider.Open(RiderLine.Tricks);
            yield return Frames(2);
            menu.Rider.TrickButton(4).Focus();
            yield return Frames(2);
            Assert.AreEqual(4, stage.Trick);
            menu.Rider.Open(RiderLine.Head);
            menu.Rider.Press(2);
            menu.Rider.Open(RiderLine.Board);
            menu.Rider.Press(2);
            menu.Rider.Open(RiderLine.Tricks);
            yield return Frames(2);
            menu.Rider.TrickButton(5).Focus();
            yield return Frames(2);
            menu.Next();
            yield return Frames(2);
            menu.Previous();
            menu.Previous();
            yield return Frames(2);
            Assert.AreEqual(Tab.Play, menu.Open);
            Assert.AreEqual((Boards.All[2].Id, new RiderLook(2, new Worn(0, 0), new Worn(0, 0), new Worn(0, 0)), RidingRules.Street), stage.Wearing);
            Assert.IsTrue(stage.Standing, "home shows no trick");
        }

        [UnityTest]
        public IEnumerator Flash_NeverStopsTheRace_AndIsGoneAfterARestart()
        {
            Submit(_boot.Screens.Menu.Play.StartButton);
            yield return Frames(3);
            var chase = _boot.GetComponentInChildren<ChaseCamera>();
            Assert.IsNotNull(chase.GetComponentInChildren<ImpactFlash>(true), "ready before the first fall, which must not stutter");
            chase.OnEvents(new[] { new SimEvent(SimEventType.Fell, 0) });
            Assert.IsTrue(chase.Flash.Showing);
            var tick = _boot.Runner.Sim.Tick;
            Assert.AreEqual(1f, Time.timeScale);
            var from = Time.realtimeSinceStartup;
            while (_boot.Runner.Sim.Tick == tick && Time.realtimeSinceStartup - from < 1f) yield return null;
            Assert.Greater(_boot.Runner.Sim.Tick, tick);

            chase.ClearEffects();
            chase.OnEvents(new[] { new SimEvent(SimEventType.Fell, 0) });
            Assert.IsTrue(chase.Flash.Showing);
            _boot.Restart();
            Assert.IsFalse(chase.Flash.Showing);
        }

        /// <summary>Camera A has no look back, so the display doesn't offer it there.</summary>
        [UnityTest]
        public IEnumerator Hud_OffersLookingBack_OnlyInACameraThatCan()
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            var hint = _boot.Screens.Hud.Root.Query<Label>(className: "hud-hint").Where(label => label.text.StartsWith("Look back")).First();
            Assert.AreEqual(CameraMode.QuarterView, _boot.Chase.Mode, "a race starts on A");
            Assert.IsFalse(IsShown(hint));
            _boot.Chase.NextMode();
            yield return Frames(3);
            Assert.IsTrue(IsShown(hint));
        }

        [UnityTest]
        public IEnumerator Hud_TellsOnlyTheLeader_ThatNoOneIsAhead()
        {
            Race(RaceMode.Solo, TrackLibrary.BackAlleys());
            yield return Frames(3);
            var sim = _boot.Runner.Sim;
            var hud = _boot.Screens.Hud;
            foreach (var place in new[] { 0, 1, sim.RiderCount - 1 })
            {
                var rider = sim.Standings[place];
                sim.EditRider(rider).HeldItem = ItemType.Lightning;
                hud.Begin(sim.Config, rider);
                hud.Refresh(0f);
                var texts = hud.Root.Query<TextElement>().Where(IsShown).ToList().Select(text => text.text).ToList();
                CollectionAssert.Contains(texts, place == 0 ? "Lightning ball (no one ahead)" : $"Lightning ball ({ControlNames.Item})");
            }
        }

        [UnityTest]
        public IEnumerator Hud_WarnsOnlyTheRiderABallIsComingFor()
        {
            Race(RaceMode.Solo, TrackLibrary.BackAlleys());
            yield return Frames(3);
            var sim = _boot.Runner.Sim;
            var hud = _boot.Screens.Hud;
            _boot.Runner.enabled = false;
            var inputs = new RiderInput[sim.RiderCount];
            for (var i = 0; i < inputs.Length; i++) inputs[i] = RiderInput.Neutral;
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            // Until GO! is gone.
            for (var i = 0; i < 90; i++) sim.Step(inputs);
            var user = sim.Standings[4];
            var target = sim.Standings[3];
            sim.EditRider(user).HeldItem = ItemType.Lightning;
            inputs[user].UseItem = true;
            sim.Step(inputs);
            Assert.AreEqual(1, sim.Items.Balls.Count);
            foreach (var rider in new[] { target, user, sim.Standings[0] })
            {
                hud.Begin(sim.Config, rider);
                hud.Refresh(0f);
                var warned = hud.Root.Query<Label>(className: "banner").Where(IsShown).ToList().Any(label => label.text == "LIGHTNING BALL!");
                Assert.AreEqual(rider == target, warned, $"rider {rider}");
            }
        }

        /// <summary>On Back Alleys six riders race, with all five perks.</summary>
        [UnityTest]
        public IEnumerator Hud_DoesNotAllocate([Values("skypark", "alleys")] string track)
        {
            Race(RaceMode.Solo, TrackLibrary.All.First(t => t.Id == track));
            // Where riders behind get their markers too.
            _boot.Chase.SetMode(CameraMode.RaisedChase);
            // Past the countdown, with every number shown at least once.
            Time.captureDeltaTime = 1f / 30f;
            try
            {
                yield return Frames(30 * 15);
            }
            finally
            {
                Time.captureDeltaTime = 0f;
            }
            Assert.Greater(_boot.Runner.Sim.RaceSeconds, 10f);
            var hud = _boot.Screens.Hud;
            for (var i = 0; i < 20; i++)
            {
                yield return null;
                Assert.That(() => hud.Refresh(0.02f), Is.Not.AllocatingGCMemory());
            }
        }

        [UnityTest]
        public IEnumerator AlwaysSomethingSelected()
        {
            var screens = _boot.Screens;
            yield return Frames(3);
            Assert.IsNotNull(screens.Focused, "from the start");
            var first = screens.Focused;

            yield return Press(Key.UpArrow);
            Assert.IsNotNull(screens.Focused, "after a key");
            Assert.AreNotSame(first, screens.Focused, "the key moved it");
            var second = screens.Focused;

            InputSystem.QueueStateEvent(_pad, new GamepadState { leftStick = Vector2.down });
            yield return Frames(3);
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            yield return Frames(2);
            Assert.IsNotNull(screens.Focused, "after the stick");
            Assert.AreNotSame(second, screens.Focused, "the stick moved it");

            // What a click on the background does.
            screens.Focused.Blur();
            yield return Frames(2);
            Assert.IsNotNull(screens.Focused, "after a click beside everything");

            InputSystem.RemoveDevice(_pad);
            yield return Frames(3);
            Assert.IsNotNull(screens.Focused, "after unplugging the controller");

            // A part that goes away while it is selected.
            screens.Menu.Play.PickTrack();
            yield return Frames(2);
            screens.Menu.Play.Picker.LevelButton(BotDifficulty.Hard).Focus();
            yield return Frames(1);
            screens.Menu.Play.Choose(RaceMode.TimeAttack);
            yield return Frames(3);
            Assert.IsNotNull(screens.Focused, "after its own part was hidden");
            Assert.IsTrue(IsShown(screens.Focused));
        }

        [UnityTest]
        public IEnumerator Mouse_PressesOnce_AndAMissKeepsTheSelection()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return Frames(3);
                var menu = _boot.Screens.Menu;
                yield return Click(mouse, _boot.Screens.Root.panel.visualTree.worldBound.min + new Vector2(4f, 4f));
                Assert.IsNotNull(_boot.Screens.Focused, "after a click beside everything");
                yield return Press(Key.UpArrow);
                Assert.IsNotNull(_boot.Screens.Focused);
                Assert.AreNotSame(menu.Play.StartButton, _boot.Screens.Focused, "the keys still work after it");

                yield return Click(mouse, menu.TabButton(Tab.Records).worldBound.center);
                Assert.AreEqual(Tab.Records, menu.Open);
                yield return Click(mouse, menu.TabButton(Tab.Play).worldBound.center);
                Assert.AreEqual(Tab.Play, menu.Open);
                yield return Click(mouse, menu.Play.TimeAttackCard.worldBound.center);
                Assert.AreEqual(RaceMode.TimeAttack, _boot.Flow.Mode);
                Assert.AreSame(menu.Play.TimeAttackCard, _boot.Screens.Focused);

                var presses = 0;
                menu.StartPressed += () => presses++;
                yield return Click(mouse, menu.Play.StartButton.worldBound.center);
                Assert.AreEqual(1, presses);
                Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
                Assert.AreEqual(1, _boot.Runner.Sim.RiderCount, "alone against the clock");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator RestingMouse_DoesNotTakeTheSelection()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var menu = _boot.Screens.Menu;
                menu.Show(Tab.Rider);
                yield return Frames(3);
                var line = menu.Rider.LineButton(RiderLine.Shoes);
                var place = line.worldBound.center;
                menu.Show(Tab.Play);
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = OnScreen(place) });
                yield return Frames(3);

                yield return Press(Key.E);
                yield return Frames(6);
                Assert.AreEqual(Tab.Rider, menu.Open);
                Assert.AreSame(menu.Default, _boot.Screens.Focused);

                InputSystem.QueueStateEvent(mouse, new MouseState { position = OnScreen(place + Vector2.one * 5f) });
                yield return Frames(3);
                Assert.AreSame(line, _boot.Screens.Focused, "until it moves");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        Vector2 OnScreen(Vector2 onPanel)
        {
            var panel = _boot.Screens.Root.panel.visualTree.worldBound;
            return new Vector2(onPanel.x / panel.width * Screen.width, (1f - onPanel.y / panel.height) * Screen.height);
        }

        IEnumerator Click(Mouse mouse, Vector2 onPanel)
        {
            var at = OnScreen(onPanel);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator OnePress_StartsTheRace([Values(false, true)] bool controller)
        {
            var presses = 0;
            _boot.Screens.Menu.StartPressed += () => presses++;
            yield return Frames(3);
            Assert.AreSame(_boot.Screens.Menu.Play.StartButton, _boot.Screens.Focused);
            if (controller) yield return Press(GamepadButton.South);
            else yield return Press(Key.Enter);
            yield return Frames(3);
            Assert.AreEqual(1, presses);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.AreEqual("alleys", _boot.Flow.Track.Id);
            Assert.IsNull(_boot.Screens.Focused, "nothing to press in a race");
        }

        [UnityTest]
        public IEnumerator KeysAndShoulderButtons_GoRoundTheTabs([Values(false, true)] bool controller)
        {
            var menu = _boot.Screens.Menu;
            yield return Frames(3);
            foreach (var tab in new[] { Tab.Rider, Tab.Records, Tab.Settings, Tab.Play })
            {
                if (controller) yield return Press(GamepadButton.RightShoulder);
                else yield return Press(Key.E);
                yield return Frames(2);
                Assert.AreEqual(tab, menu.Open);
                Assert.AreSame(menu.Default, _boot.Screens.Focused, tab.ToString());
                Assert.IsTrue(IsShown(_boot.Screens.Focused), tab.ToString());
                Assert.AreEqual(menu.ShowsRider, _boot.Screens.Stage.isActiveAndEnabled, tab.ToString());
            }
            if (controller) yield return Press(GamepadButton.LeftShoulder);
            else yield return Press(Key.Q);
            Assert.AreEqual(Tab.Settings, menu.Open);
            if (controller) yield return Press(GamepadButton.East);
            else yield return Press(Key.Escape);
            yield return Frames(2);
            Assert.AreEqual(Tab.Play, menu.Open);
        }

        [UnityTest]
        public IEnumerator Tabs_StayWhileThePanelIsOpen_AndInARace()
        {
            yield return Frames(3);
            yield return Press(Key.F1);
            yield return Press(Key.E);
            Assert.AreEqual(Tab.Play, _boot.Screens.Menu.Open);
            yield return Press(Key.F1);
            Submit(_boot.Screens.Menu.Play.StartButton);
            yield return Frames(3);
            yield return Press(GamepadButton.RightShoulder);
            Assert.AreEqual(Tab.Play, _boot.Screens.Menu.Open);
        }

        static void Move(ScreenHost screens, NavigationMoveEvent.Direction direction)
        {
            var from = screens.Focused;
            using (var move = NavigationMoveEvent.GetPooled(direction))
            {
                move.target = from;
                from.SendEvent(move);
            }
        }

        static readonly NavigationMoveEvent.Direction[] Ways =
        {
            NavigationMoveEvent.Direction.Up, NavigationMoveEvent.Direction.Down, NavigationMoveEvent.Direction.Left,
            NavigationMoveEvent.Direction.Right
        };

        [UnityTest]
        public IEnumerator TheArrows_ReachEveryButton()
        {
            var screens = _boot.Screens;
            var menu = screens.Menu;
            var pages = new List<(string name, Action open)>
            {
                ("home", () => menu.Show(Tab.Play)), ("tracks", () => menu.Play.PickTrack()), ("records", () => menu.Show(Tab.Records)),
                ("settings", () => menu.Show(Tab.Settings)), ("quit", () => menu.Settings.AskToQuit()),
            };
            pages.AddRange(RiderStates());
            foreach (var (page, show) in pages)
            {
                show();
                yield return Frames(4);
                var all = menu.Root.Query<Button>().Where(IsShown).ToList();
                var reached = new HashSet<Button> { screens.Focused };
                var open = new Queue<Button>(reached);
                while (open.Count > 0)
                {
                    var from = open.Dequeue();
                    foreach (var way in Ways)
                    {
                        // An arrow can open another list.
                        if (menu.Open == Tab.Rider)
                        {
                            show();
                            yield return null;
                        }
                        from.Focus();
                        yield return null;
                        Move(screens, way);
                        yield return null;
                        if (screens.Focused != null && reached.Add(screens.Focused)) open.Enqueue(screens.Focused);
                    }
                }
                foreach (var button in all)
                    Assert.IsTrue(reached.Contains(button), $"{page}: '{string.Join(" ", button.Query<TextElement>().ToList().Select(t => t.text))}'");
            }
        }

        [UnityTest]
        public IEnumerator Tracks_AreChosenWithTheArrows_AndRacedWithEnter()
        {
            var play = _boot.Screens.Menu.Play;
            Submit(play.TrackCard);
            yield return Frames(3);
            Assert.IsTrue(play.Picking);
            Assert.AreSame(play.Picker.TrackButton(_boot.Flow.Track), _boot.Screens.Focused);
            yield return Press(Key.RightArrow);
            Assert.AreEqual("neon-city", _boot.Flow.Track.Id);
            Assert.AreEqual("backdrop-neon-city", _boot.Screens.Menu.Backdrop);
            yield return Press(Key.RightArrow);
            Assert.AreEqual("neon-city", _boot.Flow.Track.Id, "it is the last");
            yield return Press(Key.Enter);
            yield return Frames(2);
            Assert.AreSame(play.Picker.RaceButton, _boot.Screens.Focused);
            yield return Press(Key.Enter);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.AreEqual("neon-city", _boot.Runner.Sim.Config.Track.Id);

            // Back in the menu it is all as it was left.
            _boot.BackToMenu();
            yield return Frames(3);
            Assert.AreEqual((Tab.Play, false), (_boot.Screens.Menu.Open, play.Picking));
            Assert.AreEqual("neon-city", _boot.Flow.Track.Id);
            Assert.AreSame(play.StartButton, _boot.Screens.Focused);
        }

        [UnityTest]
        public IEnumerator Records_LeadToThatTrackAgainstTheClock()
        {
            var menu = _boot.Screens.Menu;
            menu.Show(Tab.Records);
            yield return Frames(3);
            Submit(menu.Records.Row(2));
            yield return Frames(3);
            Assert.AreEqual(Tab.Play, menu.Open);
            Assert.AreEqual(("neon-city", RaceMode.TimeAttack), (_boot.Flow.Track.Id, _boot.Flow.Mode));
            Assert.AreSame(menu.Play.StartButton, _boot.Screens.Focused);
        }

        static float Light(Color colour)
        {
            var linear = colour.linear;
            return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
        }

        /// <summary>The words against everything behind them, over a picture as bad as it can be: white for light words, black for dark.</summary>
        static void AssertReadable(TextElement text, string where)
        {
            var layers = new Stack<Color>();
            for (VisualElement at = text; at != null; at = at.parent) layers.Push(at.resolvedStyle.backgroundColor);
            var words = text.resolvedStyle.color;
            var behind = Light(words) > 0.18f ? Color.white : Color.black;
            // The screen mixes light, not the numbers a colour is written with.
            foreach (var layer in layers) behind = Color.Lerp(behind.linear, new Color(layer.r, layer.g, layer.b).linear, layer.a).gamma;
            var (a, b) = (Light(words) + 0.05f, Light(behind) + 0.05f);
            Assert.GreaterOrEqual(Mathf.Max(a, b) / Mathf.Min(a, b), 4.5f, $"{where}: '{text.text}' {words} on {behind}");
        }

        static void AssertReadable(VisualElement root, string where)
        {
            foreach (var text in root.Query<TextElement>().Where(IsShown).ToList())
                if (!string.IsNullOrEmpty(text.text) && !text.ClassListContains("banner")) AssertReadable(text, where);
        }

        [UnityTest]
        public IEnumerator EveryWord_IsReadable_OverAnyPicture()
        {
            var menu = _boot.Screens.Menu;
            yield return Frames(3);
            foreach (var tab in new[] { Tab.Play, Tab.Rider, Tab.Records, Tab.Settings })
            {
                menu.Show(tab);
                // Past the buttons' change of colour.
                yield return new WaitForSecondsRealtime(0.25f);
                AssertReadable(menu.Root, tab.ToString());
            }
            foreach (var state in RiderStates())
            {
                state.open();
                yield return new WaitForSecondsRealtime(0.25f);
                AssertReadable(menu.Root, state.name);
            }
            menu.Show(Tab.Settings);
            menu.Settings.AskToQuit();
            yield return new WaitForSecondsRealtime(0.25f);
            AssertReadable(menu.Root, "quit");
            menu.Show(Tab.Play);
            menu.Play.PickTrack();
            yield return new WaitForSecondsRealtime(0.25f);
            AssertReadable(menu.Root, "tracks");

            foreach (var mode in new[] { RaceMode.Solo, RaceMode.TimeAttack })
            {
                Race(mode);
                yield return Frames(3);
                _boot.Screens.Hud.enabled = false;
                _boot.Screens.Hud.ShowItem(ItemType.Boost, true, 5f);
                _boot.Screens.Hud.ShowEnd(12);
                _boot.Screens.Hud.ShowMarkers(2, 0f, 1f);
                yield return Frames(2);
                AssertReadable(_boot.Screens.Hud.Root, $"race {mode}");
                _boot.Screens.Hud.enabled = true;
                _boot.TogglePause();
                yield return new WaitForSecondsRealtime(0.25f);
                AssertReadable(_boot.Screens.Pause.Root, "pause");
                _boot.TogglePause();
                EndRace();
                yield return new WaitForSecondsRealtime(0.25f);
                AssertReadable(_boot.Screens.Results.Root, $"results {mode}");
            }
        }

        [UnityTest]
        public IEnumerator Cancel_WithTheController_LeavesPauseAndResults()
        {
            Race(RaceMode.Solo);
            yield return Frames(3);
            yield return Press(GamepadButton.Start);
            Assert.AreEqual(GameScreen.Paused, _boot.Flow.Current);
            yield return Press(GamepadButton.East);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.AreEqual(1f, Time.timeScale);

            EndRace();
            yield return new WaitForSecondsRealtime(0.85f);
            yield return Press(GamepadButton.East);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.MainMenu, _boot.Flow.Current);
        }

        [UnityTest]
        public IEnumerator OpenF1Panel_BlocksConfirm()
        {
            yield return Frames(3);
            yield return Press(Key.F1);
            yield return Press(Key.Enter);
            yield return Press(GamepadButton.South);
            Assert.AreEqual(GameScreen.MainMenu, _boot.Flow.Current);

            yield return Press(Key.F1);
            yield return Frames(2);
            Assert.IsNotNull(_boot.Screens.Focused, "selected again once it closes");
            yield return Press(Key.Enter);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
        }

        [UnityTest]
        public IEnumerator Tricks_StayBetweenThePanels()
        {
            var menu = _boot.Screens.Menu;
            var stage = _boot.Screens.Stage;
            var equipped = _boot.Flow.Equipped;
            menu.Show(Tab.Rider);
            yield return Frames(3);
            var left = menu.Root.Q(className: "rider-who").worldBound.xMax;
            var right = menu.Root.Q(className: "rider-gear").worldBound.xMin;
            var top = menu.Root.Q(className: "bar").worldBound.yMax;
            var bottom = menu.Root.worldBound.yMax;
            Rect Both(Rect one, Rect two) => Rect.MinMaxRect(Mathf.Min(one.xMin, two.xMin), Mathf.Min(one.yMin, two.yMin),
                Mathf.Max(one.xMax, two.xMax), Mathf.Max(one.yMax, two.yMax));
            var outside = new List<string>();
            foreach (var board in Boards.All)
                for (var character = 0; character < equipped.Heads.Count; character++)
                {
                    var all = default(Rect);
                    Showcase.Dress(equipped, character, 0);
                    equipped.Ride(board);
                    for (var trick = 0; trick < _boot.Flow.Tricks.All.Count; trick++)
                    {
                        stage.ShowTrick(trick);
                        if (trick == 0) all = RiderOnThePage();
                        while (!stage.Standing)
                        {
                            stage.Step(0.15f);
                            all = Both(all, RiderOnThePage());
                        }
                    }
                    if (all.xMin < left || all.xMax > right || all.yMin < top || all.yMax > bottom)
                        outside.Add($"{character} {board.Id}: {all.xMin:0} to {all.xMax:0}, {all.yMin:0} to {all.yMax:0}");
                    yield return null;
                }
            Assert.IsEmpty(string.Join("; ", outside), $"{left} to {right}, {top} to {bottom}");
        }

        [UnityTest]
        public IEnumerator TheWinnersBoard_IsWhollyInThePicture()
        {
            var stage = _boot.Screens.Stage;
            _boot.Screens.Menu.Show(Tab.Rider);
            yield return Frames(3);
            var picture = _boot.Screens.Menu.Root.Q(className: "hub-rider").worldBound;
            stage.Cheering = true;
            foreach (var board in Boards.All)
            {
                stage.Wear(board.Id, RiderLook.Whole(0), RidingRules.Street);
                for (var i = 0; i < 20; i++)
                {
                    stage.Step(0.1f);
                    var rider = RiderOnThePage();
                    Assert.IsTrue(rider.xMin >= picture.xMin && rider.xMax <= picture.xMax && rider.yMin >= picture.yMin
                        && rider.yMax <= picture.yMax, $"{board.Id} {rider} in {picture}");
                }
            }
        }

        [UnityTest]
        public IEnumerator LeftAndRight_CrossTheRiderFromEveryButton()
        {
            var screens = _boot.Screens;
            screens.Menu.Show(Tab.Rider);
            yield return Frames(3);
            var rider = screens.Menu.Rider;
            var who = rider.Root.Q(className: "rider-who");
            var gear = rider.Root.Q(className: "rider-gear");
            foreach (RiderLine line in Enum.GetValues(typeof(RiderLine)))
            {
                rider.LineButton(line).Focus();
                yield return null;
                Move(screens, NavigationMoveEvent.Direction.Right);
                yield return Frames(2);
                Assert.AreEqual(line, rider.Line);
                Assert.IsTrue(gear.Contains(screens.Focused), $"right from {line}");
                Move(screens, NavigationMoveEvent.Direction.Left);
                yield return Frames(2);
                Assert.AreSame(rider.LineButton(line), screens.Focused, $"left from the list of {line}");
            }
            // Between two buttons in a row the arrows go from one to the next.
            rider.Open(RiderLine.Top);
            yield return Frames(2);
            rider.ShopButton.Focus();
            yield return null;
            Move(screens, NavigationMoveEvent.Direction.Left);
            yield return null;
            Assert.AreSame(rider.YoursButton, screens.Focused);
        }

        /// <summary>The rider in the middle, the coins and the file, all from the keys or the controller alone.</summary>
        [UnityTest]
        public IEnumerator APiece_IsTriedOnAndBought([Values(false, true)] bool controller)
        {
            IEnumerator Ok() => controller ? Press(GamepadButton.South) : Press(Key.Enter);
            IEnumerator Go(Key key, GamepadButton button) => controller ? Press(button) : Press(key);
            var menu = _boot.Screens.Menu;
            var (rider, stage) = (menu.Rider, _boot.Screens.Stage);
            _boot.Flow.Locker.EarnRace(520 - _boot.Flow.Locker.Coins);
            menu.Show(Tab.Rider);
            yield return Frames(3);
            yield return Ok();
            Assert.AreSame(rider.RowButton(0), _boot.Screens.Focused);
            yield return Go(Key.UpArrow, GamepadButton.DpadUp);
            yield return Go(Key.RightArrow, GamepadButton.DpadRight);
            Assert.AreSame(rider.ShopButton, _boot.Screens.Focused);
            yield return Ok();
            Assert.AreEqual(rider.Look, stage.Wearing.look);
            Assert.AreEqual(1, stage.Wearing.look.Top.Outfit, "it is on the rider");
            Assert.AreEqual(0, _boot.Flow.Equipped.Look.Top.Outfit);
            yield return Go(Key.DownArrow, GamepadButton.DpadDown);
            yield return Ok();
            Assert.AreEqual(2, stage.Wearing.look.Top.Outfit);
            yield return Ok();
            Assert.AreSame(rider.BuyButton, _boot.Screens.Focused);
            yield return Ok();
            Assert.IsTrue(rider.Asking);
            Assert.AreEqual(520, _boot.Flow.Locker.Coins);
            yield return Go(Key.UpArrow, GamepadButton.DpadUp);
            Assert.IsFalse(rider.Asking, "moving away takes the question back");
            yield return Go(Key.DownArrow, GamepadButton.DpadDown);
            yield return Ok();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Ok();
            Assert.AreEqual(120, _boot.Flow.Locker.Coins);
            Assert.AreEqual(2, stage.Wearing.look.Top.Outfit);
            Assert.AreSame(menu.Default, _boot.Screens.Focused);
            var locker = new Locker(Path.Combine(_directory, "locker.json"), PieceCatalog.Default);
            var kept = EquippedSet.Load(Path.Combine(_directory, "equipped.json"), locker);
            Assert.AreEqual((120, stage.Wearing.look), (locker.Coins, kept.Look));
        }

        [UnityTest]
        public IEnumerator ADoubleClickOnBuy_OnlyAsks_AndTheMouseMovingAwayTakesItBack()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var rider = _boot.Screens.Menu.Rider;
                _boot.Flow.Locker.EarnRace(5000 - _boot.Flow.Locker.Coins);
                _boot.Screens.Menu.Show(Tab.Rider);
                rider.OpenShop(true);
                yield return Frames(3);
                var clock = 10f;
                rider.Clock = () => clock;
                yield return Click(mouse, rider.BuyButton.worldBound.center);
                clock += 0.15f;
                yield return Click(mouse, rider.BuyButton.worldBound.center);
                Assert.IsTrue(rider.Asking);
                Assert.AreEqual(5000, _boot.Flow.Locker.Coins);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = OnScreen(rider.RowButton(1).worldBound.center) });
                yield return Frames(3);
                Assert.IsFalse(rider.Asking);
                yield return Click(mouse, rider.BuyButton.worldBound.center);
                clock += 1f;
                yield return Click(mouse, rider.BuyButton.worldBound.center);
                Assert.AreEqual(4600, _boot.Flow.Locker.Coins);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        /// <summary>Without the file of coins and clothes the game starts as it does for a new player.</summary>
        IEnumerator StartAnew()
        {
            Object.DestroyImmediate(_game);
            File.Delete(Path.Combine(_directory, "locker.json"));
            _game = new GameObject("GameBootstrap");
            _game.SetActive(false);
            _boot = _game.AddComponent<GameBootstrap>();
            _boot.MedalPath = Path.Combine(_directory, "medals.json");
            _game.SetActive(true);
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator FirstStart_FitsEverySize([Values(0, 1, 2, 3)] int size)
        {
            yield return StartAnew();
            _screen = new RenderTexture(Sizes[size].x, Sizes[size].y, 24);
            _boot.Screens.Target = _screen;
            var first = _boot.Screens.Menu.First;
            for (var i = 0; i < 4; i++)
            {
                first.ChooseHead(i);
                first.ChooseSet(3 - i);
                yield return Frames(2);
                Assert.AreEqual(first.Look, _boot.Screens.Stage.Wearing.look);
                AssertNothingIsCutOff(_boot.Screens.Root, $"first start {i} {Sizes[size]}");
                AssertNothingOverlaps($"first start {i} {Sizes[size]}");
            }
            yield return new WaitForSecondsRealtime(0.25f);
            AssertReadable(_boot.Screens.Menu.Root, "first start");
        }

        [UnityTest]
        public IEnumerator FirstStart_FromTheKeysOrTheController([Values(false, true)] bool controller)
        {
            yield return StartAnew();
            var screens = _boot.Screens;
            var first = screens.Menu.First;
            Assert.AreSame(first.HeadButton(0), screens.Focused);
            yield return Press(controller ? Key.Q : Key.Escape);
            yield return Press(controller ? GamepadButton.RightShoulder : GamepadButton.East);
            Assert.IsTrue(IsShown(first.Root), "nothing skips it");
            Assert.IsNotNull(screens.Focused);
            IEnumerator Ok() => controller ? Press(GamepadButton.South) : Press(Key.Enter);
            IEnumerator Go(Key key, GamepadButton button) => controller ? Press(button) : Press(key);
            yield return Go(Key.DownArrow, GamepadButton.DpadDown);
            yield return Ok();
            yield return Go(Key.RightArrow, GamepadButton.DpadRight);
            Assert.AreSame(first.SetButton(1), screens.Focused, "at the set that is picked");
            for (var i = 0; i < 2; i++) yield return Go(Key.DownArrow, GamepadButton.DpadDown);
            yield return Ok();
            yield return Go(Key.DownArrow, GamepadButton.DpadDown);
            Assert.AreSame(first.ConfirmButton, screens.Focused);
            yield return Ok();
            yield return Frames(2);
            Assert.AreEqual(("counterweight", 1), (_boot.Flow.Locker.FreeSet.Id, _boot.Flow.Equipped.HeadIndex));
            Assert.AreEqual(_boot.Flow.Equipped.Look, screens.Stage.Wearing.look);
            Assert.AreSame(screens.Menu.Play.StartButton, screens.Focused);
            yield return Ok();
            yield return Frames(2);
            Assert.AreEqual(GameScreen.MainMenu, _boot.Flow.Current, "too soon to have meant Start");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Ok();
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.AreEqual(1f / 3f, _boot.Runner.Sim.Config.Riders[0].Stats.Balance, 1e-4f);
        }

        [UnityTest]
        public IEnumerator WithThreeTricks_ASecondPressPicksTheFourth()
        {
            var menu = _boot.Screens.Menu;
            var equipped = _boot.Flow.Equipped;
            foreach (var trick in equipped.Tricks.ToArray()) equipped.ToggleTrick(trick);
            foreach (var trick in new[] { 0, 1, 2 }) equipped.ToggleTrick(trick);
            menu.Show(Tab.Play);
            yield return Frames(3);
            Submit(menu.Play.StartButton);
            yield return Frames(3);
            Submit(_boot.Screens.Focused);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, equipped.Tricks);
        }

        [UnityTest]
        public IEnumerator WithThreeTricks_StartLeadsToThem()
        {
            var menu = _boot.Screens.Menu;
            _boot.Flow.Equipped.ToggleTrick(_boot.Flow.Equipped.Tricks[0]);
            yield return Frames(3);
            foreach (var picking in new[] { false, true })
            {
                menu.Show(Tab.Play);
                if (picking) menu.Play.PickTrack();
                yield return Frames(3);
                Submit(picking ? menu.Play.Picker.RaceButton : menu.Play.StartButton);
                yield return Frames(3);
                Assert.AreEqual(GameScreen.MainMenu, _boot.Flow.Current);
                Assert.AreEqual(Tab.Rider, menu.Open);
                Assert.IsTrue(Enumerable.Range(0, 8).Any(i => menu.Rider.TrickButton(i) == _boot.Screens.Focused), "at the tricks");
            }
            Submit(menu.Rider.TrickButton(7));
            menu.Show(Tab.Play);
            yield return Frames(2);
            Submit(menu.Play.StartButton);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
        }

    }
}
