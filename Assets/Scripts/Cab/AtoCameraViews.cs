using UnityEngine;
using RailwayRenaissance.UI.Interact;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // Review/demo camera modes for the ATO line scenes. The scene's driver camera sits at the world origin, so every mode carries
    // the camera with the vehicle body (same frame as CabRailMotion.Vehicle). Keys 1-5 select, Z cycles (Tab calls up the tablet).
    public sealed class AtoCameraViews : MonoBehaviour
    {
        struct View { public string name; public Vector3 position, look; }
        View[] views;
        int current;
        Camera cam;
        CabRailMotion motion;
        InteractPanel strip, notice;
        float savedFar, savedNear, baseFov, kick; bool wasCrosshair;
        public readonly Stride stride = new Stride(); StaminaView staminaView;
        public StaminaView Gauge => staminaView ??= new StaminaView();      // one gauge for the legs, aboard or out on the platform
        const float maxWalkZ = 58.4f;   // car 3 (tail car) cab rear partition; saloon end wall of car 1 at 19.2, cars 2 and 3 follow through the gangways

        public bool Driving => current == 0 || current == 6;
        public bool Walking => current == 5;
        public bool Outside => current >= 1 && current <= 4;
        public bool WorldWalkSuspended { get; set; }
        public event System.Action<CabSideDoor> SteppingThroughOpenDoor;
        CabSideDoor[] sideDoors;

        public void ReattachToTrain(int viewIndex = 5)
        {
            WorldWalkSuspended = false;
            if (views != null && views.Length > 0) Apply(Mathf.Clamp(viewIndex, 0, views.Length - 1));
        }

        void Start()
        {
            motion = FindAnyObjectByType<CabRailMotion>();
            cam = Camera.main;
            if (cam == null || motion == null || motion.Vehicle == null) { enabled = false; return; }
            float rail = -(float)CabReviewTrack.RailDatum;                 // rail top in the vehicle frame
            // Vehicle frame: nose toward -Z, origin at the nose end, body centre at z = 8.6, driver eye at (.65, 1.38, .78).
            views = new[]
            {
                new View{name="驾驶室",     position=new Vector3(.65f,1.38f,.78f),        look=new Vector3(.60f,.98f,-.8f)},
                new View{name="车外追尾",   position=new Vector3(4.6f,2.0f,8.6f+19f),     look=new Vector3(-.4f,1.5f,8.6f-28f)},
                new View{name="车头迎面",   position=new Vector3(2.6f,rail+1.6f,-18f),    look=new Vector3(0f,rail+1.5f,-1f)},
                new View{name="轨道特写",   position=new Vector3(1.95f,rail+.45f,2.5f),   look=new Vector3(.75f,rail,-2.5f)},
                new View{name="高空俯瞰",   position=new Vector3(8f,22f,8.6f+26f),        look=new Vector3(0f,0f,8.6f-8f)},
                new View{name="客舱漫步",   position=new Vector3(0f,1.42f,3.3f),          look=new Vector3(0f,1.30f,15f)},
                new View{name="尾端驾驶室", position=new Vector3(-.65f,1.38f,59.80f),     look=new Vector3(-.60f,.98f,61.38f)},   // car 3 cab: car 1 driver eye turned 180 degrees about z = 30.29
                // key 8 cycles these close-ups of the mouse fittings (right mouse looks, WASD / QE nudges the eye)
                new View{name="鼠鼠视角·移动梯", position=new Vector3(-.95f,.24f,.62f),  look=new Vector3(-.44f,.30f,.05f)},
                new View{name="鼠鼠视角·鼠门",   position=new Vector3(-.36f,.20f,2.56f),  look=new Vector3(-.58f,.16f,2.07f)},
                new View{name="鼠鼠视角·鼠厕",   position=new Vector3(.58f,.24f,16.78f),  look=new Vector3(.80f,.17f,17.38f)},
                new View{name="鼠鼠视角·茶水柜", position=new Vector3(.30f,.40f,38.45f), look=new Vector3(-1.10f,.40f,39.35f)},
                new View{name="鼠鼠视角·跑轮",   position=new Vector3(.30f,.24f,38.90f),  look=new Vector3(1.10f,.18f,39.50f)},
                new View{name="鼠鼠视角·尾车梯", position=new Vector3(.95f,.24f,59.96f),  look=new Vector3(.44f,.30f,60.53f)},
            };
            savedFar = cam.farClipPlane; baseFov = cam.fieldOfView; savedNear = cam.nearClipPlane;
            AtoPerfHud.Ensure();
            CabHands.Ensure(this);
            MousePaws.Ensure(this);
            CabInertia.Ensure(this);
            CabOverspeed.Ensure(this); CabMotionFx.Ensure(this); CabRailDynamics.Ensure(this);
            AimInput.Ensure(gameObject); wasCrosshair = AimInput.Crosshair; FindDoors();
            if (GetComponent<CabGaugeZoom>() == null) gameObject.AddComponent<CabGaugeZoom>();
            instance = this;
            if (GetComponent<CabMouseSleep>() == null) gameObject.AddComponent<CabMouseSleep>();
            if (GetComponent<CabCharacterSwitch>() == null) gameObject.AddComponent<CabCharacterSwitch>();
            if (GetComponent<CabSeatUse>() == null) gameObject.AddComponent<CabSeatUse>();
            CabCrewCall.Fit();
            if (GetComponent<CabHandFittings>() == null) gameObject.AddComponent<CabHandFittings>();
            if (GetComponent<SaloonSeatFittings>() == null) gameObject.AddComponent<SaloonSeatFittings>();
            if (GetComponent<MouseLife>() == null) gameObject.AddComponent<MouseLife>();
            CabDeskExtras.Fit();
            if (GetComponent<AnimeInterior>() == null) gameObject.AddComponent<AnimeInterior>();
            if (cam.farClipPlane < 3000f) cam.farClipPlane = 3000f;
            StartOnFoot();
        }

        // the visit begins standing in the driving cab; 1 sits down at the desk
        void StartOnFoot()
        {
            left.Clear(); Apply(5);
            cam.transform.localPosition = new Vector3(.08f, EyeHeight, 1.10f);
            cam.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        }

        void OnDisable() { if (cam != null && savedFar > 0f) { cam.farClipPlane = savedFar; cam.fieldOfView = baseFov; if (savedNear > 0f) cam.nearClipPlane = savedNear; } staminaView?.Remove(); strip?.Remove(); notice?.Remove(); strip = notice = null; }
        void LateUpdate()
        {
            if (WorldWalkSuspended) { strip?.Remove(); strip = null; notice?.Remove(); notice = null; return; }
            ViewStrip();
        }

        void Update()
        {
            if (WorldWalkSuspended) return;
            var k = Keyboard.current;
            if (k == null || views == null || GangwayWormholeFX.CameraLocked) return;   // the gangway cutscene owns the camera
            if (RailwayRenaissance.UI.Interact.ChoiceCard.Open || RailwayRenaissance.UI.Interact.ChoiceCard.AnsweredFrame == Time.frameCount) return;        // the number keys answer the choice
            if (InteractPanel.ModalShown) return;     // a menu or a page is up: the world behind does not answer
            if (CabGaugeZoom.Active) return;          // the eye is at an instrument
            if (CabMouseSleep.Asleep && !(k.digit1Key.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame || k.digit3Key.wasPressedThisFrame || k.digit4Key.wasPressedThisFrame || k.digit5Key.wasPressedThisFrame || k.digit6Key.wasPressedThisFrame || k.digit7Key.wasPressedThisFrame || k.zKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame)) return;
            if (k.digit1Key.wasPressedThisFrame) Apply(0);
            else if (k.digit2Key.wasPressedThisFrame) Apply(1);
            else if (k.digit3Key.wasPressedThisFrame) Apply(2);
            else if (k.digit4Key.wasPressedThisFrame) Apply(3);
            else if (k.digit5Key.wasPressedThisFrame) Apply(4);
            else if (k.digit6Key.wasPressedThisFrame) Apply(5);
            else if (k.digit7Key.wasPressedThisFrame) Apply(6);
            else if (k.digit8Key.wasPressedThisFrame) Apply(current < MouseFirst || current + 1 >= views.Length ? MouseFirst : current + 1);
            else if (k.zKey.wasPressedThisFrame) { var role = CrewRoster.Of(current); Apply(current + 1 < views.Length && role.Owns(current + 1) ? current + 1 : role.first); }
            else if (Driving && (k.wKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) StandUp();
            if (Settling) { moving = false; SitDown(Mathf.Min(Time.unscaledDeltaTime, .05f)); return; }
            Look();
            if (current == 5) Walk();
            else
            {
                stride.Step(false, false, false, Time.unscaledTime, Time.unscaledDeltaTime, Stride.ToggleMode);
                if (current >= MouseFirst) Peek(); else if (Outside) Fly();
            }
            // hurrying widens the view a little
            float want = current == 5 && moving ? stride.Gait == Gait.Sprint ? 8f : stride.Gait == Gait.Run ? 3f : 0f : 0f;
            kick = Mathf.Lerp(kick, want, 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime)); cam.fieldOfView = baseFov + kick;
            if (current != 5) moving = false;
            (staminaView ??= new StaminaView()).Show(stride, current == 5, Time.unscaledDeltaTime);
        }

        bool moving;

        // crosshair mode turns the view with the mouse everywhere; mouse mode turns it while the right button is held
        void Look()
        {
            var m = Mouse.current; var t = cam.transform;
            if (wasCrosshair != AimInput.Crosshair)
            {
                wasCrosshair = AimInput.Crosshair;
                if (!wasCrosshair && (current == 0 || current == 6)) Apply(current);       // the driving seat faces forward again
            }
            bool locked = AimInput.Locked && !AimInput.Holding;
            bool dragged = !AimInput.Locked && m != null && m.rightButton.isPressed;
            if (m == null || !(locked || dragged)) return;
            var d = m.delta.ReadValue() * (locked ? .09f : .12f);
            var e = t.localEulerAngles; float pitch = e.x > 180 ? e.x - 360 : e.x;
            t.localRotation = Quaternion.Euler(Mathf.Clamp(pitch - d.y, -75, 75), e.y + d.x, 0);
        }

        // Walking: W/S forward and back, A/D sideways, Space jumps, Shift hurries (see Stride). The whole train is one walk: both cabs,
        // the saloons between them and the two partition doors, which let the walker through only while they stand open.
        const float EyeHeight = 1.42f, JumpSpeed = 2.4f, Gravity = 9.8f, TailMirror = 60.58f, RiseSeconds = .55f;
        static readonly Rect Aisle = Rect.MinMaxRect(-.38f, 2.20f, .34f, maxWalkZ);                  // x, z in the vehicle frame
        static readonly Rect[] FrontCab = { Rect.MinMaxRect(-.50f, .40f, .34f, 1.74f), Rect.MinMaxRect(-1.10f, 1.38f, 1.05f, 1.74f) };   // between the seats, behind them
        static readonly Rect FrontDoorway = Rect.MinMaxRect(-.18f, 1.70f, .18f, 2.30f);
        static readonly Rect[] TailCab = { Mirror(FrontCab[0]), Mirror(FrontCab[1]) };
        static readonly Rect TailDoorway = Mirror(FrontDoorway);
        static Rect Mirror(Rect r) => Rect.MinMaxRect(-r.xMax, TailMirror - r.yMax, -r.xMin, TailMirror - r.yMin);      // the tail cab is the front one turned round
        readonly System.Collections.Generic.List<(CabPassageDoor door, float z)> between = new System.Collections.Generic.List<(CabPassageDoor, float)>();     // partitions along the saloons
        CabPassageDoor frontDoor, tailDoor; float lift, climb, rise = 1f, shutAt = -10f; Vector3 riseFrom, riseTo;

        public bool Airborne => lift > 0f;
        public bool Seated { get; private set; }

        public void Show(int index) => Apply(index);

        public int Current => current;
        public Gait Pace => moving ? stride.Gait : Gait.Walk;

        // where each character was when the player last left them
        readonly System.Collections.Generic.Dictionary<string, (int view, Vector3 at, Quaternion turn, bool seated)> left = new System.Collections.Generic.Dictionary<string, (int, Vector3, Quaternion, bool)>();
        CabCharacterSwitch switcher; CrewRole stripRole;

        public void Switch(CrewRole role)
        {
            if (role == null || role.Owns(current)) return;
            if (!left.TryGetValue(role.id, out var was)) { Apply(role.home); return; }
            Apply(was.view); cam.transform.localPosition = was.at; cam.transform.localRotation = was.turn; Seated = was.seated;
        }

        static AtoCameraViews instance;
        // looking out of a mouse's eyes: what takes a person's hands does not answer
        public static bool AsMouse => instance != null && instance.isActiveAndEnabled && instance.current >= MouseFirst;

        // in a passenger seat: the view stays put and turns; a movement key stands up into the aisle
        public void Sit(Vector3 eye, Vector3 facing)
        {
            bool onFoot = Application.isPlaying && current == 5 && !Seated && cam.transform.parent == motion.Vehicle;
            var from = cam.transform.localPosition; var look = cam.transform.localRotation;
            Apply(5); Seated = true;
            sitTo = eye; turnTo = Quaternion.LookRotation(facing, Vector3.up);
            if (!onFoot) { cam.transform.localPosition = sitTo; cam.transform.localRotation = turnTo; return; }
            sitFrom = from; turnFrom = look; settle = 0f;
            cam.transform.localPosition = from; cam.transform.localRotation = look;
        }

        const float SitSeconds = .95f;
        float settle = 1f; Vector3 sitFrom, sitTo; Quaternion turnFrom, turnTo;
        public bool Settling => settle < 1f;

        // turn round, step back over the seat, lower into it and give a little with the cushion
        void SitDown(float dt)
        {
            float before = settle; settle = Mathf.Min(1f, settle + dt / SitSeconds);
            float Part(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, settle));
            var at = Vector3.Lerp(sitFrom, sitTo, Part(0f, .68f));
            at.y = Mathf.Lerp(sitFrom.y, sitTo.y, Part(.3f, .84f)) - .035f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.76f, 1f, settle));
            cam.transform.localPosition = at;
            float nod = 7f * Mathf.Sin(Mathf.PI * Part(.3f, .95f));
            cam.transform.localRotation = Quaternion.Slerp(turnFrom, turnTo, Part(0f, .6f)) * Quaternion.Euler(nod, 0f, 0f);
            if (before < .72f && settle >= .72f) CabFeel.Sound(CabNoise.Cushion, cam.transform.position + Vector3.down * .5f, .9f);
        }

        void FindDoors()
        {
            // the two cab doors are the ones where the cabs are; any other stands across the aisle between them
            between.Clear(); frontDoor = tailDoor = null;
            foreach (var door in FindObjectsByType<CabPassageDoor>(FindObjectsSortMode.None))
            {
                if (door.GetComponentsInChildren<Renderer>().Length == 0) continue;
                float z = motion.Vehicle.InverseTransformPoint(door.transform.position).z;
                if (Mathf.Abs(z - 1.9f) < 1.5f) frontDoor = door;
                else if (Mathf.Abs(z - (TailMirror - 1.9f)) < 1.5f) tailDoor = door;
                else between.Add((door, z));
            }
        }

        static bool Open(CabPassageDoor door) => door == null || door.OpenFraction > .5f;

        public bool CanStand(float x, float z)
        {
            var p = new Vector2(x, z);
            if (cam != null && InLadder(new Vector3(x, EyeHeight, z), .1f, true, cam.transform.localPosition)) return false;
            // an open leaf stands out into its cab: nobody walks through it
            if (frontDoor != null && Open(frontDoor) && x > -.46f && x < -.30f && z > 1.22f && z < 1.90f) return false;
            if (tailDoor != null && Open(tailDoor) && x < .46f && x > .30f && z < TailMirror - 1.22f && z > TailMirror - 1.90f) return false;
            foreach (var (door, at) in between)
            {
                if (!Open(door) && Mathf.Abs(z - at) < .22f) return false;
                if (Open(door) && x < -.30f && z > at - .68f && z < at + .02f) return false;
            }
            // a shut cab door shuts its doorway, whatever the floor plan says of the space round it
            if (FrontDoorway.Contains(p) && !Open(frontDoor) || TailDoorway.Contains(p) && !Open(tailDoor)) return false;
            if (Aisle.Contains(p)) return true;
            // the rest of a cab floor: anywhere the furniture is not
            if (CabFloor.Contains(p) && Clear(x, z)) return true;
            if (Mirror(CabFloor).Contains(p) && Clear(x, z)) return true;
            // and in the saloons, in between the rows of seats
            if (Mathf.Abs(x) <= SideReach && InRows(z) && Clear(x, z)) return true;
            // with the map, so is everywhere else inside the train: lobbies, washrooms, up to the doors
            if (map == null && !mapMissing) Clear(x, z);
            if (map != null && Mathf.Abs(x) <= SideReach && z > CabFloor.yMin && z < TailMirror - CabFloor.yMin && Clear(x, z)) return true;
            foreach (var r in FrontCab) if (r.Contains(p)) return true;
            foreach (var r in TailCab) if (r.Contains(p)) return true;
            if (FrontDoorway.Contains(p)) return Open(frontDoor);
            return TailDoorway.Contains(p) && Open(tailDoor);
        }

        static readonly Rect CabFloor = Rect.MinMaxRect(-1.20f, .40f, 1.20f, 1.74f);
        const float Shoulder = .08f, Shin = .12f, Chest = 1.1f, Broad = 1.3f;
        System.Collections.Generic.List<Rect> furniture;
        CabWalkMap map; bool mapMissing;
        System.Collections.Generic.List<(ToiletSlidingDoor door, Renderer[] parts)> washrooms;

        // a washroom door that is not drawn well back stands in the way
        bool WashroomDoorShut(float x, float z)
        {
            if (washrooms == null)
            {
                washrooms = new System.Collections.Generic.List<(ToiletSlidingDoor, Renderer[])>();
                foreach (var d in FindObjectsByType<ToiletSlidingDoor>(FindObjectsSortMode.None)) washrooms.Add((d, d.GetComponentsInChildren<Renderer>()));
            }
            foreach (var (door, parts) in washrooms)
            {
                if (door == null || door.Level > .6f) continue;
                foreach (var r in parts)
                {
                    if (!r.enabled) continue;
                    var box = r.bounds; var at = motion.Vehicle.InverseTransformPoint(box.center); var half = box.extents;
                    if (Mathf.Abs(x - at.x) < half.x + Shoulder && Mathf.Abs(z - at.z) < half.z + Shoulder && at.y - half.y < Chest) return true;
                }
            }
            return false;
        }

        const float SideReach = 1.2f, RowReach = .75f;
        System.Collections.Generic.List<float> rows; int turned; float measured;

        bool InRows(float z)
        {
            if (rows == null)
            {
                rows = new System.Collections.Generic.List<float>();
                foreach (var seat in FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None)) rows.Add(motion.Vehicle.InverseTransformPoint(seat.transform.position).z);
            }
            foreach (var row in rows) if (Mathf.Abs(z - row) < RowReach) return true;
            return false;
        }

        // Footprints, in the vehicle frame, of whatever stands between shin and chest height in either cab or among the seats. Anything
        // broader than a piece of furniture (shell, floor, lining) is left to the floor's own edges.
        bool Clear(float x, float z)
        {
            if (map == null && !mapMissing) { map = Resources.Load<CabWalkMap>(CabWalkMap.ResourcePath); mapMissing = map == null; }
            if (map != null && (map.Blocked(x, z, Shoulder) || WashroomDoorShut(x, z))) return false;
            // seats that have been turned round stand differently: measure again once they have come to rest
            if (turned != RotatingSeat.Turns) { turned = RotatingSeat.Turns; measured = Time.unscaledTime; }
            else if (measured > 0f && Time.unscaledTime - measured > .2f) { measured = 0f; furniture = null; }
            if (furniture == null)
            {
                furniture = new System.Collections.Generic.List<Rect>();
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    // a seat's foot is stepped over
                    if (map != null && !CabWalkMap.Moves(r.transform)) continue;      // fixed parts are in the map
                    if (!r.enabled || r.name == "Passenger_Seat_Base" || r.GetComponentInParent<CabPassageDoor>() != null || r.GetComponentInParent<CabSideDoor>() != null || r.GetComponentInParent<MouseCartToy>() != null) continue;
                    var box = r.localBounds; Vector3 low = Vector3.one * float.MaxValue, high = -low;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                        var at = motion.Vehicle.InverseTransformPoint(r.transform.TransformPoint(corner));
                        low = Vector3.Min(low, at); high = Vector3.Max(high, at);
                    }
                    bool cab = low.z < CabFloor.yMax && high.z > CabFloor.yMin || low.z < TailMirror - CabFloor.yMin && high.z > TailMirror - CabFloor.yMax;
                    if (!(map != null || cab || InRows(low.z) || InRows(high.z)) || low.y > Chest || high.y < Shin || high.x - low.x > Broad || high.z - low.z > Broad) continue;
                    furniture.Add(Rect.MinMaxRect(low.x - Shoulder, low.z - Shoulder, high.x + Shoulder, high.z + Shoulder));
                }
            }
            var p = new Vector2(x, z);
            foreach (var piece in furniture) if (piece.Contains(p)) return false;
            return true;
        }

        // out of the seat, onto the floor beside it
        void StandUp()
        {
            bool tail = current == 6; var from = cam.transform.localPosition;
            current = 5; lift = climb = 0f;
            riseFrom = from; rise = 0f;
            riseTo = new Vector3(tail ? -.08f : .08f, EyeHeight, tail ? TailMirror - 1.10f : 1.10f);
        }

        void Walk()
        {
            var k = Keyboard.current; var t = cam.transform; float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (Seated)
            {
                moving = false;
                if (!(k.wKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) return;
                Seated = false; riseFrom = t.localPosition; riseTo = new Vector3(0f, EyeHeight, riseFrom.z); rise = 0f;
                CabFeel.Sound(CabNoise.Cushion, t.position + Vector3.down * .5f, .6f);
            }
            if (rise < 1f)          // still getting up
            {
                rise = Mathf.Min(1f, rise + dt / RiseSeconds);
                // lean forward off the seat, then come up and across
                var at = Vector3.Lerp(riseFrom, riseTo, Mathf.SmoothStep(0f, 1f, rise));
                at.y -= .045f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, .4f, rise));
                t.localPosition = at;
                moving = false; return;
            }
            var feet = t.localPosition;
            float f = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0), s = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
            moving = f != 0 || s != 0;
            // the pace eases towards the gait's speed (picking up faster than it lets go) so hurrying is a run-up, not a jump
            walkPace = Mathf.MoveTowards(walkPace, moving ? stride.Speed : Stride.WalkSpeed, (stride.Speed > walkPace ? 5f : 12f) * dt);
            stride.Step(k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame, k.leftShiftKey.isPressed || k.rightShiftKey.isPressed, moving, Time.unscaledTime, Time.unscaledDeltaTime, Stride.ToggleMode);
            if (k.spaceKey.wasPressedThisFrame && lift <= 0f) climb = JumpSpeed;
            if (climb != 0f || lift > 0f)
            {
                lift += climb * dt; climb -= Gravity * dt;
                if (lift <= 0f) { lift = 0f; climb = 0f; }
            }
            if (moving)
            {
                var fwd = t.localRotation * Vector3.forward; fwd.y = 0; fwd.Normalize();
                var move = Vector3.ClampMagnitude(fwd * f + new Vector3(fwd.z, 0, -fwd.x) * s, 1f) * (walkPace * dt);
                int steps = Mathf.Max(1, Mathf.CeilToInt(move.magnitude / .03f)); move /= steps;
                for (int i = 0; i < steps; i++)
                {
                    if (CanStand(feet.x + move.x, feet.z + move.z)) { feet.x += move.x; feet.z += move.z; }
                    else
                    {
                        if (!CabDoorInterlock.SpeedLocked && SteppingThroughOpenDoor != null)
                        {
                            sideDoors ??= FindObjectsByType<CabSideDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                            Vector3 worldCam = t.position;
                            Vector3 worldMove = motion.Vehicle.TransformDirection(move); worldMove.y = 0f;
                            if (worldMove.sqrMagnitude > 1e-8f)
                            {
                                Vector2 mw = new Vector2(worldMove.x, worldMove.z).normalized;
                                foreach (var sd in sideDoors)
                                {
                                    if (sd == null || sd.OpenFraction <= 0.45f) continue;
                                    Vector3 dw = sd.PointAt(Vector3.zero, sd.OpenFraction);
                                    Vector2 dxz = new Vector2(dw.x - worldCam.x, dw.z - worldCam.z);
                                    if (dxz.magnitude < 1.65f && Vector2.Dot(mw, dxz.normalized) > 0.15f)
                                    {
                                        SteppingThroughOpenDoor.Invoke(sd);
                                        return;
                                    }
                                }
                            }
                        }
                        if (CanStand(feet.x + move.x, feet.z)) feet.x += move.x;
                        else if (CanStand(feet.x, feet.z + move.z)) feet.z += move.z;
                    }
                    foreach (var (door, at) in between) if (!Open(door) && Mathf.Abs(feet.z + Mathf.Sign(move.z) * .12f - at) < .22f && Mathf.Abs(move.z) >= Mathf.Abs(move.x)) shutAt = Time.unscaledTime;
                    // walking at a doorway a little off its middle: an open one draws the walker in, a shut one says why it will not
                    var ahead = new Vector2(0f, feet.z + Mathf.Sign(move.z) * .12f);
                    bool front = FrontDoorway.Contains(ahead), back = TailDoorway.Contains(ahead);
                    if (!(front || back) || Mathf.Abs(feet.x) > .45f || Mathf.Abs(move.z) < Mathf.Abs(move.x)) continue;
                    if (!Open(front ? frontDoor : tailDoor)) shutAt = Time.unscaledTime;
                    else if (!CanStand(feet.x, feet.z + move.z)) feet.x = Mathf.MoveTowards(feet.x, 0f, Mathf.Abs(move.z));
                }
            }
            feet.y = EyeHeight + lift;
            t.localPosition = feet;
        }

        // Outside views: they start at their set spot and then fly with the train. WASD along the view, E / Q up and down, Shift faster.
        float flySprint, flyTap = -10f, flyPace = 4f, walkPace = 1.4f;
        void Fly()
        {
            var k = Keyboard.current; var t = cam.transform;
            float f = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0), s = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), u = (k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0);
            u += (k.spaceKey.isPressed ? 1 : 0) - (k.ctrlKey.isPressed ? 1 : 0);
            u = Mathf.Clamp(u, -1f, 1f);
            // Shift held is a quick fly (16 m/s); two quick taps of Shift, the same gesture as the walker's sprint, give the flat-out
            // sprint, which lasts while Shift stays down. The leash to the starting spot widens so the view can leave the train behind.
            bool rush = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            if (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame)
            {
                bool twice = Time.unscaledTime - flyTap <= Stride.DoubleTap; flyTap = twice ? -10f : Time.unscaledTime; flySprint = twice ? 1f : 0f;
            }
            if (!rush) flySprint = 0f;
            if (f == 0 && s == 0 && u == 0) { flyPace = 4f; return; }
            // the pace builds up with an acceleration instead of jumping: briskly towards a fly, harder towards the sprint
            float aim = flySprint > 0f ? 300f : rush ? 16f : 4f;
            flyPace = Mathf.MoveTowards(flyPace, aim, (aim > flyPace ? (flySprint > 0f ? 160f : 24f) : 200f) * Mathf.Min(Time.unscaledDeltaTime, .05f));
            float pace = Mathf.Max(flyPace, 4f);
            float speed = pace * Mathf.Min(Time.unscaledDeltaTime, .05f);
            var move = t.localRotation * new Vector3(s, 0, f) + Vector3.up * u;
            var pos = views[current].position + Vector3.ClampMagnitude(t.localPosition + Vector3.ClampMagnitude(move, 1f) * speed - views[current].position, 4000f);
            pos.y = Mathf.Max(pos.y, -(float)CabReviewTrack.RailDatum + .25f);       // not under the rails
            t.localPosition = pos;
        }

        public const int MouseFirst = 7;
        const float MouseHop = 3.6f, MouseJet = 16f, MouseGravity = 9.8f, MouseClimb = 2.4f;
        bool mouseAir; float mouseVy;
        public bool MouseHopping => mouseAir;

        // Close-up views: hold right mouse to look around, WASD moves level, Q / E lowers and raises; stays within 70 cm of where the view starts.
        // A mouse goes wherever the floor goes, under seats and tables too: only the car's sides, the partitions (except through an
        // open door) and the rolling ladder stop it.
        void Peek()
        {
            var t = cam.transform;
            // moving and fitting through things is worked out for the crouched eye; standing up is added on top afterwards
            if (mouseLift != 0f && (t.localPosition - liftedAt).sqrMagnitude < 1e-6f) t.localPosition -= Vector3.up * mouseLift;
            else mouseLift = 0f;                // something else has put the eye somewhere
            Scurry();
            Stand();
        }

        // A mouse about 24 cm to the tips of its ears stands with its eyes some 20 cm up. It ducks by itself for its holes and for
        // whatever is too low to stand under.
        const float MouseStand = .08f;
        float mouseLift; Vector3 liftedAt;

        void Stand()
        {
            var t = cam.transform; var at = t.localPosition;
            float room = 0f;
            MouseGangway.Gate = DoorGate;
            if (!MouseGangway.Holds(motion.Vehicle, new Vector3(at.x, Mathf.Min(at.y, .125f), at.z)))
                for (int step = 4; step > 0; step--)
                {
                    float up = MouseStand * step / 4f;
                    if (!MouseInSolid(at + Vector3.up * up)) { room = up; break; }
                }
            // down at once enough not to scrape, up again at an easier pace
            mouseLift = Mathf.MoveTowards(mouseLift, room, (room < mouseLift ? .7f : .25f) * Mathf.Min(Time.unscaledDeltaTime, .05f));
            liftedAt = at + Vector3.up * mouseLift; t.localPosition = liftedAt;
        }

        void Scurry()
        {
            var k = Keyboard.current; var t = cam.transform;
            float f = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0), s = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), u = (k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0);
            // off the edge of a rack it drops back down
            float roof = MouseCeiling(t.localPosition);
            if (t.localPosition.y > roof) { var down = t.localPosition; down.y = Mathf.MoveTowards(down.y, roof, 2.2f * Mathf.Min(Time.unscaledDeltaTime, .05f)); t.localPosition = down; }
            // a hop on Space (about 65 cm), a jetpack while it is held (a steady climb to a low cruising speed); let go and the mouse drops
            float airDt = Mathf.Min(Time.unscaledDeltaTime, .05f); bool jet = k.spaceKey.isPressed;
            if (u != 0f) { mouseAir = false; mouseVy = 0f; }
            else if (k.spaceKey.wasPressedThisFrame && !mouseAir) { mouseAir = true; mouseVy = MouseHop; }
            if (mouseAir) mouseVy = Mathf.Min(mouseVy + ((jet ? MouseJet : 0f) - MouseGravity) * airDt, MouseClimb);
            if (f == 0 && s == 0 && u == 0 && !mouseAir) return;
            var fwd = t.localRotation * Vector3.forward; fwd.y = 0; fwd.Normalize();
            float pace = (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed ? 1.8f : .6f) * Mathf.Min(Time.unscaledDeltaTime, .05f);
            var move = (fwd * f + new Vector3(fwd.z, 0, -fwd.x) * s + Vector3.up * u) * pace;
            if (mouseAir) move.y += mouseVy * airDt;
            var pos = t.localPosition; float yBefore = pos.y;
            for (int axis = 0; axis < 3; axis++)        // one axis at a time, so it slides along whatever it meets
            {
                var next = pos; next[axis] += move[axis];
                next.x = Mathf.Abs(next.x) > 1.25f && MouseGangway.Holds(motion.Vehicle, next) ? Mathf.Clamp(next.x, -1.5f, 1.5f) : Mathf.Clamp(next.x, -1.25f, 1.25f);   // a way into the wall (the rack hole) reaches past the usual limit
                next.z = Mathf.Clamp(next.z, 0f, TailMirror);
                next.y = Mathf.Clamp(next.y, .12f, MouseGangway.Ceiling(motion.Vehicle, next, Mathf.Max(MouseCeiling(next), pos.y)));
                if (Passes(pos, next) && !InLadder(next, .02f, false, pos) && MouseFits(pos, next)) pos = next;
            }
            if (mouseAir)
            {
                if (pos.y <= .125f && mouseVy <= 0f) { mouseAir = false; mouseVy = 0f; }      // landed
                else if (mouseVy > 0f && pos.y - yBefore < mouseVy * airDt * .5f) mouseVy = 0f;   // met a roof
            }
            // lined up with the opening of the way between the cars
            MouseGangway.Gate = DoorGate;
            if (move.x != 0f || move.z != 0f) { var lined = MouseGangway.Funnel(motion.Vehicle, pos, move); if (lined != pos && Passes(pos, lined) && MouseFits(pos, lined)) pos = lined; }
            t.localPosition = pos;
        }

        // The mouse's body round its eye, in metres: half its width, and how far it reaches below and above the eye.
        const float MouseHalf = .05f, MouseBelow = .12f, MouseAbove = .025f;
        readonly System.Collections.Generic.List<(Vector3 low, Vector3 high)> movers = new System.Collections.Generic.List<(Vector3, Vector3)>();
        Renderer[] moving3; float moversAt = -1f;

        // whether the mouse's body at `eye` is inside something: the train's fixed parts from the map, seats and washroom doors read live
        public bool MouseInSolid(Vector3 eye)
        {
            var low = eye - new Vector3(MouseHalf, MouseBelow, MouseHalf); var high = eye + new Vector3(MouseHalf, MouseAbove, MouseHalf);
            var m = CabSight.Map;
            MouseGangway.Gate = DoorGate;
            if (MouseGangway.Seals(motion.Vehicle, eye)) return true;       // the closed end of a dead-end way
            if (MouseGangway.Holds(motion.Vehicle, eye)) return false;      // in one of the mouse ways through the walls
            // the mouse's own door is a hole in the partition
            bool hole = eye.y < .3f && Mathf.Abs(eye.x + .58f) < .14f && Mathf.Abs(eye.z - 1.91f) < .35f && MouseDoorOpen(false);
            if (!hole && m != null && m.HasVolume && m.Filled(low, high)) return true;
            if (moving3 == null)
            {
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (CabWalkMap.Moves(r.transform) || r.GetComponentInParent<ToiletSlidingDoor>() != null) list.Add(r);
                moving3 = list.ToArray(); moversAt = -1f;
            }
            if (moversAt < 0f || Time.unscaledTime - moversAt > .25f || Time.unscaledTime < moversAt)
            {
                moversAt = Time.unscaledTime; movers.Clear();
                foreach (var r in moving3)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var box = r.localBounds; Vector3 a = Vector3.one * float.MaxValue, b = -a;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                        var at = motion.Vehicle.InverseTransformPoint(r.transform.TransformPoint(corner)); a = Vector3.Min(a, at); b = Vector3.Max(b, at);
                    }
                    movers.Add((a, b));
                }
            }
            foreach (var (a, b) in movers)
                if (low.x < b.x && high.x > a.x && low.y < b.y && high.y > a.y && low.z < b.z && high.z > a.z) return true;
            return false;
        }

        // a mouse that finds itself inside something (put there, or something moved onto it) may still make its way out
        bool MouseFits(Vector3 from, Vector3 to) => !MouseInSolid(to) || MouseInSolid(from);

        // over the luggage racks along the saloon walls a mouse can climb higher than elsewhere
        static float MouseCeiling(Vector3 at) => Mathf.Abs(at.x) > .8f && at.z > 2.3f && at.z < TailMirror - 2.3f ? 2.02f : 1.5f;

        bool Passes(Vector3 from, Vector3 to)
        {
            bool Through(CabPassageDoor door, float at) => (from.z - at) * (to.z - at) > 0f && Mathf.Abs(to.z - at) > .05f || Open(door) && Mathf.Abs(to.x) < .27f;
            foreach (var (door, at) in between) if (!Through(door, at)) return false;
            // the mouse's own door, low in the front partition
            bool hole = to.y < .3f && Mathf.Abs(to.x + .58f) < .14f && Mathf.Abs(to.z - 1.91f) < .35f && MouseDoorOpen(false);
            bool rearHole = to.y < .3f && Mathf.Abs(to.x - .62f) < .16f && Mathf.Abs(to.z - (TailMirror - 1.91f)) < .35f && MouseDoorOpen(true);
            return (hole || Through(frontDoor, 1.91f)) && (rearHole || Through(tailDoor, TailMirror - 1.91f));
        }

        MouseToggleToy mouseDoor, mouseDoorRear; bool soughtMouseDoor;
        bool DoorGate(int which) => MouseDoorOpen(which == 2);
        bool MouseDoorOpen(bool rear)
        {
            if (!soughtMouseDoor)
            {
                soughtMouseDoor = true;
                foreach (var toy in FindObjectsByType<MouseToggleToy>(FindObjectsSortMode.None))
                {
                    if (toy.title != "鼠门") continue;
                    float z = motion.Vehicle.InverseTransformPoint(toy.transform.position).z;
                    if (z < 4f) mouseDoor = toy; else if (z > TailMirror - 6f) mouseDoorRear = toy;
                }
            }
            var door = rear ? mouseDoorRear : mouseDoor;
            return door != null && door.on;
        }

        MouseCartToy[] ladders;
        // true when the step would take `to` into a ladder; one already inside (the ladder was pushed onto it) may still get out
        bool InLadder(Vector3 to, float margin, bool anyHeight, Vector3 from)
        {
            ladders ??= FindObjectsByType<MouseCartToy>(FindObjectsSortMode.None);
            foreach (var ladder in ladders)
            {
                if (ladder == null || !ladder.isActiveAndEnabled) continue;
                if (ladder.Occupies(motion.Vehicle.TransformPoint(to), margin, anyHeight) && !ladder.Occupies(motion.Vehicle.TransformPoint(from), margin, anyHeight)) return true;
            }
            return false;
        }

        void Apply(int index)
        {
            if (cam.transform.parent == motion.Vehicle)
            {
                var role = CrewRoster.Of(current);
                if (!role.Owns(index)) left[role.id] = (current, Settling ? sitTo : cam.transform.localPosition - (current >= MouseFirst ? Vector3.up * mouseLift : Vector3.zero), Settling ? turnTo : cam.transform.localRotation, Seated);
            }
            settle = 1f; mouseLift = 0f;
            toldUntil = Time.unscaledTime + Told;
            current = index; lift = climb = 0f; rise = 1f; Seated = false;
            var v = views[index];
            var t = cam.transform;
            t.SetParent(motion.Vehicle, false);
            t.localPosition = v.position;
            t.localRotation = Quaternion.LookRotation(v.look - v.position, Vector3.up);
            if (index >= MouseFirst && MouseInSolid(v.position)) t.localPosition = MouseRoom(v.position);
            // a mouse eye in the tunnels sits a few centimetres below the roof: the usual near plane would cut the rock away
            if (savedNear > 0f) cam.nearClipPlane = index >= MouseFirst ? Mathf.Min(savedNear, .012f) : savedNear;
        }

        // the nearest spot within a hand's breadth of `at` where the whole mouse is clear of everything
        Vector3 MouseRoom(Vector3 at)
        {
            for (float r = .04f; r <= .3f; r += .04f)
                for (int up = 0; up < 3; up++)
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6f; var p = at + new Vector3(Mathf.Cos(a) * r, up * .06f, Mathf.Sin(a) * r);
                        if (Mathf.Abs(p.x) <= 1.25f && !MouseInSolid(p)) return p;
                    }
            return at;
        }

        string Where()
        {
            if (current != 5 || cam == null) return views[current].name;
            if (Seated) return "坐在座位上 · WASD 起身";
            float z = cam.transform.localPosition.z;
            return z < Aisle.yMin ? "驾驶室走动" : z > Aisle.yMax ? "尾端驾驶室走动" : views[current].name;
        }

        const float Told = 3.2f;       // seconds the view line stays after a change
        float toldUntil;

        // Which view this is and what the keys do: said when it changes, and again while the pointer rests on the character cards.
        public void ViewStrip()
        {
            if (!Application.isPlaying || views == null) return;
            switcher ??= GetComponent<CabCharacterSwitch>();
            var m = Mouse.current;
            bool pointing = !AimInput.Locked && m != null && (switcher != null && switcher.Hovered
                || strip != null && m.position.ReadValue().x < 720f * Screen.height / 1080f && m.position.ReadValue().y < 420f * Screen.height / 1080f);
            if (pointing) toldUntil = Mathf.Max(toldUntil, Time.unscaledTime + .6f);
            if (Time.unscaledTime > toldUntil || InteractPanel.ModalShown) { strip?.Remove(); strip = null; }
            else
            {
                var role = CrewRoster.Of(current);
                if (strip != null && stripRole != role) { strip.Remove(); strip = null; }
                if (strip == null || !strip.Alive)
                {
                    strip?.Remove(); var p = strip = new InteractPanel(PanelDock.BottomLeft, 660f, margin: 14f).Offset(20f, 196f); stripRole = role;
                    p.Text(() => "视角 · " + Where(), InteractTheme.Body, InteractTheme.Text, true);
                    int many = role.count < 0 ? views.Length - role.first : role.count;
                    var chips = new InteractPanel.Chip[many];
                    for (int i = 0; i < many; i++) { int index = role.first + i; chips[i] = new InteractPanel.Chip((i + 1).ToString(), () => Apply(index), () => current == index); }
                    p.Chips(chips);
                    p.Text(() => "C 换角色 · Z 换视角 · Tab 平板" + (AtoLineLauncher.Running ? " · Esc 菜单" : "") + ((AimInput.Crosshair ? " · Ctrl 显示鼠标" : " · Ctrl 准星瞄准") + (Driving ? "\nWASD 起身走动 · 空格跳" : current == 5 ? (AimInput.Crosshair ? "" : "\n右键拖动环视") + "\nWASD 走动 · 空格跳 · Shift " + (Stride.ToggleMode ? "单按切换加速" : "按住加速") + " · 双击 Shift 极速" : Outside ? "\nWASD 移动 · Q / E 降升 · Shift 加速" + (AimInput.Crosshair ? "" : " · 右键拖动环视") : current >= MouseFirst ? "\n再按 8 换一处 · 左键抓/点 · ↑↓ 换动作 · WASD / QE 挪动 · Shift 加快" : "")), InteractTheme.Small, InteractTheme.TextSoft);
                }
                strip.Refresh();
            }
            bool shut = current == 5 && Time.unscaledTime - shutAt < 1.5f;
            bool near = current == 5 && cam != null && (shut || cam.transform.localPosition.z > 17.2f && cam.transform.localPosition.z < TailMirror - 40f);
            if (!near) { notice?.Remove(); notice = null; return; }
            if (notice == null || !notice.Alive)
            {
                notice?.Remove(); notice = new InteractPanel(PanelDock.TopCenter, 520f).Offset(24f, 88f).Passive();
                notice.Text(() => Time.unscaledTime - shutAt < 1.5f ? "隔门关着 · 对准门把手，向下压再推开" : cam.transform.localPosition.z > 18.2f ? "车尾端 · 洗手间在右侧" : "通往车尾洗手间", InteractTheme.Body, InteractTheme.Text, true).style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            notice.Refresh();
        }
    }
}
