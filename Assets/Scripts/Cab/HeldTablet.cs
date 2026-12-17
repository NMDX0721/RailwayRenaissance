using System;
using RailwayRenaissance.UI.Tablet.SystemShell;
using RailwayRenaissance.Characters;
using RailwayRenaissance.World;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // The tablet as a thing in the hands (stage 1b of the tablet-in-3D work, 2026-12-05). Tab in the 3D scenes calls the tablet up
    // (GameMainUI overlay); in window mode this lifts a 3D tablet from the waist into view, the left hand cradling it and the right
    // index finger following the pointer and pressing on a click, while the head bows to look down at it. Put away, all of it reverses.
    //   first person in the train (CabHands' arms) and out on the corridor (the protagonist's own body, head culled):
    //       the tablet UI is drawn onto the model's glass through a RenderTexture (GameMainUI.SetOverlaySurface); a click is
    //       a ray through the pointer onto the glass, so a finger in front of the screen covers it as it would.
    //   third person (corridor): the figure holds it at the chest and bows its head; the camera stays, the UI stays a screen window.
    //   full screen, the mouse, the outside review views: no tablet in the hands, the plain overlay as before.
    // The model is Resources/Models/Tablet/HeldTablet (tools/tablet/build_tablet.py); without it a plain slab is made here.
    [DefaultExecutionOrder(-500)]
    public sealed class HeldTablet : MonoBehaviour
    {
        const string ModelPath = "Models/Tablet/HeldTablet";
        const float PullSeconds = .5f, PullSecondsReduced = .15f;
        const float LookDown = 30f;               // degrees the head bows on foot (total, from level)
        const float SeatExtraLookDown = 15f;       // in a driving seat the head already bows ~14 degrees: this much more
        const float ViewFraction = .54f;           // the glass's height as a share of the view's height, first person
        const float BelowCentre = 9f;              // degrees under the view's centre for the middle of the glass
        const int MinTextureHeight = 576, MaxTextureHeight = 1080;

        static HeldTablet instance;

        enum Holder { None, Cab, CorridorFirst, CorridorThird }

        Camera cam; Transform model; Material glassMaterial; RenderTexture surface;
        Vector3 glassOrigin, glassU, glassV;          // glass in model space: point = origin + u * glassU + v * glassV (uv 0..1)
        float shown, nearSaved, nearSet; bool want, surfaceOn, pitchOn;
        Holder holder; CorridorProtagonist figure; CharacterHands figureHands;
        Quaternion pitchBase, pitchWritten;
        static readonly Vector3 FingerRestUv = new(.90f, -.18f, 0f);
        Vector3 fingerUv = FingerRestUv; float press;
        Vector2 lastPointer;
        float fingerActiveUntil;
        Action navigationAction;
        TabletGestureAction navigationGesture;
        float navigationStarted;
        const float NavigationSwipeSeconds = .22f;
        const float NavigationApproachSeconds = .08f;
        const float NavigationReleaseSeconds = .04f;

        internal static void PlayNavigationGesture(TabletGestureAction gesture, Action action)
        {
            var tablet = instance;
            if (tablet?.navigationAction != null) return;
            if (tablet == null || !tablet.want || tablet.shown < .98f || !global::GameMainUI.OverlayWindowed || ReduceMotion)
            {
                action();
                return;
            }
            tablet.navigationGesture = gesture;
            tablet.navigationStarted = Time.unscaledTime;
            tablet.navigationAction = action;
        }

        float NavigationGestureDuration => NavigationApproachSeconds + NavigationSwipeSeconds +
            NavigationReleaseSeconds + (navigationGesture == TabletGestureAction.Recents ? .15f : 0f);

        WufengCorridorTrainBridge bridge; AtoCameraViews views; float lookedFor = -10f;
        readonly List<Material> modelMaterials = new();
        Renderer powerKey, volumeKey;
        Vector3 powerRest, volumeRest;
        float powerPressed = -1f, volumePressed = -1f;

        internal static bool HasPowerKey => instance != null && instance.powerKey != null;
        internal static bool HasVolumeKey => instance != null && instance.volumeKey != null;

        internal static void PressKey(int index)
        {
            if (instance == null) return;
            if (index == 0) instance.powerPressed = Time.unscaledTime;
            else instance.volumePressed = Time.unscaledTime;
        }

        /// <summary>The tablet is in the hands (lifting, held or being put away).</summary>
        public static bool Held => instance != null && instance.shown > 0f;

        /// <summary>Tab: call the tablet up. Sets up the hands and the glass first so the UI goes straight onto it.</summary>
        public static void Raise()
        {
            if (instance == null) instance = new GameObject("HeldTablet").AddComponent<HeldTablet>();
            instance.Prepare();
            global::GameMainUI.ShowOverlay();
        }

        void Prepare()
        {
            Find();
            holder = PickHolder();
            bool onGlass = holder == Holder.Cab || holder == Holder.CorridorFirst;
            global::GameMainUI.OverlayShowDelayMs = holder != Holder.None && global::GameMainUI.OverlayWindowed ? Mathf.RoundToInt(Seconds() * 1000f * .6f) : 0;
            if (onGlass && global::GameMainUI.OverlayWindowed) AttachSurface(); else DetachSurface();
        }

        void Find()
        {
            if (Time.unscaledTime - lookedFor < 1f && (views != null || bridge != null)) return;
            lookedFor = Time.unscaledTime;
            if (views == null) views = FindAnyObjectByType<AtoCameraViews>();
            if (bridge == null) bridge = FindAnyObjectByType<WufengCorridorTrainBridge>();
        }

        Holder PickHolder()
        {
            cam = Camera.main;
            if (cam == null || !global::GameMainUI.OverlayWindowed && global::GameMainUI.OverlayActive) return Holder.None;
            if (bridge != null && bridge.IsWorldWalking)
            {
                figure = bridge.WalkingProtagonist;
                if (figure == null || bridge.IsBoarding || bridge.ActiveTraversal != WorldTraversalKind.None) return Holder.None;
                return bridge.IsThirdPerson ? Holder.CorridorThird : Holder.CorridorFirst;
            }
            figure = null;
            if (views != null && views.isActiveAndEnabled && !CabDerailment.Active && views.Current < AtoCameraViews.MouseFirst && (views.Walking || views.Driving))
                return Holder.Cab;
            return Holder.None;
        }

        float Seconds() => ReduceMotion ? PullSecondsReduced : PullSeconds;
        static bool ReduceMotion => global::GameMainUI.Instance != null && global::GameMainUI.Instance.PresentationPreferences != null && global::GameMainUI.Instance.PresentationPreferences.ReduceMotion;

        // early: take back last frame's bow before the camera's owners read the view (the cab's mouse look builds on it)
        void Update()
        {
            if (pitchOn && cam != null && cam.transform.localRotation == pitchWritten) cam.transform.localRotation = pitchBase;
        }

        // Called from the late pass (HeldTabletPose) after every camera owner has placed the view and before the hands are worked.
        internal void Pose()
        {
            bool overlay = global::GameMainUI.OverlayActive;
            if (!overlay) navigationAction = null;
            if (!overlay && shown <= 0f && !surfaceOn) return;
            Find();
            if (overlay && shown <= 0f) holder = PickHolder();
            else if (!overlay && shown <= 0f) holder = Holder.None;
            // the holder can go away under us (a view switch, boarding): put it straight down
            if (holder != Holder.None && cam == null) holder = Holder.None;
            if (holder == Holder.CorridorFirst || holder == Holder.CorridorThird)
            {
                if (bridge == null || bridge.WalkingProtagonist != figure || bridge.IsBoarding) { holder = Holder.None; shown = 0f; }
                else holder = bridge.IsThirdPerson ? Holder.CorridorThird : Holder.CorridorFirst;
            }
            if (holder == Holder.Cab && (views == null || !(views.Walking || views.Driving) || views.Current >= AtoCameraViews.MouseFirst || CabDerailment.Active)) { holder = Holder.None; shown = 0f; }

            bool nextWant = overlay && global::GameMainUI.OverlayWindowed && holder != Holder.None;
            float delta = nextWant == want ? Mathf.Min(Time.unscaledDeltaTime, .1f) : 0f;
            want = nextWant;
            if (navigationAction != null &&
                (!want || ReduceMotion || Time.unscaledTime - navigationStarted >= NavigationGestureDuration))
            {
                var complete = navigationAction;
                navigationAction = null;
                complete();
                if (!global::GameMainUI.OverlayActive) return;
            }
            bool onGlass = want && holder != Holder.CorridorThird;
            if (onGlass && !surfaceOn) AttachSurface();
            // put away by Tab: the UI stays on the glass and fades there until the tablet is down; full screen or third person: off at once
            else if (!onGlass && surfaceOn && (overlay || shown <= 0f)) DetachSurface();

            shown = Mathf.MoveTowards(shown, want ? 1f : 0f, delta / Seconds());
            if (shown <= 0f || holder == Holder.None)
            {
                shown = 0f;
                EndPitch();
                RestoreNear();
                if (model != null && model.gameObject.activeSelf) model.gameObject.SetActive(false);
                if (!overlay) global::GameMainUI.OverlayShowDelayMs = 0;
                return;
            }
            if (!EnsureModel()) return;
            model.gameObject.SetActive(true);
            float k = shown * shown * (3f - 2f * shown);

            if (holder == Holder.CorridorThird) { EndPitch(); RestoreNear(); PoseAtChest(k); }
            else PoseInView(k);
            if (surfaceOn)
                global::GameMainUI.PositionHeldTabletChrome(cam, GlassPoint(-.025f, -.04f),
                    GlassPoint(-.025f, 1.04f), GlassPoint(1.025f, -.04f), GlassPoint(1.025f, 1.04f));
            UpdateHardwareKeys(onGlass && shown >= .98f);
            if (onGlass && shown >= .98f) ReadHardwarePress();
        }

        void UpdateHardwareKeys(bool visible)
        {
            Vector3 across = model.TransformDirection(glassU.normalized);
            Vector3 up = model.TransformDirection(glassV.normalized);
            float now = Time.unscaledTime;
            if (powerKey != null)
                powerKey.transform.localPosition = powerRest +
                    powerKey.transform.parent.InverseTransformVector(across * KeyTravel(now - powerPressed));
            if (volumeKey != null)
                volumeKey.transform.localPosition = volumeRest -
                    volumeKey.transform.parent.InverseTransformVector(up * KeyTravel(now - volumePressed));
            global::GameMainUI.PositionTabletKey(0, cam,
                powerKey != null ? powerKey.bounds.center : Vector3.zero, visible && powerKey != null);
            Vector3 rocker = volumeKey != null ? volumeKey.bounds.center : Vector3.zero;
            global::GameMainUI.PositionTabletKey(1, cam, rocker - across * .0065f, visible && volumeKey != null);
            global::GameMainUI.PositionTabletKey(2, cam, rocker + across * .0065f, visible && volumeKey != null);
        }

        static float KeyTravel(float elapsed) => .00046f * Mathf.Clamp01(Mathf.Min(elapsed / .035f, (.16f - elapsed) / .125f));

        void ReadHardwarePress()
        {
            Vector2 point;
            var touch = Touchscreen.current?.primaryTouch;
            if (touch?.press.wasPressedThisFrame == true) point = touch.position.ReadValue();
            else if (Mouse.current?.leftButton.wasPressedThisFrame == true) point = Mouse.current.position.ReadValue();
            else return;
            int key = ModelKeyAt(point);
            if (key >= 0) global::GameMainUI.PressModelKey(key, point);
        }

        int ModelKeyAt(Vector2 point)
        {
            var ray = cam.ScreenPointToRay(point);
            if (powerKey != null && powerKey.bounds.IntersectRay(ray)) return 0;
            if (volumeKey == null || !volumeKey.bounds.IntersectRay(ray, out float depth)) return -1;
            return Vector3.Dot(ray.GetPoint(depth) - volumeKey.bounds.center,
                model.TransformDirection(glassU)) < 0 ? 1 : 2;
        }

        // ---------- first person ----------

        void PoseInView(float k)
        {
            var t = cam.transform;
            // bow the head: no further than LookDown below level, and not at all if already looking that low
            float pitch = Pitch(t.localRotation);
            bool seated = holder == Holder.Cab && views != null && views.Driving;
            float extra = (seated ? Mathf.Min(SeatExtraLookDown, Mathf.Max(0f, 65f - pitch)) : Mathf.Max(0f, LookDown - pitch)) * k;
            BeginPitch();
            pitchBase = t.localRotation;
            t.localRotation = pitchBase * Quaternion.Euler(extra, 0f, 0f);
            pitchWritten = t.localRotation;

            // where the glass sits: a little under the centre of the view, close enough to fill ViewFraction of its height
            float h = model.TransformVector(glassV).magnitude;
            float distance = h / (ViewFraction * 2f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
            distance = Mathf.Max(distance, .2f);
            Vector3 dir = Quaternion.Euler(BelowCentre, 0f, 0f) * Vector3.forward;
            Vector3 heldAt = dir * distance;
            Quaternion heldTurn = Quaternion.LookRotation(dir, Vector3.up);
            // where it comes from: low at the waist, lying back, a little to the right
            Vector3 waistAt = new Vector3(.06f, -.52f, .26f);
            Quaternion waistTurn = Quaternion.LookRotation(new Vector3(0f, -.95f, .3f), Vector3.forward);
            Vector3 local = Vector3.Lerp(waistAt, heldAt, k);
            Quaternion turn = Quaternion.Slerp(waistTurn, heldTurn, k);
            // a slow breath of movement while it is held
            float breath = Mathf.Sin(Time.unscaledTime * 1.3f) * .0025f * k;
            local.y += breath;
            PlaceGlass(t.TransformPoint(local), t.rotation * turn);

            if (cam.nearClipPlane > .05f || nearSet > 0f)
            {
                if (nearSet <= 0f) nearSaved = cam.nearClipPlane;
                if (cam.nearClipPlane > .05f) cam.nearClipPlane = .05f;
                nearSet = cam.nearClipPlane;
            }
            Hands(k);
        }

        static float Pitch(Quaternion q) { float x = q.eulerAngles.x; return x > 180f ? x - 360f : x; }

        void BeginPitch() { if (!pitchOn) { pitchOn = true; } }

        void EndPitch()
        {
            if (!pitchOn) return;
            pitchOn = false;
            if (cam != null && cam.transform.localRotation == pitchWritten) cam.transform.localRotation = pitchBase;
        }

        void RestoreNear()
        {
            if (nearSet <= 0f) return;
            if (cam != null && Mathf.Approximately(cam.nearClipPlane, nearSet)) cam.nearClipPlane = nearSaved;
            nearSet = 0f;
        }

        // ---------- third person ----------

        CorridorProtagonist bonesFor; Transform namedNeck, namedHead;

        void NeckAndHead(Animator animator, out Transform neck, out Transform head)
        {
            if (animator != null && animator.isHuman)
            {
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                return;
            }
            if (bonesFor != figure)
            {
                bonesFor = figure; namedNeck = namedHead = null;
                if (figure != null)
                    foreach (var t in figure.GetComponentsInChildren<Transform>(true))
                    {
                        if (namedNeck == null && t.name == "Neck") namedNeck = t;
                        else if (namedHead == null && t.name == "Head") namedHead = t;
                    }
            }
            neck = namedNeck; head = namedHead;
        }

        void PoseAtChest(float k)
        {
            var animator = figure.GetComponentInChildren<Animator>();
            Transform chest = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.UpperChest) : null;
            if (chest == null && animator != null && animator.isHuman) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            var body = figure.transform;
            Vector3 chestAt = chest != null ? chest.position : body.position + body.up * 1.3f;
            Vector3 heldAt = chestAt + body.forward * .34f - body.up * .16f;
            Vector3 waistAt = chestAt + body.forward * .18f - body.up * .5f + body.right * .1f;
            // glass tipped back towards the face
            Vector3 face = Quaternion.AngleAxis(55f, body.right) * -body.forward;
            Quaternion heldTurn = Quaternion.LookRotation(-face, Vector3.Cross(-face, body.right));
            Quaternion waistTurn = Quaternion.LookRotation(-body.up, body.forward);
            PlaceGlass(Vector3.Lerp(waistAt, heldAt, k), Quaternion.Slerp(waistTurn, heldTurn, k));

            // bow the head and neck. The shipped protagonist is a Generic rig (animator.isHuman is false), so fall back to the
            // bones named Neck / Head, as CorridorProtagonist does
            NeckAndHead(animator, out var neck, out var head);
            if (neck != null) neck.rotation = Quaternion.AngleAxis(12f * k, body.right) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(20f * k, body.right) * head.rotation;
            Hands(k);
        }

        // ---------- the glass ----------

        // place the model so the glass's centre is at `at`, facing along `turn`'s forward (away from the eye), its up along turn's up
        void PlaceGlass(Vector3 at, Quaternion turn)
        {
            Vector3 fwdL = Vector3.Cross(glassU, glassV).normalized;      // u right × v up = into the screen (left-handed)
            Vector3 upL = glassV.normalized;
            Quaternion r = turn * Quaternion.Inverse(Quaternion.LookRotation(fwdL, upL));
            model.rotation = r;
            Vector3 centreL = glassOrigin + glassU * .5f + glassV * .5f;
            model.position = at - r * Vector3.Scale(centreL, model.localScale);
        }

        Vector3 GlassPoint(float u, float v, float lift = 0f)
        {
            Vector3 p = model.TransformPoint(glassOrigin + glassU * u + glassV * v);
            return p + GlassFacing() * lift;
        }

        Vector3 GlassFacing() => -(model.rotation * Vector3.Cross(glassU, glassV)).normalized;     // out of the screen, towards the eye

        // screen point (bottom-left origin) to glass uv, or null off the glass
        Vector2? ScreenToUv(Vector2 screen)
        {
            if (cam == null || model == null || shown < .98f) return null;
            var ray = cam.ScreenPointToRay(screen);
            Vector3 o = model.TransformPoint(glassOrigin), U = model.TransformVector(glassU), V = model.TransformVector(glassV);
            Vector3 n = Vector3.Cross(U, V);
            float denom = Vector3.Dot(ray.direction, n);
            if (Mathf.Abs(denom) < 1e-6f) return null;
            float s = Vector3.Dot(o - ray.origin, n) / denom;
            if (s <= 0f) return null;
            Vector3 d = ray.GetPoint(s) - o;
            float uu = Vector3.Dot(U, U), vv = Vector3.Dot(V, V), uv = Vector3.Dot(U, V), du = Vector3.Dot(d, U), dv = Vector3.Dot(d, V);
            float det = uu * vv - uv * uv;
            if (Mathf.Abs(det) < 1e-12f) return null;
            float a = (du * vv - dv * uv) / det, b = (dv * uu - du * uv) / det;
            if (a < 0f || a > 1f || b < 0f || b > 1f) return null;
            return new Vector2(a, b);
        }

        // the glass point at uv (0..1, bottom-left) on the screen (bottom-left origin); null when it is behind the camera
        Vector2? UvToScreen(Vector2 uv)
        {
            if (cam == null || model == null) return null;
            Vector3 p = cam.WorldToScreenPoint(model.TransformPoint(glassOrigin + uv.x * glassU + uv.y * glassV));
            return p.z > 0f ? new Vector2(p.x, p.y) : (Vector2?)null;
        }

        // ---------- hands ----------

        void Hands(float k)
        {
            // Brace the lower left edge from behind. The arm approaches from below the display.
            Vector3 toEye = GlassFacing();
            Vector3 across = model.TransformDirection(glassU).normalized, up = model.TransformDirection(glassV).normalized;
            Vector3 left = GlassPoint(-.13f, -.06f, -.043f);
            Vector3 leftFingers = (up * .9f - across * .18f - toEye * .3f).normalized;
            Vector3 leftBack = -toEye;
            // right index: over whatever the pointer is over on the glass, a little off it; down on it while the button is held
            var mouse = Mouse.current;
            Vector2 pointer = AimInput.Position;
            Vector2? uv = holder == Holder.CorridorThird ? WindowUv(pointer) : ScreenToUv(pointer);
            bool down = uv.HasValue && mouse != null && mouse.leftButton.isPressed && k >= .98f;
            if (down || (pointer - lastPointer).sqrMagnitude >= 1f) fingerActiveUntil = Time.unscaledTime + .65f;
            lastPointer = pointer;
            bool reaching = uv.HasValue && Time.unscaledTime < fingerActiveUntil;
            Vector3 aim = reaching ? new Vector3(uv.Value.x, uv.Value.y, 0f) : FingerRestUv;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            fingerUv = Vector3.Lerp(fingerUv, aim, 1f - Mathf.Exp(-14f * dt));
            press = Mathf.MoveTowards(press, down ? 1f : 0f, dt / .07f);
            float lift = Mathf.Lerp(reaching ? .016f : -.035f, .002f, press) + (1f - k) * .05f;
            if (navigationAction != null)
            {
                float elapsed = Time.unscaledTime - navigationStarted;
                bool back = navigationGesture == TabletGestureAction.Back;
                Vector3 from = back ? new Vector3(.027f, .48f, 0) : new Vector3(.55f, .035f, 0);
                Vector3 to = back ? new Vector3(.30f, .48f, 0) : new Vector3(.55f, .40f, 0);
                float travel = Mathf.Clamp01((elapsed - NavigationApproachSeconds) / NavigationSwipeSeconds);
                if (elapsed < NavigationApproachSeconds)
                {
                    fingerUv = Vector3.Lerp(fingerUv, from, 1f - Mathf.Exp(-42f * dt));
                    press = Mathf.Clamp01(elapsed / NavigationApproachSeconds);
                }
                else
                {
                    fingerUv = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, travel));
                    press = Mathf.Clamp01((NavigationGestureDuration - elapsed) / NavigationReleaseSeconds);
                }
                lift = Mathf.Lerp(.016f, .002f, press);
            }
            Vector3 right = GlassPoint(fingerUv.x, fingerUv.y, lift);
            // The right index comes up from below and to the right, lying at a shallow angle to the glass (a finger pointing straight
            // into the screen is seen end-on and shows as a blob); the back of the hand faces up and towards the eye.
            Vector3 rightFingers = (-toEye * .55f + up * .8f - across * .15f).normalized;
            Vector3 rightBack = (toEye * .83f + up * .55f + across * .25f).normalized;

            if (holder == Holder.Cab)
            {
                CabHands.HoldAligned(HandGesture.Cradle, left, leftFingers, leftBack, 0f, -1);
                CabHands.HoldAligned(HandGesture.Press, right, rightFingers, rightBack, press, 1);
            }
            else if (figure != null)
            {
                if (figureHands == null || figureHands.gameObject != figure.gameObject)
                {
                    figureHands = figure.GetComponent<CharacterHands>();
                    if (figureHands == null) figureHands = figure.gameObject.AddComponent<CharacterHands>();
                }
                figureHands.HoldAligned(HandGesture.Cradle, left, leftFingers, leftBack, -1);
                figureHands.HoldAligned(HandGesture.Press, right, rightFingers, rightBack, 1, press);
            }
        }

        // third person: the UI is a window on the screen (GameMainUI's default window), so read the pointer against that
        static Vector2? WindowUv(Vector2 p)
        {
            float h = Screen.height * global::GameMainUI.OverlayWindowHeight, w = h * Screen.width / Mathf.Max(1f, Screen.height);
            float x0 = (Screen.width - w) * .5f, y0 = Screen.height * global::GameMainUI.OverlayBottomMargin;
            float u = (p.x - x0) / w, v = (p.y - y0) / h;
            return u < 0f || u > 1f || v < 0f || v > 1f ? (Vector2?)null : new Vector2(u, v);
        }

        // ---------- surface ----------

        void AttachSurface()
        {
            if (!EnsureModel()) return;
            // Supersample the projected glass instead of rendering a second full-screen view.
            int height = Mathf.Clamp(Mathf.CeilToInt(Screen.height * ViewFraction * 1.36f / 64f) * 64,
                MinTextureHeight, MaxTextureHeight);
            if (surface != null && surface.height != height)
            {
                surface.Release();
                Destroy(surface);
                surface = null;
            }
            if (surface == null)
            {
                float aspect = glassU.magnitude / Mathf.Max(1e-4f, glassV.magnitude);
                int width = Mathf.RoundToInt(height * aspect);
                surface = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "HeldTablet_Screen", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                surface.Create();
            }
            SetGlassTexture(surface);
            global::GameMainUI.SetOverlaySurface(surface, ScreenToUv, UvToScreen);
            surfaceOn = true;
        }

        void DetachSurface()
        {
            if (!surfaceOn) return;
            surfaceOn = false;
            global::GameMainUI.SetOverlaySurface(null, null);
            SetGlassTexture(null);
        }

        void SetGlassTexture(Texture texture)
        {
            if (glassMaterial == null) return;
            var black = Texture2D.blackTexture;
            foreach (var name in new[] { "_BaseMap", "_MainTex", "_EmissionMap" })
                if (glassMaterial.HasProperty(name)) glassMaterial.SetTexture(name, texture != null ? texture : black);
            if (glassMaterial.HasProperty("_BaseColor")) glassMaterial.SetColor("_BaseColor", texture != null ? Color.white : new Color(.02f, .02f, .025f));
        }

        // ---------- model ----------

        bool EnsureModel()
        {
            if (model != null) return true;
            var prefab = Resources.Load<GameObject>(ModelPath);
            GameObject root;
            Transform glass = null;
            root = null;
            if (prefab != null)
            {
                root = Instantiate(prefab);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Screen__")) { glass = t; break; }
                model = root.transform;
                // the glass is read from its mesh (HeldTabletImport keeps the model readable); anything wrong: the plain slab
                if (glass == null || !FitGlass(glass)) { Debug.LogWarning("HeldTablet: " + ModelPath + " has no usable Screen__glass, using a plain slab"); Destroy(root); root = null; glass = null; model = null; }
            }
            if (root == null)
            {
                root = MakeSlab(out glass);
                model = root.transform;
                if (!FitGlass(glass)) { Destroy(root); model = null; return false; }
            }
            root.name = "HeldTablet_Model";
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                Dress(r, r.transform == glass);
                if (r.name.StartsWith("PowerKey__")) { powerKey = r; powerRest = r.transform.localPosition; }
                if (r.name.StartsWith("VolumeKey__")) { volumeKey = r; volumeRest = r.transform.localPosition; }
            }
            root.SetActive(false);
            return true;
        }

        // materials by the key after "__" in the object's name
        void Dress(Renderer r, bool isGlass)
        {
            string key = r.name.Contains("__") ? r.name.Substring(r.name.LastIndexOf("__") + 2).ToLowerInvariant() : "";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material m;
            if (isGlass && unlit != null) m = new Material(unlit);
            else if (lit != null) m = new Material(lit);
            else if (r.sharedMaterial != null) m = new Material(r.sharedMaterial);
            else return;
            modelMaterials.Add(m);
            m.name = "HeldTablet_" + (isGlass ? "glass" : key);
            Color c; float metal = 0f, smooth = .5f;
            switch (key)
            {
                case "aluminium": c = new Color(.55f, .57f, .60f); metal = .88f; smooth = .61f; break;
                case "bezel_black": c = new Color(.025f, .026f, .03f); smooth = .8f; break;
                case "lens_black": c = new Color(.018f, .020f, .025f); metal = .45f; smooth = .68f; break;
                case "gasket": c = new Color(.026f, .027f, .030f); smooth = .32f; break;
                case "camera_insert": c = new Color(.022f, .024f, .030f); metal = .24f; smooth = .72f; break;
                case "camera_trim": c = new Color(.19f, .21f, .22f); metal = .82f; smooth = .73f; break;
                case "optical_glass": c = new Color(.016f, .027f, .045f); metal = .35f; smooth = .89f; break;
                case "lens_coating": c = new Color(.023f, .033f, .033f); metal = .24f; smooth = .85f; break;
                case "flash_diffuser": c = new Color(.70f, .65f, .54f); smooth = .57f; break;
                case "flash_prism": c = new Color(.57f, .49f, .35f); smooth = .66f; break;
                case "wordmark_ink": c = new Color(.024f, .028f, .034f); metal = .08f; smooth = .35f; break;
                case "camera_mark": c = new Color(.029f, .033f, .042f); metal = .20f; smooth = .47f; break;
                case "contact_gold": c = new Color(.52f, .36f, .15f); metal = .84f; smooth = .67f; break;
                default: c = isGlass ? Color.white : new Color(.3f, .3f, .32f); break;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (isGlass)
            {
                if (unlit == null && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white); }
                glassMaterial = m;
            }
            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
        }

        // read the glass's shape from its mesh: an affine fit of position against uv, in model space (export axes do not matter)
        bool FitGlass(Transform glass)
        {
            var mesh = glass.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;
            var verts = mesh.vertices; var uvs = mesh.uv;
            if (verts.Length < 3 || uvs.Length != verts.Length) return false;
            Vector3 mean = Vector3.zero; Vector2 uvMean = Vector2.zero;
            var p = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) { p[i] = model.InverseTransformPoint(glass.TransformPoint(verts[i])); mean += p[i]; uvMean += uvs[i]; }
            mean /= verts.Length; uvMean /= verts.Length;
            float suu = 0f, svv = 0f, suv = 0f; Vector3 spu = Vector3.zero, spv = Vector3.zero;
            for (int i = 0; i < verts.Length; i++)
            {
                float du = uvs[i].x - uvMean.x, dv = uvs[i].y - uvMean.y; Vector3 dp = p[i] - mean;
                suu += du * du; svv += dv * dv; suv += du * dv; spu += dp * du; spv += dp * dv;
            }
            float det = suu * svv - suv * suv;
            if (Mathf.Abs(det) < 1e-10f) return false;
            glassU = (spu * svv - spv * suv) / det;
            glassV = (spv * suu - spu * suv) / det;
            glassOrigin = mean - glassU * uvMean.x - glassV * uvMean.y;
            return glassU.sqrMagnitude > 1e-8f && glassV.sqrMagnitude > 1e-8f;
        }

        // Missing model fallback retains the production screen proportions.
        static GameObject MakeSlab(out Transform glass)
        {
            var root = new GameObject("HeldTablet");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body__aluminium"; body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(.2962f, .2031f, .00567f);
            var bezel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bezel.name = "Bezel__bezel_black"; bezel.transform.SetParent(root.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, -.0026f); bezel.transform.localScale = new Vector3(.294f, .201f, .0012f);
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);         // a quad faces -z: towards the eye when the slab looks along +z
            face.name = "Screen__glass"; face.transform.SetParent(root.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -.0034f); face.transform.localScale = new Vector3(.2811f, .1874f, 1f);
            glass = face.transform;
            return root;
        }

        void OnDestroy()
        {
            EndPitch();
            RestoreNear();
            DetachSurface();
            if (surface != null) { surface.Release(); Destroy(surface); }
            if (model != null) Destroy(model.gameObject);
            foreach (var material in modelMaterials) Destroy(material);
            if (instance == this) instance = null;
        }

        void Awake()
        {
            gameObject.AddComponent<HeldTabletPose>().owner = this;
        }
    }

    // The late half of HeldTablet: after the cameras (AtoCameraViews, the corridor bridge) have placed the view, before the hands
    // (CabHands, CharacterHands) work the arms this frame.
    [DefaultExecutionOrder(250)]
    sealed class HeldTabletPose : MonoBehaviour
    {
        internal HeldTablet owner;
        void LateUpdate() { if (owner != null) owner.Pose(); }
    }
}
