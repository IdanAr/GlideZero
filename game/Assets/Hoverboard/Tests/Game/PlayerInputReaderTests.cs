using Hoverboard.Game.Inputs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hoverboard.Game.Tests
{
    /// <summary>
    /// Edit mode calls no MonoBehaviour messages, so the tests do what OnEnable, Update and
    /// OnDestroy would.
    /// </summary>
    public class PlayerInputReaderTests : InputTestFixture
    {
        Keyboard _keyboard;
        Gamepad _gamepad;
        GameObject _go;
        PlayerInputReader _reader;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _go = new GameObject("Input");
            _reader = _go.AddComponent<PlayerInputReader>();
            _reader.EnableActions();
        }

        public override void TearDown()
        {
            _reader.DisposeActions();
            Object.DestroyImmediate(_go);
            base.TearDown();
        }

        Simulation.RiderInput Frame()
        {
            _reader.ReadAxes();
            return _reader.Latch.Consume();
        }

        [Test]
        public void Keyboard_ArrowsAndTrickKeys_MapToLatch()
        {
            Press(_keyboard.rightArrowKey);
            Press(_keyboard.upArrowKey);
            var input = Frame();
            Assert.AreEqual(1f, input.Steer);
            Assert.AreEqual(1f, input.Throttle);
            Assert.AreEqual(0f, input.Brake);
            Release(_keyboard.rightArrowKey);
            Release(_keyboard.upArrowKey);

            Press(_keyboard.leftArrowKey);
            Press(_keyboard.downArrowKey);
            input = Frame();
            Assert.AreEqual(-1f, input.Steer);
            Assert.AreEqual(1f, input.Brake);
            Release(_keyboard.leftArrowKey);
            Release(_keyboard.downArrowKey);

            PressAndRelease(_keyboard.aKey);
            Assert.AreEqual(0, Frame().TrickSlot);
            PressAndRelease(_keyboard.sKey);
            Assert.AreEqual(1, Frame().TrickSlot);
            PressAndRelease(_keyboard.dKey);
            Assert.AreEqual(2, Frame().TrickSlot);
            PressAndRelease(_keyboard.fKey);
            Assert.AreEqual(3, Frame().TrickSlot);

            PressAndRelease(_keyboard.rKey);
            input = Frame();
            Assert.IsTrue(input.Boost);
            Assert.IsFalse(input.UseItem);

            PressAndRelease(_keyboard.spaceKey);
            input = Frame();
            Assert.IsTrue(input.UseItem);
            Assert.IsFalse(input.Boost);

            input = Frame();
            Assert.AreEqual(0f, input.Steer);
            Assert.AreEqual(0f, input.Throttle);
            Assert.AreEqual(-1, input.TrickSlot);
        }

        [Test]
        public void Keyboard_TrickKeyTappedTwice_TapsTwo()
        {
            PressAndRelease(_keyboard.dKey);
            PressAndRelease(_keyboard.dKey);
            var input = Frame();
            Assert.AreEqual(2, input.TrickSlot);
            Assert.AreEqual(2, input.TrickTaps);
        }

        [Test]
        public void Gamepad_StickTriggersButtons_MapToLatch()
        {
            Set(_gamepad.leftStick, new Vector2(-1f, 0f));
            Set(_gamepad.rightTrigger, 1f);
            var input = Frame();
            Assert.AreEqual(-1f, input.Steer, 1e-4f);
            Assert.AreEqual(1f, input.Throttle, 1e-4f);
            Assert.AreEqual(0f, input.Brake);
            Set(_gamepad.rightTrigger, 0f);

            Set(_gamepad.leftTrigger, 1f);
            Assert.AreEqual(1f, Frame().Brake, 1e-4f);
            Set(_gamepad.leftTrigger, 0f);

            PressAndRelease(_gamepad.buttonSouth);
            Assert.AreEqual(0, Frame().TrickSlot);
            PressAndRelease(_gamepad.buttonEast);
            Assert.AreEqual(1, Frame().TrickSlot);
            PressAndRelease(_gamepad.buttonWest);
            Assert.AreEqual(2, Frame().TrickSlot);
            PressAndRelease(_gamepad.buttonNorth);
            Assert.AreEqual(3, Frame().TrickSlot);

            PressAndRelease(_gamepad.rightShoulder);
            Assert.IsTrue(Frame().Boost);
            PressAndRelease(_gamepad.leftShoulder);
            Assert.IsTrue(Frame().UseItem);
        }

        [Test]
        public void KeyboardAndGamepad_Together_NoStuckAxis()
        {
            Press(_keyboard.rightArrowKey);
            Assert.AreEqual(1f, Frame().Steer);

            Set(_gamepad.leftStick, new Vector2(-1f, 0f));
            Assert.AreEqual(1f, Mathf.Abs(Frame().Steer), 1e-4f);

            Release(_keyboard.rightArrowKey);
            Assert.AreEqual(-1f, Frame().Steer, 1e-4f);

            Set(_gamepad.leftStick, Vector2.zero);
            Assert.AreEqual(0f, Frame().Steer);

            // And the other order: the stick lets go first.
            Set(_gamepad.leftStick, new Vector2(-1f, 0f));
            Press(_keyboard.rightArrowKey);
            Set(_gamepad.leftStick, Vector2.zero);
            Assert.AreEqual(1f, Frame().Steer);
            Release(_keyboard.rightArrowKey);
            Assert.AreEqual(0f, Frame().Steer);
        }

        [Test]
        public void GamepadRemoved_WhileSteering_SteerReturnsToZero()
        {
            Set(_gamepad.leftStick, new Vector2(-1f, 0f));
            Set(_gamepad.rightTrigger, 1f);
            Assert.AreEqual(-1f, Frame().Steer, 1e-4f);

            InputSystem.RemoveDevice(_gamepad);
            var input = Frame();
            Assert.AreEqual(0f, input.Steer);
            Assert.AreEqual(0f, input.Throttle);
        }

        [Test]
        public void EnterAndSouth_RaiseConfirm_EscapeAndStart_RaisePause()
        {
            var confirms = 0;
            var pauses = 0;
            _reader.ConfirmPressed += () => confirms++;
            _reader.PausePressed += () => pauses++;

            PressAndRelease(_keyboard.enterKey);
            PressAndRelease(_gamepad.buttonSouth);
            PressAndRelease(_keyboard.escapeKey);
            PressAndRelease(_gamepad.startButton);

            Assert.AreEqual(2, confirms);
            Assert.AreEqual(2, pauses);
        }

        [Test]
        public void G_IsReserved_DoesNothing()
        {
            var events = 0;
            _reader.ConfirmPressed += () => events++;
            _reader.PausePressed += () => events++;

            PressAndRelease(_keyboard.gKey);
            var input = Frame();

            Assert.AreEqual(0, events);
            Assert.AreEqual(-1, input.TrickSlot);
            Assert.IsFalse(input.Boost);
            Assert.IsFalse(input.UseItem);
        }

        [Test]
        public void Disposed_NoLongerLatches()
        {
            _reader.DisposeActions();
            PressAndRelease(_keyboard.aKey);
            Press(_keyboard.rightArrowKey);
            var input = Frame();
            Assert.AreEqual(-1, input.TrickSlot);
            Assert.AreEqual(0f, input.Steer);
        }
    }
}
