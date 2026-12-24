using System;
using System.Collections.Generic;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Game.Cameras;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// Shows the screen the game is on, laid out for 1920x1080 and scaled to fit. One button is
    /// always selected, whichever of the mouse, the keys and the controller was used last.
    /// </summary>
    public sealed class ScreenHost : MonoBehaviour
    {
        /// <summary>The panel settings ProjectSetup makes, with Theme.uss.</summary>
        internal const string PanelResource = "ScreenPanel";

        /// <summary>A is trick 1 as well as confirm, so a press meant as a trick mustn't restart.</summary>
        const float ResultsDelay = 0.75f;

        PanelSettings _panel;
        InputActionAsset _actions;
        InputSystemUIInputModule _input;
        InputAction _tabBefore;
        InputAction _tabAfter;
        EventSystem _events;
        VisualElement _shown;
        Button _default;
        Button _last;
        float _pressableAt;

        public VisualElement Root { get; private set; }
        public Hub Menu { get; private set; }
        public RaceHud Hud { get; private set; }
        public Pause Pause { get; private set; }
        public Results Results { get; private set; }

        /// <summary>The rider of the menu and of the results.</summary>
        internal MenuStage Stage { get; private set; }

        /// <summary>The selected button; null while there is nothing to press.</summary>
        public Button Focused
        {
            get
            {
                var focused = Root?.focusController?.focusedElement as Button;
                return focused != null && CanBePressed(focused) ? focused : null;
            }
        }

        /// <summary>While it says so, nothing on the screens can be pressed.</summary>
        internal Func<bool> Blocked { get; set; }

        /// <summary>Draws into a picture instead of the window.</summary>
        internal RenderTexture Target
        {
            set => _panel.targetTexture = value;
        }

        internal static ScreenHost Create(Transform parent, GameFlow flow, MedalStore medals, Light sun,
            RaceRunner runner, ChaseCamera chase, SoundSettings sound, IReadOnlyList<TrackDefinition> tracks = null)
        {
            var holder = new GameObject("Screens");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var host = holder.AddComponent<ScreenHost>();
            var document = holder.AddComponent<UIDocument>();
            host._panel = Instantiate(Resources.Load<PanelSettings>(PanelResource));
            document.panelSettings = host._panel;
            host._events = holder.AddComponent<EventSystem>();
            host._input = holder.AddComponent<InputSystemUIInputModule>();
            host.BindInput();
            holder.SetActive(true);
            host.Build(document.rootVisualElement, flow, medals, sun, runner, chase, sound, tracks ?? TrackLibrary.All);
            return host;
        }

        void Build(VisualElement root, GameFlow flow, MedalStore medals, Light sun, RaceRunner runner, ChaseCamera chase,
            SoundSettings sound, IReadOnlyList<TrackDefinition> tracks)
        {
            var art = ArtLibrary.Load();
            Root = root;
            Root.AddToClassList("root");
            Stage = MenuStage.Create(transform, art, flow.Tricks, sun);
            Menu = new Hub(flow, tracks, medals, art, sound, Stage);
            Menu.Changed += ShowMenuPage;
            Hud = RaceHud.Create(transform, runner, chase, medals);
            Pause = new Pause(sound);
            Results = new Results(Stage);
            foreach (var screen in new[] { Menu.Root, Hud.Root, Pause.Root, Results.Root }) Root.Add(screen);
            Root.RegisterCallback<NavigationCancelEvent>(_ => GoBack());
            Show(flow.Current);
        }

        void GoBack()
        {
            if (_shown == Menu.Root) Menu.GoBack();
            else if (_shown == Results.Root) Results.GoBack();
            // Esc is the pause key too, and would pause again at once.
            else if (_shown == Pause.Root && _input.cancel.action.activeControl?.device is Gamepad) Pause.GoBack();
        }

        /// <summary>Arrows, stick or d-pad to move; Enter, Space or A to press; Esc or B to go back.</summary>
        void BindInput()
        {
            _actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = _actions.AddActionMap("Screens");
            var move = map.AddAction("Move", InputActionType.PassThrough);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");
            move.AddBinding("<Gamepad>/dpad");
            var submit = map.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter");
            submit.AddBinding("<Keyboard>/numpadEnter");
            submit.AddBinding("<Keyboard>/space");
            submit.AddBinding("<Gamepad>/buttonSouth");
            var cancel = map.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape");
            cancel.AddBinding("<Gamepad>/buttonEast");
            var point = map.AddAction("Point", InputActionType.PassThrough, "<Pointer>/position");
            var click = map.AddAction("Click", InputActionType.PassThrough, "<Pointer>/press");
            var wheel = map.AddAction("Wheel", InputActionType.PassThrough, "<Mouse>/scroll");
            _tabBefore = map.AddAction("TabBefore", InputActionType.Button, "<Keyboard>/q");
            _tabBefore.AddBinding("<Gamepad>/leftShoulder");
            _tabAfter = map.AddAction("TabAfter", InputActionType.Button, "<Keyboard>/e");
            _tabAfter.AddBinding("<Gamepad>/rightShoulder");

            _input.actionsAsset = _actions;
            _input.move = InputActionReference.Create(move);
            _input.submit = InputActionReference.Create(submit);
            _input.cancel = InputActionReference.Create(cancel);
            _input.point = InputActionReference.Create(point);
            _input.leftClick = InputActionReference.Create(click);
            _input.scrollWheel = InputActionReference.Create(wheel);
            // The others are the input module's to switch on.
            _tabBefore.Enable();
            _tabAfter.Enable();
        }

        public void Show(GameScreen screen)
        {
            switch (screen)
            {
                case GameScreen.MainMenu:
                    // Home, with the records of the race just ridden.
                    Menu.Show(Tab.Play);
                    (_shown, _default) = (Menu.Root, Menu.Default);
                    break;
                case GameScreen.Paused:
                    (_shown, _default) = (Pause.Root, Pause.ResumeButton);
                    break;
                case GameScreen.Results:
                    (_shown, _default) = (Results.Root, Results.AgainButton);
                    break;
                default:
                    // A race has nothing to press.
                    (_shown, _default) = (null, null);
                    break;
            }
            _last = null;
            _pressableAt = Time.unscaledTime + (screen == GameScreen.Results ? ResultsDelay : 0f);
            foreach (var root in new[] { Menu.Root, Pause.Root, Results.Root })
                root.style.display = root == _shown ? DisplayStyle.Flex : DisplayStyle.None;
            var racing = screen == GameScreen.Racing || screen == GameScreen.Paused;
            Hud.Root.style.display = racing ? DisplayStyle.Flex : DisplayStyle.None;
            Hud.gameObject.SetActive(racing);
            ShowStage();
            KeepSelected();
        }

        void ShowStage() => Stage.gameObject.SetActive(_shown == Results.Root || _shown == Menu.Root && Menu.ShowsRider);

        /// <summary>Another page of the menu has a button of its own to begin on.</summary>
        void ShowMenuPage()
        {
            if (_shown != Menu.Root) return;
            (_default, _last) = (Menu.Default, null);
            ShowStage();
            _default.Focus();
        }

        void Update()
        {
            KeepSelected();
            HearInput();
            if (_shown != Menu.Root || !_input.enabled) return;
            if (_tabBefore.WasPressedThisFrame()) Menu.Previous();
            else if (_tabAfter.WasPressedThisFrame()) Menu.Next();
        }

        /// <summary>
        /// Keys and buttons go to the object Unity makes for the panel, and only while that is
        /// the selected one. It is made a frame late, and a click beside everything drops it.
        /// </summary>
        void HearInput()
        {
            if (_shown == null) return;
            var panel = GetComponentInChildren<PanelEventHandler>();
            if (panel != null && _events.currentSelectedGameObject != panel.gameObject)
                _events.SetSelectedGameObject(panel.gameObject);
        }

        void KeepSelected()
        {
            var enabledNow = _shown != null && Time.unscaledTime >= _pressableAt && (Blocked == null || !Blocked());
            if (_input.enabled != enabledNow) _input.enabled = enabledNow;
            var focused = Focused;
            if (_shown == null)
            {
                (Root.focusController?.focusedElement as VisualElement)?.Blur();
                return;
            }
            if (focused != null && _shown.Contains(focused))
            {
                _last = focused;
                return;
            }
            var next = CanBePressed(_last) ? _last : CanBePressed(_default) ? _default
                : _shown.Query<Button>().Where(CanBePressed).First();
            next?.Focus();
        }

        /// <summary>By the styles that were set, since the layout is only worked out later in the frame.</summary>
        static bool CanBePressed(VisualElement button)
        {
            if (button == null || !button.enabledInHierarchy) return false;
            for (var part = button; part != null; part = part.parent)
                if (part.style.display == DisplayStyle.None || part.style.visibility == Visibility.Hidden) return false;
            return true;
        }

        void OnDestroy()
        {
            foreach (var made in new UnityEngine.Object[] { _panel, _actions })
                if (made != null) DestroyImmediate(made);
        }
    }
}
