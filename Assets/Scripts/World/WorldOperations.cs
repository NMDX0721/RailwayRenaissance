using System;
using System.Collections.Generic;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Operations;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    // The line's working day in the corridor: passengers, tickets and the timetable (LineOperations holds the record).
    //  · Passengers come to the platform over the hour before their train, as simple stand-in figures (no character models yet).
    //    About a third already hold a ticket; the rest queue at the Wufeng ticket window. The clerk (老钱, off-stage) sells one every
    //    few minutes; the player sells one per press of E. Chashan is unstaffed: its passengers get on without a ticket.
    //  · When the train stands at a platform within 40 minutes of the next service, that service's passengers board. Leaving the
    //    platform records the departure against the timetable (on time = at most 3 minutes late); stopping at the other end records
    //    the arrival, and the passengers get off. Those without a ticket wait at the exit gate for the player to check them (fare
    //    paid on the spot); left waiting too long, they walk off without paying.
    //  · A train far behind its time loses waiting passengers: ticket holders get their fare back, the rest are simply lost fares.
    //  · The wooden timetable boards on both platforms open TimetableView.
    // Nothing here is permanent: the day's numbers go into that evening's settlement and the next day starts clean.
    public sealed class WorldOperations : MonoBehaviour
    {
        const string TicketSpot = "ops_ticket_wufeng";
        static readonly string[] Stations = { "wufeng", "chashan" };

        enum State { Hidden, Arriving, Queue, Waiting, Boarding, Riding, Alighting, AtGate, Leaving, Gone }

        sealed class Pax
        {
            public string station, service; public float arrive; public bool ticket;
            public State state; public GameObject go; public Vector3 spot, from; public float t, leaveAt = -1f, gateUntil, scale, bobSeed;
            public int slot;
        }

        WufengCorridorTrainBridge bridge;
        RailwayCorridorAlignment alignment;
        CabRailMotion motion;
        readonly List<Pax> pax = new();
        readonly Dictionary<string, List<Pax>> riding = new();   // service → passengers on board
        int plannedDay = int.MinValue, plannedPlan = -1;
        string dockedAt; float stillFor, clerkMinutes;
        bool toldGiveUp;
        InteractPanel hint; string hintText = "";
        Font numbers;
        AudioSource sfx; static AudioClip coinClip;

        void Awake() => bridge = GetComponent<WufengCorridorTrainBridge>();

        void OnEnable()
        {
            CorridorStationInteraction.AnchorUsed += OnAnchorUsed;
            RegisterSpots();
        }

        void OnDisable()
        {
            CorridorStationInteraction.AnchorUsed -= OnAnchorUsed;
            hint?.Remove(); hint = null;
            foreach (var p in pax) if (p.go != null) Destroy(p.go);
            pax.Clear(); riding.Clear();
        }

        void RegisterSpots()
        {
            var x = WorldQuestRunner.ExtraSpots;
            x[TicketSpot] = (new WorldSpotDef { id = TicketSpot, title = "雾峰站 · 售票窗口", subtitle = $"老钱在卖票，按 E 帮他卖一张（去茶山 {FareFrom("wufeng")} 沙币）", kind = "QuestSpot",
                place = "anchor:ticket_counter", oz = 1.2f, s = -22f, lateral = 6.2f, height = .9f, radius = 2.4f, mouseFriendly = true }, true);
            x["ops_timetable_wufeng"] = (new WorldSpotDef { id = "ops_timetable_wufeng", title = "雾峰站 · 时刻表板", subtitle = "按 E 看今天的班次与准点", kind = "QuestSpot",
                place = "track", s = -8f, lateral = 6.4f, height = 1.3f, radius = 2.2f, mouseFriendly = true }, true);
            x["ops_timetable_chashan"] = (new WorldSpotDef { id = "ops_timetable_chashan", title = "茶山站 · 时刻表板", subtitle = "按 E 看今天的班次与准点", kind = "QuestSpot",
                place = "track", s = 7992f, lateral = 6.4f, height = 1.3f, radius = 2.2f, mouseFriendly = true }, true);
            foreach (var st in Stations) x["ops_gate_" + st] = (GateDef(st), false);
            WorldQuestRunner.SpotsChanged();
        }

        static WorldSpotDef GateDef(string st) => new WorldSpotDef { id = "ops_gate_" + st, title = LineOperations.StationName(st) + "站 · 出站检票口",
            subtitle = $"按 E 给没票的乘客补票（{FareFrom(st)} 沙币）", kind = "QuestSpot", place = "track", s = st == "wufeng" ? 42f : 8042f, lateral = 6f, height = .9f, radius = 2.6f, mouseFriendly = true };

        // the stage fare from a station to the other end of the 3D corridor (雾峰 ↔ 茶山, 8 km)
        static int FareFrom(string st) => LineOperations.FareBetween(st, st == "wufeng" ? "chashan" : "wufeng");

        RailwayCorridorAlignment Alignment() { if (alignment == null) alignment = FindAnyObjectByType<RailwayCorridorAlignment>(); return alignment; }

        float Hour => bridge != null && bridge.Atmosphere != null ? bridge.Atmosphere.Hour : 9.5f;

        void Update()
        {
            if (bridge == null || Alignment() == null) return;
            float hour = Hour, dt = Time.deltaTime;
            int day = LineOperations.DayReader(), plan = LineOperations.PlanReader();
            if (day != plannedDay || plan != plannedPlan) PlanDay(day, plan, hour);

            UpdateTrain(hour, dt);
            UpdateClerk(hour);
            foreach (var p in pax) Step(p, hour, dt);
            foreach (var p in pax) if (p.state == State.Gone && p.go != null) { Destroy(p.go); p.go = null; }   // retired: not just hidden, or they pile up for the life of the scene
            pax.RemoveAll(p => p.state == State.Gone);
            UpdateGateSpots();
            UpdateHint(hour);
        }

        // ---------------------------------------------------------------- the day's passengers
        void PlanDay(int day, int plan, float hour)
        {
            foreach (var p in pax) if (p.go != null) Destroy(p.go);
            pax.Clear(); riding.Clear(); toldGiveUp = false;
            plannedDay = day; plannedPlan = plan;
            LineOperations.Recount();
            var set = LineOperations.Settings;
            float trust = Mathf.Clamp(GameData.GetTrust(), 0, 100) / 100f, recent = LineOperations.RecentRate();
            float flow = Mathf.Lerp(.6f, 1.4f, trust) * (recent < 0f ? 1f : Mathf.Lerp(.8f, 1.2f, recent));
            foreach (var s in LineOperations.Services())
            {
                if (LineOperations.Departed(s).HasValue || hour * 60f > s.dep * 60f + set.matchAfterMinutes) continue;
                int key = 0; foreach (char ch in s.id) key = key * 31 + ch;   // string hashes differ between runs
                var rng = new System.Random(day * 131 + key * 7 + plan);
                int n = Mathf.Clamp(Mathf.RoundToInt(set.passengersPerService * flow * (.75f + (float)rng.NextDouble() * .5f)), 1, set.maxWaiting);
                for (int i = 0; i < n; i++)
                {
                    float before = set.arriveBeforeMinutes / 60f * (.08f + .92f * (float)rng.NextDouble());
                    pax.Add(new Pax { station = s.from, service = s.id, arrive = s.dep - before, ticket = rng.NextDouble() < set.ticketShare,
                        scale = .9f + (float)rng.NextDouble() * .18f, bobSeed = (float)rng.NextDouble() * 10f, slot = i });
                }
            }
        }

        // ---------------------------------------------------------------- the train
        void UpdateTrain(float hour, float dt)
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (motion == null) return;
            double s = motion.Station; float speed = bridge.CurrentSpeedMps;
            string here = null;
            foreach (var st in Stations) if (TryStation(st, out var a, out var b, out _) && s >= a - 5 && s <= b + 5) here = st;

            if (here != null && speed < .15f)
            {
                stillFor += dt;
                if (stillFor >= 1.5f && dockedAt != here) Docked(here, hour);
            }
            else stillFor = 0f;

            if (dockedAt != null && speed > .5f && here != dockedAt) { string from = dockedAt; dockedAt = null; Departed(from, hour); }
            if (dockedAt != null) Board(dockedAt, hour);
        }

        void Docked(string st, float hour)
        {
            dockedAt = st;
            var svc = LineOperations.RecordArrival(st, hour);
            if (svc == null) return;
            int late = LineOperations.Arrived(svc) ?? 0;
            WorldQuestRunner.Notice($"{svc.id} 次 到达{LineOperations.StationName(st)}", LateWords(late, "到"));
            WorldQuests.Report(WorldQuests.Kind.Arrive, st, Mathf.Max(0, late));
            if (!riding.TryGetValue(svc.id, out var list)) return;
            int i = 0;
            foreach (var p in list)
            {
                p.station = st; p.state = p.ticket ? State.Leaving : State.Alighting; p.t = 0f; p.slot = i++;
                p.from = Platform(st, Stop(st) + (p.slot % 6 - 2.5f) * 2.2f, 1.9f);
                p.spot = p.ticket ? Platform(st, Stop(st) + 70f + p.slot % 3, 7f) : GateQueue(st, p.slot);
                Show(p, p.from);
            }
            riding.Remove(svc.id);
        }

        void Departed(string st, float hour)
        {
            var svc = LineOperations.RecordDeparture(st, hour);
            if (svc == null)
            {
                WorldQuestRunner.Notice("计划外运行", $"现在 {LineOperations.Clock(hour)}，附近没有从{LineOperations.StationName(st)}开出的班次，这一趟不计入时刻表。");
                return;
            }
            int late = LineOperations.Departed(svc) ?? 0;
            WorldQuestRunner.Notice($"{svc.id} 次 {LineOperations.StationName(svc.from)}→{LineOperations.StationName(svc.to)}", LateWords(late, "开"));
            if (LineOperations.OnTime(late)) { WorldQuests.Report(WorldQuests.Kind.OnTime, st); WorldQuests.Report(WorldQuests.Kind.OnTime, "any"); }

            var list = new List<Pax>();
            foreach (var p in pax)
            {
                if (p.service != svc.id || p.station != st) continue;
                if (p.state == State.Boarding || p.state == State.Riding) { p.state = State.Riding; Hide(p); list.Add(p); }
                else if (p.state == State.Queue || p.state == State.Waiting || p.state == State.Arriving) GiveUp(p, hour, "missed");
                else if (p.state == State.Hidden) p.state = State.Gone;   // would have come for a train that has gone
            }
            riding[svc.id] = list;
        }

        // the next service's passengers get on while the train stands within 40 minutes of its time.
        // Only those holding a ticket (Waiting): the Wufeng ticket queue stays at the window for 老钱 or the player.
        void Board(string st, float hour)
        {
            var next = LineOperations.NextFrom(st, hour);
            if (next == null || hour * 60f < next.dep * 60f - LineOperations.Settings.matchBeforeMinutes) return;
            foreach (var p in pax)
            {
                if (p.service != next.id || p.station != st) continue;
                if (p.state != State.Waiting) continue;
                p.state = State.Boarding; p.t = 0f; p.from = p.go != null ? p.go.transform.position : p.spot;
                p.spot = Platform(st, Mathf.Clamp(Along(p.from), (float)Stop(st) - 40f, (float)Stop(st) + 10f), 1.7f);
            }
        }

        static string LateWords(int late, string verb)
        {
            if (late < -1) return $"早{verb} {-late} 分钟。提前开车会落下乘客，不算准点。";
            if (late <= LineOperations.Settings.onTimeMinutes) return late <= 0 ? $"正点{verb}车。" : $"晚 {late} 分钟，算准点。";
            return $"晚点 {late} 分钟。";
        }

        // ---------------------------------------------------------------- tickets
        float lastHour = -1f;
        void UpdateClerk(float hour)
        {
            // 老钱 sells at the Wufeng window on his own, slowly; counted in minutes of the 3D day, so waiting on a bench counts too
            float minutes = lastHour < 0f ? 0f : Mathf.Repeat(hour - lastHour, 24f) * 60f;
            lastHour = hour;
            if (minutes > 300f) minutes = 0f;   // the hour was set by hand
            clerkMinutes += minutes;
            float each = Mathf.Max(1f, LineOperations.Settings.clerkMinutes);
            while (clerkMinutes >= each)
            {
                clerkMinutes -= each;
                var first = FirstInQueue("wufeng");
                if (first == null) { clerkMinutes = 0f; break; }
                SellTo(first, false);
            }
        }

        Pax FirstInQueue(string st)
        {
            Pax best = null;
            foreach (var p in pax) if (p.station == st && p.state == State.Queue && (best == null || p.slot < best.slot)) best = p;
            return best;
        }

        int QueueLength(string st) { int n = 0; foreach (var p in pax) if (p.station == st && p.state == State.Queue) n++; return n; }
        int AtGate(string st) { int n = 0; foreach (var p in pax) if (p.station == st && (p.state == State.AtGate || p.state == State.Alighting && !p.ticket)) n++; return n; }
        int Waiting(string st) { int n = 0; foreach (var p in pax) if (p.station == st && (p.state == State.Waiting || p.state == State.Queue)) n++; return n; }

        void SellTo(Pax p, bool byPlayer)
        {
            p.ticket = true; p.state = State.Waiting; p.t = 0f; p.from = p.go != null ? p.go.transform.position : p.spot;
            p.spot = WaitSpot(p);
            LineOperations.Sell(FareFrom(p.station));
            if (byPlayer)
            {
                WorldQuests.Report(WorldQuests.Kind.Sell, p.station);
                Coin(WorldQuestRunner.Spot(TicketSpot), FareFrom(p.station));
            }
            // the rest of the queue steps up
            int i = 0; foreach (var q in pax) if (q.station == p.station && q.state == State.Queue) { q.slot = i; q.spot = QueueSpot(q.station, i++); q.from = q.go != null ? q.go.transform.position : q.spot; q.t = 0f; }
        }

        void OnAnchorUsed(CorridorInteractableAnchor a)
        {
            if (a == null) return;
            switch (a.anchorId)
            {
                case TicketSpot:
                {
                    var p = FirstInQueue("wufeng");
                    if (p == null) { WorldQuestRunner.Notice("售票窗口", "窗口前没人排队，老钱在喝茶。"); return; }
                    SellTo(p, true);
                    return;
                }
                case "ops_timetable_wufeng": TimetableView.Open("wufeng", this); return;
                case "ops_timetable_chashan": TimetableView.Open("chashan", this); return;
                case "ops_gate_wufeng": CheckAtGate("wufeng"); return;
                case "ops_gate_chashan": CheckAtGate("chashan"); return;
            }
        }

        void CheckAtGate(string st)
        {
            Pax first = null;
            foreach (var p in pax) if (p.station == st && p.state == State.AtGate && (first == null || p.slot < first.slot)) first = p;
            if (first == null) { WorldQuestRunner.Notice("出站检票口", "没有要补票的乘客。"); return; }
            first.ticket = true; first.state = State.Leaving; first.t = 0f; first.from = first.go != null ? first.go.transform.position : first.spot;
            first.spot = Platform(st, Stop(st) + 70f, 7f);
            int fare = FareFrom(st);
            LineOperations.Sell(fare);
            WorldQuests.Report(WorldQuests.Kind.Check, st);
            Coin(WorldQuestRunner.Spot("ops_gate_" + st), fare);
        }

        void GiveUp(Pax p, float hour, string why)
        {
            int fare = FareFrom(p.station);
            if (p.state == State.Hidden) { p.state = State.Gone; if (p.ticket) LineOperations.Refund(fare); LineOperations.Lose(fare); return; }
            if (p.ticket) LineOperations.Refund(fare);
            LineOperations.Lose(fare);
            p.state = State.Leaving; p.t = 0f; p.from = p.go != null ? p.go.transform.position : p.spot;
            p.spot = Platform(p.station, Along(p.from) + (Along(p.from) > Stop(p.station) ? 40f : -40f), 8f);
            if (!toldGiveUp && why == "late")
            {
                toldGiveUp = true;
                WorldQuestRunner.Notice("站台", "车迟迟不来，有乘客等不及走了。已买票的退了票款。");
            }
        }

        // ---------------------------------------------------------------- each passenger
        void Step(Pax p, float hour, float dt)
        {
            var set = LineOperations.Settings;
            switch (p.state)
            {
                case State.Hidden:
                    if (hour < p.arrive) return;
                    p.from = Platform(p.station, Stop(p.station) + (p.slot % 2 == 0 ? -58f : 58f), 7.5f);
                    p.spot = p.ticket || p.station != "wufeng" ? WaitSpot(p) : QueueSpot(p.station, QueueLength(p.station));
                    if (!p.ticket && p.station == "wufeng") p.slot = QueueLength(p.station);
                    p.state = State.Arriving; p.t = 0f; Show(p, p.from);
                    break;
                case State.Arriving:
                    if (Walk(p, dt)) p.state = p.ticket || p.station != "wufeng" ? State.Waiting : State.Queue;
                    break;
                case State.Queue:
                case State.Waiting:
                    Walk(p, dt); Idle(p, dt);
                    var svc = LineOperations.Service(p.service);
                    if (svc == null) { GiveUp(p, hour, "plan"); break; }
                    float lateBy = hour * 60f - svc.dep * 60f;
                    if (lateBy > set.matchAfterMinutes) { GiveUp(p, hour, "late"); break; }
                    if (lateBy > set.giveUpMinutes)
                    {
                        if (p.leaveAt < 0f) p.leaveAt = svc.dep + (set.giveUpMinutes + (p.bobSeed * 37f) % 60f) / 60f;
                        if (hour >= p.leaveAt) GiveUp(p, hour, "late");
                    }
                    break;
                case State.Boarding:
                    if (Walk(p, dt)) { p.state = State.Riding; Hide(p); }
                    break;
                case State.Alighting:
                    // the gate allowance starts once they stand at the gate, not when the train came in (the walk takes longer than the allowance on the walking clock)
                    if (Walk(p, dt)) { p.state = State.AtGate; p.gateUntil = hour + set.gateWaitMinutes / 60f; }
                    break;
                case State.AtGate:
                    Idle(p, dt);
                    if (hour >= p.gateUntil || hour < p.gateUntil - 6f) { p.state = State.Leaving; p.t = 0f; p.from = p.go != null ? p.go.transform.position : p.spot; p.spot = Platform(p.station, Stop(p.station) + 80f, 8f); LineOperations.Lose(FareFrom(p.station)); }
                    break;
                case State.Leaving:
                    if (Walk(p, dt)) { Hide(p); p.state = State.Gone; }
                    break;
            }
        }

        // walks from `from` to `spot` at about 1.2 m/s; true when there
        bool Walk(Pax p, float dt)
        {
            if (p.go == null) return true;
            var tr = p.go.transform; Vector3 to = p.spot - tr.position; to.y = 0f;
            float dist = to.magnitude;
            // grows in over the first half second, shrinks out when leaving the scene
            bool going = p.state == State.Leaving || p.state == State.Boarding;
            float grow = going ? Mathf.Clamp01(dist / (p.state == State.Boarding ? 1.2f : 3f)) : Mathf.Clamp01(p.t * 2.5f);
            p.t += dt;
            tr.localScale = Vector3.one * p.scale * Mathf.SmoothStep(0f, 1f, grow);
            if (dist < .08f) { tr.position = p.spot; return true; }
            var step = to / dist * Mathf.Min(dist, 1.25f * dt);
            tr.position += step; tr.position = new Vector3(tr.position.x, Mathf.Lerp(tr.position.y, p.spot.y, dt * 6f), tr.position.z);
            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(to / dist, Vector3.up), dt * 8f);
            // a walking bob
            var body = tr.childCount > 0 ? tr.GetChild(0) : null;
            if (body != null) body.localPosition = new Vector3(0f, .62f + Mathf.Abs(Mathf.Sin((Time.time + p.bobSeed) * 7f)) * .03f, 0f);
            return false;
        }

        // standing about: faces the track, sways a little
        void Idle(Pax p, float dt)
        {
            if (p.go == null || Alignment() == null) return;
            var tr = p.go.transform;
            alignment.ProjectToTrack(tr.position, out double s, out _, out _);
            var smp = alignment.SampleAt(s);
            var face = -smp.Right * Sign(p.station); face.y = 0f;
            if (face.sqrMagnitude > .01f) tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(face.normalized) * Quaternion.Euler(0f, Mathf.Sin(Time.time * .4f + p.bobSeed) * 14f, 0f), dt * 2f);
        }

        // ---------------------------------------------------------------- places
        bool TryStation(string id, out double a, out double b, out double stop)
        {
            if (Alignment() != null) foreach (var st in alignment.Stations) if (st.stationId == id) { a = st.startS; b = st.endS; stop = st.stopS; return true; }
            if (id == "wufeng") { a = -55; b = 55; stop = 0; return true; }
            if (id == "chashan") { a = 7955; b = 8045; stop = 8000; return true; }
            a = b = stop = 0; return false;
        }

        float Stop(string st) => TryStation(st, out _, out _, out var stop) ? (float)stop : 0f;

        StationPlatformSpec? Spec(string id) { if (Alignment() != null) foreach (var st in alignment.Stations) if (st.stationId == id) return st; return null; }
        float Sign(string st) { var s = Spec(st); return s.HasValue && s.Value.lateralSign != 0f ? Mathf.Sign(s.Value.lateralSign) : 1f; }

        float Along(Vector3 pos) { if (Alignment() == null) return 0f; alignment.ProjectToTrack(pos, out double s, out _, out _); return (float)s; }

        // a point on the platform: corridor metres, metres from the track centre on the platform side, standing on whatever is there
        Vector3 Platform(string st, float s, float lateral)
        {
            var smp = alignment.SampleAt(s);
            var spec = Spec(st);
            float up = spec.HasValue && spec.Value.platformHeightAboveRail > 0f ? spec.Value.platformHeightAboveRail : .55f;
            var p = smp.Position + smp.Right * (lateral * Sign(st)) + smp.Up * up;
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p;
        }

        Vector3 WaitSpot(Pax p)
        {
            var spec = Spec(p.station);
            float edge = spec.HasValue ? spec.Value.edgeOffsetFromCenterX : 2.15f, width = spec.HasValue && spec.Value.platformWidth > 1f ? spec.Value.platformWidth : 4.5f;
            float u = (p.bobSeed * 0.37f) % 1f, v = (p.bobSeed * 0.71f) % 1f;
            return Platform(p.station, Stop(p.station) - 36f + u * 50f, edge + 1.4f + v * Mathf.Max(.5f, width - 2.2f));
        }

        Vector3 QueueSpot(string st, int i)
        {
            var window = WorldQuestRunner.Spot(TicketSpot);
            if (window == null) return Platform(st, Stop(st) - 22f - 1f - i * .85f, 5.2f);
            Vector3 w = window.position; float s = Along(w);
            var back = Platform(st, s - 1f - i * .85f, 0f) - Platform(st, s, 0f); back.y = 0f;
            var p = w + back + Vector3.down * .9f;
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p;
        }

        Vector3 GateQueue(string st, int i)
        {
            float s = st == "wufeng" ? 42f : 8042f;
            return Platform(st, s - 1.2f - i % 8 * .8f, 5.2f + i / 8 * .9f);
        }

        // ---------------------------------------------------------------- figures (stand-ins until there are passenger models)
        static readonly Color[] Coats =
        {
            new(.27f, .36f, .52f), new(.55f, .25f, .22f), new(.36f, .45f, .30f), new(.62f, .55f, .42f),
            new(.30f, .30f, .34f), new(.70f, .62f, .52f), new(.42f, .30f, .45f), new(.20f, .42f, .46f),
        };
        static readonly Dictionary<Color, Material> materials = new();
        static Material Mat(Color c)
        {
            if (materials.TryGetValue(c, out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .15f);
            materials[c] = m; return m;
        }

        void Show(Pax p, Vector3 at)
        {
            if (p.go == null)
            {
                var root = new GameObject("Passenger_" + p.service + "_" + p.slot);
                if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(root, gameObject.scene);
                int k = Mathf.Abs((int)(p.bobSeed * 1000f)) % Coats.Length;
                var body = Part(root.transform, PrimitiveType.Capsule, new Vector3(0f, .62f, 0f), new Vector3(.44f, .62f, .32f), Mat(Coats[k]));
                Part(body, PrimitiveType.Sphere, new Vector3(0f, 1.32f, 0f), new Vector3(.52f, .36f, .66f), Mat(new Color(.86f, .72f, .60f)));
                Part(body, PrimitiveType.Sphere, new Vector3(0f, 1.42f, -.02f), new Vector3(.56f, .22f, .68f), Mat(new Color(.12f, .10f, .09f)));
                if (k % 3 == 0) Part(body, PrimitiveType.Cube, new Vector3(.3f, .28f, 0f), new Vector3(.18f, .36f, .4f), Mat(new Color(.45f, .32f, .2f)));   // a bag
                if (k % 4 == 1) Part(body, PrimitiveType.Cylinder, new Vector3(0f, 1.62f, 0f), new Vector3(.8f, .03f, .8f), Mat(new Color(.74f, .66f, .42f)));  // a straw hat
                p.go = root;
            }
            p.go.SetActive(true);
            p.go.transform.position = at; p.go.transform.localScale = Vector3.one * .01f; p.t = 0f;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            var c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return g.transform;
        }

        static void Hide(Pax p) { if (p.go != null) p.go.SetActive(false); }

        // ---------------------------------------------------------------- feedback
        void Coin(Transform at, int fare)
        {
            if (sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f; sfx.volume = .5f; }
            sfx.PlayOneShot(CoinClip(), GameData.EffectsLevel);
            if (at == null) return;
            numbers ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("FareFloat");
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            go.transform.position = at.position + Vector3.up * .6f;
            var tm = go.AddComponent<TextMesh>(); tm.text = "+" + fare; tm.font = numbers; tm.fontSize = 64; tm.characterSize = .03f;
            tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(1f, .86f, .35f);
            go.GetComponent<MeshRenderer>().sharedMaterial = numbers.material;
            go.AddComponent<FareFloat>();
        }

        static AudioClip CoinClip()
        {
            if (coinClip != null) return coinClip;
            const int rate = 22050; int n = rate / 3; var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, env = Mathf.Exp(-t * 14f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 1568f * t) * .6f + Mathf.Sin(2f * Mathf.PI * 2093f * t) * (t > .06f ? .5f : 0f)) * env * .4f;
            }
            coinClip = AudioClip.Create("FareCoin", n, 1, rate, false); coinClip.SetData(data, 0); return coinClip;
        }

        void UpdateGateSpots()
        {
            foreach (var st in Stations)
            {
                bool want = AtGate(st) > 0;
                var key = "ops_gate_" + st;
                if (WorldQuestRunner.ExtraSpots.TryGetValue(key, out var cur) && cur.show != want)
                {
                    WorldQuestRunner.ExtraSpots[key] = (cur.def, want);
                    WorldQuestRunner.SpotsChanged();
                }
            }
        }

        // on a platform, one line about the next train; nowhere else (the HUD keeps only the objective)
        void UpdateHint(float hour)
        {
            string text = "";
            if (bridge.IsWorldWalking && !InteractPanel.ModalShown && !TimetableView.IsOpen)
            {
                alignment.ProjectToTrack(bridge.PlayerFeetPosition, out double s, out float lat, out _);
                foreach (var st in Stations)
                {
                    if (!TryStation(st, out var a, out var b, out _) || s < a - 20 || s > b + 20 || Mathf.Abs(lat) > 22f) continue;
                    var next = LineOperations.NextFrom(st, hour);
                    text = next == null
                        ? $"{LineOperations.StationName(st)}站 · 现在 {LineOperations.Clock(hour)} · 今天的班次已经开完"
                        : $"{LineOperations.StationName(st)}站 · 现在 {LineOperations.Clock(hour)} · 下一班 {next.id} 次 {LineOperations.Clock(next.dep)} 开往{LineOperations.StationName(next.to)}（{Until(next.dep, hour)}）";
                    int w = Waiting(st), q = QueueLength(st), g = AtGate(st);
                    if (w > 0) text += $"\n候车 {w} 人" + (q > 0 ? $"，售票窗口排队 {q} 人" : "");
                    if (g > 0) text += (w > 0 ? "，" : "\n") + $"出站口 {g} 人待补票";
                }
            }
            if (text == hintText) return;
            hintText = text;
            if (string.IsNullOrEmpty(text)) { hint?.Remove(); hint = null; return; }
            if (hint == null || !hint.Alive)
            {
                hint = new InteractPanel(PanelDock.BottomLeft, 420f, margin: 28f).Passive();
                hint.Text(() => hintText, InteractTheme.Small);
            }
            hint.Refresh();
        }

        static string Until(float dep, float hour)
        {
            int m = Mathf.RoundToInt((dep - hour) * 60f);
            return m >= 0 ? $"还有 {m} 分" : $"已晚 {-m} 分";
        }

        void LateUpdate() { hint?.Refresh(); }

        // for the timetable view
        public int WaitingAt(string st) => Waiting(st);
        public int QueueAt(string st) => QueueLength(st);
        public int GateAt(string st) => AtGate(st);
        public float CurrentHour => Hour;
    }

    // "+35" rising over the window and fading
    sealed class FareFloat : MonoBehaviour
    {
        float age; TextMesh tm;
        void Awake() => tm = GetComponent<TextMesh>();
        void Update()
        {
            age += Time.deltaTime;
            transform.position += Vector3.up * Time.deltaTime * .6f;
            var cam = Camera.main; if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            if (tm != null) { var c = tm.color; c.a = Mathf.Clamp01(1.4f - age); tm.color = c; }
            if (age > 1.4f) Destroy(gameObject);
        }
    }
}
