using System;
using Hoverboard.Game.Art;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Persistence;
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

        PanelSettings _panel;
        InputActionAsset _actions;
        InputSystemUIInputModule _input;
        EventSystem _events;
        RiderPreview _preview;
        VisualElement _shown;
        Button _default;
        Button _last;

        public VisualElement Root { get; private set; }
        public MainMenu Menu { get; private set; }
        public Loadout Loadout { get; private set; }

        /// <summary>The selected button; null while no screen is up.</summary>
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

        internal static ScreenHost Create(Transform parent, GameFlow flow, MedalStore medals, Light sun)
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
            host.Build(document.rootVisualElement, flow, medals, sun);
            return host;
        }

        void Build(VisualElement root, GameFlow flow, MedalStore medals, Light sun)
        {
            var art = ArtLibrary.Load();
            Root = root;
            Root.AddToClassList("root");
            Menu = new MainMenu(TrackLibrary.All, medals, art);
            _preview = RiderPreview.Create(transform, art, flow.Tricks, sun);
            Loadout = new Loadout(flow, art, _preview);
            Root.Add(Menu.Root);
            Root.Add(Loadout.Root);
            Root.RegisterCallback<NavigationCancelEvent>(_ =>
            {
                if (_shown == Loadout.Root) Loadout.GoBack();
            });
            Show(flow.Current);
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

        /// <summary>The menu or the loadout, or nothing on the screens of a race.</summary>
        public void Show(GameScreen screen)
        {
            _shown = screen == GameScreen.MainMenu ? Menu.Root : screen == GameScreen.Loadout ? Loadout.Root : null;
            _default = screen == GameScreen.MainMenu ? Menu.StartButton : Loadout.ConfirmButton;
            _last = null;
            foreach (var root in new[] { Menu.Root, Loadout.Root })
                root.style.display = root == _shown ? DisplayStyle.Flex : DisplayStyle.None;
            _preview.gameObject.SetActive(_shown == Loadout.Root);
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
            var enabledNow = _shown != null && (Blocked == null || !Blocked());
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
