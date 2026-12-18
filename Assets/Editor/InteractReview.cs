using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

// The 3D interaction UI over the real scene at noon, captured in play mode (the scene is not saved).
// Batch, WITHOUT -quit: -executeMethod InteractReview.Run     Output: tools/ato_track/review/interact/
[InitializeOnLoad]
public static class InteractReview
{
    const string Key = "InteractReview.Pending";
    // INTERACT_OUT redirects the pictures, so a before/after pair does not overwrite the kept set
    static readonly string Dir = Environment.GetEnvironmentVariable("INTERACT_OUT") ?? "tools/ato_track/review/interact";
    const int W = 1920, H = 1080, Settle = 24;

    static double deadline; static int stage, frame, shot; static bool prepared;
    static Camera cam; static RenderTexture view, panel; static VisualElement backdrop;
    static List<(string name, Action set)> shots;
    static readonly List<GameObject> temporary = new List<GameObject>();
    static Texture2D thumbnail;
    static Transform body;
    // positions below are written in the vehicle frame (nose towards -Z); in play mode the vehicle sits somewhere along the line
    static Vector3 V(Vector3 p) => body != null ? body.TransformPoint(p) : p;

    static InteractReview() { if (SessionState.GetBool(Key, false)) Start(); }

    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Start();
        EditorApplication.isPlaying = true;
    }

    static void Start()
    {
        stage = 0; frame = 0; shot = 0; prepared = false;
        deadline = EditorApplication.timeSinceStartup + 420.0;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("interaction review timed out at shot " + shot);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            EditorApplication.QueuePlayerLoopUpdate();
            if (Time.frameCount - frame < Settle) return;
            frame = Time.frameCount;
            if (stage == 0) { if (Time.frameCount < 40) return; Prepare(); stage = 1; return; }
            if (stage == 1)
            {
                if (shot >= shots.Count) { Debug.Log("INTERACT_REVIEW done " + shots.Count); Finish(0); return; }
                Reset(); Daylight(); shots[shot].set(); cam.Render(); stage = 2; return;
            }
            if (stage == 2)
            {
                shots[shot].set(); cam.Render(); stage = 3; return;        // second pass: layout sizes are known now; the panel repaints before the capture
            }
            Capture(shots[shot].name); shot++; stage = 1;
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    static void Finish(int code)
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.isPlaying = false; EditorApplication.Exit(code);
    }

    static void Prepare()
    {
        cam = Camera.main; InteractEase.Instant = true;
        foreach (var v in Object.FindObjectsByType<AtoCameraViews>(FindObjectsSortMode.None)) v.enabled = false;
        var motion = Object.FindAnyObjectByType<CabRailMotion>(); body = motion != null ? motion.Vehicle : null;
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f; AtoRenderQualityAccess.Set(true);
        Debug.Log("INTERACT_REVIEW vehicle at " + (body != null ? body.position.ToString("F2") + " rot " + body.eulerAngles.ToString("F1") : "none"));
        Daylight();

        view = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; view.Create(); cam.targetTexture = view;
        panel = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); panel.Create();
        var document = InteractLayer.Instance.Document; var settings = document.panelSettings;
        settings.targetTexture = panel; settings.clearColor = true; settings.colorClearValue = Color.black;
        backdrop = InteractTheme.Fill(); backdrop.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(view)); document.rootVisualElement.Insert(0, backdrop);

        // the layers are driven by hand here, so nothing else may move or clear them
        foreach (var c in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (c is HoloAction || c is CabHatch || c is CabHandbrakePrompt || c is CabContextInteraction || c is MouseToyInput || c is MouseToyUI || c is AtoHud || c is StopMarker || c is HoloLabelCursor || c is HoloCrosshair || c is CabCharacterSwitch) c.enabled = false;
        Physics.SyncTransforms();
        shots = Shots(); prepared = true;
        var only = Environment.GetEnvironmentVariable("INTERACT_ONLY");      // e.g. "15_,27_": just those pictures
        if (!string.IsNullOrEmpty(only)) shots = shots.Where(s => only.Split(',').Any(k => s.name.Contains(k))).ToList();
        cam.enabled = false;                                   // rendered by hand only, so no runtime camera script gets between pose and picture
    }

    static void Daylight()
    {
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        day.UseSkyInstance(); day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true);
        lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetCabPreset(0); day.SetHour(12f);
    }

    static DriveGuideView guideView;
    // the driving guide over a given view, at the step a made-up cab calls for
    static void Guided(CabSnapshot s, float distance, AtoHud.HudMode mode, float main = 0f, float pipe = 0f, DriveTutor tutor = null)
    {
        tutor ??= new DriveTutor(); var t = new TutorSnapshot { cab = s, distance = distance }; var step = tutor.Tick(t);
        var hud = Hud(); hud.step = ""; hud.markerTarget = null; hud.objectiveTitle = ""; hud.objectiveText = ""; hud.speedLimitKmh = s.limitKmh;
        var part = DriveGuideView.Waiting(step, s) ? null : DriveGuideView.Part(step, 1, cam.transform.position);
        var info = new DriveGuideView.Info { part = part, key = "[E]", turn = mode == AtoHud.HudMode.Walking ? "按住右键看过去" : "按 Ctrl 开准星看过去", mainKpa = main, pipeKpa = pipe };
        if (part is CabHandbrakePrompt brake && brake.action != null) info.hand = brake.action.direction == HoloDirection.RotateBack ? InteractGesture.RotateBack : InteractGesture.Rotate;
        guideView = new DriveGuideView(); guideView.Show(cam, tutor, t, info, 0f); hud.Refresh(cam, mode); guideView.Show(cam, tutor, t, info, 0f);
        Debug.Log("INTERACT_REVIEW guide " + step + " part " + (part != null ? part.name : "none"));
    }

    static void Reset()
    {
        guideView?.Clear(); guideView = null;
        foreach (var c in backdrop.parent.Children().ToList()) if (c != backdrop) c.Clear();
        ChoiceCard.Dismiss();
        foreach (var c in Object.FindObjectsByType<CabContextInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(CabContextInteraction).GetField("settings", hidden).SetValue(c, false); c.CloseEquipmentInfo(); typeof(CabContextInteraction).GetMethod("ClearPages", hidden).Invoke(c, null);
        }
        var sim = Object.FindAnyObjectByType<CabSimulationDriver>(); if (sim != null) { sim.ReviewPanelVisible = false; sim.ReviewPanel(); }
        foreach (var h in Object.FindObjectsByType<CabHatch>(FindObjectsSortMode.None)) h.Pose(false);
        foreach (var t in Object.FindObjectsByType<MouseToyUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.ClearPreview();
        foreach (var h in Object.FindObjectsByType<AtoHud>(FindObjectsInactive.Include, FindObjectsSortMode.None)) h.ClearPreview();
        foreach (var a in Actions()) a.ClearPreview();
        foreach (var c in Object.FindObjectsByType<HoloLabelCursor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.ClearPreview();
        foreach (var c in Object.FindObjectsByType<HoloCrosshair>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.ClearPreview();
        foreach (var g in temporary) if (g != null) Object.Destroy(g); temporary.Clear();
        foreach (var n in new[] { "StopMarker_Track", "StopMarker_Point" }) { var o = GameObject.Find(n); if (o != null) o.SetActive(false); }
    }

    static void Look(Vector3 from, Vector3 to, float fov) => World(V(from), V(to), fov);
    static void World(Vector3 from, Vector3 to, float fov) { cam.transform.position = from; cam.transform.rotation = Quaternion.LookRotation(to - from, body != null ? body.up : Vector3.up); cam.fieldOfView = fov; }

    static HoloAction[] Actions() => Object.FindObjectsByType<HoloAction>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    static HoloAction Action(string word) => Actions().Where(a => a.word == word).OrderBy(a => a.transform.position.z).ThenByDescending(a => a.transform.position.x).FirstOrDefault();
    static MouseGrip Grip(string word, Vector3 near) => MouseGrip.All.Where(g => g != null && g.word == word).OrderBy(g => Vector3.Distance(g.Anchor, V(near))).FirstOrDefault();

    static HoloAction Temporary(Vector3 at, string word, HoloDirection direction, HoloHand hand, float hold = 0f, float limit = 0f)
    {
        var go = new GameObject("Review_Action"); go.transform.position = V(at); temporary.Add(go);
        var a = go.AddComponent<HoloAction>(); a.enabled = false; a.word = word; a.direction = direction; a.hand = hand; a.holdSeconds = hold; a.timeLimit = limit; return a;
    }

    static AtoHud Hud()
    {
        var h = Object.FindAnyObjectByType<AtoHud>(FindObjectsInactive.Include);
        if (h == null) h = new GameObject("Ato_Hud_Review").AddComponent<AtoHud>();
        h.enabled = false; return h;
    }

    static void Toy(string name, string word, Vector3 near, Vector3 from, Vector3 look, float fov, float amount)
    {
        Look(from, look, fov);
        var grip = Grip(word, near); if (grip == null) { Debug.LogError("INTERACT_REVIEW grip missing " + word + " for " + name); return; }
        Object.FindAnyObjectByType<MouseToyUI>(FindObjectsInactive.Include).Preview(cam, grip, amount);
    }

    static List<(string, Action)> Shots()
    {
        var list = new List<(string, Action)>();
        void Prompt(string name, string word, float fov, float amount)
        {
            list.Add((name, () =>
            {
                var a = Action(word); if (a == null) { Debug.LogError("INTERACT_REVIEW action missing " + word); return; }
                var at = body != null ? body.InverseTransformPoint(a.transform.position) : a.transform.position; float side = at.z < 8 ? 1f : -1f; bool end = word == "呼叫乘务";
                Look(end ? new Vector3(.20f, at.y + .22f, at.z + side * .55f) : new Vector3(-.05f, at.y + .22f, at.z + side * 1.05f), at + Vector3.down * .08f, fov);
                a.PreviewOpen(cam, amount);
            }));
        }
        Prompt("01_prompt_door", "推门", 58, .55f);
        Prompt("02_prompt_luggage", "行李", 58, .4f);
        Prompt("03_prompt_hold_timer", "呼叫乘务", 55, .65f);

        list.Add(("04_prompt_two_hands", () =>
        {
            // demonstration of the two-hand and rotate prompts; no scene object asks for them yet
            Look(new Vector3(.45f, 1.38f, 1.55f), new Vector3(.55f, .98f, .15f), 62);
            Temporary(new Vector3(.82f, 1.02f, .22f), "扶住盖板", HoloDirection.None, HoloHand.Left, 1.2f).PreviewOpen(cam, .5f);
            Temporary(new Vector3(.30f, .98f, .22f), "拧开阀门", HoloDirection.Rotate, HoloHand.Right, 0f, 5f).PreviewOpen(cam, .35f);
        }));

        list.Add(("05_toy_ladder", () => Toy("ladder", "升降", new Vector3(-.32f, .62f, .05f), new Vector3(-1.05f, .98f, .86f), new Vector3(-.40f, .38f, .05f), 55, .62f)));
        list.Add(("06_toy_mouse_door", () => Toy("door", "鼠门", new Vector3(-.62f, .15f, 2.1f), new Vector3(-.30f, .50f, 2.62f), new Vector3(-.58f, .17f, 2.07f), 55, .45f)));
        list.Add(("07_toy_wheel", () => Toy("wheel", "跑轮", new Vector3(.9f, .23f, 39.6f), new Vector3(.20f, .82f, 38.70f), new Vector3(1.05f, .18f, 39.50f), 56, .5f)));

        list.Add(("08_cab_hover", () =>
        {
            Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.58f, 1.02f, -.5f), 62);
            var cursor = Object.FindAnyObjectByType<HoloLabelCursor>(FindObjectsInactive.Include);
            var targets = Object.FindObjectsByType<HoloLabelTarget>(FindObjectsSortMode.None);
            var target = targets.Where(t => t.label == "司控器").Concat(targets.Where(t => t.label == "制动阀")).FirstOrDefault();
            if (cursor == null || target == null) { Debug.LogError("INTERACT_REVIEW hover target missing"); return; }
            var col = target.GetComponentInChildren<Collider>(); var world = col != null ? col.bounds.center : target.transform.position;
            var at = body != null ? body.InverseTransformPoint(world) : world;
            Look(new Vector3(.65f, 1.38f, .78f), Vector3.Lerp(at, new Vector3(.58f, 1.05f, -.5f), .5f), 62);
            cursor.Preview(cam, target);
        }));

        void Drive(string name, Vector3 from, Vector3 look, float fov)
        {
            list.Add((name, () =>
            {
                Look(from, look, fov);
                var state = Object.FindAnyObjectByType<CabEngineState>(); var motion = Object.FindAnyObjectByType<CabRailMotion>();
                state.DistanceToNextStation = 140f; state.NextStationName = "雾峰村"; state.CurrentSpeedKmh = 38f;
                var hud = Hud(); hud.markerTarget = null; hud.objectiveTitle = "在停车点停稳"; hud.objectiveText = ""; hud.step = ""; hud.speedLimitKmh = 65f; hud.nextLimit = "下一限速 36 · 210 m";
                hud.Refresh(cam, AtoHud.HudMode.Driving);
                var stop = hud.GetComponent<StopMarker>(); if (stop == null) stop = hud.gameObject.AddComponent<StopMarker>(); stop.enabled = false;
                stop.Draw(motion != null ? motion.Station : 0, 140f, cam);
            }));
        }
        Drive("09_drive_cab", new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.12f, -3f), 62);
        Drive("10_drive_stop_marker_outside", new Vector3(3.2f, 4.6f, -3f), new Vector3(0f, -.6f, -60f), 52);

        list.Add(("11_walk_compass_marker", () =>
        {
            Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.25f, 1.28f, 3f), 66);
            var hud = Hud(); var holo = Object.FindAnyObjectByType<SaloonHoloPanel>();
            var panels = Object.FindObjectsByType<SaloonHoloPanel>(FindObjectsSortMode.None).OrderBy(p => p.transform.position.z).ToArray();
            hud.markerTarget = panels.Length > 0 ? panels[0].transform : null; hud.objectiveTitle = "调整客舱灯光"; hud.objectiveText = "走到端门旁的墙面开关处"; hud.step = "";
            hud.Refresh(cam, AtoHud.HudMode.Walking);
        }));
        list.Add(("12_tutorial_edge_marker", () =>
        {
            Look(new Vector3(0f, 1.42f, 12f), new Vector3(1.4f, 1.15f, 14.5f), 66);
            var hud = Hud(); var panels = Object.FindObjectsByType<SaloonHoloPanel>(FindObjectsSortMode.None).OrderBy(p => p.transform.position.z).ToArray();
            hud.markerTarget = panels.Length > 0 ? panels[0].transform : null; hud.step = "按住右键，环顾车厢"; hud.stepNote = "松开后指针回到画面里";
            hud.Refresh(cam, AtoHud.HudMode.Walking);
        }));

        list.Add(("13_choice_card", () =>
        {
            Look(new Vector3(-.05f, 1.30f, 6.6f), new Vector3(.35f, 1.05f, 9.4f), 55);
            ChoiceCard.FlagReader = flag => false;
            var card = ChoiceCard.Show("岁月（样例对白）", new[]
            {
                new ChoiceOption { id = "sample.comfort", word = "安慰" },
                new ChoiceOption { id = "sample.ask", word = "追问" },
                new ChoiceOption { id = "sample.silent", word = "沉默" },
                new ChoiceOption { id = "sample.confess", word = "坦白", flag = "sample_letter", lockReason = "需要：读过那封信" },
            }, 6f, null);
            card.Hover(1); card.SetRemaining(.62f); card.enabled = false;
        }));

        list.Add(("14_flow_chart", () =>
        {
            var data = new FlowChartData { chapter = "样例章节 · 进站之前", subtitle = "示例数据，只用来确认版式" };
            data.Add("start", "发车", FlowNodeKind.Start, 0, 0f);
            data.Add("check", "检查车门", FlowNodeKind.Action, 1, 0f, "start");
            data.Add("lamp", "打开客舱灯", FlowNodeKind.Action, 2, -1.4f, "check");
            data.Add("talk", "与岁月交谈", FlowNodeKind.Decision, 2, .6f, "check");
            data.Add("comfort", "安慰", FlowNodeKind.Action, 3, -.2f, "talk");
            data.Add("ask", "追问", FlowNodeKind.Action, 3, .9f, "talk");
            data.Add("letter", "读那封信", FlowNodeKind.Action, 3, 2.1f, "talk").requires = "检修盖板";
            data.Add("end_a", "准点进站", FlowNodeKind.Ending, 4, -.7f, "lamp", "comfort").thumbnail = thumbnail;
            data.Add("end_b", "留在车上", FlowNodeKind.Ending, 4, 1.7f, "ask", "letter");
            var done = new HashSet<string> { "check", "lamp", "talk", "comfort", "end_a" };
            FlowChartView.Show(data.Apply(done.Contains));
        }));
        // the movements side by side, to check no two can be mistaken for each other
        void Row(string name, bool wrong, params (string word, HoloDirection way)[] items)
        {
            list.Add((name, () =>
            {
                Look(new Vector3(.45f, 1.45f, 1.75f), new Vector3(.45f, 1.02f, .1f), 62);
                for (int i = 0; i < items.Length; i++)
                {
                    var ray = cam.ViewportPointToRay(new Vector3(.17f + .23f * i, i % 2 == 0 ? .62f : .38f, 0f));
                    var a = Temporary(Vector3.zero, items[i].word, items[i].way, HoloHand.Either); a.transform.position = ray.GetPoint(1.1f);
                    a.PreviewOpen(cam, .4f, wrong);
                }
            }));
        }
        Row("15_moves_drag", false, ("推开", HoloDirection.Right), ("提起", HoloDirection.Up), ("拉下", HoloDirection.Down), ("合上", HoloDirection.Left));
        // the drag at four moments, for judging the movement
        list.Add(("35_drag_stages", () =>
        {
            Look(new Vector3(.45f, 1.45f, 1.75f), new Vector3(.45f, 1.02f, .1f), 62);
            float[] amounts = { .04f, .36f, .68f, .97f };
            for (int i = 0; i < amounts.Length; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(.14f + .22f * i, .56f, 0f));
                var a = Temporary(Vector3.zero, "拉下", HoloDirection.Down, HoloHand.Either); a.transform.position = ray.GetPoint(1.1f);
                a.PreviewOpen(cam, amounts[i]);
            }
        }));
        // the shaped prompts: lever, slide, knob, hand wheel, button
        list.Add(("36_shapes", () =>
        {
            Look(new Vector3(.45f, 1.45f, 1.75f), new Vector3(.45f, 1.02f, .1f), 62);
            var items = new[] { ("拉下手柄", HoloDirection.Down, .12f, .12f, .66f), ("推上闸杆", HoloDirection.Up, .55f, .37f, .46f), ("拉开盖板", HoloDirection.Right, .4f, .62f, .70f),
                                ("拧紧旋钮", HoloDirection.Rotate, .35f, .12f, .28f), ("施加手刹", HoloDirection.Rotate, .5f, .40f, .24f), ("按钮", HoloDirection.None, 0f, .66f, .34f) };
            foreach (var (word, way, amount, x, y) in items)
            {
                var ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
                var a = Temporary(Vector3.zero, word, way, HoloHand.Either); a.transform.position = ray.GetPoint(1.1f); a.PreviewOpen(cam, amount);
            }
        }));
        // a combined action at each of its steps
        list.Add(("38_combo", () =>
        {
            Look(new Vector3(.45f, 1.45f, 1.75f), new Vector3(.45f, 1.02f, .1f), 62);
            var items = new[] { ("推门", 0, .14f, .60f), ("推门", 1, .62f, .64f), ("行李", 0, .14f, .28f), ("行李", 1, .62f, .30f) };
            foreach (var (word, at, x, y) in items)
            {
                var ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
                var a = Temporary(Vector3.zero, word, HoloDirection.None, HoloHand.Either); a.transform.position = ray.GetPoint(1.1f); a.PreviewOpen(cam, .4f, false, at);
            }
        }));
        // the driving controls as lever and wheel
        foreach (var which in new[] { CabDrivingAction.AutomaticBrake, CabDrivingAction.Throttle })
        {
            var kind = which;
            list.Add(("37_control_" + kind, () =>
            {
                var target = Object.FindObjectsByType<CabDrivingTarget>(FindObjectsSortMode.None).Where(d => d.Action == kind).OrderBy(d => d.transform.position.z).First();
                var at = target.GetComponentInChildren<Collider>().bounds.center;
                Look(new Vector3(.55f, 1.42f, .95f), body != null ? body.InverseTransformPoint(at) + new Vector3(0f, .05f, 0f) : at, 55);
                var widget = new CabControlWidget(); widget.Show(cam, target, Object.FindAnyObjectByType<CabEngineState>(), at, null, "[鼠标左键] 增加一档", 0f);
            }));
        }
        Row("16_moves_rotate", false, ("拧紧", HoloDirection.Rotate), ("拧松", HoloDirection.RotateBack), ("按钮", HoloDirection.None));
        Row("17_moves_wrong_way", true, ("推开", HoloDirection.Right), ("拧紧", HoloDirection.Rotate), ("拧松", HoloDirection.RotateBack));

        list.Add(("18_handbrake", () =>
        {
            var link = Object.FindObjectsByType<CabHandbrakePrompt>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.z).First();
            Look(new Vector3(.66f, 1.30f, .50f), new Vector3(.99f, .74f, .75f), 55);
            link.action.PreviewOpen(cam, .45f);
        }));
        void Hatch(string name, string pivot, bool open, int step, Vector3 from, Vector3 look, float fov)
        {
            list.Add((name, () =>
            {
                var hatch = Object.FindObjectsByType<CabHatch>(FindObjectsSortMode.None).Where(h => h.name == pivot).OrderBy(h => h.transform.position.z).First();
                hatch.Pose(open); Physics.SyncTransforms(); Look(from, look, fov);
                var s = hatch.steps[step]; hatch.action.word = s.word; hatch.action.direction = s.gesture; hatch.action.PreviewOpen(cam, .3f);
            }));
        }
        var cabinetEye = new Vector3(-1.30f, 1.36f, .86f); var cabinetLook = new Vector3(-1.10f, .55f, 1.60f);
        Hatch("19_cabinet_closed", "Hatch_Cabinet", false, 0, cabinetEye, cabinetLook, 55);
        Hatch("20_cabinet_open", "Hatch_Cabinet", true, 1, cabinetEye, cabinetLook, 55);
        var serviceEye = new Vector3(.84f, 1.10f, .28f); var serviceLook = new Vector3(1.00f, .36f, .66f);
        Hatch("21_service_latch", "Hatch_Service", false, 0, serviceEye, serviceLook, 52);
        Hatch("22_service_open", "Hatch_Service", true, 2, serviceEye, serviceLook, 52);

        list.Add(("23_context_card", () =>
        {
            Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.05f, -.6f), 62);
            var card = new CabContextCard();
            card.Feedback("操作已提交");
            card.Show(cam, V(new Vector3(.45f, .98f, -.35f)), "停放电源 · 钥匙", new List<CabContextCard.Item>
            { new CabContextCard.Item { label = "开启主控" }, new CabContextCard.Item { label = "拔出钥匙", hold = true, reason = "先关闭主控" } }, 0, .5f, "E", null);
        }));
        list.Add(("24_saloon_panel", () =>
        {
            var p = Object.FindObjectsByType<SaloonHoloPanel>(FindObjectsSortMode.None).OrderBy(x => x.transform.position.z).First();
            var face = p.wallMounted ? p.wallFacing.normalized : Vector3.forward;
            World(p.transform.position + face * 1.0f + Vector3.up * .05f, p.transform.position, 52); p.PreviewOpen(cam);
        }));
        // settings, equipment page and the test panels (once IMGUI boxes)
        void Pages(string name, Action open)
        {
            list.Add((name, () =>
            {
                Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.10f, -2f), 62);
                open(); InteractPanel.SettleAll();
            }));
        }
        void Unfold(object owner)
        {
            if (owner == null) return;
            var f = owner.GetType().GetField("panel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            owner.GetType().GetMethod("ReviewPanel").Invoke(owner, null);
            if (f.GetValue(owner) is InteractPanel p) p.Open = true;
        }
        for (int tab = 0; tab < 4; tab++)
        {
            int page = tab;
            Pages("25_settings_" + new[] { "controls", "quality", "sound", "help" }[page], () =>
            {
                var c = Context(); c.OpenSettings();
                typeof(CabContextInteraction).GetField("settingsTab", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(c, page);
                typeof(CabContextInteraction).GetField("firstVisit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(c, false);
                c.Pages();
            });
        }
        Pages("26_equipment", () => { var c = Context(); c.ShowEquipmentInfo(Object.FindObjectsByType<CabSafetyEquipment>(FindObjectsSortMode.None).OrderBy(e => e.transform.position.z).First()); c.Pages(); });
        // each drawer of the rail on its own (one opens at a time)
        void Drawer(string name, Func<object> owner)
        {
            Pages(name, () =>
            {
                Context().Pages();
                var all = new object[] { Object.FindObjectsByType<CabExteriorLighting>(FindObjectsSortMode.None).OrderBy(e => e.transform.position.z).First(), Object.FindAnyObjectByType<CabInteriorLighting>(), Object.FindAnyObjectByType<CabDaylightEnvironment>() };
                foreach (var o in all) { o.GetType().GetMethod("ReviewPanel").Invoke(o, null); }
                Unfold(owner());
                var views = Object.FindAnyObjectByType<AtoCameraViews>(); if (views != null) views.ViewStrip();
            });
        }
        Drawer("27_drawer_exterior", () => Object.FindObjectsByType<CabExteriorLighting>(FindObjectsSortMode.None).OrderBy(e => e.transform.position.z).First());
        Drawer("31_drawer_weather", () => Object.FindAnyObjectByType<CabDaylightEnvironment>());
        // crosshair mode aimed at a prompt, and the stamina capsule while hurrying
        list.Add(("33_crosshair", () =>
        {
            var a = Action("推门"); var at = body != null ? body.InverseTransformPoint(a.transform.position) : a.transform.position; float side = at.z < 8 ? 1f : -1f;
            Look(new Vector3(-.05f, at.y + .22f, at.z + side * 1.05f), at, 58); a.PreviewOpen(cam, 0f);
            Cross().Preview(true);
        }));
        foreach (var (name, index) in new[] { ("70_characters_crew", 5), ("71_characters_mouse", 8) })
            list.Add((name, () =>
            {
                var views = Object.FindAnyObjectByType<AtoCameraViews>(); views.Show(index);
                if (index == 5) Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.1f, 1.28f, 3f), 72); else Look(new Vector3(-.36f, .20f, 2.56f), new Vector3(-.58f, .16f, 2.07f), 60);
                Object.FindAnyObjectByType<CabCharacterSwitch>().Preview(index); views.ViewStrip();
            }));
        list.Add(("34_stamina", () =>
        {
            Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.1f, 1.28f, 3f), 72);
            var stride = new Stride(); stride.Step(true, true, true, 0f, 0f, false); stride.Step(false, true, true, .5f, .1f, false); stride.Step(true, true, true, .6f, 0f, false); stride.Step(false, true, true, 1f, 2.6f, false);
            var hud = Hud(); hud.step = ""; hud.objectiveTitle = "调整客舱灯光"; hud.objectiveText = "走到端门旁的墙面开关处"; hud.Refresh(cam, AtoHud.HudMode.Walking); new StaminaView().Preview(stride); Cross().Preview(false);
        }));
        list.Add(("41_stamina_low", () =>
        {
            Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.1f, 1.28f, 3f), 72);
            var stride = new Stride(); stride.Step(true, true, true, 0f, 0f, false); stride.Step(false, true, true, .5f, .1f, false); stride.Step(false, true, true, 1f, 20f, false);
            var hud = Hud(); hud.step = ""; hud.objectiveTitle = "调整客舱灯光"; hud.objectiveText = "走到端门旁的墙面开关处"; hud.Refresh(cam, AtoHud.HudMode.Walking); new StaminaView().Preview(stride); Cross().Preview(false);
        }));
        // the work badge with a hand-drawn face and hunger running low, and the dialog that changes the face
        // the driving guide: at the key, away in the saloon, waiting for air, on the line, and the run finished
        var running = new CabSnapshot { key = true, master = true, pump = true, started = true, running = true, brake = 1, parking = true, limitKmh = 65f };
        list.Add(("42_guide_key", () => { Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, .90f, -.60f), 62); Guided(new CabSnapshot { parking = true, brake = 1 }, 700f, AtoHud.HudMode.Driving); }));
        list.Add(("43_guide_from_saloon", () => { Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.1f, 1.28f, 15f), 72); Guided(new CabSnapshot { parking = true, brake = 1 }, 700f, AtoHud.HudMode.Walking); }));
        list.Add(("44_guide_charging", () => { Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.05f, -.9f), 62); Guided(running, 700f, AtoHud.HudMode.Driving, 420f, 380f); }));
        list.Add(("45_guide_forward", () => { Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, .95f, -.60f), 62); var s = running; s.mainKpa = 700f; s.pipeKpa = 500f; Guided(s, 700f, AtoHud.HudMode.Driving, 700f, 500f); }));
        list.Add(("46_guide_cruise", () =>
        {
            Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.12f, -3f), 62);
            var tutor = new DriveTutor(); var s = running; s.mainKpa = 700f; s.pipeKpa = 500f; s.parking = false; s.forward = s.reverserSet = true; s.throttle = 3; s.speedKmh = 36f;
            tutor.Tick(new TutorSnapshot { cab = s, distance = 700f }); Guided(s, 340f, AtoHud.HudMode.Driving, 700f, 500f, tutor);
        }));
        list.Add(("47_guide_done", () =>
        {
            Look(new Vector3(.65f, 1.38f, .78f), new Vector3(.45f, 1.05f, -.9f), 62);
            var tutor = new DriveTutor(); var s = running; s.mainKpa = 700f; s.pipeKpa = 500f; s.parking = false; s.forward = s.reverserSet = true; s.speedKmh = 20f;
            tutor.Tick(new TutorSnapshot { cab = s, distance = 300f }); s.speedKmh = 0f; s.brake = 3; tutor.Tick(new TutorSnapshot { cab = s, distance = 5f }); Guided(new CabSnapshot { parking = true, brake = 3 }, 5f, AtoHud.HudMode.Driving, 0f, 0f, tutor);
        }));
        list.Add(("39_badge_editor", () =>
        {
            Look(new Vector3(0f, 1.42f, 9.2f), new Vector3(.1f, 1.28f, 3f), 72);
            var hud = Hud(); hud.step = ""; hud.objectiveTitle = "调整客舱灯光"; hud.objectiveText = "走到端门旁的墙面开关处"; hud.Refresh(cam, AtoHud.HudMode.Walking); hud.Badge.OpenEditor(); hud.Refresh(cam, AtoHud.HudMode.Walking);
        }));
        // the four driving modes in their drawer, and a word from the mice
        list.Add(("40_drive_modes", () =>
        {
            Look(new Vector3(-.2f, 1.45f, 1.5f), new Vector3(-.4f, 1.0f, .2f), 66);
            var director = Object.FindAnyObjectByType<CabDrivingModeDirector>(); CabDrivingModeDirector.PersistOverride = false; director.Assist.mode = DriveMode.Learn; director.Preview(false, "记住了：开燃油泵，以后我们来");
            var hud = Hud(); hud.step = ""; hud.objectiveTitle = "启动机车"; hud.objectiveText = "在配电箱前开主控"; hud.Refresh(cam, AtoHud.HudMode.Driving);
            Unfold(Object.FindObjectsByType<Component>(FindObjectsSortMode.None).FirstOrDefault(c => c.GetType().Name == "CabAtoResearchDriver"));
        }));
        Pages("28_sim_panel", () =>
        {
            var driver = Object.FindAnyObjectByType<CabSimulationDriver>(); driver.ReviewPanelVisible = true; driver.ReviewPanel();
            Unfold(Object.FindObjectsByType<Component>(FindObjectsSortMode.None).FirstOrDefault(c => c.GetType().Name == "CabAtoResearchDriver"));
        });
        // the sample chapter: its objective with the route's speed limit, and its chart part way through
        list.Add(("29_story_objective", () =>
        {
            InteractRecord.Clear(); Look(new Vector3(-.2f, 1.45f, .65f), new Vector3(-1.10f, .70f, 1.62f), 62);
            var hud = Hud(); var cabinet = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Hatch_Cabinet").OrderBy(t => t.position.z).First();
            hud.objectiveTitle = "打开司机室后部的配电箱"; hud.objectiveText = "样例章节 · O 看流程图"; hud.step = ""; hud.markerTarget = cabinet; hud.Refresh(cam, AtoHud.HudMode.Driving);
        }));
        list.Add(("30_story_chart", () =>
        {
            InteractRecord.Load(new[] { TrainStoryRunner.CabinetOpen, TrainStoryRunner.CabinetClose, TrainStoryRunner.Skip, TrainStoryRunner.Release, TrainStoryRunner.Rushed });
            var data = TrainStoryRunner.Chart(); foreach (var n in data.nodes) if (n.id == TrainStoryRunner.Rushed) n.thumbnail = thumbnail;
            FlowChartView.Show(data).AddAction("重新开始本章", null); InteractRecord.Clear();
        }));
        return list;
    }

    static HoloCrosshair Cross()
    {
        var c = Object.FindAnyObjectByType<HoloCrosshair>(FindObjectsInactive.Include);
        if (c == null) c = new GameObject("Review_Crosshair").AddComponent<HoloCrosshair>();
        c.enabled = false; return c;
    }

    static CabContextInteraction Context() => Object.FindAnyObjectByType<CabContextInteraction>(FindObjectsInactive.Include);

    static void Capture(string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = panel;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Dir + "/" + name + ".png", tex.EncodeToPNG());
        if (thumbnail == null)
        {
            RenderTexture.active = view;
            var small = RenderTexture.GetTemporary(480, 270, 0); Graphics.Blit(view, small); RenderTexture.active = small;
            thumbnail = new Texture2D(480, 270, TextureFormat.RGB24, false); thumbnail.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); thumbnail.Apply();
            RenderTexture.active = null; RenderTexture.ReleaseTemporary(small);
        }
        RenderTexture.active = previous; Object.Destroy(tex);
        Debug.Log("INTERACT_REVIEW shot " + name);
    }
}
