using RailwayRenaissance.Characters;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 连接 3 节 NF-5K 列车与 8.32 km 雾峰走廊：
    /// 1) 零空气墙自由上下车（X 键或直接走过已打开的 CabSideDoor）；
    /// 2) 第一人称 (1P) ↔ 第三人称 (3P, V / F5 键) 切换（含人物/五鼠尺度虚拟角色与滚轮距缩放）；
    /// 3) 穿墙自由飞行视角 (F8 键进入/退出，Esc 退出，随时从车内/车外无碰撞穿墙巡游)；
    /// 4) 五鼠 0.20 m 尺度 (M 键)、时段 (F6) 与自动昼夜 (F7)、ATC 8000 m 里程同步。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class WufengCorridorTrainBridge : MonoBehaviour
    {
        static readonly float[] TimePresets = { 7.5f, 10.0f, 14.5f, 16.75f, 18.25f };

        RailwayCorridorAlignment alignment;
        bool boundForWufeng;
        CabRailMotion motion;
        CabSimulationDriver driver;
        CabEngineState engineState;
        AtoCameraViews atoViews;
        CabSideDoor[] sideDoors;
        CorridorTerrainStreamer terrainStreamer;
        CorridorAtmosphereController atmosphere;

        Camera mainCam;
        InteractPanel walkHint;
        GameObject playerAvatar;
        CorridorProtagonist protagonist;
        CorridorMouseAvatar mouseAvatar;
        CorridorBreathing breathing;
        CorridorBoarding boarding;
        Vector3 avatarFeetPos, horizontalVelocity;
        WorldTraversal traversal;
        float traversalTime;
        public WorldTraversalKind ActiveTraversal => traversal.Kind;
        float avatarYaw, thirdPersonDist = 3.2f;
        float yaw, pitch, verticalVel, currentEyeHeight = 1.65f, lastBoardSwitchTime = -10f;
        bool mouseScale, freeFlyWasWorldWalking, thirdPersonPreference, loadedProtagonist, squeezing, blocked;
        int timeIdx = 1, freeFlyReturnView = 5;

        public bool IsWorldWalking { get; private set; }
        public bool IsThirdPerson { get; private set; }
        public bool IsFreeFlying { get; private set; }
        public bool IsMouseScale => mouseScale;
        public bool IsBoarding => boarding != null && boarding.Active;
        public float CurrentEyeHeight => currentEyeHeight;
        public Vector3 PlayerFeetPosition => avatarFeetPos;
        public float CurrentSpeedMps => driver != null && driver.Model != null ? Mathf.Abs((float)driver.Model.State.SpeedMps) : 0f;
        public CorridorAtmosphereController Atmosphere => atmosphere;
        public int TimePresetIndex => timeIdx;
        public static int TimePresetCount => TimePresets.Length;
        public float ThirdPersonDistance
        {
            get => thirdPersonDist;
            set
            {
                thirdPersonDist = Mathf.Clamp(value, mouseScale ? 0.65f : 1.8f, mouseScale ? 2.4f : 6.0f);
                if (IsWorldWalking && IsThirdPerson) PositionWalkCamera();
            }
        }
        bool PlayingProtagonist => !mouseScale && (atoViews == null || CrewRoster.All[0].Owns(atoViews.Current));
        /// <summary>The protagonist figure while it is the one walking out here (null as the mouse or another crew member); HeldTablet puts the tablet in its hands.</summary>
        public CorridorProtagonist WalkingProtagonist => IsWorldWalking && PlayingProtagonist && protagonist != null && protagonist.gameObject.activeInHierarchy ? protagonist : null;
        public Transform MouseAvatarTransform => mouseScale && mouseAvatar != null && mouseAvatar.gameObject.activeInHierarchy ? mouseAvatar.transform : null;
        bool MustCatchBreath => IsWorldWalking && PlayingProtagonist && atoViews?.stride.Exhausted == true;

        void Awake()
        {
            alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            motion = GetComponent<CabRailMotion>() ?? FindAnyObjectByType<CabRailMotion>();
            driver = GetComponent<CabSimulationDriver>() ?? FindAnyObjectByType<CabSimulationDriver>();
            engineState = GetComponent<CabEngineState>() ?? FindAnyObjectByType<CabEngineState>();
            BindCorridorTrack();
        }

        void Start()
        {
            if (FindAnyObjectByType<AtoCameraViews>() == null)
                AtoLineRoute.Prepare(gameObject.scene);

            atoViews = FindAnyObjectByType<AtoCameraViews>();
            if (atoViews != null)
                atoViews.SteppingThroughOpenDoor += OnSteppingThroughOpenDoor;

            sideDoors = FindObjectsByType<CabSideDoor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            terrainStreamer = FindAnyObjectByType<CorridorTerrainStreamer>();
            atmosphere = CorridorAtmosphereController.Current ?? FindAnyObjectByType<CorridorAtmosphereController>();
            mainCam = Camera.main;
            boarding = GetComponent<CorridorBoarding>() ?? gameObject.AddComponent<CorridorBoarding>();
            boarding.GroundAt = at => SampleWalkGroundY(at, .3f);

            if (atmosphere != null)
            {
                atmosphere.SetHour(atmosphere.Hour);
                CrewBadge.ExternalHourProvider = () => atmosphere != null ? atmosphere.Hour : (float?)null;
            }

            foreach (var oldWalk in FindObjectsByType<CorridorFreeWalkPreview>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                oldWalk.enabled = false;

            if (GetComponent<WufengCorridorExploreUI>() == null)
                gameObject.AddComponent<WufengCorridorExploreUI>();

            if (GetComponent<WorldActionWheel>() == null)
                gameObject.AddComponent<WorldActionWheel>();

            if (GetComponent<CorridorBgmController>() == null)
                gameObject.AddComponent<CorridorBgmController>();

            if (GetComponent<CorridorStationInteraction>() == null)
                gameObject.AddComponent<CorridorStationInteraction>();

            if (GetComponent<MouseCrewPractice>() == null)
                gameObject.AddComponent<MouseCrewPractice>();

            if (GetComponent<CorridorMobileGamepadInput>() == null)
                gameObject.AddComponent<CorridorMobileGamepadInput>();

            CorridorWeatherController.EnsureInScene();
            CorridorSurfaceWaterSim.EnsureInScene();
            CorridorSnowTrailSim.EnsureInScene();
            CorridorPrecipitationFX.EnsureInScene();
            CorridorFootstepFluidFX.EnsureInScene();
            CorridorWeatherAudio.EnsureInScene();
            CorridorUmbrella.EnsureInScene();
            CorridorWaterReflection.EnsureInScene();
            CabWindshieldWeather.EnsureInScene();
            if (driver != null)
            {
                driver.WeatherRailGrip = () => CorridorWeatherState.RailGripMultiplier;
                driver.WeatherAmbientC = () => CorridorWeatherState.AmbientTempC;
            }

            if (GetComponent<CorridorSandCraftTraffic>() == null)
                gameObject.AddComponent<CorridorSandCraftTraffic>();

            var stationBuilding = GameObject.Find("Wufeng_Station_Building");
            if (stationBuilding != null && stationBuilding.GetComponent<WufengAnimeInterior>() == null)
                stationBuilding.AddComponent<WufengAnimeInterior>();

            if (GetComponent<TrainExteriorAnime>() == null)
                gameObject.AddComponent<TrainExteriorAnime>();   // 车外壳套同款室外画风
        }

        void OnDisable()
        {
            RailwayRenaissance.Cab.CabHands.Suppressed = false;
            if (mouseAvatar != null) mouseAvatar.gameObject.SetActive(false);
            walkHint?.Remove();
            walkHint = null;
            traversal = default;
            if (playerAvatar != null) playerAvatar.SetActive(false);
        }

        void OnDestroy()
        {
            if (atoViews != null)
                atoViews.SteppingThroughOpenDoor -= OnSteppingThroughOpenDoor;
            CrewBadge.ExternalHourProvider = null;
            walkHint?.Remove();
            walkHint = null;
            if (playerAvatar != null) Destroy(playerAvatar);
            if (mouseAvatar != null) Destroy(mouseAvatar.gameObject);
        }

        public void BindCorridorTrack()
        {
            if (alignment == null || motion == null) return;
            alignment.EnsureBuilt();
            var custom = CabReviewTrack.Custom(
                alignment.RangeStart,
                alignment.RangeEnd,
                hasGrade: true,
                sampler: SampleTrack,
                gradePermille: s => alignment.SampleAt(s).GradePermille);
            motion.UseTrack(custom);
        }

        CabReviewTrack.Sample SampleTrack(double s)
        {
            var smp = alignment.SampleAt(s);
            return new CabReviewTrack.Sample
            {
                Position = smp.Position,
                Forward = smp.Forward,
                Right = smp.Right,
                Curvature = smp.Curvature,
            };
        }

        void Update()
        {
            // While the protagonist walks the world, the protagonist's own model is the only pair of arms.
            // The cab's first-person arms would otherwise hang over the bottom of the screen.
            RailwayRenaissance.Cab.CabHands.Suppressed = IsWorldWalking || IsFreeFlying || IsThirdPerson;
            var kb = Keyboard.current;
            if (InteractPanel.ModalShown)
            {
                walkHint?.Remove();
                walkHint = null;
                return;
            }
            if (IsBoarding) return;      // on the steps: nothing else until the climb is over
            // the crash owns the camera until it is rewound: no getting off, on or flying about meanwhile
            if (CabDerailment.Active) { walkHint?.Remove(); walkHint = null; return; }

            if (kb != null && kb.f6Key.wasPressedThisFrame && atmosphere != null)
            {
                timeIdx = (timeIdx + 1) % TimePresets.Length;
                atmosphere.AutoAdvance = false;
                atmosphere.SetHour(TimePresets[timeIdx]);
            }
            if (kb != null && kb.f7Key.wasPressedThisFrame && atmosphere != null)
                atmosphere.AutoAdvance = !atmosphere.AutoAdvance;
            // F9 切换天气档位，Shift+F9 开关自动演进。F10 被 AtoLineLauncher 用作退出 3D 世界，F5 被视角切换占用，所以不再单独占一个功能键
            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                if (kb.shiftKey.isPressed) CorridorWeatherController.EnsureInScene().ToggleAutoCycle();
                else CorridorWeatherController.EnsureInScene().CyclePreset();
            }

            if (kb != null && (kb.f8Key.wasPressedThisFrame || (IsFreeFlying && kb.escapeKey.wasPressedThisFrame)))
            {
                ToggleFreeFly();
                return;
            }

            if (IsFreeFlying)
            {
                StepFreeFly();
                RefreshModeHint();
                return;
            }

            if (ActiveTraversal != WorldTraversalKind.None)
            {
                StepWorldWalk();
                return;
            }

            float speed = driver != null && driver.Model != null ? Mathf.Abs((float)driver.Model.State.SpeedMps) : 0f;

            bool boardToggle = (kb != null && kb.xKey.wasPressedThisFrame) || CorridorMobileGamepadInput.ConsumeBoardTogglePressed();
            if (boardToggle && !MustCatchBreath && Time.unscaledTime - lastBoardSwitchTime > 0.25f)
            {
                if (!IsWorldWalking && speed < 0.5f) ClimbDown(NearestDoor(mainCam != null ? mainCam.transform.position : transform.position, float.MaxValue));
                else if (IsWorldWalking)
                {
                    var near = NearestDoor(avatarFeetPos + Vector3.up * 1.2f, 6f);
                    if (near != null && speed < 0.5f) ClimbUp(near); else StepOnTrain();
                }
                return;
            }

            if (!IsWorldWalking)
                return;

            if ((kb != null && (kb.vKey.wasPressedThisFrame || kb.f5Key.wasPressedThisFrame)) || CorridorMobileGamepadInput.ConsumeViewTogglePressed())
                ToggleThirdPerson();

            if (kb != null && kb.digit1Key.wasPressedThisFrame) { StepOnTrain(0); return; }
            if (kb != null && kb.digit2Key.wasPressedThisFrame) { StepOnTrain(1); return; }
            if (kb != null && kb.digit3Key.wasPressedThisFrame) { StepOnTrain(2); return; }
            if (kb != null && kb.digit4Key.wasPressedThisFrame) { StepOnTrain(3); return; }
            if (kb != null && kb.digit5Key.wasPressedThisFrame) { StepOnTrain(4); return; }
            if (kb != null && kb.digit6Key.wasPressedThisFrame) { StepOnTrain(5); return; }      // Tab calls up the tablet

            if ((kb != null && kb.mKey.wasPressedThisFrame) || CorridorMobileGamepadInput.ConsumeMouseScaleTogglePressed())
            {
                SetMouseScale(!mouseScale);
            }

            StepWorldWalk();
            RefreshModeHint();
        }

        void LateUpdate()
        {
            RailwayRenaissance.Cab.CabHands.Suppressed = IsWorldWalking || IsFreeFlying || IsThirdPerson;
            if (!IsWorldWalking || !PlayingProtagonist) breathing?.ResetBreath();
            if (engineState == null || motion == null || alignment == null) return;
            double s = motion.Station;
            // which end we are bound for follows the reverser (kept while it is in neutral), not how far along we are
            int direction = driver != null && driver.Model != null ? driver.Model.State.ActiveDirection : 0;
            if (direction != 0) boundForWufeng = direction < 0;
            engineState.BoundBack = boundForWufeng;
            if (!boundForWufeng)
            {
                engineState.NextStationName = "茶山";
                engineState.NextStationNameEn = "Chashan";
                engineState.DistanceToNextStation = Mathf.Max(0f, (float)(8000.0 - s));
            }
            else
            {
                engineState.NextStationName = "雾峰";
                engineState.NextStationNameEn = "Wufeng";
                engineState.DistanceToNextStation = Mathf.Max(0f, (float)s);
            }
        }

        public void ToggleThirdPerson()
        {
            SetThirdPerson(!IsThirdPerson);
        }

        public bool SetThirdPerson(bool enabled)
        {
            if (!IsWorldWalking) return false;
            IsThirdPerson = thirdPersonPreference = enabled;
            PositionWalkCamera();
            return true;
        }

        public void SetMouseScale(bool enabled)
        {
            if (mouseScale != enabled)
            {
                StopTraversal();
                horizontalVelocity = Vector3.zero;
            }
            mouseScale = enabled;
            currentEyeHeight = enabled ? .20f : 1.65f;
            UpdateAvatarScale();
        }

        public void SetTimePreset(int index)
        {
            if (atmosphere == null || TimePresets.Length == 0) return;
            timeIdx = ((index % TimePresets.Length) + TimePresets.Length) % TimePresets.Length;
            atmosphere.AutoAdvance = false;
            atmosphere.SetHour(TimePresets[timeIdx]);
        }

        public void ToggleFreeFly()
        {
            mainCam = mainCam != null ? mainCam : Camera.main;
            if (mainCam == null) return;

            if (!IsFreeFlying)
            {
                StopTraversal();
                freeFlyWasWorldWalking = IsWorldWalking;
                freeFlyReturnView = atoViews != null ? atoViews.Current : 5;
                IsThirdPerson = false;
                HideAvatar();
                IsWorldWalking = false;
                atoViews?.Gauge.Remove();
                if (atoViews != null) atoViews.WorldWalkSuspended = true;
                mainCam.transform.SetParent(null, true);
                Vector3 e = mainCam.transform.eulerAngles;
                yaw = e.y;
                pitch = e.x > 180f ? e.x - 360f : e.x;
                IsFreeFlying = true;
            }
            else
            {
                IsFreeFlying = false;
                walkHint?.Remove();
                walkHint = null;
                if (freeFlyWasWorldWalking)
                {
                    bool small = mouseScale;
                    StepOffTrain(mainCam.transform.position);
                    SetMouseScale(small);       // back from flying at the size one was
                }
                else
                    StepOnTrain(freeFlyReturnView);
            }
        }

        void OnSteppingThroughOpenDoor(CabSideDoor door)
        {
            if (CabDerailment.Active || IsWorldWalking || IsFreeFlying || Time.unscaledTime - lastBoardSwitchTime < 0.75f) return;
            ClimbDown(door);
        }

        CabSideDoor NearestDoor(Vector3 from, float within)
        {
            CabSideDoor best = null; float nearest = within * within;
            if (sideDoors != null)
                foreach (var door in sideDoors)
                {
                    if (door == null) continue;
                    var d = CorridorBoarding.Doorway(door) - from; d.y *= .4f;
                    if (d.sqrMagnitude < nearest) { nearest = d.sqrMagnitude; best = door; }
                }
            return best;
        }

        // out through a door and down its steps; without a door (or outside play) the walker is simply set down
        void ClimbDown(CabSideDoor door)
        {
            if (door == null) { StepOffTrain(); return; }
            if (!StepOffTrain(CorridorBoarding.Doorway(door))) return;
            if (boarding == null || motion == null || motion.Vehicle == null) return;
            var outward = avatarFeetPos - motion.Vehicle.position; var side = motion.Vehicle.right * Mathf.Sign(Vector3.Dot(outward, motion.Vehicle.right));
            yaw = avatarYaw = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg; pitch = 0f;      // at the bottom one looks away from the car
            HideAvatar();
            boarding.Begin(motion, mainCam, door, avatarFeetPos, true, mouseScale, PlayingProtagonist && TryLoadProtagonist() ? protagonist : null,
                () => { lastBoardSwitchTime = Time.unscaledTime; horizontalVelocity = Vector3.zero; PositionWalkCamera(); },
                !IsThirdPerson);
        }

        void ClimbUp(CabSideDoor door)
        {
            if (MustCatchBreath) return;
            if (boarding == null || motion == null || motion.Vehicle == null) { StepOnTrainNearDoor(door); return; }
            var middle = CorridorBoarding.Doorway(door);
            var side = motion.Vehicle.right * Mathf.Sign(Vector3.Dot(middle - motion.Vehicle.position, motion.Vehicle.right));
            var foot = middle + side * .75f; foot.y = SampleWalkGroundY(new Vector3(foot.x, avatarFeetPos.y, foot.z));
            walkHint?.Remove(); walkHint = null; atoViews?.Gauge.Remove(); HideAvatar();
            horizontalVelocity = Vector3.zero; verticalVel = 0f;
            boarding.Begin(motion, mainCam, door, foot, false, mouseScale, PlayingProtagonist && TryLoadProtagonist() ? protagonist : null,
                () => StepOnTrainNearDoor(door), !IsThirdPerson);
        }

        public bool StepOffDoor(CabSideDoor door)
        {
            if (door == null) return StepOffTrain();
            Vector3 doorPos = door.PointAt(Vector3.zero, door.OpenFraction);
            return StepOffTrain(doorPos);
        }

        public bool StepOffTrain(Vector3? exitNearWorld = null)
        {
            mainCam = mainCam != null ? mainCam : Camera.main;
            if (mainCam == null || CabDerailment.Active) return false;

            IsFreeFlying = false;
            Vector3 basePos;
            if (exitNearWorld.HasValue)
            {
                basePos = exitNearWorld.Value;
                if (motion != null && motion.Vehicle != null)
                {
                    Vector3 sideDir = motion.Vehicle.right;
                    float sideSign = Vector3.Dot(basePos - motion.Vehicle.position, sideDir) >= 0f ? 1f : -1f;
                    basePos += sideDir * (sideSign * 1.15f);
                }
            }
            else if (motion != null && motion.Vehicle != null)
            {
                var nearest = PlatformClearanceVolume.FindNearest(motion.Vehicle.position, 45f);
                float sideSign = nearest != null ? nearest.spec.lateralSign : 1f;
                basePos = motion.Vehicle.position + motion.Vehicle.right * (sideSign * 2.45f) + motion.Vehicle.forward * 2.5f;
            }
            else if (alignment != null)
            {
                var smp = alignment.SampleAt(0.0);
                basePos = smp.Position + smp.Right * 2.55f;
            }
            else
            {
                basePos = mainCam.transform.position;
            }

            float groundY = SampleWalkGroundY(basePos);
            if (atoViews != null) atoViews.WorldWalkSuspended = true;
            mainCam.transform.SetParent(null, true);

            Vector3 e = mainCam.transform.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
            avatarYaw = yaw;
            traversal = default;
            avatarFeetPos = new Vector3(basePos.x, groundY, basePos.z);
            verticalVel = 0f;
            horizontalVelocity = Vector3.zero;
            squeezing = blocked = false;
            IsWorldWalking = true;
            SetMouseScale(atoViews != null && atoViews.Current >= AtoCameraViews.MouseFirst);      // a mouse steps off as a mouse
            IsThirdPerson = thirdPersonPreference;
            lastBoardSwitchTime = Time.unscaledTime;
            PositionWalkCamera();
            return true;
        }

        public bool StepOnTrain(int viewIndex = 5)
        {
            if (MustCatchBreath || CabDerailment.Active) return false;
            StopTraversal();
            IsWorldWalking = false;
            IsThirdPerson = false;
            IsFreeFlying = false;
            verticalVel = 0f;
            horizontalVelocity = Vector3.zero;
            squeezing = blocked = false;
            lastBoardSwitchTime = Time.unscaledTime;
            HideAvatar();
            walkHint?.Remove();
            walkHint = null;
            if (atoViews != null)
            {
                atoViews.ReattachToTrain(viewIndex);
                return true;
            }
            return false;
        }

        void StepOnTrainNearDoor(CabSideDoor door)
        {
            if (!StepOnTrain(5) || mainCam == null || motion == null || motion.Vehicle == null || door == null) return;
            Vector3 doorWorld = door.PointAt(Vector3.zero, door.OpenFraction);
            Vector3 localDoor = motion.Vehicle.InverseTransformPoint(doorWorld);
            float inwardX = Mathf.Clamp(localDoor.x - Mathf.Sign(localDoor.x) * 0.55f, -0.08f, 0.08f);      // in the middle of the lobby, facing down the car
            float localZ = Mathf.Clamp(localDoor.z, 0.55f, 58.2f);
            mainCam.transform.localPosition = Footing(inwardX, localZ);
        }

        // the nearest place to (x, z) aboard where one can really stand: in the doorway's own lobby, not inside its furniture
        Vector3 Footing(float x, float z)
        {
            if (atoViews == null || atoViews.CanStand(x, z)) return new Vector3(x, 1.42f, z);
            for (float r = .1f; r <= 1.2f; r += .1f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r;
                    if (atoViews.CanStand(px, pz)) return new Vector3(px, 1.42f, pz);
                }
            return new Vector3(0f, 1.42f, z);
        }

        void StepWorldWalk()
        {
            if (mainCam == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            bool lookActive = (AimInput.Locked && !AimInput.Holding) || (mouse != null && mouse.rightButton.isPressed);
            if (lookActive && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float sens = AimInput.Locked ? 0.12f : 0.18f;
                yaw += delta.x * sens;
                pitch = Mathf.Clamp(pitch - delta.y * sens, -75f, 75f);
            }

            Vector2 extraLook = CorridorMobileGamepadInput.ConsumeLookDelta();
            if (extraLook.sqrMagnitude > 0.00001f)
            {
                yaw += extraLook.x;
                pitch = Mathf.Clamp(pitch - extraLook.y, -75f, 75f);
            }

            if (IsThirdPerson)
            {
                float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;
                float gpZoom = CorridorMobileGamepadInput.ThirdPersonZoomDelta;
                if (Mathf.Abs(scroll) > 0.01f || Mathf.Abs(gpZoom) > 0.0001f)
                    thirdPersonDist = Mathf.Clamp(thirdPersonDist - scroll * 0.002f - gpZoom, mouseScale ? 0.65f : 1.8f, mouseScale ? 2.4f : 6.0f);
            }

            float moveF = kb != null ? ((kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f)) : 0f;
            float moveR = kb != null ? ((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f)) : 0f;
            Vector2 moveVec = new Vector2(moveR, moveF) + CorridorMobileGamepadInput.MoveAxis;
            if (moveVec.sqrMagnitude > 1f) moveVec.Normalize();
            bool sprint = (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) || CorridorMobileGamepadInput.SprintHeld;
            bool held = sprint;
            float pace = 0f;
            if (!mouseScale && atoViews != null)
            {
                // the same legs as aboard: Shift runs, twice sprints, and the breath runs out
                bool pressed = (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame)) || CorridorMobileGamepadInput.SprintPressed;
                var stride = atoViews.stride;
                bool moving = moveVec.sqrMagnitude > 0.001f;
                bool canOverexert = !PlayingProtagonist || CrewVitals.CanOverexert;
                stride.Step(pressed, sprint, moving, Time.unscaledTime, dt, Stride.ToggleMode,
                    MustCatchBreath && held && moving && canOverexert, canOverexert);
                pace = PlayingProtagonist
                    ? stride.Gait == Gait.Sprint ? CorridorProtagonist.RunSpeed * 1.22f :
                        stride.Gait == Gait.Run ? CorridorProtagonist.RunSpeed : CorridorProtagonist.WalkSpeed
                    : stride.Gait == Gait.Sprint ? 7.2f : stride.Gait == Gait.Run ? 5f : 3.2f;
                sprint = stride.Gait != Gait.Walk;
                atoViews.Gauge.Show(stride, true, dt);
            }
            else atoViews?.Gauge.Remove();
            bool jump = (kb != null && kb.spaceKey.wasPressedThisFrame) || CorridorMobileGamepadInput.ConsumeJumpPressed();
            WalkWorld(moveVec, sprint, jump, dt, pace, held);
        }

        public bool TryShowMiddleFinger()
        {
            return IsWorldWalking && PlayingProtagonist &&
                protagonist != null && protagonist.TryShowMiddleFinger();
        }

        public bool TryShowOpenPalm(bool left = false) =>
            IsWorldWalking && PlayingProtagonist &&
            protagonist != null && protagonist.TryShowOpenPalm(left);

        public void SetWalkPitch(float degrees)
        {
            if (!IsWorldWalking || IsBoarding) return;
            pitch = Mathf.Clamp(degrees, -75f, 75f);
            PositionWalkCamera();
        }

        public void WalkWorld(Vector2 input, bool sprint, bool jump, float dt, float pace = 0f, bool forceRun = false)
        {
            if (!IsWorldWalking || mainCam == null) return;
            if (ActiveTraversal != WorldTraversalKind.None)
            {
                AdvanceTraversal(dt);
                return;
            }
            bool human = PlayingProtagonist;
            var look = mouseScale && IsThirdPerson && mouseAvatar != null ? mouseAvatar.AlternateSkin : null;
            var mouseDrive = look ? (MouseCrewDriveProfile?)look.Drive : null;
            var practice = look ? GetComponent<MouseCrewPractice>() : null;
            if (practice && practice.HoldsStill(look))
            {
                input = Vector2.zero;
                jump = false;
                horizontalVelocity = Vector3.zero;
            }
            Stride stride = human && atoViews != null ? atoViews.stride : null;
            float stamina = stride?.Stamina ?? 1f;
            bool exhausted = stride?.Exhausted ?? false;
            float moveSpeed = pace > 0f ? pace :
                human ? (sprint ? CorridorProtagonist.RunSpeed : CorridorProtagonist.WalkSpeed) :
                mouseScale ? (sprint ? mouseDrive?.sprint ?? CorridorMouseAvatar.RunSpeed :
                    mouseDrive?.walk ?? CorridorMouseAvatar.WalkSpeed) : (sprint ? 7.2f : 3.2f);
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 moveVec = (yawRot * new Vector3(input.x, 0f, input.y)).normalized;
            bool forced = exhausted && forceRun && moveVec.sqrMagnitude > .001f && CrewVitals.CanOverexert;
            bool chargedSprint = human && pace > CorridorProtagonist.RunSpeed && CrewVitals.CanOverexert;
            if (forced)
            {
                moveSpeed = CorridorProtagonist.RunSpeed * .89f;
                sprint = true;
                jump = false;
            }
            else if (exhausted)
            {
                moveVec = horizontalVelocity = Vector3.zero;
                jump = false;
            }
            else if (human && stamina < CorridorBreathing.LowStamina)
                moveSpeed *= Mathf.Lerp(.57f, 1f, stamina / CorridorBreathing.LowStamina);
            bool hasInput = moveVec.sqrMagnitude > .001f;
            if (jump && (human || mouseScale) && !squeezing && verticalVel <= 0f &&
                avatarFeetPos.y <= SampleWalkGroundY(avatarFeetPos, .16f) + .03f &&
                WorldTraversal.TryPlan(avatarFeetPos, hasInput ? moveVec : yawRot * Vector3.forward,
                    protagonist != null ? protagonist.Motions : WorldCharacterMotionLibrary.Shared, out var action, mouseScale ? CorridorMouseAvatar.TraversalScale : 1f))
            {
                traversal = action;
                traversalTime = 0f;
                horizontalVelocity = Vector3.zero;
                avatarYaw = Mathf.Atan2(action.Forward.x, action.Forward.z) * Mathf.Rad2Deg;
                AdvanceTraversal(dt);
                return;
            }
            Vector3 moveIntent = moveVec;
            Vector3 desiredVelocity = moveVec * moveSpeed;
            if (human)
            {
                bool turning = Vector3.Dot(horizontalVelocity, moveVec) < .65f * horizontalVelocity.magnitude;
                float acceleration = !hasInput ? 11f : turning ? 10f : sprint ? 8f : 6f;
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, desiredVelocity, acceleration * dt);
            }
            else if (mouseDrive is MouseCrewDriveProfile gait && verticalVel <= 0f &&
                avatarFeetPos.y <= SampleWalkGroundY(avatarFeetPos, .16f) + .03f)
            {
                bool reversing = hasInput && Vector3.Dot(horizontalVelocity, desiredVelocity) < 0f;
                float change = !hasInput || reversing ? gait.braking : gait.acceleration * (sprint ? 1.13f : 1f);
                // Ease the first grounded push while remaining fully responsive after a few centimetres.
                // Only opt-in crew use this; walk/sprint caps, braking, jump, and Tuanzi stay intact.
                if(hasInput && !reversing && horizontalVelocity.sqrMagnitude < desiredVelocity.sqrMagnitude)
                {
                    float push=Mathf.InverseLerp(0f,gait.walk*.52f,horizontalVelocity.magnitude);
                    change*=Mathf.Lerp(.60f,1f,push*push*(3f-2f*push));
                }
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity,desiredVelocity, dt * change);
            }
            else horizontalVelocity = desiredVelocity;
            Vector3 requested = horizontalVelocity * dt;
            Vector3 candidate = avatarFeetPos + requested;

            if (Time.unscaledTime - lastBoardSwitchTime > 0.75f && moveVec.sqrMagnitude > 0.01f && !CabDoorInterlock.SpeedLocked && sideDoors != null && motion != null && motion.Vehicle != null)
            {
                Vector2 mv2 = new Vector2(moveVec.x, moveVec.z);
                foreach (var door in sideDoors)
                {
                    if (door == null || door.OpenFraction <= 0.45f) continue;
                    Vector3 dw = door.PointAt(Vector3.zero, door.OpenFraction);
                    if (Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(dw.x, dw.z)) < 1.15f)
                    {
                        Vector2 inward = new Vector2(motion.Vehicle.position.x - candidate.x, motion.Vehicle.position.z - candidate.z);
                        if (inward.sqrMagnitude > 1e-4f && Vector2.Dot(mv2, inward.normalized) > 0.25f)
                        {
                            ClimbUp(door);
                            return;
                        }
                    }
                }
            }

            Vector3 moved = requested;
            if (human)
            {
                bool onGround = verticalVel <= 0f && avatarFeetPos.y <= SampleWalkGroundY(avatarFeetPos, .16f) + .03f;
                moved = CorridorBodyClearance.Move(avatarFeetPos, requested, onGround, squeezing, out squeezing);
                blocked = hasInput && requested.sqrMagnitude > .000001f && moved.sqrMagnitude < .000001f;
                if (blocked && !squeezing) horizontalVelocity = Vector3.zero;
                if (squeezing) jump = false;
            }
            else
            {
                squeezing = blocked = false;
                if (mouseScale) moved = CorridorBodyClearance.MoveSmall(avatarFeetPos, requested, CorridorMouseAvatar.TraversalScale);
            }
            if (moved.sqrMagnitude > .0000001f)
            {
                moveVec = moved.normalized;
                float targetYaw = Mathf.Atan2(moveVec.x, moveVec.z) * Mathf.Rad2Deg;
                avatarYaw = Mathf.MoveTowardsAngle(avatarYaw, targetYaw, 540f * dt);
            }
            avatarFeetPos += moved;
            float groundY = SampleWalkGroundY(avatarFeetPos, human ? .23f : 1.8f);
            float fallSpeed = Mathf.Max(0f, -verticalVel);
            if (avatarFeetPos.y <= groundY + 0.03f && verticalVel <= 0f)
            {
                avatarFeetPos.y = groundY;
                verticalVel = 0f;
                if (jump)
                    verticalVel = mouseScale ? mouseDrive?.jumpLaunch ?? 2.0f : 4.2f;
            }
            else
            {
                verticalVel -= 9.8f * dt;
                fallSpeed = Mathf.Max(fallSpeed, -verticalVel);
                avatarFeetPos.y += verticalVel * dt;
                if (avatarFeetPos.y < groundY) { avatarFeetPos.y = groundY; verticalVel = 0f; }
            }

            bool grounded = avatarFeetPos.y <= groundY + .03f && verticalVel <= 0f;
            if (human && dt > 0f)
            {
                if ((forced || chargedSprint) && moved.sqrMagnitude > .000001f)
                    CrewVitals.SpendFastRun(dt);
                if (grounded && fallSpeed > CrewVitals.SafeFallSpeed)
                    CrewVitals.Land(fallSpeed);
                if (breathing == null) breathing = gameObject.AddComponent<CorridorBreathing>();
                breathing.Tick(moved.magnitude / dt, stamina, chargedSprint || forced, exhausted, dt);
            }
            PositionWalkCamera(moveVec, sprint, grounded, dt, dt > 0f ? moved / dt : Vector3.zero, fallSpeed,
                moveIntent, forced || chargedSprint);
        }

        void AdvanceTraversal(float dt)
        {
            float stepTime = Mathf.Min(traversalTime + Mathf.Max(0f, dt), traversal.Duration);
            float progress = stepTime / traversal.Duration;
            Vector3 next = traversal.FeetAt(progress);
            if (traversal.Obstacle == null || !traversal.Obstacle.enabled || !CorridorBodyClearance.CanStand(next, traversal.Scale))
            {
                StopTraversal();
                PositionWalkCamera();
                return;
            }
            traversalTime = stepTime;
            avatarFeetPos = next;
            verticalVel = 0f;
            if (progress >= 1f) traversal = default;
            PositionWalkCamera(grounded: progress >= 1f, dt: dt);
        }

        void StopTraversal()
        {
            if (traversal.Kind == WorldTraversalKind.None) return;
            avatarFeetPos = traversal.Start;
            traversal = default;
            verticalVel = 0f;
        }

        void PositionWalkCamera(Vector3 direction = default, bool sprint = false, bool grounded = true,
            float dt = 0f, Vector3 actualVelocity = default, float fallSpeed = 0f,
            Vector3 moveIntent = default, bool fastSprint = false)
        {
            if (mainCam == null) return;
            Quaternion lookRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 eye = avatarFeetPos + Vector3.up * currentEyeHeight;
            if (!IsThirdPerson)
            {
                PositionFirstPerson(eye, lookRot, direction, sprint, grounded, dt, actualVelocity, fallSpeed, moveIntent, fastSprint);
                return;
            }

            float distance = mouseScale ? Mathf.Min(thirdPersonDist, 2.2f) : thirdPersonDist;
            // Center only the selected alternate mouse look; no change to Tuanzi or the camera controls.
            float eyePivot = PlayingProtagonist ? 1.38f : currentEyeHeight * .92f;
            if (mouseScale && mouseAvatar != null && mouseAvatar.AlternateThirdPersonPivot is float crewPivot)
                eyePivot = crewPivot;
            Vector3 pivot = avatarFeetPos + Vector3.up * eyePivot;
            Vector3 offset = lookRot * new Vector3(mouseScale ? 0f : .30f, 0f, -distance) +
                Vector3.up * (mouseScale ? .08f : .35f);
            float radius = mouseScale ? .04f : .18f;
            float visibleDistance = CameraDistance(pivot, offset, radius, out Vector3 cameraDirection);
            if (!mouseScale && visibleDistance < 1.35f)
            {
                var alternative = Quaternion.Euler(0f, yaw, 0f) * new Vector3(-.85f, 1.10f, -2.4f);
                float room = CameraDistance(pivot, alternative, radius, out var alternateDirection);
                if (room > visibleDistance)
                {
                    visibleDistance = room;
                    cameraDirection = alternateDirection;
                }
            }
            if (visibleDistance < (mouseScale ? .15f : .85f))
            {
                HideAvatar();
                mainCam.transform.SetPositionAndRotation(eye, lookRot);
                return;
            }

            if (!mouseScale && mouseAvatar != null) mouseAvatar.gameObject.SetActive(false);
            if (mouseScale && mouseAvatar == null)
            {
                var prefab = Resources.Load<GameObject>("World/Tuanzi");
                if (prefab != null) mouseAvatar = Instantiate(prefab).GetComponent<CorridorMouseAvatar>();
            }
            if (mouseScale && mouseAvatar != null)
            {
                if (playerAvatar != null) playerAvatar.SetActive(false);
                if (protagonist != null) protagonist.gameObject.SetActive(false);
                mouseAvatar.gameObject.SetActive(true);
                mouseAvatar.transform.SetPositionAndRotation(avatarFeetPos, Quaternion.Euler(0f, avatarYaw, 0f));
                mouseAvatar.Present(new Vector2(actualVelocity.x, actualVelocity.z).magnitude, grounded,
                    verticalVel, dt, traversal, traversal.Kind == WorldTraversalKind.None ? 0f : traversalTime / traversal.Duration);
            }
            else if (PlayingProtagonist && TryLoadProtagonist())
            {
                protagonist.FirstPersonLook = 0f;
                protagonist.SetFirstPerson(false);
                if (playerAvatar != null) playerAvatar.SetActive(false);
                if (!protagonist.gameObject.activeSelf)
                    protagonist.transform.rotation = Quaternion.Euler(0f, avatarYaw, 0f);
                if (ActiveTraversal != WorldTraversalKind.None)
                    protagonist.PresentTraversal(avatarFeetPos, traversal, traversalTime / traversal.Duration);
                else
                    protagonist.Present(avatarFeetPos, direction, sprint, grounded, squeezing, dt, actualVelocity, fallSpeed,
                        breathing?.Lift ?? 0f, breathing?.Effort ?? 0f, atoViews?.stride.Exhausted ?? false, moveIntent, fastSprint);
            }
            else if (!PlayingProtagonist)
            {
                if (protagonist != null) protagonist.gameObject.SetActive(false);
                EnsureAvatar();
                UpdateAvatarScale();
                playerAvatar.SetActive(true);
                playerAvatar.transform.SetPositionAndRotation(avatarFeetPos, Quaternion.Euler(0f, avatarYaw, 0f));
            }
            Vector3 cameraPosition = pivot + cameraDirection * visibleDistance;
            if (visibleDistance < 1.35f || Vector3.Dot(cameraDirection, offset.normalized) < .99f)
                lookRot = Quaternion.LookRotation(pivot - cameraPosition + lookRot * Vector3.forward * .9f);
            mainCam.transform.SetPositionAndRotation(cameraPosition, lookRot);
        }

        void PositionFirstPerson(Vector3 eye, Quaternion look, Vector3 direction, bool sprint, bool grounded,
            float dt, Vector3 velocity, float fallSpeed, Vector3 moveIntent, bool fastSprint)
        {
            if (!PlayingProtagonist || !TryLoadProtagonist())
            {
                HideAvatar();
                mainCam.transform.SetPositionAndRotation(eye, look);
                return;
            }
            if (playerAvatar != null) playerAvatar.SetActive(false);
            if (mouseAvatar != null) mouseAvatar.gameObject.SetActive(false);
            var facing = Quaternion.Euler(0f, yaw, 0f);
            float lean = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 72f, pitch));
            protagonist.FirstPersonLook = Mathf.InverseLerp(8f, 28f, pitch) * (1f - lean);
            if (ActiveTraversal != WorldTraversalKind.None)
            {
                protagonist.PresentTraversal(avatarFeetPos, traversal, traversalTime / traversal.Duration);
                look = Quaternion.Euler(Mathf.Max(pitch, 46f), yaw, 0f);
                lean = 0f;
                float phase = traversalTime / traversal.Duration;
                if (traversal.Kind == WorldTraversalKind.Vault)
                {
                    float support = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f, .19f, phase)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.31f, .58f, phase)));
                    eye += Vector3.up * (.23f * support);
                    look = Quaternion.Euler(Mathf.Max(pitch, Mathf.Lerp(46f, 66f, support)), yaw, 0f);
                }
            }
            else
            {
                if (!squeezing) protagonist.transform.rotation = facing;
                protagonist.Present(avatarFeetPos, direction, sprint, grounded, squeezing, dt, velocity, fallSpeed,
                    breathing?.Lift ?? 0f, breathing?.Effort ?? 0f, atoViews?.stride.Exhausted ?? false, moveIntent, fastSprint);
                if (!squeezing) protagonist.transform.rotation = facing;
                look = Quaternion.Euler(pitch + lean * 10f, yaw, 0f);
            }
            protagonist.SetFirstPerson(true);
            // The eye normally rides ahead of the belly. An arm cannot reach past that point, so
            // while a hand gesture is raised the eye drifts back as if the head pulled in to look.
            float gestureBack = CorridorProtagonist.FirstPersonGestureEyeBack * protagonist.GestureLift;
            eye += facing * Vector3.forward * (CorridorProtagonist.FirstPersonEyeLead - gestureBack + .22f * lean);
            mainCam.transform.SetPositionAndRotation(eye, look);
        }

        static float CameraDistance(Vector3 pivot, Vector3 offset, float radius, out Vector3 direction)
        {
            float distance = offset.magnitude;
            direction = offset / distance;
            return Physics.SphereCast(pivot, radius, direction, out var hit, distance, ~0,
                QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hit.distance - .08f) : distance;
        }

        bool TryLoadProtagonist()
        {
            if (loadedProtagonist) return protagonist != null;
            loadedProtagonist = true;
            var prefab = Resources.Load<GameObject>(CorridorProtagonist.ResourcePath);
            if (prefab != null)
            {
                protagonist = Instantiate(prefab, avatarFeetPos, Quaternion.Euler(0f, avatarYaw, 0f)).GetComponent<CorridorProtagonist>();
                if (protagonist != null) protagonist.gameObject.SetActive(false);
            }
            return protagonist != null;
        }

        void HideAvatar()
        {
            if (mouseAvatar != null) mouseAvatar.gameObject.SetActive(false);
            if (protagonist != null && protagonist.gameObject.activeSelf) protagonist.gameObject.SetActive(false);
            if (playerAvatar != null && playerAvatar.activeSelf) playerAvatar.SetActive(false);
        }

        void StepFreeFly()
        {
            if (mainCam == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            bool lookActive = (AimInput.Locked && !AimInput.Holding) || (mouse != null && mouse.rightButton.isPressed);
            if (lookActive && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float sens = AimInput.Locked ? 0.14f : 0.20f;
                yaw += delta.x * sens;
                pitch = Mathf.Clamp(pitch - delta.y * sens, -85f, 85f);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            mainCam.transform.rotation = rot;

            float moveF = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            float moveR = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float moveU = ((kb.eKey.isPressed || kb.spaceKey.isPressed) ? 1f : 0f) - ((kb.qKey.isPressed || kb.leftCtrlKey.isPressed) ? 1f : 0f);
            bool fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bool turbo = kb.leftAltKey.isPressed;
            float speed = turbo ? 60f : (fast ? 24f : 8.5f);

            Vector3 dir = rot * new Vector3(moveR, 0f, moveF) + Vector3.up * moveU;
            if (dir.sqrMagnitude > 1e-4f)
                mainCam.transform.position += dir.normalized * (speed * dt);
        }

        void EnsureAvatar()
        {
            if (playerAvatar != null) return;
            playerAvatar = new GameObject("Corridor_Player_Avatar");

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(playerAvatar.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.55f, 0.30f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = CreateAvatarMat(new Color(0.18f, 0.24f, 0.34f));

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(playerAvatar.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.54f, 0f);
            head.transform.localScale = new Vector3(0.28f, 0.30f, 0.28f);
            Destroy(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = CreateAvatarMat(new Color(0.95f, 0.84f, 0.74f));

            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "Cap";
            cap.transform.SetParent(playerAvatar.transform, false);
            cap.transform.localPosition = new Vector3(0f, 1.69f, 0.03f);
            cap.transform.localScale = new Vector3(0.30f, 0.06f, 0.32f);
            Destroy(cap.GetComponent<Collider>());
            cap.GetComponent<Renderer>().sharedMaterial = CreateAvatarMat(new Color(0.10f, 0.22f, 0.44f));
        }

        static Material CreateAvatarMat(Color col)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", 0.22f);
            return m;
        }

        void UpdateAvatarScale()
        {
            if (playerAvatar == null) return;
            float s = mouseScale ? (0.20f / 1.65f) : 1f;
            playerAvatar.transform.localScale = Vector3.one * s;
        }

        void RefreshModeHint()
        {
            if (InteractPanel.ModalShown) { walkHint?.Remove(); walkHint = null; return; }
            if (CorridorMobileGamepadInput.IsTouchOnlyMode)
            {
                bool hasStatus = MustCatchBreath || blocked || squeezing ||
                    (PlayingProtagonist && (atoViews?.stride.Stamina ?? 1f) < CorridorBreathing.LowStamina);
                if (!hasStatus) { walkHint?.Remove(); walkHint = null; return; }
                if (walkHint == null || !walkHint.Alive)
                {
                    walkHint?.Remove();
                    walkHint = new InteractPanel(PanelDock.BottomLeft, 240f, margin: 14f).Offset(24f, 290f).Passive();
                    walkHint.Text(() => MustCatchBreath ? (horizontalVelocity.sqrMagnitude > .04f ? "透支奔跑" : "力竭，原地缓一缓")
                        : blocked ? "通道受阻"
                        : squeezing ? "侧身挤行"
                        : "气喘，步速降低",
                        InteractTheme.Small, InteractTheme.TextSoft);
                }
                walkHint.Refresh();
                return;
            }
            if (walkHint == null || !walkHint.Alive)
            {
                walkHint?.Remove();
                walkHint = new InteractPanel(PanelDock.BottomLeft, 700f, margin: 14f).Offset(20f, 196f).Passive();
                walkHint.Text(() => IsFreeFlying
                    ? "自由穿墙视角 · WASD 飞 · E/空格 升 · Q/Ctrl 降 · Shift/Alt 加速 · F8/Esc 退出"
                    : $"世界步行（{(IsThirdPerson ? "第三人称" : "第一人称")} · {(mouseScale ? "0.20 m 五鼠" : PlayingProtagonist ? "林彪悍" : "1.65 m 站立")}）· V/F5 切人称 · 空格 跳跃/翻越/攀爬 · F8 穿墙飞 · M 切五鼠 · X/走回车门上车" +
                        (MustCatchBreath ? (horizontalVelocity.sqrMagnitude > .04f ? " · 透支奔跑" :
                                CrewVitals.CanOverexert ? " · 力竭 · 按住 Shift 移动可透支" : " · 力竭，原地缓一缓") :
                            blocked ? " · 通道受阻" : squeezing ? " · 侧身挤行" :
                            PlayingProtagonist && (atoViews?.stride.Stamina ?? 1f) < CorridorBreathing.LowStamina ? " · 气喘，步速降低" : " · F6 切时段 · F7 昼夜"),
                    InteractTheme.Small, InteractTheme.TextSoft);
            }
            walkHint.Refresh();
        }


        float SampleWalkGroundY(Vector3 worldPos, float rayLift = 1.8f)
        {
            Vector3 rayOrigin = worldPos + Vector3.up * rayLift;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            if (terrainStreamer != null && terrainStreamer.TrySampleHeight(worldPos, out float terY))
                return terY;
            return RailwayCorridorAlignment.RailDatum;
        }
    }
}
