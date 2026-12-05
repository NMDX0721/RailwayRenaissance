using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // The two ways of pointing at things in the 3D scenes, switched at any time by tapping Ctrl:
    //   mouse      the pointer is visible and picks what it is over; the view turns with the right button
    //   crosshair  the pointer is hidden and locked, the mouse turns the view, and everything is picked by the crosshair in the middle.
    // While something is being dragged or turned in crosshair mode the view stands still and the mouse moves a hand dot instead.
    // Every pointer consumer reads Position from here. Dialogs, choices, the flow chart and reading pages bring the pointer back.
    // So does leaving the window or reaching for a screenshot (PrintScreen, the Windows or Alt key); a click in the game takes it again.
    [DefaultExecutionOrder(-200)]
    public sealed class AimInput : MonoBehaviour
    {
        public const string Pref = "Cab.Interaction.Aim.v1";       // 1 = mouse, 0 = crosshair
        const float TapSeconds = .6f;
        static AimInput instance; static bool? crosshair; static int heldFrame = -10; static Vector2 hand;
        bool armed, applied; float since;
        public static bool LetGo { get; private set; }     // the pointer has been handed back until the next click

        public static bool Crosshair
        {
            get => crosshair ??= PlayerPrefs.GetInt(Pref, 1) == 0;
            set { crosshair = value; PlayerPrefs.SetInt(Pref, value ? 0 : 1); PlayerPrefs.Save(); }
        }
        public static bool Suspended => LetGo && Crosshair || ChoiceCard.Open || FlowChartView.Open || InteractPanel.ModalShown || HoloPickup.Reading;
        public static bool Locked => instance != null && instance.isActiveAndEnabled && Crosshair && !Suspended;
        public static bool Holding => Locked && Time.frameCount - heldFrame <= 1;
        public static Vector2 Centre => new Vector2(Screen.width * .5f, Screen.height * .5f);
        public static Vector2 Position => Locked ? (Holding ? hand : Centre) : Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);

        // call every frame while a drag is on
        public static void Hold() { if (!Locked) return; if (Time.frameCount - heldFrame > 1) hand = Centre; heldFrame = Time.frameCount; }
        // start a drag with the hand dot at a given place (on the bead of a turning prompt)
        public static void Grab(Vector2 at) { if (!Locked) return; hand = at; heldFrame = Time.frameCount; }

        // the tablet was put away: take the pointer back at once (an Alt or Windows press on the tablet would otherwise wait for a click)
        public static void Retake() { LetGo = false; }

        public static AimInput Ensure(GameObject host)
        {
            if (instance == null) instance = host.GetComponent<AimInput>() ?? host.AddComponent<AimInput>();
            return instance;
        }

        void OnEnable() { if (instance == null) instance = this; }
        void Start() { if (FindAnyObjectByType<HoloCrosshair>() == null) gameObject.AddComponent<HoloCrosshair>(); }

        void Update()
        {
            var keys = Keyboard.current; var mouse = Mouse.current;
            if (keys != null)
            {
                // a tap of Ctrl on its own: any other key or button while it is down makes it part of a shortcut
                bool began = keys.leftCtrlKey.wasPressedThisFrame || keys.rightCtrlKey.wasPressedThisFrame;
                bool ended = keys.leftCtrlKey.wasReleasedThisFrame || keys.rightCtrlKey.wasReleasedThisFrame;
                if (began) { armed = true; since = Time.unscaledTime; }
                else if (armed) foreach (var key in keys.allKeys) if (key != null && key.wasPressedThisFrame) { armed = false; break; }      // anyKey stays pressed while Ctrl is down
                if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) armed = false;
                // the tablet over the world borrows the mouse without changing the saved choice: a Ctrl tap there is the tablet's, not a switch
                if (InteractPanel.ExternalShown) armed = false;
                if (ended && armed) { armed = false; if (Time.unscaledTime - since <= TapSeconds) Crosshair = !Crosshair; }
            }
            bool away = !Application.isBatchMode && !Application.isFocused
                || keys != null && (keys.printScreenKey.wasPressedThisFrame || keys.leftMetaKey.wasPressedThisFrame || keys.rightMetaKey.wasPressedThisFrame || keys.leftAltKey.wasPressedThisFrame || keys.rightAltKey.wasPressedThisFrame);
            if (away) LetGo = true;
            // taken back on the release, so the click that returns to the game touches nothing in it
            else if (LetGo && mouse != null && mouse.leftButton.wasReleasedThisFrame) LetGo = false;
            if (Holding && mouse != null)
            {
                hand += mouse.delta.ReadValue();
                hand = new Vector2(Mathf.Clamp(hand.x, 0f, Screen.width), Mathf.Clamp(hand.y, 0f, Screen.height));
            }
            Apply();
        }

        void Apply()
        {
            bool want = Locked;
            if (want && (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; applied = true; }
            else if (!want && applied) Release();
        }

        void Release() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; applied = false; }

        void OnApplicationFocus(bool focused) { if (!focused && !Application.isBatchMode) { LetGo = true; if (applied) Release(); } }

        void OnDisable() { LetGo = false; if (applied) Release(); if (instance == this) instance = null; }
    }
}
