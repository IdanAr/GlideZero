using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hoverboard.Game.Inputs
{
    /// <summary>
    /// Reads the keyboard and the gamepad into an InputLatch: the axes every frame, the
    /// presses as they happen. The arrow keys' steering is eased in and out (KeySteerRamp);
    /// the stick's goes through as it is. C switches camera and B looks back. G is reserved
    /// for passing and does nothing yet.
    /// </summary>
    // Before the race runner, so that a frame's ticks see that frame's axes.
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        static readonly string[] TrickKeys = { "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d", "<Keyboard>/f" };

        static readonly string[] TrickButtons =
            { "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/buttonWest", "<Gamepad>/buttonNorth" };

        public InputLatch Latch { get; } = new InputLatch();

        /// <summary>Esc or Start.</summary>
        public event Action PausePressed;

        /// <summary>Enter or the gamepad's South button, which is also trick slot 1.</summary>
        public event Action ConfirmPressed;

        /// <summary>C or the gamepad's d-pad up: the next camera. Select is taken by the tuning panel.</summary>
        public event Action CameraPressed;

        /// <summary>B or the right stick's click, held: look back.</summary>
        public bool LookBackHeld => _lookBack != null && _lookBack.IsPressed();

        /// <summary>The arrow keys' rise time to full steer (KeySteerRamp). A view-side value: it
        /// shapes the input, is no part of the physics and so doesn't affect medals.</summary>
        public float KeyRiseSeconds
        {
            get => _keySteer.RiseSeconds;
            set => _keySteer.RiseSeconds = value;
        }

        // Each device has its own axis actions. A value action follows only the control
        // actuated most, so one shared action could hold on to a key or a stick that has
        // since let go; read apart, each goes back to 0 on release and on removal.
        InputActionMap _map;
        InputAction _steerKeys;
        InputAction _steerPad;
        InputAction _throttleKeys;
        InputAction _throttlePad;
        InputAction _brakeKeys;
        InputAction _brakePad;
        InputAction _lookBack;
        readonly KeySteerRamp _keySteer = new KeySteerRamp();

        void OnEnable() => EnableActions();

        void OnDisable() => DisposeActions();

        void OnDestroy() => DisposeActions();

        // Real time: the keys ease the same however the race's clock runs.
        void Update() => ReadAxes(Time.unscaledDeltaTime);

        internal void EnableActions()
        {
            if (_map == null) Build();
            _map.Enable();
        }

        internal void DisposeActions()
        {
            if (_map == null) return;
            _map.Disable();
            _map.Dispose();
            _map = null;
            _lookBack = null;
            _keySteer.Reset();
            Latch.SetAxes(0f, 0f, 0f);
        }

        /// <summary>The axes now, dt seconds after the last read.</summary>
        internal void ReadAxes(float dt)
        {
            if (_map == null)
            {
                _keySteer.Reset();
                Latch.SetAxes(0f, 0f, 0f);
                return;
            }

            var keys = _keySteer.Step(_steerKeys.ReadValue<float>(), dt);
            Latch.SetAxes(
                Larger(keys, _steerPad.ReadValue<float>()),
                Larger(_throttleKeys.ReadValue<float>(), _throttlePad.ReadValue<float>()),
                Larger(_brakeKeys.ReadValue<float>(), _brakePad.ReadValue<float>()));
        }

        /// <summary>The value of larger magnitude; a tie goes to the first.</summary>
        static float Larger(float a, float b) => Mathf.Abs(b) > Mathf.Abs(a) ? b : a;

        void Build()
        {
            _map = new InputActionMap("Player");

            _steerKeys = _map.AddAction("SteerKeys", InputActionType.Value);
            _steerKeys.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");
            _steerPad = _map.AddAction("SteerPad", InputActionType.Value, "<Gamepad>/leftStick/x");

            _throttleKeys = _map.AddAction("ThrottleKeys", InputActionType.Value, "<Keyboard>/upArrow");
            _throttlePad = _map.AddAction("ThrottlePad", InputActionType.Value, "<Gamepad>/rightTrigger");
            _brakeKeys = _map.AddAction("BrakeKeys", InputActionType.Value, "<Keyboard>/downArrow");
            _brakePad = _map.AddAction("BrakePad", InputActionType.Value, "<Gamepad>/leftTrigger");

            for (var slot = 0; slot < TrickKeys.Length; slot++)
            {
                var trick = Button($"Trick{slot + 1}", TrickKeys[slot], TrickButtons[slot]);
                var pressed = slot;
                trick.performed += _ => Latch.PressTrick(pressed);
            }

            Button("Boost", "<Keyboard>/r", "<Gamepad>/rightShoulder").performed += _ => Latch.PressBoost();
            Button("Item", "<Keyboard>/space", "<Gamepad>/leftShoulder").performed += _ => Latch.PressItem();
            Button("Pause", "<Keyboard>/escape", "<Gamepad>/start").performed += _ => PausePressed?.Invoke();
            Button("Camera", "<Keyboard>/c", "<Gamepad>/dpad/up").performed += _ => CameraPressed?.Invoke();
            _lookBack = Button("LookBack", "<Keyboard>/b", "<Gamepad>/rightStickPress");
            var confirm = Button("Confirm", "<Keyboard>/enter", "<Gamepad>/buttonSouth");
            confirm.AddBinding("<Keyboard>/numpadEnter");
            confirm.performed += _ => ConfirmPressed?.Invoke();
        }

        InputAction Button(string name, string key, string button)
        {
            var action = _map.AddAction(name, InputActionType.Button, key);
            action.AddBinding(button);
            return action;
        }
    }
}
