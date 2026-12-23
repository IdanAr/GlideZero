using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Persistence;
using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Object = UnityEngine.Object;

namespace Hoverboard.Game.PlayTests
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

            _directory = Path.Combine(Path.GetTempPath(), "hoverboard-menu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _game = new GameObject("GameBootstrap");
            _game.SetActive(false);
            _boot = _game.AddComponent<GameBootstrap>();
            _boot.MedalPath = Path.Combine(_directory, "medals.json");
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

        static void AssertNothingIsCutOff(VisualElement root, string where)
        {
            var screen = root.panel.visualTree.worldBound;
            Assert.GreaterOrEqual(screen.width, 1919f, where);
            Assert.GreaterOrEqual(screen.height, 1079f, where);
            var parts = root.Query<TextElement>().Where(IsShown).ToList();
            Assert.Greater(parts.Count, 5, where);
            foreach (var part in parts)
            {
                var name = $"{where}: '{part.text}' {part.name}";
                var area = part.worldBound;
                Assert.Greater(area.width, 1f, name);
                Assert.IsTrue(area.xMin >= -0.5f && area.yMin >= -0.5f && area.xMax <= screen.xMax + 0.5f
                    && area.yMax <= screen.yMax + 0.5f, $"{name} at {area} is outside {screen}");
                if (string.IsNullOrEmpty(part.text)) continue;
                var text = part.MeasureTextSize(part.text, 0f, VisualElement.MeasureMode.Undefined, 0f,
                    VisualElement.MeasureMode.Undefined);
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
            AssertNothingIsCutOff(_boot.Screens.Root, $"menu {Sizes[size]}");

            Submit(_boot.Screens.Menu.StartButton);
            yield return Frames(4);
            Assert.AreEqual(GameScreen.Loadout, _boot.Flow.Current);
            AssertNothingIsCutOff(_boot.Screens.Root, $"loadout {Sizes[size]}");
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
            Submit(screens.Menu.ModeButton(RaceMode.Solo));
            yield return Frames(2);
            screens.Menu.LevelButton(BotDifficulty.Hard).Focus();
            yield return Frames(1);
            Submit(screens.Menu.ModeButton(RaceMode.TimeAttack));
            screens.Menu.LevelButton(BotDifficulty.Hard).Focus();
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
                Assert.AreNotSame(menu.StartButton, _boot.Screens.Focused, "the keys still work after it");

                yield return Click(mouse, menu.ModeButton(RaceMode.TimeAttack).worldBound.center);
                Assert.AreEqual(RaceMode.TimeAttack, menu.Mode);
                Assert.AreSame(menu.ModeButton(RaceMode.TimeAttack), _boot.Screens.Focused);

                var presses = 0;
                menu.StartPressed += () => presses++;
                yield return Click(mouse, menu.StartButton.worldBound.center);
                Assert.AreEqual(1, presses);
                Assert.AreEqual(GameScreen.Loadout, _boot.Flow.Current);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        IEnumerator Click(Mouse mouse, Vector2 onPanel)
        {
            var panel = _boot.Screens.Root.panel.visualTree.worldBound;
            var at = new Vector2(onPanel.x / panel.width * Screen.width, (1f - onPanel.y / panel.height) * Screen.height);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator Submit_TriggersTheSelectedOnce([Values(false, true)] bool controller)
        {
            var presses = 0;
            _boot.Screens.Menu.StartPressed += () => presses++;
            yield return Frames(3);
            if (controller) yield return Press(GamepadButton.South);
            else yield return Press(Key.Enter);
            yield return Frames(3);
            Assert.AreEqual(1, presses);
            Assert.AreEqual(GameScreen.Loadout, _boot.Flow.Current, "one press goes one screen on");
            Assert.IsNotNull(_boot.Screens.Focused);

            if (controller) yield return Press(GamepadButton.South);
            else yield return Press(Key.Enter);
            yield return Frames(2);
            Assert.AreEqual(GameScreen.Racing, _boot.Flow.Current);
            Assert.IsNull(_boot.Screens.Focused, "nothing to press in a race");
        }

        [UnityTest]
        public IEnumerator Cancel_GoesBackFromTheLoadout([Values(false, true)] bool controller)
        {
            Submit(_boot.Screens.Menu.StartButton);
            yield return Frames(3);
            if (controller) yield return Press(GamepadButton.East);
            else yield return Press(Key.Escape);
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
            Assert.AreEqual(GameScreen.Loadout, _boot.Flow.Current);
        }

        [UnityTest]
        public IEnumerator Loadout_NeedsFourTricks()
        {
            Submit(_boot.Screens.Menu.StartButton);
            yield return Frames(3);
            var loadout = _boot.Screens.Loadout;
            Assert.IsTrue(loadout.ConfirmButton.enabledInHierarchy);

            var pressed = 0;
            loadout.ConfirmPressed += () => pressed++;
            Submit(loadout.TrickButton(_boot.Flow.Loadout[0]));
            yield return Frames(3);
            Assert.IsFalse(loadout.ConfirmButton.enabledInHierarchy, "3 tricks");
            Assert.IsNotNull(_boot.Screens.Focused);
            Assert.AreNotSame(loadout.ConfirmButton, _boot.Screens.Focused);
            Submit(loadout.ConfirmButton);
            yield return Frames(2);
            Assert.AreEqual(0, pressed);

            Submit(loadout.TrickButton(7));
            yield return Frames(2);
            Assert.IsTrue(loadout.ConfirmButton.enabledInHierarchy, "4 again");
        }

        [UnityTest]
        public IEnumerator Loadout_ShowsWhatIsChosen()
        {
            Submit(_boot.Screens.Menu.StartButton);
            yield return Frames(3);
            var preview = _boot.Screens.Loadout.Preview;
            var first = preview.Model;
            Assert.IsNotNull(first);

            Submit(_boot.Screens.Loadout.BoardButton(1));
            Submit(_boot.Screens.Loadout.OutfitButton(2));
            yield return Frames(2);
            Assert.AreEqual(2, _boot.Flow.Outfit);
            Assert.AreSame(Boards.All[1], _boot.Flow.Board);
            Assert.AreNotSame(first, preview.Model);
            Assert.AreEqual((Boards.All[1].Id, 2), preview.Wearing);

            var turn = preview.Model.transform.rotation;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.Greater(Quaternion.Angle(turn, preview.Model.transform.rotation), 0f, "it turns");

            _boot.Screens.Loadout.TrickButton(4).Focus();
            yield return Frames(2);
            Assert.AreEqual(4, preview.Trick);
        }
    }
}
