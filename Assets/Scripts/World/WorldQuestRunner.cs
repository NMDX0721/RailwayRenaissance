using System;
using System.Collections.Generic;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    // Plays the world quests in the Wufeng corridor. The quest core (WorldQuests) holds the content and the progress; this runner is
    // the scene side of it:
    //  · starts the quests of this scene the first time the player is on foot;
    //  · makes each quest's spots as interaction anchors (phone, signal lever, crossing gate, flag post, hand-over point), so the scene
    //    needs no rebuild, and shows them only while they matter;
    //  · reports what it can see for itself: pointing at a signal, the flag sweep, the train leaving one station and stopping at another;
    //  · asks the quest's choices on a choice card;
    //  · tracks the current objective on the HUD (AtoHud: objective line and the star at the screen edge), says each settled
    //    objective's line, and shows the flow chart when a quest ends.
    // Anchors themselves report through CorridorStationInteraction. Runs before it so that a press it takes is not used twice.
    [DefaultExecutionOrder(-50)]
    public sealed partial class WorldQuestRunner : MonoBehaviour
    {
        public const string SceneId = "wufeng";
        const float SweepPeriod = 1.1f, SweepLimit = 4.4f, ZoneHalf = .08f, StillSeconds = 1.5f;

        // the flag sweep is on: the interact key belongs to it
        public static bool Busy { get; private set; }
        // a frame whose interact press the runner has used
        public static int PressTakenFrame { get; private set; } = -1;

        WufengCorridorTrainBridge bridge;
        RailwayCorridorAlignment alignment;
        CabRailMotion motion;
        CabContextInteraction cabInput;
        bool started, dirty = true;
        int plannedDay = int.MinValue;
        float nextRefresh, stillFor;
        readonly Dictionary<string, CorridorInteractableAnchor> spots = new();
        readonly Dictionary<string, Transform> stopMarks = new();

        InteractPanel aimHint, toast, sweepPanel, fallbackTrack;
        float toastUntil;
        readonly Queue<(string title, string body)> toasts = new();
        string shownTitle, shownText; Transform shownMarker; bool claimed;

        WorldQuestDef sweepQuest; WorldObjectiveDef sweepObjective; float sweepTime; int sweepStartFrame;
        WorldQuestDef chartPending; float chartAt;
        static AudioClip ringClip;

        public static WorldQuestRunner Instance { get; private set; }
        // spots other systems want made the same way (the line's ticket windows, gates and timetable boards): id → (spot, shown)
        public static readonly Dictionary<string, (WorldSpotDef def, bool show)> ExtraSpots = new();
        public static void SpotsChanged() { if (Instance != null) Instance.dirty = true; }
        public static Transform Spot(string id) => Instance != null && Instance.spots.TryGetValue(id, out var a) && a != null ? a.transform : null;
        // a short note in the top-centre queue
        public static void Notice(string title, string body) { if (Instance != null) Instance.Say(title, body); }

        void Awake()
        {
            Instance = this;
            bridge = GetComponent<WufengCorridorTrainBridge>();
            if (GetComponent<WorldOperations>() == null) gameObject.AddComponent<WorldOperations>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            WorldQuests.ObjectiveSettled += OnSettled;
            WorldQuests.Completed += OnCompleted;
            WorldQuests.Changed += MarkDirty;
            CorridorStationInteraction.AnchorUsed += OnAnchorUsed;
        }

        void OnDisable()
        {
            WorldQuests.ObjectiveSettled -= OnSettled;
            WorldQuests.Completed -= OnCompleted;
            WorldQuests.Changed -= MarkDirty;
            CorridorStationInteraction.AnchorUsed -= OnAnchorUsed;
            EndSweep();
            if (waiting) EndWait();
            aimHint?.Remove(); aimHint = null;
            toast?.Remove(); toast = null;
            fallbackTrack?.Remove(); fallbackTrack = null;
            Release();
        }

        void MarkDirty() => dirty = true;

        void Update()
        {
            if (bridge == null) return;
            if (!started)
            {
                if (!bridge.IsWorldWalking) return;
                started = true;
                StartClock();
                WorldQuests.StartFor(SceneId);
                dirty = true;
            }
            // a new day (the day was closed on the sofa or the tablet): plan its quests
            int day = WorldQuests.DayReader();
            if (day != plannedDay) { plannedDay = day; WorldQuests.PlanToday(SceneId); dirty = true; }

            if (dirty || Time.unscaledTime >= nextRefresh)
            {
                dirty = false; nextRefresh = Time.unscaledTime + .5f;
                RefreshSpots();
            }

            UpdateClockPace();
            UpdateWait(Time.unscaledDeltaTime);
            UpdateSweep();
            UpdatePointing();
            UpdateTrain(Time.deltaTime);
            UpdateReach();
            UpdateChoice();
            UpdateTracking();
            UpdateToast();
            UpdateChart();
        }

        // ---------------------------------------------------------------- input
        CabContextInteraction Bound()
        {
            if (cabInput == null) cabInput = FindAnyObjectByType<CabContextInteraction>();
            return cabInput != null && cabInput.isActiveAndEnabled ? cabInput : null;
        }

        bool Pressed()
        {
            var cab = Bound();
            if (cab != null) return cab.PrimaryPressed;
            var kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
        }

        string KeyLabel() { var cab = Bound(); return cab != null ? cab.PrimaryLabel : "E"; }

        bool Free => bridge.IsWorldWalking && !bridge.IsFreeFlying && !InteractPanel.ModalShown && !ChoiceCard.Open && !FlowChartView.Open;

        // ---------------------------------------------------------------- spots
        // quests may share a spot by giving it the same id (the station's signal lever, the crossing): it shows while any of them wants it
        void RefreshSpots()
        {
            var wanted = new Dictionary<string, (WorldSpotDef def, bool show)>();
            foreach (var q in WorldQuests.ActiveQuests())
            {
                foreach (var s in q.spots)
                {
                    if (string.IsNullOrEmpty(s.id)) continue;
                    var gate = string.IsNullOrEmpty(s.showWhen) ? null : WorldQuests.Objective(q, s.showWhen);
                    bool show = gate == null || WorldQuests.Ready(q, gate);
                    wanted[s.id] = wanted.TryGetValue(s.id, out var w) ? (w.def, w.show || show) : (s, show);
                }
            }
            foreach (var kv in ExtraSpots)
                if (kv.Value.def != null && !wanted.ContainsKey(kv.Key)) wanted[kv.Key] = kv.Value;
            foreach (var s in WorldQuests.Director.waitSpots)
                if (!string.IsNullOrEmpty(s.id) && !wanted.ContainsKey(s.id)) wanted[s.id] = (s, true);
            bool changed = false;
            foreach (var kv in wanted)
            {
                spots.TryGetValue(kv.Key, out var a);
                if (a == null && kv.Value.show) { a = MakeSpot(kv.Value.def); if (a != null) { spots[kv.Key] = a; changed = true; } }
                if (a != null && a.gameObject.activeSelf != kv.Value.show) { a.gameObject.SetActive(kv.Value.show); changed = true; }
            }
            var gone = new List<string>();
            foreach (var kv in spots) if (!wanted.ContainsKey(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { if (spots[id] != null) Destroy(spots[id].gameObject); spots.Remove(id); changed = true; }
            if (changed) CorridorStationInteraction.InvalidateAnchors();
        }

        CorridorInteractableAnchor MakeSpot(WorldSpotDef s)
        {
            if (!TryPlace(s, out var pos, out var target)) return null;
            var go = new GameObject("QuestSpot_" + s.id);
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            go.transform.position = pos;
            var a = go.AddComponent<CorridorInteractableAnchor>();
            a.anchorId = s.id; a.title = s.title; a.subtitle = s.subtitle;
            a.kind = Enum.TryParse(s.kind, out CorridorAnchorKind k) ? k : CorridorAnchorKind.QuestSpot;
            a.interactRadius = s.radius > 0f ? s.radius : 2.2f;
            a.mouseFriendly = s.mouseFriendly;
            a.target = target;
            if (a.kind == CorridorAnchorKind.Telephone)
            {
                var src = go.AddComponent<AudioSource>();
                src.clip = RingClip(); src.loop = true; src.playOnAwake = true; src.spatialBlend = 1f;
                src.minDistance = 2f; src.maxDistance = 28f; src.volume = .55f; src.Play();
            }
            return a;
        }

        bool TryPlace(WorldSpotDef s, out Vector3 pos, out Component target)
        {
            pos = Vector3.zero; target = null;
            string place = s.place ?? "";
            var offset = new Vector3(s.ox, s.oy, s.oz);
            // ifmissing:<anchorId> stands in for one of the scene's own anchors, only where the scene lacks it
            if (place.StartsWith("ifmissing:", StringComparison.Ordinal))
            {
                string id = place.Substring(10);
                foreach (var a in FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (a.anchorId == id && !a.name.StartsWith("QuestSpot_", StringComparison.Ordinal)) return false;
                if (Alignment() == null) return false;
                place = "track";
            }
            if (place.StartsWith("anchor:", StringComparison.Ordinal))
            {
                string id = place.Substring(7);
                foreach (var a in FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (a.anchorId != id) continue;
                    pos = a.transform.position + a.transform.rotation * offset; return true;
                }
                // a scene built without that anchor (no walkable station house): fall back to the track place the content gives
                if (s.lateral == 0f || Alignment() == null) return false;
                place = "track";
            }
            if (Alignment() == null) return false;
            if (place.StartsWith("signal:", StringComparison.Ordinal))
            {
                double at = place.EndsWith("chashan", StringComparison.Ordinal) ? alignment.SignalChashanS : alignment.SignalWufengS;
                var near = alignment.SampleAt(at).Position;
                var sig = Nearest(FindObjectsByType<SemaphoreSignal>(FindObjectsSortMode.None), near, 80f);
                if (sig == null) return false;
                pos = sig.transform.position + sig.transform.rotation * offset; target = sig; return true;
            }
            if (place.StartsWith("gate:", StringComparison.Ordinal))
            {
                var smp = alignment.SampleAt(alignment.CrossingWufengS);
                var gates = FindObjectsByType<LevelCrossingGate>(FindObjectsSortMode.None);
                if (gates.Length == 0) return false;
                // the gate's root may sit at the scene origin with the bars placed on their own: with one gate, take it
                target = gates.Length == 1 ? gates[0] : Nearest(gates, smp.Position, float.MaxValue);
                pos = smp.Position + smp.Right * s.lateral + Vector3.up * s.height; return true;
            }
            if (place == "track")
            {
                var smp = alignment.SampleAt(s.s);
                pos = smp.Position + smp.Right * s.lateral + smp.Up * s.height; return true;
            }
            return false;
        }

        RailwayCorridorAlignment Alignment()
        {
            if (alignment == null) alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            return alignment;
        }

        static T Nearest<T>(T[] all, Vector3 to, float within) where T : Component
        {
            T best = null; float bestD = within * within;
            foreach (var c in all) { if (c == null) continue; float d = (c.transform.position - to).sqrMagnitude; if (d <= bestD) { bestD = d; best = c; } }
            return best;
        }

        // the star: the objective's marker (or key) as a spot of ours, else an anchor of the scene, else a mark at a station's stop
        Transform MarkerFor(WorldQuestDef q, WorldObjectiveDef o)
        {
            string id = string.IsNullOrEmpty(o.marker) ? o.key : o.marker;
            if (string.IsNullOrEmpty(id)) return null;
            int dot = id.LastIndexOf('.');
            string bare = dot > 0 ? id.Substring(0, dot) : id;
            foreach (var key in new[] { id, bare })
            {
                if (spots.TryGetValue(key, out var a) && a != null)
                {
                    if (a.target != null && (o.kind == WorldQuests.Kind.Point)) return a.target.transform;
                    return a.transform;
                }
            }
            if (o.kind == WorldQuests.Kind.Stop) return StopMark(o.key);
            if (o.kind == WorldQuests.Kind.Reach) return TryRange(o.key, out double a0, out double b0) ? MarkAt("reach_" + o.key, (a0 + b0) * .5, 1.5f) : null;
            if (o.kind == WorldQuests.Kind.Depart) return null;
            foreach (var a in FindObjectsByType<CorridorInteractableAnchor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (a.anchorId == id) return a.transform;
            return null;
        }

        Transform StopMark(string station) => TryStation(station, out _, out _, out double stopS) ? MarkAt("stop_" + station, stopS, 1.2f) : null;

        bool TryStation(string id, out double startS, out double endS, out double stopS)
        {
            if (Alignment() != null)
                foreach (var st in alignment.Stations)
                    if (st.stationId == id) { startS = st.startS; endS = st.endS; stopS = st.stopS; return true; }
            // the corridor's two stations, as documented in WUFENG_3D_CORRIDOR.md §2.1
            if (id == "wufeng") { startS = -55; endS = 55; stopS = 0; return true; }
            if (id == "chashan") { startS = 7955; endS = 8045; stopS = 8000; return true; }
            startS = endS = stopS = 0; return false;
        }

        // ---------------------------------------------------------------- walking to a stretch of the line
        // key "from-to" in corridor metres, e.g. "3460-3540"; on foot, within 15 m of the track
        static bool TryRange(string key, out double from, out double to)
        {
            from = to = 0; if (string.IsNullOrEmpty(key)) return false;
            int dash = key.IndexOf('-', 1);
            return dash > 0 && double.TryParse(key.Substring(0, dash), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out from)
                && double.TryParse(key.Substring(dash + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out to);
        }

        double feetS; float feetLateral; readonly List<string> reachHits = new List<string>();
        void UpdateReach()
        {
            if (!bridge.IsWorldWalking || bridge.IsFreeFlying || Alignment() == null) return;
            // every ready walking objective is checked, not just the first in the content file: two daily quests (the gully, the curve) can both want one
            reachHits.Clear(); bool projected = false;
            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Reach))
            {
                var o = hit.objective;
                if (o == null || !TryRange(o.key, out double from, out double to)) continue;
                if (!projected) { alignment.ProjectToTrack(bridge.PlayerFeetPosition, out feetS, out feetLateral, out _); projected = true; }
                if (feetS >= from && feetS <= to && Mathf.Abs(feetLateral) <= 15f && !reachHits.Contains(o.key)) reachHits.Add(o.key);
            }
            foreach (var key in reachHits) WorldQuests.Report(WorldQuests.Kind.Reach, key);
        }

        Transform MarkAt(string name, double s, float up)
        {
            if (stopMarks.TryGetValue(name, out var t) && t != null) return t;
            if (Alignment() == null) return null;
            var smp = alignment.SampleAt(s);
            var go = new GameObject("QuestMark_" + name);
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            go.transform.position = smp.Position + smp.Up * up;
            stopMarks[name] = go.transform;
            return go.transform;
        }

        // ---------------------------------------------------------------- pointing and calling
        void UpdatePointing()
        {
            WorldQuestDef q = null; WorldObjectiveDef o = null;
            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Point)) { q = hit.quest; o = hit.objective; break; }
            SemaphoreSignal signal = null; string aspect = "";
            if (o != null && Free && !Busy)
            {
                int dot = o.key.LastIndexOf('.');
                string spotId = dot > 0 ? o.key.Substring(0, dot) : o.key;
                aspect = dot > 0 ? o.key.Substring(dot + 1) : "";
                if (spots.TryGetValue(spotId, out var a) && a != null) signal = a.target as SemaphoreSignal;
            }
            var cam = Camera.main;
            bool aimed = false;
            if (signal != null && cam != null)
            {
                Vector3 lens = signal.transform.position + Vector3.up * 4.3f;
                Vector3 to = lens - cam.transform.position; float dist = to.magnitude;
                aimed = dist > 1f && dist < 90f && Vector3.Angle(cam.transform.forward, to) < Mathf.Lerp(10f, 3.5f, dist / 90f);
            }
            if (!aimed) { if (aimHint != null) { aimHint.Remove(); aimHint = null; } return; }

            if (aimHint == null || !aimHint.Alive)
            {
                aimHint = new InteractPanel(PanelDock.Center, 360f, $"[{KeyLabel()}] 指差呼称", margin: 0f).Passive().Offset(0f, 90f);
                aimHint.Text(() => "手指信号，大声确认", InteractTheme.Small);
            }
            aimHint.Refresh();
            if (!Pressed()) return;
            PressTakenFrame = Time.frameCount;
            string now = signal.IsProceed ? "clear" : "stop";
            if (now == aspect || string.IsNullOrEmpty(aspect)) WorldQuests.Report(WorldQuests.Kind.Point, o.key);
            else Say(WorldQuests.Title(q), signal.IsProceed ? "灯里：那个……信号已经开放了，应该呼「进行」。" : "灯里：那个……信号还是红的，要先扳手柄开放信号哦。");
        }

        // ---------------------------------------------------------------- the flag sweep
        void OnAnchorUsed(CorridorInteractableAnchor a)
        {
            if (Busy || a == null) return;
            if (TryWait(a)) return;
            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Timing))
            {
                if (hit.objective.key != a.anchorId) continue;
                sweepQuest = hit.quest; sweepObjective = hit.objective; sweepTime = 0f; sweepStartFrame = Time.frameCount; Busy = true;
                sweepPanel = new InteractPanel(PanelDock.BottomCenter, 520f, "举旗 · 指针走进绿区时按 " + KeyLabel(), margin: 150f).Passive();
                sweepPanel.Text(SweepBar, InteractTheme.Title, null, true);
                sweepPanel.Refresh();
                return;
            }
        }

        float SweepPos => Mathf.PingPong(sweepTime / SweepPeriod, 1f);

        string SweepBar()
        {
            const int n = 31; var c = new char[n];
            int cursor = Mathf.RoundToInt(SweepPos * (n - 1));
            float half = sweepObjective != null && sweepObjective.tolerance > 0f ? sweepObjective.tolerance : ZoneHalf;
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)(n - 1);
                c[i] = i == cursor ? '|' : Mathf.Abs(f - .5f) <= half ? '=' : '-';
            }
            return "[" + new string(c) + "]";
        }

        void UpdateSweep()
        {
            if (!Busy || sweepObjective == null) return;   // Busy also covers waiting on a bench
            // the tablet (or another dialog) is in front: hold the sweep, so a key typed there neither scores it nor lets it run out behind the overlay
            if (InteractPanel.ModalShown || ChoiceCard.Open || FlowChartView.Open) { sweepStartFrame = Time.frameCount; return; }
            sweepTime += Time.unscaledDeltaTime;
            sweepPanel?.Refresh();
            bool press = Time.frameCount != sweepStartFrame && Pressed();
            if (!press && sweepTime < SweepLimit) return;
            PressTakenFrame = Time.frameCount;
            float off = press ? Mathf.Abs(SweepPos - .5f) : 1f;
            var q = sweepQuest; var o = sweepObjective;
            EndSweep();
            if (q != null && o != null && WorldQuests.Ready(q, o)) WorldQuests.Report(WorldQuests.Kind.Timing, o.key, off);
        }

        void EndSweep()
        {
            Busy = false; sweepQuest = null; sweepObjective = null;
            sweepPanel?.Remove(); sweepPanel = null;
        }

        // ---------------------------------------------------------------- the train: leaving and stopping
        void UpdateTrain(float dt)
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (motion == null) return;
            double s = motion.Station; float speed = bridge.CurrentSpeedMps;

            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Depart))
            {
                if (!TryStation(hit.objective.key, out double a, out double b, out _)) continue;
                if (speed > .5f && (s > b + 5.0 || s < a - 5.0)) { WorldQuests.Report(WorldQuests.Kind.Depart, hit.objective.key); break; }
            }

            bool waiting = false;
            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Stop))
            {
                if (!TryStation(hit.objective.key, out double a, out double b, out double stop)) continue;
                if (s < a || s > b || speed > .15f) continue;
                waiting = true;
                stillFor += dt;
                if (stillFor >= StillSeconds)
                {
                    stillFor = 0f;
                    WorldQuests.Report(WorldQuests.Kind.Stop, hit.objective.key, (float)Math.Abs(s - stop));
                }
                break;
            }
            if (!waiting) stillFor = 0f;
        }

        // ---------------------------------------------------------------- choices
        void UpdateChoice()
        {
            if (!Free || Busy) return;
            foreach (var hit in WorldQuests.ReadyObjectives(WorldQuests.Kind.Choose))
            {
                var q = hit.quest; var o = hit.objective;
                var c = WorldQuests.Choice(q, o.key);
                if (c == null || c.options.Length == 0) { WorldQuests.Choose(q, o, -1); return; }
                var options = new List<ChoiceOption>();
                foreach (var opt in c.options) options.Add(new ChoiceOption { id = opt.id, word = opt.word });
                ChoiceCard.Show(c.speaker, options, c.seconds > 0f ? c.seconds : 12f, index => WorldQuests.Choose(q, o, index));
                return;
            }
        }

        // ---------------------------------------------------------------- tracking
        void UpdateTracking()
        {
            var q = WorldQuests.Tracked;
            var o = WorldQuests.Current(q);
            if (q == null || o == null) { Release(); return; }
            string title = o.text, name = WorldQuests.Title(q), text = string.IsNullOrEmpty(q.giver) ? "手记 · " + name : "手记 · " + name + " · " + q.giver;
            var marker = MarkerFor(q, o);
            WorldQuests.HudClaimed = claimed = true;
            if (AtoHud.Instance != null)
            {
                fallbackTrack?.Remove(); fallbackTrack = null;
                if (title != shownTitle || text != shownText || marker != shownMarker || AtoHud.Instance.objectiveTitle != title)
                    AtoHud.SetObjective(title, text, marker);
            }
            else
            {
                // no HUD in this scene: a small line of our own at the top left
                if (fallbackTrack == null || !fallbackTrack.Alive)
                {
                    fallbackTrack = new InteractPanel(PanelDock.TopLeft, 420f, null, margin: 28f).Passive();
                    fallbackTrack.Text(() => shownTitle ?? "", InteractTheme.Body, null, true);
                    fallbackTrack.Text(() => shownText ?? "", InteractTheme.Small);
                }
                fallbackTrack.Refresh();
            }
            shownTitle = title; shownText = text; shownMarker = marker;
        }

        void Release()
        {
            if (!claimed) return;
            claimed = false; WorldQuests.HudClaimed = false;
            shownTitle = shownText = null; shownMarker = null;
            fallbackTrack?.Remove(); fallbackTrack = null;
            if (AtoHud.Instance != null) AtoHud.SetObjective("自由漫游", "", null);
        }

        // ---------------------------------------------------------------- lines and the end of a quest
        void OnSettled(WorldQuestDef q, WorldObjectiveDef o, bool done)
        {
            dirty = true;
            string line = !done ? o.missSay : o.tolerance > 0f && WorldQuests.Good(q, o) && !string.IsNullOrEmpty(o.goodSay) ? o.goodSay : o.say;
            if (!string.IsNullOrEmpty(line)) Say("手记 · " + WorldQuests.Title(q), line);
        }

        void OnCompleted(WorldQuestDef q, WorldEndingDef ending)
        {
            dirty = true;
            Say("手记完成 · " + WorldQuests.Title(q), ending != null ? ending.title + "：" + ending.text : "这一页写完了。");
            if (!WorldQuests.Daily(q)) { chartPending = q; chartAt = Time.unscaledTime + 3f; }   // daily quests end with their line only
        }

        void Say(string title, string body) => toasts.Enqueue((title, body));

        void UpdateToast()
        {
            if (toast != null && Time.unscaledTime < toastUntil) { toast.Refresh(); return; }
            toast?.Remove(); toast = null;
            if (toasts.Count == 0) return;
            var (title, body) = toasts.Dequeue();
            toast = new InteractPanel(PanelDock.TopCenter, 600f, title, margin: 120f).Passive();
            toast.Text(() => body, InteractTheme.Body);
            toast.Refresh();
            toastUntil = Time.unscaledTime + Mathf.Clamp(2.5f + body.Length * .09f, 3.5f, 8f);
        }

        void UpdateChart()
        {
            if (chartPending == null || Time.unscaledTime < chartAt || !Free) return;
            var q = chartPending; chartPending = null;
            var view = FlowChartView.Show(Chart(q));
            view.AddAction("重新开始本章", () =>
            {
                WorldQuests.Restart(q);
                view.Close();
                started = false;   // starts again the next time the player is on foot
            });
        }

        // the quest as a flow chart: objectives left to right, a choice splits into rows that join again, the endings last
        public static FlowChartData Chart(WorldQuestDef q)
        {
            var data = new FlowChartData { chapter = WorldQuests.Title(q), subtitle = string.IsNullOrEmpty(q.giver) ? "手记" : "手记 · " + q.giver };
            string head = WorldQuests.Base(q);
            data.Add("chart.start", "开始", FlowNodeKind.Start, 0, 0f);
            int col = 1; var prev = new List<string> { "chart.start" };
            var branches = new Dictionary<string, (float row, int col, List<string> tails)>();
            foreach (var o in q.objectives)
            {
                if (o.kind == WorldQuests.Kind.Choose)
                {
                    var c = WorldQuests.Choice(q, o.key); if (c == null) continue;
                    int n = c.options.Length;
                    for (int k = 0; k < n; k++)
                    {
                        float row = (k - (n - 1) * .5f) * 2.2f;
                        data.Add(c.options[k].id, c.options[k].word, FlowNodeKind.Decision, col, row, prev.ToArray());
                        branches[c.options[k].id] = (row, col + 1, new List<string> { c.options[k].id });
                    }
                    col++; continue;
                }
                string branch = null;
                foreach (var w in o.when) if (branches.ContainsKey(WorldQuests.Resolve(q, w))) branch = WorldQuests.Resolve(q, w);
                if (branch != null)
                {
                    var b = branches[branch];
                    data.Add(head + o.id, Short(o.text), FlowNodeKind.Action, b.col, b.row, b.tails.ToArray());
                    branches[branch] = (b.row, b.col + 1, new List<string> { head + o.id });
                    continue;
                }
                if (branches.Count > 0)
                {
                    prev = new List<string>();
                    foreach (var b in branches.Values) { prev.AddRange(b.tails); col = Mathf.Max(col, b.col); }
                    branches.Clear();
                }
                data.Add(head + o.id, Short(o.text), FlowNodeKind.Action, col, 0f, prev.ToArray());
                prev = new List<string> { head + o.id }; col++;
            }
            if (branches.Count > 0) { prev = new List<string>(); foreach (var b in branches.Values) { prev.AddRange(b.tails); col = Mathf.Max(col, b.col); } }
            int m = q.endings.Length;
            for (int k = 0; k < m; k++)
                data.Add(head + "end." + q.endings[k].id, q.endings[k].title, FlowNodeKind.Ending, col, (k - (m - 1) * .5f) * 1.2f, prev.ToArray());
            return data.Apply(id => id == "chart.start" || InteractRecord.Has(id));
        }

        static string Short(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int cut = text.IndexOfAny(new[] { '，', '（', '(' });
            string s = cut > 0 ? text.Substring(0, cut) : text;
            return s.Length > 12 ? s.Substring(0, 12) : s;
        }

        // a magneto telephone bell, made once: two bursts of a 440/480 Hz pair struck twenty times a second, then a pause
        static AudioClip RingClip()
        {
            if (ringClip != null) return ringClip;
            const int rate = 22050; const float length = 3f;
            int n = (int)(rate * length); var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, phase = t % 3f;
                bool on = phase < .45f || (phase > .65f && phase < 1.1f);
                if (!on) continue;
                float strike = Mathf.Sin(2f * Mathf.PI * 20f * t) > 0f ? 1f : .35f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 480f * t)) * .5f * strike * .35f;
            }
            ringClip = AudioClip.Create("QuestPhoneRing", n, 1, rate, false);
            ringClip.SetData(data, 0);
            return ringClip;
        }
    }
}
