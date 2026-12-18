using RailwayRenaissance.Characters;
using System;
using System.Collections.Generic;
using UnityEngine;
using RailwayRenaissance.UI.Interact;
using RailwayRenaissance.UI.Tablet.SystemShell;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    public sealed class CabContextInteraction : MonoBehaviour
    {
        const string BindingPref = "Cab.Interaction.Primary.v1", IntroPref = "Cab.Interaction.Intro.v1";
        const string GuidePref = "Cab.Interaction.Guide.v1";
        readonly List<Choice> choices = new List<Choice>();
        readonly List<Collider> candidates = new List<Collider>();
        readonly Collider[] nearby = new Collider[4];
        readonly float[] nearbyDistances = new float[4];
        CabInteriorLighting interiorLighting;
        CabExteriorLighting exteriorLighting;
        CabDaylightEnvironment daylight;
        CabRailReviewViews railViews;
        float nextReferenceRefresh;
        public int LastQueryCount { get; private set; }
        InputAction primary;
        Camera view;
        Component focused;
        Collider focusedCollider;
        CabEngineState state;
        CabSimulationDriver driver;
        InteractPanel gear, dialog; Component dialogFor; 
        bool settings, firstVisit, capturing, guide = true;
        int selected;
        float inputAfter, holdStart = -1, feedbackUntil;
        string feedback, bindingMessage;
        Rect actionRect;
        CabSafetyEquipment equipmentInfo;
        public string PrimaryPath => primary == null ? "<Keyboard>/e" : primary.bindings[0].effectivePath;
        public string PrimaryLabel => primary == null ? "E" : primary.GetBindingDisplayString();
        public bool PrimaryPressed => primary != null && primary.WasPressedThisFrame();
        public bool ModalOpen => settings || equipmentInfo!=null;
        public bool ShowEquipmentInfo(CabSafetyEquipment equipment)
        {
            if(equipment==null)return false;
            equipmentInfo=equipment;holdStart=-1;return true;
        }
        public void CloseEquipmentInfo()
        {
            equipmentInfo=null;focused=null;focusedCollider=null;holdStart=-1;inputAfter=Time.unscaledTime+.25f;
        }
        struct Choice
        {
            public string label;
            public string reason;
            public Func<bool> execute;
            public bool deliberate;
            public Choice(string text, Func<bool> action, bool hold = false) { label=text;execute=action;deliberate=hold;reason=null; }
        }
        CabContextCard card;
        // the driving guide: the rules, what it draws, and the part it is pointing at
        public readonly DriveTutor Tutor = new DriveTutor(); DriveGuideView guideView; CabDrivingModeDirector director; AtoCameraViews cameraViews;
        Component guidePart, preselected; TutorStep partFor, preselectedFor; float partRefresh, doneFor; int partEnd;
        public bool GuideOn => guide;
        public Component GuidePart => guidePart;
        readonly CabControlWidget control = new CabControlWidget();
        bool quiet;       // a prompt close by has the floor
        public bool Offering => focused != null && choices.Count > 0;
        Vector2 ControlCentre => view.WorldToScreenPoint(focusedCollider.bounds.center);

        // a lever or hand wheel being dragged keeps the focus until the button comes up; a press that never moved counts as a click
        bool DragControl()
        {
            if (!control.Holding) return false;
            var mouse = Mouse.current; var d = focused as CabDrivingTarget;
            if (mouse == null || d == null || focusedCollider == null || view == null) { control.Release(); return false; }
            AimInput.Hold(); PromptFocus.Grip(this); HandFor(true);
            bool emergency = d.Action == CabDrivingAction.AutomaticBrake && state.BrakePos == BrakeNotch.Full;
            int step = control.Drag(Pointer, ControlCentre, emergency);
            if (step != 0)
            {
                holdStart = -1;
                if (!d.Activate(step < 0)) { feedback = state.LastProcedureWarning; feedbackUntil = Time.unscaledTime + 2.5f; }
            }
            BuildChoices();
            if (PrimaryPath != "<Mouse>/leftButton") { if (!mouse.leftButton.isPressed) control.Release(); return true; }
            bool deliberate = choices.Count > 0 && choices[selected].deliberate;
            if (deliberate && !control.Moved && holdStart >= 0 && Time.unscaledTime - holdStart >= .7f) { ExecuteSelected(); holdStart = -1; control.Release(); inputAfter = Time.unscaledTime + .25f; }
            else if (!mouse.leftButton.isPressed) { if (!control.Moved && !deliberate && choices.Count > 0) ExecuteSelected(); holdStart = -1; control.Release(); }
            return true;
        }
        void OnEnable()
        {
            candidates.Clear();
            RefreshSceneReferences();
            state = GetComponent<CabEngineState>(); driver = GetComponent<CabSimulationDriver>();
            if(driver!=null)driver.ReviewPanelVisible=false;
            view = Camera.main;
            primary = new InputAction("CabInteract", InputActionType.Button, "<Keyboard>/e");
            SetPrimaryPath(PlayerPrefs.GetString(BindingPref, "<Keyboard>/e"), false);
            primary.Enable();
            if (Application.isPlaying) AimInput.Ensure(gameObject);
            guide = PlayerPrefs.GetInt(GuidePref, 1) == 1;
            firstVisit = PlayerPrefs.GetInt(IntroPref, 0) == 0;
            settings = firstVisit;
            inputAfter = Time.unscaledTime + .25f;
            foreach (var t in GetComponentsInChildren<CabStartupClickTarget>())
                candidates.AddRange(t.GetComponents<Collider>());
            foreach (var t in GetComponentsInChildren<CabDrivingTarget>())
                candidates.AddRange(t.GetComponentsInChildren<Collider>());
            foreach (var t in GetComponentsInChildren<CabSafetyEquipment>())
                candidates.AddRange(t.GetComponents<Collider>());
            foreach (var t in transform.root.GetComponentsInChildren<CabPassageDoor>())
                candidates.AddRange(t.GetComponentsInChildren<Collider>());
            var tail = GameObject.Find("Car3_Tail");   // the tail cab's controls live in the car 3 copy
            if (tail != null)
            {
                foreach (var t in tail.GetComponentsInChildren<CabStartupClickTarget>(true)) candidates.AddRange(t.GetComponents<Collider>());
                foreach (var t in tail.GetComponentsInChildren<CabDrivingTarget>(true)) candidates.AddRange(t.GetComponentsInChildren<Collider>());
                foreach (var t in tail.GetComponentsInChildren<CabSafetyEquipment>(true)) candidates.AddRange(t.GetComponents<Collider>());
            }
            foreach (var t in transform.root.GetComponentsInChildren<CabSideDoor>(true))
                candidates.AddRange(t.GetComponentsInChildren<Collider>(true));
            foreach (var t in transform.root.GetComponentsInChildren<GangwayWormholeFX>(true))
                candidates.AddRange(t.GetComponentsInChildren<Collider>(true));
        }
        void OnDisable() { primary?.Dispose(); primary=null; card?.Clear(); guideView?.Clear(); control.Clear(); ClearPages(); }
        public bool SetPrimaryPath(string path, bool persist = true)
        {
            if (primary == null || !ValidPath(path)) return false;
            primary.ApplyBindingOverride(0, path);
            if (persist) { PlayerPrefs.SetString(BindingPref, path); PlayerPrefs.Save(); }
            inputAfter=Time.unscaledTime+.25f;holdStart=-1;return true;
        }
        public static bool ValidPath(string path)
        {
            if (path == "<Mouse>/leftButton" || path == "<Mouse>/rightButton") return true;
            if (path == null || !path.StartsWith("<Keyboard>/", StringComparison.Ordinal)) return false;
            string key = path.Substring(11);
            if (!Enum.TryParse<Key>(key, true, out var parsed)) return false;
            // Navigation, overlays and modifiers must remain available during rebinding.
            return parsed != Key.None && parsed != Key.Escape && parsed != Key.F2 && parsed != Key.Tab
                && parsed != Key.LeftShift && parsed != Key.RightShift && parsed != Key.LeftCtrl
                && parsed != Key.RightCtrl && parsed != Key.LeftAlt && parsed != Key.RightAlt
                && parsed != Key.LeftMeta && parsed != Key.RightMeta;
        }
        Vector2 Pointer => AimInput.Position;
        Vector2 GuiPointer => new Vector2(Pointer.x, Screen.height-Pointer.y);
        bool OverOtherUI()
        {
            if(Time.unscaledTime>=nextReferenceRefresh)RefreshSceneReferences();
            if (AimInput.Locked) return false;
            if (guideView != null && guideView.Contains(GuiPointer)) return true;
            if (InteractPanel.PointerOver(GuiPointer)) return true;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
            if (driver != null && driver.BlocksPointer(Pointer)) return true;
            if (interiorLighting!=null && interiorLighting.isActiveAndEnabled && interiorLighting.BlocksPointer(GuiPointer)) return true;
            if (exteriorLighting!=null && exteriorLighting.isActiveAndEnabled && exteriorLighting.BlocksPointer(GuiPointer)) return true;
            if(daylight!=null&&daylight.BlocksPointer(GuiPointer))return true;
            return railViews!=null && railViews.isActiveAndEnabled && railViews.BlocksPointer(Pointer);
        }
        void RefreshSceneReferences()
        {
            interiorLighting=FindAnyObjectByType<CabInteriorLighting>();
            exteriorLighting=FindAnyObjectByType<CabExteriorLighting>();
            daylight=FindAnyObjectByType<CabDaylightEnvironment>();
            railViews=FindAnyObjectByType<CabRailReviewViews>();
            nextReferenceRefresh=Time.unscaledTime+1f;
        }
        void Update()
        {
            LastQueryCount=0;
            if (view == null) view=Camera.main;
            if(equipmentInfo!=null)
            {
                holdStart=-1;
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)CloseEquipmentInfo();
                return;
            }
            if (settings)
            {
                holdStart=-1;
                if (capturing) Capture();
                else if (!firstVisit && Keyboard.current?.escapeKey.wasPressedThisFrame==true) CloseSettings();
                return;
            }
            if(RailwayRenaissance.UI.Interact.ChoiceCard.Open||RailwayRenaissance.UI.Interact.FlowChartView.Open){focused=null;choices.Clear();holdStart=-1;return;}
            if(CabGaugeZoom.Active||CabMouseSleep.Asleep||AtoCameraViews.AsMouse){focused=null;choices.Clear();holdStart=-1;return;}
            // the tablet over the world takes the mouse: a lever still in hand is let go, or moving the pointer on the tablet would keep working it
            if(InteractPanel.ModalShown){if(control.Holding)control.Release();focused=null;choices.Clear();holdStart=-1;return;}
            if(DragControl())return;
            if(PromptFocus.Taken(this)){focused=null;choices.Clear();holdStart=-1;return;}      // the hand is on something else
            if(view!=null&&focusedCollider!=null&&(!focusedCollider.gameObject.activeInHierarchy
                ||Vector3.Distance(view.transform.position,focusedCollider.bounds.center)>2.4f))
            {focused=null;focusedCollider=null;holdStart=-1;}
            bool overActions=focused!=null&&actionRect.Contains(GuiPointer);
            if (view == null || (!overActions && OverOtherUI())) { focused=null;choices.Clear();holdStart=-1;return; }
            if(!overActions)
            {
            var point = Pointer;
            var ray=view.ScreenPointToRay(point);
            Component next=null;Collider nextCollider=null;
            CabPhysicsQueries.Prepare();
            LastQueryCount++;
            if (Physics.Raycast(ray,out var hit,2.2f,~0,QueryTriggerInteraction.Ignore))
            { next=Target(hit.collider);if(next!=null)nextCollider=hit.collider; }
            // Proximity hints never execute an action or steal an aimed target.
            if (next==null)
            {
                int nearbyCount=0;
                foreach(var c in candidates)
                {
                    if(c==null||!c.enabled||!c.gameObject.activeInHierarchy)continue;
                    var position=c.bounds.center;
                    var viewport=view.WorldToViewportPoint(position);
                    if(viewport.z<=0||viewport.x<.3f||viewport.x>.7f||viewport.y<.22f||viewport.y>.78f)continue;      // near the middle of the view only
                    float distance=Vector3.Distance(view.transform.position,position);
                    if(distance>=1.15f)continue;
                    int slot=0;while(slot<nearbyCount&&nearbyDistances[slot]<=distance)slot++;
                    if(slot==nearby.Length)continue;
                    for(int i=Mathf.Min(nearbyCount,nearby.Length-1);i>slot;i--){nearby[i]=nearby[i-1];nearbyDistances[i]=nearbyDistances[i-1];}
                    nearby[slot]=c;nearbyDistances[slot]=distance;nearbyCount=Mathf.Min(nearbyCount+1,nearby.Length);
                }
                for(int i=0;i<nearbyCount;i++)
                {
                    var c=nearby[i];float distance=nearbyDistances[i];
                    var candidateTarget=Target(c);if(candidateTarget==null)continue;
                    var direction=c.bounds.center-view.transform.position;
                    LastQueryCount++;
                    if(Physics.Raycast(view.transform.position,direction.normalized,out var sight,distance+.02f,~0,QueryTriggerInteraction.Ignore)
                        &&Target(sight.collider)==candidateTarget)
                    {next=candidateTarget;nextCollider=c;break;}
                }
            }
            if(next!=focused){focused=next;focusedCollider=nextCollider;selected=0;holdStart=-1;inputAfter=Time.unscaledTime+.12f;}
            }
            BuildChoices();
            if(choices.Count==0){preselected=null;return;}
            // on the part the guide points at, the action it asks for is already picked
            if(guide&&focused==guidePart&&(preselected!=focused||preselectedFor!=Tutor.Step)){selected=Mathf.Clamp(Preferred(),0,choices.Count-1);holdStart=-1;preselected=focused;preselectedFor=Tutor.Step;}
            else if(focused!=preselected)preselected=null;
            float wheel=Mouse.current?.scroll.ReadValue().y??0;
            if(wheel!=0){selected=(selected+(wheel<0?1:choices.Count-1))%choices.Count;holdStart=-1;}
            var arrows=Keyboard.current;
            if(arrows!=null&&(arrows.downArrowKey.wasPressedThisFrame||arrows.upArrowKey.wasPressedThisFrame)){selected=(selected+(arrows.downArrowKey.wasPressedThisFrame?1:choices.Count-1))%choices.Count;holdStart=-1;}
            if(overActions&&PrimaryPath.StartsWith("<Mouse>/",StringComparison.Ordinal)){holdStart=-1;return;}
            if(Time.unscaledTime<inputAfter||quiet){if(quiet)holdStart=-1;return;}
            if(focused is CabDrivingTarget handled&&CabControlWidget.Handles(handled)&&Mouse.current!=null)
            {
                if(Mouse.current.leftButton.wasPressedThisFrame&&focusedCollider!=null){control.Press(Pointer,ControlCentre);holdStart=Time.unscaledTime;PromptFocus.Grip(this);return;}
                if(PrimaryPath=="<Mouse>/leftButton")return;
            }
            if(choices[selected].deliberate)
            {
                if(primary.WasPressedThisFrame())holdStart=Time.unscaledTime;
                if(!primary.IsPressed())holdStart=-1;
                if(holdStart>=0&&Time.unscaledTime-holdStart>=.7f){ExecuteSelected();holdStart=-1;inputAfter=Time.unscaledTime+.25f;}
            }
            else if(primary.WasPressedThisFrame())ExecuteSelected();
        }
        // doors and the starter key are worked through their own prompts
        static bool ByHand(Component c) => c != null && c.GetComponent<CabWorkedByHand>() != null;
        static Component Target(Collider collider)
        {
            var door=collider.GetComponentInParent<CabPassageDoor>();
            if(door!=null)return ByHand(door)?null:door;
            var worm=collider.GetComponentInParent<GangwayWormholeFX>();
            if(worm!=null)return worm;
            var side=collider.GetComponentInParent<CabSideDoor>();
            if(side!=null)return ByHand(side)?null:side;
            var equipment=collider.GetComponentInParent<CabSafetyEquipment>();
            if(equipment!=null)return equipment;
            var startup=collider.GetComponent<CabStartupClickTarget>();
            if(startup!=null)return ByHand(startup)?null:startup;
            var driving=collider.GetComponentInParent<CabDrivingTarget>();
            return driving!=null&&(driving.GetComponent<CabHandbrakePrompt>()!=null||ByHand(driving))?null:driving;      // those have their own action prompts
        }
        void BuildChoices()
        {
            choices.Clear();
            if(focused is CabPassageDoor door)
                choices.Add(new Choice(door.WantsOpen?"关闭客舱隔门":"打开客舱隔门",()=>door.Toggle()));
            else if(focused is CabSideDoor side)
                choices.Add(new Choice(CabDoorInterlock.SpeedLocked?"车门行车中锁闭":side.WantsOpen?"关闭车门":"打开车门",()=>side.Toggle()));
            else if(focused is GangwayWormholeFX worm&&worm.CooldownLeft<=0f)
                choices.Add(new Choice("触发风挡光效",()=>worm.TriggerManual()));
            else if(focused is CabSafetyEquipment equipment)
            {
                choices.Add(new Choice(equipment.IsManual?"阅读手册 / READ MANUAL":"设备资料 / EQUIPMENT DETAILS",()=>ShowEquipmentInfo(equipment)));
                if(!equipment.IsManual)choices.Add(new Choice(equipment.Held?"放回并固定 / RETURN":"取下检查 / REMOVE",()=>equipment.Toggle(),true));
            }
            else if(focused is CabDrivingTarget d)
            {
                if(d.Action==CabDrivingAction.ParkingBrake)
                {
                    choices.Add(new Choice("施加停放制动",()=>d.Activate(),true));
                    choices.Add(new Choice("缓解停放制动",()=>d.Activate(true),true));
                }
                else
                {
                string up=d.Action==CabDrivingAction.Throttle?"增加一档":d.Action==CabDrivingAction.Reverser?"向前一位":"施加一档";
                string down=d.Action==CabDrivingAction.Throttle?"减少一档":d.Action==CabDrivingAction.Reverser?"向后一位":"缓解一档";
                bool emergency=d.Action==CabDrivingAction.AutomaticBrake&&state.BrakePos==BrakeNotch.Full;
                choices.Add(new Choice(emergency?"进入紧急制动":up,()=>d.Activate(),emergency));
                choices.Add(new Choice(down,()=>d.Activate(true)));
                }
            }
            else if(focused is CabStartupClickTarget s)
            {
                var c=s.Controls;
                switch(s.Action)
                {
                    case CabStartupAction.Key:
                        if(!c.KeyInserted)choices.Add(new Choice("插入钥匙",()=>s.Activate()));
                        else {choices.Add(new Choice(c.MasterEnabled?"关闭主控":"开启主控",()=>s.Activate()));choices.Add(new Choice("拔出钥匙",()=>s.Activate(true)));}break;
                    case CabStartupAction.FuelPump: choices.Add(new Choice(c.FuelPumpEnabled?"关闭燃油泵":"开启燃油泵",()=>s.Activate()));break;
                    case CabStartupAction.Start: choices.Add(new Choice("启动柴油机",()=>s.Activate()));break;
                    case CabStartupAction.Stop: choices.Add(new Choice("停止柴油机",()=>s.Activate(),true));break;
                }
            }
            selected=Mathf.Clamp(selected,0,Mathf.Max(0,choices.Count-1));
            for(int i=0;i<choices.Count;i++)
            {
                var choice=choices[i];choice.reason=UnavailableReason(i);choices[i]=choice;
            }
        }
        string UnavailableReason(int index)
        {
            if(focused is CabDrivingTarget d)
            {
                if(d.Action==CabDrivingAction.ParkingBrake)
                {
                    if(driver==null)return "当前场景未启用模拟后端";
                    if(Mathf.Abs(state.CurrentSpeedKmh)>.1f||state.ThrottleNotch!=0)return "先停车并将牵引归零";
                    return driver.ParkingBrake==(index==0)?"已到该位置":null;
                }
                if(d.Action==CabDrivingAction.Throttle)
                {
                    if(index==1)return state.ThrottleNotch==0?"已归零":null;
                    if(state.ThrottleNotch==8)return "已到最高档";
                    if(!state.IsEngineRunning)return "等待柴油机运行";
                    if(state.Reverser==ReverserPosition.Neutral)return "先选择行驶方向";
                    if(driver!=null&&driver.ParkingBrake)return "先解除停放制动";
                    if(state.MainReservoirKpa<600||state.BrakePipeKpa<470)return "等待充风";
                    if(state.BrakeCylinderKpa>=20||state.BrakePos>=BrakeNotch.Common)return "先缓解制动";
                }
                if(d.Action==CabDrivingAction.AutomaticBrake&&((index==0&&state.BrakePos==BrakeNotch.Emergency)||(index==1&&state.BrakePos==BrakeNotch.Release)))return "已到端位";
                if(d.Action==CabDrivingAction.IndependentBrake&&((index==0&&state.IndependentBrakeNotch>=1)||(index==1&&state.IndependentBrakeNotch<=0)))return "已到端位";
                if(d.Action==CabDrivingAction.Reverser)
                {
                    if(Mathf.Abs(state.CurrentSpeedKmh)>.5f||state.ThrottleNotch!=0)return "先停车并将牵引归零";
                    if((index==0&&state.Reverser==ReverserPosition.Forward)||(index==1&&state.Reverser==ReverserPosition.Reverse))return "已到端位";
                    var target=(ReverserPosition)Mathf.Clamp((int)state.Reverser+(index==0?1:-1),-1,1);
                    if(!state.IsEngineRunning&&target!=ReverserPosition.Neutral)return "等待柴油机运行";
                }
            }
            if(focused is CabStartupClickTarget s)
            {
                var c=s.Controls;
                if(s.Action==CabStartupAction.Key&&c.KeyInserted)
                {
                    if(state.IsEngineStarted)return "先停止柴油机";
                    if(index==1&&c.MasterEnabled)return "先关闭主控";
                }
                if(s.Action==CabStartupAction.FuelPump)
                {if(!c.MasterEnabled)return "先开启主控";if(state.IsEngineStarted)return "运行中保持油泵状态";}
                if(s.Action==CabStartupAction.Start)
                {if(state.IsEngineStarted)return "已发出启动请求";if(!c.MasterEnabled||!c.FuelPumpEnabled)return "先开启主控和油泵";}
            }
            return null;
        }
        // what the hand does for the thing in focus: held while a lever is dragged, once through for a choice taken
        void HandFor(bool holding)
        {
            if(focused==null&&focusedCollider==null)return;
            var at=focusedCollider!=null?focusedCollider.bounds.center:focused.transform.position;
            var gesture=focused is CabDrivingTarget?HandGesture.Grip
                :focused is CabStartupClickTarget start?(start.Action==CabStartupAction.Key?HandGesture.Pinch:start.Action==CabStartupAction.FuelPump?HandGesture.Flick:HandGesture.Press)
                :focused is CabPassageDoor?HandGesture.Palm:HandGesture.Press;
            if(holding)CabHands.Hold(gesture,at,0f,1f);else CabHands.Do(gesture,at);
        }
        void ExecuteSelected()
        {
            if(selected>=choices.Count)return;
            HandFor(false);
            if(choices[selected].reason!=null){feedback=choices[selected].reason;feedbackUntil=Time.unscaledTime+2.5f;return;}
            bool accepted=choices[selected].execute();
            if(focused is CabSafetyEquipment equipment)
            {
                if(selected==0&&accepted){feedbackUntil=0;return;}
                feedback=accepted?(selected==0?equipment.Description:equipment.Hint):"请靠近原挂架，一次只取用一件。\nReturn to the original bracket; carry one item at a time.";
                feedbackUntil=Time.unscaledTime+(selected==0?8:2.5f);return;
            }
            feedback=accepted?"操作已提交":focused is CabStartupClickTarget s?
                (string.IsNullOrEmpty(s.Controls.LastWarning)?"当前条件不允许此操作":s.Controls.LastWarning):state.LastProcedureWarning;
            feedbackUntil=Time.unscaledTime+2.5f;
        }
        void Capture()
        {
            if(Time.unscaledTime<inputAfter)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){capturing=false;bindingMessage="已取消，保留原按键";return;}
            string path=null;
            if(Mouse.current?.leftButton.wasPressedThisFrame==true)path="<Mouse>/leftButton";
            else if(Mouse.current?.rightButton.wasPressedThisFrame==true)path="<Mouse>/rightButton";
            else if(Keyboard.current!=null)foreach(var key in Keyboard.current.allKeys)if(key.wasPressedThisFrame){path="<Keyboard>/"+key.keyCode.ToString();break;}
            if(path==null)return;
            if(!SetPrimaryPath(path)){bindingMessage="该键保留给导航或系统，请换一个";return;}
            capturing=false;bindingMessage="已修改为 "+PrimaryLabel;
        }
        void CloseSettings()
        {
            settings=false;firstVisit=false;capturing=false;focused=null;inputAfter=Time.unscaledTime+.3f;
            PlayerPrefs.SetInt(IntroPref,1);PlayerPrefs.SetInt(GuidePref,guide?1:0);PlayerPrefs.Save();
            if(guide&&Tutor.Step==TutorStep.Done)RestartGuide();
        }
        public void RestartGuide() { guide = true; Tutor.Reset(); doneFor = 0f; guidePart = null; }
        void HideGuide()
        {
            guide = false; guideView?.Hide(); guidePart = null;
            if (!Application.isBatchMode) { PlayerPrefs.SetInt(GuidePref, 0); PlayerPrefs.Save(); }
        }

        public TutorSnapshot ReadTutor()
        {
            if (director == null) director = GetComponent<CabDrivingModeDirector>();
            var t = new TutorSnapshot { cab = director.Read(), distance = state.DistanceToNextStation };
            // "forwards" as the driver in the live cab means it
            t.cab.forward = state.Reverser == (state.DrivingEnd == 3 ? ReverserPosition.Reverse : ReverserPosition.Forward);
            var model = driver != null ? driver.Model : null;
            t.overshot = model != null && !state.OnOwnRoute && model.State.PositionM - model.State.StopPositionM > DriveTutor.StopWindow;
            return t;
        }

        // one frame of the guide
        public void Guide(float dt)
        {
            if (director == null) director = GetComponent<CabDrivingModeDirector>();
            if (cameraViews == null) cameraViews = FindAnyObjectByType<AtoCameraViews>();
            var hud = AtoHud.Instance;
            bool shown = guide && !settings && equipmentInfo == null && view != null && director != null && driver != null && !InteractPanel.ModalShown && !ChoiceCard.Open && !FlowChartView.Open
                && (cameraViews == null || cameraViews.Driving || cameraViews.Walking) && (hud == null || hud.mode != AtoHud.HudMode.Hidden);
            if (!shown) { guideView?.Hide(); return; }
            var snapshot = ReadTutor(); var step = Tutor.Tick(snapshot);
            if (step == TutorStep.Done) { doneFor += dt; if (doneFor > 9f) { HideGuide(); return; } } else doneFor = 0f;
            int end = CabChangeover.ActiveEnd; partRefresh -= dt;
            if (step != partFor || end != partEnd || partRefresh <= 0f || guidePart == null)
            { guidePart = DriveGuideView.Part(step, end, view.transform.position); partFor = step; partEnd = end; partRefresh = 1f; }
            if (DriveGuideView.Waiting(step, snapshot.cab)) { guidePart = null; partRefresh = 0f; }
            var info = new DriveGuideView.Info
            {
                part = guidePart, key = "[" + PrimaryLabel + "]",
                // from the driving seat the view only turns with the crosshair; on foot the right button turns it too
                turn = AimInput.Crosshair ? "转过去看" : cameraViews != null && cameraViews.Walking ? "按住右键看过去" : "按 Ctrl 开准星看过去", mice = MiceDo(step), inReach = guidePart != null && focused == guidePart && choices.Count > 0,
                mainKpa = state.MainReservoirKpa, pipeKpa = state.BrakePipeKpa,
                crank = driver.Model != null ? (float)(driver.Model.State.CrankTime / driver.Model.Config.StartSeconds) : 0f
            };
            if (guidePart is CabHandbrakePrompt brake && brake.action != null)
            { info.range = brake.action.range; info.hand = brake.action.direction == HoloDirection.RotateBack ? InteractGesture.RotateBack : InteractGesture.Rotate; }
            if (guideView == null) guideView = new DriveGuideView { Close = () => { HideGuide(); feedback = "引导已收起，可在右侧「交互设置」里重新打开"; feedbackUntil = Time.unscaledTime + 3f; } };
            guideView.Show(view, Tutor, snapshot, info, Mathf.Min(Time.unscaledDeltaTime, .05f));
        }

        // whether the mice are about to take this step themselves in the chosen driving mode
        bool MiceDo(TutorStep step)
        {
            if (director.Mode == DriveMode.Hardcore) return false;
            if (director.Mode == DriveMode.Auto && !director.Suspended && step >= TutorStep.CloseDoors && step <= TutorStep.Stopping) return true;
            Chore job;
            switch (step)
            {
                case TutorStep.InsertKey: job = Chore.InsertKey; break;
                case TutorStep.Master: job = Chore.Master; break;
                case TutorStep.FuelPump: job = Chore.FuelPump; break;
                case TutorStep.StartEngine: job = Chore.StartEngine; break;
                case TutorStep.CloseDoors: job = Chore.CloseDoors; break;
                case TutorStep.Forward: job = Chore.SetForward; break;
                case TutorStep.ReleaseBrake: job = Chore.ReleaseBrake; break;
                case TutorStep.ReleaseIndependent: job = Chore.ReleaseIndependent; break;
                case TutorStep.ReleaseParking: job = Chore.ReleaseParking; break;
                case TutorStep.Secure: job = Chore.ApplyParking; break;
                default: return false;
            }
            return director.Assist.Wait(job) == 0f;
        }

        // which of the part's actions the guide is asking for
        public int Preferred()
        {
            switch (Tutor.Step)
            {
                case TutorStep.RemoveKey: case TutorStep.CutPower: case TutorStep.ReleaseBrake: case TutorStep.ReleaseIndependent: return 1;
                case TutorStep.NeutralForStart: case TutorStep.Neutral: return state.Reverser == (state.DrivingEnd == 3 ? ReverserPosition.Reverse : ReverserPosition.Forward) ? 1 : 0;
                default: return 0;
            }
        }
        // the settings word at the top, the two dialogs and the centre dot
        public void Pages()
        {
            bool blocked = settings || equipmentInfo != null;
            if (!blocked && (gear == null || !gear.Alive))
            {
                gear?.Remove(); gear = new InteractPanel(PanelDock.TopRight, 160f, folded: "交互设置", icon: Icon.Gear) { Instead = OpenSettings };   // first button of the rail
            }
            if (blocked && gear != null) { gear.Remove(); gear = null; }
            gear?.Refresh();
            var wanted = equipmentInfo != null ? (Component)equipmentInfo : settings ? this : null;
            if (wanted != dialogFor || dialog != null && !dialog.Alive) { dialog?.Remove(); dialog = null; dialogFor = null; }
            if (wanted != null && dialog == null) { dialog = equipmentInfo != null ? EquipmentPage(equipmentInfo) : SettingsPage(); dialogFor = wanted; }
            dialog?.Refresh();
        }
        public void OpenSettings() { settings = true; inputAfter = Time.unscaledTime + .25f; holdStart = -1; }
        void ClearPages() { gear?.Remove(); dialog?.Remove(); gear = dialog = null; dialogFor = null; }
        InteractPanel EquipmentPage(CabSafetyEquipment equipment)
        {
            var p = new InteractPanel(PanelDock.Center, 720f, equipment.IsManual ? "使用与维护手册 · O&M MANUAL" : "随车设备资料 · EQUIPMENT DOSSIER", true, 60f);
            p.Window(CloseEquipmentInfo, false);                 // a long read: the full screen page, with the corner button
            p.Text(() => equipment.Description);
            p.Space(16f);
            p.Chips(new InteractPanel.Chip("关闭 / CLOSE · Esc", CloseEquipmentInfo));
            return p;
        }
        // The actions beside the part in reach, the step guide and short answers are drawn in the shared interaction layer.
        void LateUpdate()
        {
            if(Application.isPlaying){Pages();Guide(Time.deltaTime);}
            card??=new CabContextCard();
            if(settings||equipmentInfo!=null||view==null){card.Clear();control.Hide();actionRect=default;return;}
            card.Feedback(Time.unscaledTime<feedbackUntil?feedback:null);
            if(focusedCollider==null||focused==null||choices.Count==0){card.Hide();control.Hide();actionRect=default;return;}
            var anchor=(Vector2)view.WorldToScreenPoint(focusedCollider.bounds.center);
            quiet=PromptFocus.Yields(this,anchor,control.Holding||holdStart>=0||actionRect.Contains(GuiPointer));
            if(quiet){card.Hide();control.Hide();actionRect=default;return;}
            if(focused is CabDrivingTarget lever&&CabControlWidget.Handles(lever))
            {
                card.Hide();actionRect=default;
                control.Show(view,lever,state,focusedCollider.bounds.center,choices[selected].reason,"["+PrimaryLabel+"] "+choices[selected].label,Time.unscaledDeltaTime);
                return;
            }
            control.Hide();
            string title=focused is CabPassageDoor door?door.Hint:focused is CabSideDoor sd?sd.Hint:focused is CabDrivingTarget d?d.Hint:focused is CabSafetyEquipment equipment?equipment.Hint:focused is GangwayWormholeFX?"车厢风挡":"驾驶台操作";
            var items=new List<CabContextCard.Item>();
            for(int i=0;i<choices.Count;i++)items.Add(new CabContextCard.Item{label=choices[i].label,hold=choices[i].deliberate,reason=choices[i].reason});
            float progress=holdStart>=0?Mathf.Clamp01((Time.unscaledTime-holdStart)/.7f):0f;
            actionRect=card.Show(view,focusedCollider.bounds.center,title,items,selected,progress,PrimaryLabel,
                i=>{selected=i;holdStart=-1;inputAfter=Time.unscaledTime+.2f;});
        }
        int settingsTab;      // 0 操作, 1 画面, 2 声音, 3 帮助
        InteractPanel SettingsPage()
        {
            var p = new InteractPanel(PanelDock.Center, 880f, firstVisit ? "选一个顺手的交互键" : "驾驶设置", true, 40f);
            p.Window(CloseSettings, false);                       // Esc is handled with the key capture above
            p.Aside(190f, .62f);
            if (firstVisit) settingsTab = 0;
            p.Pager(() => settingsTab, i => { if (!capturing) settingsTab = i; }, 452f, new[] { "操作", "画面", "声音", "帮助" },
                () => ControlsPage(p), () => QualityPage(p), () => SoundPage(p), () => HelpPage(p));
            p.Pills(new InteractPanel.Chip(firstVisit ? "开始练习" : "完成", CloseSettings, () => true, () => !capturing));
            return p;
        }
        string KeyCap => PrimaryPath == "<Keyboard>/e" || PrimaryPath.StartsWith("<Mouse>/", StringComparison.Ordinal) ? "…" : PrimaryLabel;
        void ControlsPage(InteractPanel p)
        {
            p.Group("交互键", () =>
            {
                p.Dials(new InteractPanel.Chip("E 键", () => SetPrimaryPath("<Keyboard>/e"), () => !capturing && PrimaryPath == "<Keyboard>/e").Cap(() => "E"),
                    new InteractPanel.Chip("鼠标左键", () => SetPrimaryPath("<Mouse>/leftButton"), () => !capturing && PrimaryPath == "<Mouse>/leftButton").With(Icon.Mouse),
                    new InteractPanel.Chip(() => capturing ? "按任意键" : "自定义", () => { capturing = true; inputAfter = Time.unscaledTime + .3f; },
                        () => capturing || PrimaryPath != "<Keyboard>/e" && PrimaryPath != "<Mouse>/leftButton").Cap(() => KeyCap));
                p.Text(() => capturing ? "Esc 取消" : bindingMessage, InteractTheme.Small, InteractTheme.TextMute, false, () => capturing || bindingMessage != null);
            });
            p.Group("Shift 加速", () => p.Dials(new InteractPanel.Chip("按住", () => Stride.ToggleMode = false, () => !Stride.ToggleMode).With(Icon.Walk),
                new InteractPanel.Chip("单按切换", () => Stride.ToggleMode = true, () => Stride.ToggleMode).With(Icon.Run)));
            p.Group("辅助", () => p.Dials(new InteractPanel.Chip("准星", () => AimInput.Crosshair = !AimInput.Crosshair, () => AimInput.Crosshair).With(Icon.Marker),
                new InteractPanel.Chip("驾驶引导", () => guide = !guide, () => guide).With(Icon.Book),
                new InteractPanel.Chip("车辆破损", () => CabDerailment.DamageOn = !CabDerailment.DamageOn, () => CabDerailment.DamageOn).With(Icon.Alert),
                new InteractPanel.Chip("重走引导", () => { RestartGuide(); CloseSettings(); }, null, () => !capturing).With(Icon.Power),
                new InteractPanel.Chip("测试面板", () => { driver.ReviewPanelVisible = true; CloseSettings(); }, null, () => driver != null && !capturing).With(Icon.Wrench)));
        }
        void QualityPage(InteractPanel p)
        {
            InteractPanel.Chip Level(int index) => new InteractPanel.Chip(AtoRenderQuality.LevelNames[index], () => AtoRenderQuality.SetLevel(index), () => AtoRenderQuality.Level == index);
            p.Group("预设", () => p.Dials(Level(0).With(Icon.Level1), Level(1).With(Icon.Level2), Level(2).With(Icon.Level3), Level(AtoRenderQuality.Custom).With(Icon.Wrench)));
            // the single items under the presets: pressing any of them makes the mix 自定义
            void Row(Icon picture, string name, AtoRenderQuality.Option option)
            {
                var values = AtoRenderQuality.Choices(option);
                p.Steps(picture, name, Array.ConvertAll(values, v => AtoRenderQuality.Word(option, v)), () => Array.IndexOf(values, AtoRenderQuality.Get(option)), i => AtoRenderQuality.Set(option, values[i]));
            }
            p.Group(null, () =>
            {
                Row(Icon.Pixels, "渲染精度", AtoRenderQuality.Option.ScalePercent);
                Row(Icon.Edges, "抗锯齿", AtoRenderQuality.Option.Msaa);
                Row(Icon.Sunset, "阴影距离", AtoRenderQuality.Option.ShadowDistance);
                Row(Icon.Layers, "阴影分级", AtoRenderQuality.Option.Cascades);
            });
            // the same saved values as the tablet's display settings
            p.Group(null, () =>
            {
                var caps = new System.Collections.Generic.SortedSet<int> { 0, 30, 60, 90, 120, 165, 240 };
                caps.Add(FramePacing.Cap);
                var values = new int[caps.Count]; caps.CopyTo(values);
                p.Steps(Icon.Gauge, "帧率上限", Array.ConvertAll(values, v => v == 0 ? "同步" : v + " 帧"), () => Array.IndexOf(values, FramePacing.Cap), i => FramePacing.Set(values[i]));
                Percent(p, Icon.Sun, "亮度", Mathf.RoundToInt(TabletDisplayPreferences.MinBrightness * 100f),
                    () => TabletDisplayPreferences.Brightness, TabletDisplayPreferences.SetBrightness);
            });
            p.Group(null, () =>
            {
                InteractPanel.Chip Switch(string name, AtoRenderQuality.Option option, Icon picture)
                    => new InteractPanel.Chip(name, () => AtoRenderQuality.Set(option, 1 - AtoRenderQuality.Get(option)), () => AtoRenderQuality.Get(option) > 0).With(picture);
                p.Dials(Switch("环境遮蔽", AtoRenderQuality.Option.AmbientOcclusion, Icon.Shade), Switch("车灯阴影", AtoRenderQuality.Option.LocalShadows, Icon.Lamp),
                    new InteractPanel.Chip("全屏", () => Screen.fullScreen = !Screen.fullScreen, () => Screen.fullScreen).With(Icon.Expand),
                    new InteractPanel.Chip("显示帧率", () => FPSDisplay.SetActive(PlayerPrefs.GetInt("ShowFPS", 0) != 1), () => PlayerPrefs.GetInt("ShowFPS", 0) == 1).With(Icon.Clock));
            });
            p.Text(AtoRenderQuality.InForce, InteractTheme.Small - 1, InteractTheme.TextMute);
        }
        // a 0..1 level as a continuous line in whole percent
        static void Percent(InteractPanel p, Icon picture, string name, int from, Func<float> get, Action<float> set)
        {
            var words = new string[101 - from];
            for (int i = 0; i < words.Length; i++) words[i] = (from + i) + "%";
            p.Steps(picture, name, words, () => Mathf.Clamp(Mathf.RoundToInt(get() * 100f) - from, 0, words.Length - 1), i => set((from + i) / 100f));
        }
        void SoundPage(InteractPanel p)
        {
            // the same levels as the tablet's sound settings
            p.Group("音量", () =>
            {
                Percent(p, Icon.Speaker, "主音量", 0, () => GameData.MasterVolume, v => GameData.MasterVolume = v);
                Percent(p, Icon.Note, "背景音乐", 0, () => GameData.BGMVolume, v => GameData.BGMVolume = v);
                Percent(p, Icon.Alert, "音效", 0, () => GameData.SFXVolume, v => GameData.SFXVolume = v);
                Percent(p, Icon.Book, "剧情配音", 0, () => VNPresentationSettings.VoiceVolume, VNPresentationSettings.SetVoiceVolume);
            });
            p.Group(null, () => p.Dials(
                new InteractPanel.Chip("静音", ToggleMute, () => GameData.MasterVolume <= .001f).With(Icon.Off),
                new InteractPanel.Chip("恢复默认", () => { GameData.MasterVolume = 1f; GameData.BGMVolume = .8f; GameData.SFXVolume = 1f; }).With(Icon.Power)));
        }
        float beforeMute = 1f;
        void ToggleMute()
        {
            if (GameData.MasterVolume > .001f) { beforeMute = GameData.MasterVolume; GameData.MasterVolume = 0f; }
            else GameData.MasterVolume = beforeMute;
        }
        void HelpPage(InteractPanel p)
        {
            InteractPanel.Chip Tip(string words) => new InteractPanel.Chip(words, null);
            p.Group("看向部件 → 读提示 → 操作", () => p.Dials(Tip("执行").Cap(() => PrimaryLabel.Length <= 3 ? PrimaryLabel : "键"),
                Tip("滚轮切换").With(Icon.Mouse), Tip("↑↓ 切换").Cap(() => "↑↓"), Tip("长按确认").With(Icon.Clock)));
            p.Group("移动", () => p.Dials(Tip("Shift 加速").With(Icon.Run), Tip("双击极速").With(Icon.Sprint), Tip("停下恢复").With(Icon.Walk)));
            p.Group("注意", () => p.Dials(Tip("暂停交互").With(Icon.Off), Tip("超速脱轨").With(Icon.Alert)));
        }
    }
}
