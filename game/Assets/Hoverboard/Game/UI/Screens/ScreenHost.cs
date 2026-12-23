using System;
using Hoverboard.Game.Art;
using Hoverboard.Game.Audio;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Cameras;
using Hoverboard.Game.Persistence;
using Hoverboard.Game.Race;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Hoverboard.Game.UI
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
        EventSystem _events;
        RiderPreview _preview;
        VisualElement _shown;
        Button _default;
        Button _last;
        float _pressableAt;

        public VisualElement Root { get; private set; }
        public MainMenu Menu { get; private set; }
        public Loadout Loadout { get; private set; }
        public RaceHud Hud { get; private set; }
        public Pause Pause { get; private set; }
        public Results Results { get; private set; }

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
            RaceRunner runner, ChaseCamera chase, SoundSettings sound)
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
            host.Build(document.rootVisualElement, flow, medals, sun, runner, chase, sound);
            return host;
        }

        void Build(VisualElement root, GameFlow flow, MedalStore medals, Light sun, RaceRunner runner, ChaseCamera chase,
            SoundSettings sound)
        {
            var art = ArtLibrary.Load();
            Root = root;
            Root.AddToClassList("root");
            Menu = new MainMenu(TrackLibrary.All, medals, art, sound);
            _preview = RiderPreview.Create(transform, art, flow.Tricks, sun);
            Loadout = new Loadout(flow, art, _preview);
            Hud = RaceHud.Create(transform, runner, chase, medals);
            Pause = new Pause(sound);
            Results = new Results(_preview);
            foreach (var screen in new[] { Menu.Root, Loadout.Root, Hud.Root, Pause.Root, Results.Root }) Root.Add(screen);
            Root.RegisterCallback<NavigationCancelEvent>(_ => GoBack());
            Show(flow.Current);
        }

        void GoBack()
        {
            if (_shown == Loadout.Root) Loadout.GoBack();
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

            _input.actionsAsset = _actions;
            _input.move = InputActionReference.Create(move);
            _input.submit = InputActionReference.Create(submit);
            _input.cancel = InputActionReference.Create(cancel);
            _input.point = InputActionReference.Create(point);
            _input.leftClick = InputActionReference.Create(click);
        }

        public void Show(GameScreen screen)
        {
            switch (screen)
            {
                case GameScreen.MainMenu:
                    (_shown, _default) = (Menu.Root, Menu.StartButton);
                    break;
                case GameScreen.Loadout:
                    Loadout.Refresh();
                    (_shown, _default) = (Loadout.Root, Loadout.ConfirmButton);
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
            foreach (var root in new[] { Menu.Root, Loadout.Root, Pause.Root, Results.Root })
                root.style.display = root == _shown ? DisplayStyle.Flex : DisplayStyle.None;
            var racing = screen == GameScreen.Racing || screen == GameScreen.Paused;
            Hud.Root.style.display = racing ? DisplayStyle.Flex : DisplayStyle.None;
            Hud.gameObject.SetActive(racing);
            _preview.gameObject.SetActive(screen == GameScreen.Loadout || screen == GameScreen.Results);
            KeepSelected();
        }

        void Update()
        {
            KeepSelected();
            HearInput();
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
