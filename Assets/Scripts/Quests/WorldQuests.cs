using System;
using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Quests
{
    // The quest core shared by the 3D world and, later, the tablet notebook. It knows nothing about scenes: gameplay scripts report what
    // the player did (WorldQuests.Report(kind, key)) and the core decides which objective that settles. All progress lives in the
    // interaction record (InteractRecord), so it is saved with the numbered slots and the visual novel can read it.
    //
    // Record ids, for a quest q (daily quests put "d<day>." after "wq."):
    //   wq.<q>.start · wq.<q>.<objective> · wq.<q>.<objective>.good · wq.<q>.<objective>.missed · wq.<q>.done · wq.<q>.end.<ending>
    // Choice options are written under the ids the content gives them. In conditions, "@x" stands for "wq.<q>.x".
    public static class WorldQuests
    {
        public static class Kind
        {
            public const string Talk = "Talk", Interact = "Interact", Enter = "Enter", Point = "Point", Timing = "Timing",
                Signal = "Signal", Gate = "Gate", Depart = "Depart", Stop = "Stop", Choose = "Choose", Reach = "Reach",
                Sell = "Sell", Check = "Check", OnTime = "OnTime", Arrive = "Arrive";   // the line's work: key = station ("any" for OnTime)
        }

        public const string ResourcePath = "Quests/world_quests";
        const string TrackedPref = "WorldQuests.Tracked.v1";

        static WorldQuestFile file;
        static string trackedId;
        public static event Action Changed;
        public static event Action<WorldQuestDef, WorldObjectiveDef, bool> ObjectiveSettled;   // done = true, missed = false
        public static event Action<WorldQuestDef, WorldEndingDef> Completed;

        // tests hand in their own content and day
        public static Func<int> DayReader = () => GameData.GetDay();
        // set while a scene's quest runner shows a quest objective on the HUD; the sample chapter in the cab stays out of the way
        public static bool HudClaimed;
        public static bool PayRewards = true;
        // what the day planner reads (tests replace it): trainCondition, trust, decayGrade, politicalTier, sand
        public static Func<string, float> StatReader = DefaultStat;
        // open orders of a type, and completing one (tests replace them)
        public static Func<string, List<(string id, string title)>> OrderSource = DefaultOrders;
        public static Action<string> OrderCompleter = id => OrderManager.CompleteOrder(id);

        static float DefaultStat(string name)
        {
            switch (name)
            {
                case "trainCondition": return GameData.GetTrainCondition();
                case "trust": return GameData.GetTrust();
                case "decayGrade": return GameData.DecayGrade;
                case "politicalTier": return GameData.PoliticalTier;
                case "sand": return SandRivalManager.GetPenetration("wufeng");
                default: return 0f;
            }
        }

        static List<(string id, string title)> DefaultOrders(string type)
        {
            var list = new List<(string id, string title)>();
            foreach (var o in OrderManager.GetActiveOrders()) if (o != null && o.type == type) list.Add((o.id, o.title));
            return list;
        }

        public static IReadOnlyList<WorldQuestDef> All { get { Ensure(); return file.quests; } }
        public static WorldDirectorDef Director { get { Ensure(); return file.director; } }

        public static void Ensure()
        {
            if (file != null) return;
            var asset = Resources.Load<TextAsset>(ResourcePath);
            Use(asset != null ? asset.text : null);
            if (asset == null) Debug.LogWarning("[WorldQuests] Resources/" + ResourcePath + ".json not found");
        }

        // replace the content (tests, hot reload); null or broken text gives an empty list
        public static void Use(string json)
        {
            WorldQuestFile parsed = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { parsed = JsonUtility.FromJson<WorldQuestFile>(json); }
                catch (Exception e) { Debug.LogWarning("[WorldQuests] could not read the quest file: " + e.Message); }
            }
            file = parsed ?? new WorldQuestFile();
            if (file.quests == null) file.quests = new WorldQuestDef[0];
            file.director ??= new WorldDirectorDef();
            file.director.waitSpots ??= new WorldSpotDef[0];
            file.director.maxPerDay = Math.Max(file.director.maxPerDay, file.director.minPerDay);
            foreach (var q in file.quests) Normalise(q);
            trackedId = PlayerPrefs.GetString(TrackedPref, "");
            PruneOldDailies();
            Changed?.Invoke();
        }

        static void Normalise(WorldQuestDef q)
        {
            q.requires ??= new string[0]; q.excludes ??= new string[0];
            q.objectives ??= new WorldObjectiveDef[0]; q.choices ??= new WorldChoiceDef[0];
            q.endings ??= new WorldEndingDef[0]; q.spots ??= new WorldSpotDef[0];
            q.conditions ??= new WorldConditionDef(); q.mechanic ??= ""; q.order ??= "";
            foreach (var o in q.objectives) { o.after ??= new string[0]; o.when ??= new string[0]; o.before ??= ""; }
            foreach (var e in q.endings) { e.when ??= new string[0]; e.unless ??= new string[0]; }
            foreach (var c in q.choices) c.options ??= new WorldOptionDef[0];
        }

        public static WorldQuestDef Find(string id) { Ensure(); foreach (var q in file.quests) if (q.id == id) return q; return null; }
        public static WorldObjectiveDef Objective(WorldQuestDef q, string id) { foreach (var o in q.objectives) if (o.id == id) return o; return null; }
        public static WorldChoiceDef Choice(WorldQuestDef q, string id) { foreach (var c in q.choices) if (c.id == id) return c; return null; }

        // ---------------------------------------------------------------- record ids
        public static bool Daily(WorldQuestDef q) => q.repeat == "daily";
        public static string Base(WorldQuestDef q) => Daily(q) ? "wq.d" + DayReader() + "." + q.id + "." : "wq." + q.id + ".";
        public static string Resolve(WorldQuestDef q, string id) => !string.IsNullOrEmpty(id) && id[0] == '@' ? Base(q) + id.Substring(1) : id;
        static bool Has(string id) => InteractRecord.Has(id);
        static bool AllHeld(WorldQuestDef q, string[] ids) { foreach (var i in ids) if (!Has(Resolve(q, i))) return false; return true; }
        static bool NoneHeld(WorldQuestDef q, string[] ids) { foreach (var i in ids) if (Has(Resolve(q, i))) return false; return true; }

        // ---------------------------------------------------------------- quest state
        public static bool Started(WorldQuestDef q) => Has(Base(q) + "start");
        public static bool Finished(WorldQuestDef q) => Has(Base(q) + "done");
        public static bool Active(WorldQuestDef q) => Started(q) && !Finished(q);
        public static bool CanStart(WorldQuestDef q) => !Started(q) && AllHeld(q, q.requires) && NoneHeld(q, q.excludes) && (string.IsNullOrEmpty(q.order) || FreeOrder(q) != null);

        public static bool Start(WorldQuestDef q)
        {
            if (q == null || !CanStart(q)) return false;
            if (!string.IsNullOrEmpty(q.order))
            {
                var order = FreeOrder(q).Value;
                InteractRecord.Add(Base(q) + "order:" + order.id);
                orderTitles[order.id] = order.title;
            }
            InteractRecord.Add(Base(q) + "start");
            if (string.IsNullOrEmpty(trackedId) || Find(trackedId) == null || !Active(Find(trackedId))) Track(q);
            Changed?.Invoke();
            return true;
        }

        // starts the scene's one-off quests that may start (daily quests come from the day planner); returns how many began
        public static int StartFor(string scene)
        {
            Ensure(); int n = 0;
            foreach (var q in file.quests)
                if (q.autoStart && !Daily(q) && (string.IsNullOrEmpty(q.scene) || q.scene == scene) && Start(q)) n++;
            return n;
        }

        public static IEnumerable<WorldQuestDef> ActiveQuests() { Ensure(); foreach (var q in file.quests) if (Active(q)) yield return q; }

        public static WorldQuestDef Tracked
        {
            get
            {
                Ensure();
                var t = string.IsNullOrEmpty(trackedId) ? null : Find(trackedId);
                if (t != null && Active(t)) return t;
                foreach (var q in file.quests) if (Active(q)) return q;
                return null;
            }
        }

        public static void Track(WorldQuestDef q)
        {
            trackedId = q != null ? q.id : "";
            PlayerPrefs.SetString(TrackedPref, trackedId);
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- orders
        static readonly Dictionary<string, string> orderTitles = new Dictionary<string, string>();

        // the order this quest carries today, if any
        public static string BoundOrder(WorldQuestDef q)
        {
            string head = Base(q) + "order:";
            foreach (var id in InteractRecord.All) if (id.StartsWith(head, StringComparison.Ordinal)) return id.Substring(head.Length);
            return null;
        }

        // an open order of the quest's type that no other quest of today carries
        static (string id, string title)? FreeOrder(WorldQuestDef q)
        {
            var taken = new HashSet<string>();
            foreach (var other in file.quests) { var b = other != q && other.order.Length > 0 ? BoundOrder(other) : null; if (b != null) taken.Add(b); }
            foreach (var o in OrderSource(q.order) ?? new List<(string id, string title)>()) if (!taken.Contains(o.id)) return o;
            return null;
        }

        // the title with "{order}" filled in from the order it carries
        public static string Title(WorldQuestDef q)
        {
            if (q == null) return "";
            if (q.title.IndexOf("{order}", StringComparison.Ordinal) < 0) return q.title;
            string id = BoundOrder(q), name = null;
            if (id != null && !orderTitles.TryGetValue(id, out name))
                foreach (var o in OrderSource(q.order) ?? new List<(string id, string title)>()) if (o.id == id) { name = o.title; orderTitles[id] = name; }
            return q.title.Replace("{order}", string.IsNullOrEmpty(name) ? "委托" : name);
        }

        // ---------------------------------------------------------------- the day planner
        public static bool ConditionsHold(WorldQuestDef q)
        {
            var c = q.conditions; if (c == null) return true;
            if (c.minDay > 0 && DayReader() < c.minDay) return false;
            if (c.trainConditionBelow > 0 && StatReader("trainCondition") >= c.trainConditionBelow) return false;
            if (c.trustBelow > 0 && StatReader("trust") >= c.trustBelow) return false;
            if (c.decayGradeAtLeast >= 0 && StatReader("decayGrade") < c.decayGradeAtLeast) return false;
            if (c.politicalTierAtLeast >= 0 && StatReader("politicalTier") < c.politicalTierAtLeast) return false;
            if (c.sandAtLeast >= 0f && StatReader("sand") < c.sandAtLeast) return false;
            return true;
        }

        public static string PlannedId() => "wq.d" + DayReader() + ".planned";

        // How many daily quests a day brings: drawn between minPerDay and maxPerDay, fixed for the day.
        public static int CountToday()
        {
            var d = file.director;
            return d.minPerDay + new System.Random(DayReader() * 104729 + 3).Next(d.maxPerDay - d.minPerDay + 1);
        }

        // Hands out today's daily quests once a day. The count varies by day; a story quest that is running takes one place.
        // First pass: at most `routineMax` routine ones, one quest per mechanic, mechanics used yesterday last. If that leaves the
        // day under the floor (minPerDay), a second pass drops the routine and mechanic limits. The draw is fixed for the day,
        // so a reload gives the same day. Returns the quests started.
        public static List<WorldQuestDef> PlanToday(string scene)
        {
            Ensure();
            var started = new List<WorldQuestDef>();
            if (InteractRecord.Has(PlannedId())) return started;
            int day = DayReader();
            int places = CountToday(), routine = 0;
            foreach (var q in file.quests) if (!Daily(q) && Active(q)) { places = Math.Max(1, places - 1); break; }
            int floor = Math.Min(places, file.director.minPerDay);

            var yesterday = new HashSet<string>();
            foreach (var q in file.quests)
                if (Daily(q) && q.mechanic.Length > 0 && InteractRecord.Has("wq.d" + (day - 1) + "." + q.id + ".start")) yesterday.Add(q.mechanic);

            var rng = new System.Random(day * 7919 + 17);
            var pool = new List<(WorldQuestDef q, double key)>();
            foreach (var q in file.quests)
            {
                if (!Daily(q) || (!string.IsNullOrEmpty(q.scene) && q.scene != scene)) continue;
                if (!CanStart(q) || !ConditionsHold(q)) continue;
                // weighted draw without replacement: smaller key first (key = -ln(u) / weight)
                double key = -Math.Log(1.0 - rng.NextDouble()) / Math.Max(1, q.weight);
                if (yesterday.Contains(q.mechanic)) key += 1000.0;   // fresh mechanics first
                pool.Add((q, key));
            }
            pool.Sort((a, b) => a.key.CompareTo(b.key));
            var mechanics = new HashSet<string>();
            foreach (var (q, _) in pool)
            {
                if (started.Count >= places) break;
                bool isRoutine = q.source == "routine";
                if (isRoutine && routine >= file.director.routineMax) continue;
                if (q.mechanic.Length > 0 && !mechanics.Add(q.mechanic)) continue;
                if (!Start(q)) continue;
                if (isRoutine) routine++;
                started.Add(q);
            }
            // the floor: whatever is left, limits aside
            foreach (var (q, _) in pool)
            {
                if (started.Count >= floor) break;
                if (started.Contains(q) || !Start(q)) continue;
                started.Add(q);
            }
            InteractRecord.Add(PlannedId());
            if (started.Count > 0) Changed?.Invoke();
            return started;
        }

        // ---------------------------------------------------------------- objective state
        public static bool Applies(WorldQuestDef q, WorldObjectiveDef o) => AllHeld(q, o.when);
        public static bool Done(WorldQuestDef q, WorldObjectiveDef o) => Has(Base(q) + o.id);
        public static bool Missed(WorldQuestDef q, WorldObjectiveDef o) => Has(Base(q) + o.id + ".missed");
        public static bool Good(WorldQuestDef q, WorldObjectiveDef o) => Has(Base(q) + o.id + ".good");
        public static bool Settled(WorldQuestDef q, WorldObjectiveDef o) => Done(q, o) || Missed(q, o);

        // an objective that can no longer apply counts as settled for those waiting on it
        static bool SettledOrMoot(WorldQuestDef q, string id)
        {
            var o = Objective(q, id); if (o == null) return true;
            if (Settled(q, o)) return true;
            if (Applies(q, o)) return false;
            return CannotApply(q, o);
        }

        // true when something this objective needs can no longer happen: a choice it hangs on went the other way (or was skipped),
        // or an objective it needs ("@x") is settled without leaving that record (missed, or done without ".good")
        public static bool CannotApply(WorldQuestDef q, WorldObjectiveDef o)
        {
            foreach (var w in o.when)
            {
                string need = Resolve(q, w); if (Has(need)) continue;
                if (w.Length > 1 && w[0] == '@')
                {
                    string rest = w.Substring(1); int dot = rest.IndexOf('.');
                    var other = Objective(q, dot < 0 ? rest : rest.Substring(0, dot));
                    if (other != null && Settled(q, other)) return true;
                    continue;
                }
                foreach (var c in q.choices)
                {
                    bool mine = false; foreach (var opt in c.options) if (opt.id == need) mine = true;
                    if (!mine) continue;
                    foreach (var co in q.objectives) if (co.kind == Kind.Choose && co.key == c.id && Settled(q, co)) return true;
                }
            }
            return false;
        }

        public static bool Ready(WorldQuestDef q, WorldObjectiveDef o)
        {
            if (!Active(q) || !Applies(q, o) || Settled(q, o)) return false;
            foreach (var a in o.after) if (!SettledOrMoot(q, a)) return false;
            return true;
        }

        // the line the HUD shows: the first ready objective that is not optional, else the first optional one
        public static WorldObjectiveDef Current(WorldQuestDef q)
        {
            if (q == null) return null;
            foreach (var o in q.objectives) if (!o.optional && Ready(q, o)) return o;
            foreach (var o in q.objectives) if (o.optional && Ready(q, o)) return o;
            return null;
        }

        public static IEnumerable<(WorldQuestDef quest, WorldObjectiveDef objective)> ReadyObjectives(string kind = null)
        {
            Ensure();
            foreach (var q in file.quests)
            {
                if (!Active(q)) continue;
                foreach (var o in q.objectives) if ((kind == null || o.kind == kind) && Ready(q, o)) yield return (q, o);
            }
        }

        // ---------------------------------------------------------------- reports
        // value: Stop = metres off the mark, Timing = share of the sweep off the centre; ignored by other kinds
        public static int Report(string kind, string key, float value = 0f)
        {
            Ensure(); int n = 0;
            var hits = new List<(WorldQuestDef, WorldObjectiveDef)>();
            foreach (var hit in ReadyObjectives(kind)) if (hit.objective.key == key) hits.Add(hit);
            foreach (var (q, o) in hits)
            {
                bool good = o.tolerance <= 0f || value <= o.tolerance;
                if (o.tolerance > 0f && good) InteractRecord.Add(Base(q) + o.id + ".good");
                Settle(q, o, true); n++;
            }
            if (n > 0) Changed?.Invoke();
            return n;
        }

        // a choice card was answered (index < 0 = ran out: the content's timeout option)
        public static void Choose(WorldQuestDef q, WorldObjectiveDef o, int index)
        {
            if (q == null || o == null || o.kind != Kind.Choose || !Ready(q, o)) return;
            var c = Choice(q, o.key);
            if (c != null && c.options.Length > 0)
            {
                int i = index >= 0 && index < c.options.Length ? index : Mathf.Clamp(c.timeoutOption, 0, c.options.Length - 1);
                InteractRecord.Add(c.options[i].id);
            }
            Settle(q, o, true);
            Changed?.Invoke();
        }

        static void Settle(WorldQuestDef q, WorldObjectiveDef o, bool done)
        {
            if (Settled(q, o)) return;
            InteractRecord.Add(Base(q) + o.id + (done ? "" : ".missed"));
            ObjectiveSettled?.Invoke(q, o, done);
            // whatever had to come before this one and did not, is missed now
            foreach (var p in q.objectives)
                if (p != o && p.before == o.id && Applies(q, p) && !Settled(q, p)) Settle(q, p, false);
            TryFinish(q);
        }

        static void TryFinish(WorldQuestDef q)
        {
            if (!Active(q)) return;
            foreach (var o in q.objectives)
            {
                if (o.optional || Settled(q, o)) continue;
                if (Applies(q, o) || !CannotApply(q, o)) return;
            }
            WorldEndingDef ending = null;
            foreach (var e in q.endings) if (AllHeld(q, e.when) && NoneHeld(q, e.unless)) { ending = e; break; }
            if (ending != null) InteractRecord.Add(Base(q) + "end." + ending.id);
            InteractRecord.Add(Base(q) + "done");
            string order = string.IsNullOrEmpty(q.order) ? null : BoundOrder(q);
            if (order != null && PayRewards)
            {
                bool open = false;
                foreach (var o in OrderSource(q.order) ?? new List<(string id, string title)>()) if (o.id == order) open = true;
                if (open) OrderCompleter(order);   // finished on the board meanwhile, or expired: nothing to pay twice
            }
            if (PayRewards)
            {
                if (q.rewardMoney != 0) GameData.AddMoney(q.rewardMoney);
                if (q.rewardTrust != 0) GameData.AddTrust(q.rewardTrust);
            }
            Completed?.Invoke(q, ending);
        }

        public static WorldEndingDef EndingOf(WorldQuestDef q)
        {
            foreach (var e in q.endings) if (Has(Base(q) + "end." + e.id)) return e;
            return null;
        }

        // forget one quest (a replay from the flow chart), keeping everything else in the record
        public static void Restart(WorldQuestDef q)
        {
            string head = Base(q);
            var keep = new List<string>();
            var options = new HashSet<string>();
            foreach (var c in q.choices) foreach (var opt in c.options) options.Add(opt.id);
            foreach (var id in InteractRecord.All) if (!id.StartsWith(head, StringComparison.Ordinal) && !options.Contains(id)) keep.Add(id);
            InteractRecord.Load(keep);
            Changed?.Invoke();
        }

        // daily quests leave a few ids a day: keep today and yesterday
        static void PruneOldDailies()
        {
            int today = DayReader();
            bool any = false; var keep = new List<string>();
            foreach (var id in InteractRecord.All)
            {
                if (id.StartsWith("wq.d", StringComparison.Ordinal))
                {
                    int dot = id.IndexOf('.', 4);
                    if (dot > 4 && int.TryParse(id.Substring(4, dot - 4), out int day) && day < today - 1) { any = true; continue; }
                }
                keep.Add(id);
            }
            if (any) InteractRecord.Load(keep);
        }
    }
}
