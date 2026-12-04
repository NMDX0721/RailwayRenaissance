using System.Collections.Generic;
using RailwayRenaissance.Cab.Research;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // Carries the chosen driving mode out in the cab: reads the controls, lets DrivingAssist decide, does the job the mice arrive at,
    // and says what happened (老鼠) or what is coming (岁月) in a capsule at the foot of the screen.
    [RequireComponent(typeof(CabEngineState), typeof(CabSimulationDriver))]
    [DisallowMultipleComponent]
    public sealed class CabDrivingModeDirector : MonoBehaviour
    {
        const string ModeKey = "Cab.DriveMode.v1", HabitKey = "Cab.DriveHabits.v1";
        public static readonly string[] Names = { "硬核驾驶", "协同驾驶", "默契驾驶", "全程托管" };
        public static readonly string[] About =
        {
            "没有自动驾驶，老鼠也不帮忙。每一步都是你的。",
            "老鼠做启机、换向、缓解停放制动这些琐事，岁月提醒你。牵引和制动归你。",
            "你重复做的、总拖着不做的，老鼠学会后代劳；忘了或慢了时补上。超速会兜底。撤掉它们做的事，它们就不再碰。",
            "老鼠和岁月 AI 完成从插钥匙到停车的全部操作。你一动手就交还给你。"
        };
        static string Job(Chore c)
        {
            switch (c)
            {
                case Chore.SafeBrake: return "超速制动";
                case Chore.CutPower: return "超速时收回牵引";
                case Chore.InsertKey: return "插钥匙";
                case Chore.Master: return "开主控";
                case Chore.FuelPump: return "开燃油泵";
                case Chore.StartEngine: return "启动柴油机";
                case Chore.CloseDoors: return "关车门";
                case Chore.SetForward: return "换向到前进";
                case Chore.ReleaseParking: return "缓解停放制动";
                case Chore.ReleaseIndependent: return "缓解独立制动";
                case Chore.ReleaseBrake: return "缓解自动制动";
                case Chore.EngageAuto: return "启用自动运行";
                default: return "停稳后施加停放制动";
            }
        }

        public readonly DrivingAssist Assist = new DrivingAssist();
        public DriveMode Mode
        {
            get => Assist.mode;
            set
            {
                if (Assist.mode == value && !Assist.suspended) return;
                if (Assist.mode == DriveMode.Auto && value != DriveMode.Auto && ato != null && ato.Active) ato.TakeOver();
                Assist.mode = value; Assist.suspended = false; ran = false;
                if (Persist) { PlayerPrefs.SetInt(ModeKey, (int)value); PlayerPrefs.Save(); }
                Say(true, Names[(int)value] + (value == DriveMode.Hardcore ? "：全靠你了" : "已开启"));
            }
        }
        public bool Suspended => Assist.suspended;
        public void Resume() { Assist.suspended = false; ran = false; Say(true, "好的，交给我们"); }
        public string LastNotice { get; private set; } = "";
        public static bool? PersistOverride;                       // tests keep the player's own settings untouched
        static bool Persist => PersistOverride ?? !Application.isBatchMode;

        CabEngineState facade; CabSimulationDriver driver; CabAtoResearchDriver ato;
        CabStartupControls[] cabs; bool ran;                       // ran: the automatic run was seen active
        float hintRest; readonly Dictionary<string, float> told = new Dictionary<string, float>(); float clock, releaseWait;
        VisualElement sheet, capsule, mark; Label who, line; float shown, hold; bool fromAi;

        void OnEnable()
        {
            facade = GetComponent<CabEngineState>(); driver = GetComponent<CabSimulationDriver>(); ato = GetComponent<CabAtoResearchDriver>();
            if (Persist)
            {
                Assist.mode = (DriveMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, 3);
                var saved = PlayerPrefs.GetString(HabitKey, ""); if (saved.Length > 0) Assist.habits = JsonUtility.FromJson<DrivingHabits>(saved) ?? new DrivingHabits();
            }
            Assist.Learned += OnLearned; Assist.Vetoed += OnVetoed; Assist.PlayerDid += OnPlayerDid;
            CabManualControlIntent.Requested += OnManual;
        }
        void OnDisable()
        {
            Assist.Learned -= OnLearned; Assist.Vetoed -= OnVetoed; Assist.PlayerDid -= OnPlayerDid;
            CabManualControlIntent.Requested -= OnManual; sheet?.Clear(); sheet = null;
        }
        void OnLearned(Chore c) => Say(false, "记住了：" + Job(c) + "，以后我们来");
        void OnVetoed(Chore c) => Say(false, Job(c) + "：好，这次听你的");
        void OnPlayerDid(Chore c) => Save();
        void Save() { if (Persist) { PlayerPrefs.SetString(HabitKey, JsonUtility.ToJson(Assist.habits)); PlayerPrefs.Save(); } }
        public void Forget() { Assist.habits = new DrivingHabits(); Save(); Say(false, "忘掉了，从头认识你"); }

        public string LearnedList()
        {
            var list = new List<string>();
            foreach (Chore c in System.Enum.GetValues(typeof(Chore))) if (Assist.IsLearned(c)) list.Add(Job(c));
            return list.Count == 0 ? "还在认识你的习惯。" : "老鼠已经接手：" + string.Join("、", list);
        }

        void OnManual(CabEngineState owner)
        {
            if (owner != facade || Assist.mode != DriveMode.Auto || Assist.suspended) return;
            Assist.suspended = true; ran = false; Say(true, "你接手了。需要时在「驾驶模式」里交还给我们");
        }

        CabStartupControls Cab(bool keyed)
        {
            if (cabs == null || cabs.Length == 0) cabs = FindObjectsByType<CabStartupControls>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            CabStartupControls head = null;
            foreach (var c in cabs) { if (c == null) continue; if (c.KeyInserted) return c; var root = c.transform.root.name; if (!root.StartsWith("Car2") && root != "Car3_Tail") head = c; }
            return keyed ? null : head != null ? head : cabs.Length > 0 ? cabs[0] : null;
        }

        // in the tail cab, forward for the driver is the model's reverse
        ReverserPosition CabForward => facade.DrivingEnd == 3 ? ReverserPosition.Reverse : ReverserPosition.Forward;

        public CabSnapshot Read()
        {
            var cab = Cab(true); var hud = AtoHud.Instance;
            return new CabSnapshot
            {
                key = cab != null, master = cab != null && cab.MasterEnabled, pump = facade.FuelPumpOn, started = facade.IsEngineStarted, running = facade.IsEngineRunning,
                forward = facade.Reverser == CabForward, noAuto = facade.DrivingEnd == 3, reverserSet = facade.Reverser != ReverserPosition.Neutral, parking = driver.ParkingBrake,
                doorsOpen = CabDoorInterlock.AnySideDoorOpen, autoActive = ato != null && ato.Active,
                speedKmh = Mathf.Abs(facade.CurrentSpeedKmh), limitKmh = hud != null ? hud.speedLimitKmh : 0f,
                pipeKpa = facade.BrakePipeKpa, mainKpa = facade.MainReservoirKpa, cylinderKpa = facade.BrakeCylinderKpa, independent = facade.IndependentBrakeNotch,
                throttle = facade.ThrottleNotch, brake = (int)facade.BrakePos
            };
        }

        bool Do(Chore c)
        {
            var cab = Cab(c != Chore.InsertKey);
            switch (c)
            {
                case Chore.SafeBrake: facade.SetBrakeNotch(BrakeNotch.Common); return true;
                case Chore.CutPower: return facade.SetThrottle(0);
                case Chore.InsertKey: return cab != null && cab.InsertKey();
                case Chore.Master: return cab != null && cab.SetMaster(true);
                case Chore.FuelPump: return cab != null && cab.SetFuelPump(true);
                case Chore.StartEngine: return cab != null && cab.TryStartEngine();
                case Chore.CloseDoors: CabDoorInterlock.CloseAll(); return true;
                case Chore.SetForward: return facade.SetReverser(CabForward);
                case Chore.ReleaseParking: driver.ParkingBrake = false; return true;
                case Chore.ReleaseIndependent: facade.SetIndependentBrake(0f); return true;
                case Chore.ReleaseBrake: facade.SetBrakeNotch(BrakeNotch.Run); return true;
                case Chore.EngageAuto: return ato != null && ato.Engage();
                default: driver.ParkingBrake = true; return true;
            }
        }

        void Update()
        {
            if (!driver.SimulationPaused) Tick(Time.deltaTime);
            Show(Time.unscaledDeltaTime);
        }

        public void Tick(float dt)
        {
            if (ato == null) ato = GetComponent<CabAtoResearchDriver>();
            clock += dt; if (Assist.mode == DriveMode.Hardcore) return;
            var s = Read();
            if (Assist.mode == DriveMode.Auto && !Assist.suspended)
            {
                if (s.autoActive) ran = true;
                else if (ran) { ran = false; Assist.AutoRunEnded(); Say(true, Mathf.Abs(s.speedKmh) < .36f ? "到站停稳，运行结束" : "自动运行退出了，请接手：" + ato.Status); if (Mathf.Abs(s.speedKmh) >= .36f) Assist.suspended = true; }
            }
            var job = Assist.Tick(s, dt);
            if (job.HasValue)
            {
                bool worked = Do(job.Value); Assist.MouseDid(job.Value, worked);
                if (worked) Say(job.Value == Chore.EngageAuto, job.Value == Chore.EngageAuto ? "自动运行已接管" : "已" + Job(job.Value));
                else Once("fail" + job.Value, false, Job(job.Value) + "没做成：" + facade.LastProcedureWarning);
            }
            if (Assist.mode == DriveMode.Assist || Assist.mode == DriveMode.Learn) Remind(s, dt);
        }

        // 岁月 speaks up about what is coming; she never touches the controls herself
        void Remind(in CabSnapshot s, float dt)
        {
            hintRest -= dt; var hud = AtoHud.Instance;
            releaseWait = s.running && s.forward && !s.parking && s.brake >= 2 && s.speedKmh < .36f ? releaseWait + dt : 0f;
            if (hintRest > 0f) return;
            if (s.limitKmh > 0f && s.speedKmh > s.limitKmh + 1f) Once("over", true, "超速了，限速 " + Mathf.RoundToInt(s.limitKmh) + "，收一收牵引");
            else if (s.speedKmh > 8f && facade.DistanceToNextStation > 0f && s.throttle > 0 && facade.DistanceToNextStation < Mathf.Pow(s.speedKmh / 3.6f, 2f) / .8f + 80f) Once("stop", true, "还有 " + Mathf.RoundToInt(facade.DistanceToNextStation) + " 米进站，该制动了");
            else if (s.speedKmh > 8f && hud != null && !string.IsNullOrEmpty(hud.nextLimit) && NextIsNear(hud.nextLimit)) Once("limit" + hud.nextLimit.Split('·')[0], true, hud.nextLimit);
            else if (releaseWait > 8f && s.throttle == 0 && !Assist.Finished) Once("release", true, "要起步的话，先缓解自动制动");
        }
        // "下一限速 36 · 180 m": worth saying inside 250 m
        static bool NextIsNear(string text)
        {
            int dot = text.IndexOf('·'); if (dot < 0 || !text.EndsWith(" m")) return false;
            var number = text.Substring(dot + 1).Replace("m", "").Replace(",", "").Trim();
            return float.TryParse(number, out var metres) && metres < 250f;
        }

        void Once(string key, bool ai, string text)
        {
            if (told.TryGetValue(key, out var at) && clock - at < 40f) return;
            told[key] = clock; hintRest = 5f; Say(ai, text);
        }

        void Say(bool ai, string text) { fromAi = ai; LastNotice = (ai ? "岁月 · " : "老鼠 · ") + text; hold = 4.5f; }

        void Show(float dt)
        {
            if (!Application.isPlaying || hold <= 0f && shown <= 0f) return;
            if (sheet == null || sheet.panel == null)
            {
                sheet = InteractLayer.Sheet("drivemode", InteractLayer.Hud); sheet.Clear(); sheet.style.alignItems = Align.Center; sheet.style.justifyContent = Justify.FlexEnd;
                capsule = InteractGlass.Dress(T.Row(), 30f, 1.5f); capsule.style.height = 60f; capsule.style.alignItems = Align.Center; capsule.style.marginBottom = 34f; capsule.style.paddingLeft = 8f; capsule.style.paddingRight = 28f; capsule.style.flexShrink = 0; sheet.Add(capsule);
                mark = T.Box(); mark.style.width = 44f; mark.style.height = 44f; T.Round(mark, 22f); mark.style.alignItems = Align.Center; mark.style.justifyContent = Justify.Center; mark.style.marginRight = 14f; capsule.Add(mark);
                who = T.Label("", T.Body + 2, T.Edge, true); who.style.unityTextOutlineWidth = 0f; who.style.textShadow = new TextShadow(); mark.Add(who);
                line = T.Label("", T.Body + 2, T.Text, true); capsule.Add(line);
            }
            hold -= dt; shown = Mathf.MoveTowards(shown, hold > 0f ? 1f : 0f, dt * 3.5f);
            who.text = fromAi ? "岁" : "鼠"; mark.style.backgroundColor = fromAi ? T.Accent : new Color(1f, .78f, .36f, 1f);
            line.text = LastNotice.Length > 5 ? LastNotice.Substring(5) : LastNotice;
            sheet.style.display = shown > .001f ? DisplayStyle.Flex : DisplayStyle.None;
            capsule.style.opacity = shown; capsule.style.translate = new Translate(0f, (1f - InteractEase.Back(shown)) * 40f);
        }

        // review captures
        public void Preview(bool ai, string text) { Say(ai, text); shown = 1f; Show(0f); }
    }
}
