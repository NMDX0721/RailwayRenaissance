using System;
using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Operations
{
    // The line's working day in the 3D world: the timetable of the current dispatch plan, when each train really left and arrived,
    // the tickets sold on the platforms and the fares lost. Content lives in Resources/Operations/timetable.json.
    //
    // Everything is written to InteractRecord (saved with the numbered save slots), one id per fact:
    //   op.d<day>.<service>.dep=<minutes late>   op.d<day>.<service>.arr=<minutes late>   (negative = early)
    //   op.d<day>.sold.<n>=<fare>   a ticket sold at a window or checked at a gate (paid at once, GameData.AddMoney)
    //   op.d<day>.lost.<n>=<fare>   a passenger who gave up and left, or got off without paying
    //   op.d<day>.refund.<n>=<fare> a ticket holder who gave up: the fare is paid back
    // Fares go by distance (user, 2026-12-05): the stage table in timetable.json, from the station kilometres; the whole 23 km line
    // is the settled 35 沙币. A record without "=<fare>" counts as the Wufeng–Chashan fare.
    // The day's settlement (GameData.AdvanceDay) reads three numbers this class keeps current: the fares already collected (so they
    // are not counted twice), the fares lost, and a punctuality factor on the passenger flow. Services that nobody drove in 3D do not
    // count either way: the tablet-only day keeps the settlement as it was.
    public static class LineOperations
    {
        public const string ResourcePath = "Operations/timetable";

        public static Func<int> DayReader = () => GameData.GetDay();
        public static Func<int> PlanReader = () => GameData.SelectedDispatchPlanIndex;
        public static bool PayFares = true;                  // tests turn the money off
        public static event Action Changed;

        static TimetableFile file;
        static int countsDay = int.MinValue, sold, lost, refunded, soldFare, lostFare, refundedFare;

        public static OpsSettings Settings { get { Ensure(); return file.settings; } }

        public static void Ensure() { if (file == null) Use(Resources.Load<TextAsset>(ResourcePath)?.text); }

        public static void Use(string json)
        {
            TimetableFile parsed = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { parsed = JsonUtility.FromJson<TimetableFile>(json); }
                catch (Exception e) { Debug.LogError("[LineOperations] timetable.json: " + e.Message); }
            }
            file = parsed ?? new TimetableFile();
            file.settings ??= new OpsSettings();
            file.settings.stations ??= new FareStation[0];
            file.settings.fareStages ??= new FareStage[0];
            file.plans ??= new TimetablePlan[0];
            foreach (var p in file.plans) p.services ??= new ServiceDef[0];
            countsDay = int.MinValue;
            Prune();
        }

        // ---------------------------------------------------------------- the timetable
        // the plan's trip count follows GameData: 保守 3, 标准 4, 加开 5
        public static int TripsForPlan(int index) => index == 0 ? 3 : index == 2 ? 5 : 4;

        public static ServiceDef[] Services()
        {
            Ensure();
            int trips = TripsForPlan(PlanReader());
            foreach (var p in file.plans) if (p.trips == trips) return p.services;
            return file.plans.Length > 0 ? file.plans[0].services : new ServiceDef[0];
        }

        public static ServiceDef Service(string id) { foreach (var s in Services()) if (s.id == id) return s; return null; }

        static string Day(int day) => "op.d" + day + ".";
        static string Today => Day(DayReader());

        // minutes late, or null when not recorded
        public static int? Departed(ServiceDef s, int? day = null) => Read((day.HasValue ? Day(day.Value) : Today) + s.id + ".dep=");
        public static int? Arrived(ServiceDef s, int? day = null) => Read((day.HasValue ? Day(day.Value) : Today) + s.id + ".arr=");

        static int? Read(string head)
        {
            foreach (var id in InteractRecord.All)
                if (id.StartsWith(head, StringComparison.Ordinal) && int.TryParse(id.Substring(head.Length), out int v)) return v;
            return null;
        }

        public static bool OnTime(int minutesLate) => minutesLate >= -1 && minutesLate <= Settings.onTimeMinutes;

        // the service a train leaving `station` at `hour` runs: the nearest not yet run, from an hour before to the late limit after
        public static ServiceDef MatchDeparture(string station, float hour)
        {
            ServiceDef best = null; float bestGap = float.MaxValue; float now = hour * 60f;
            foreach (var s in Services())
            {
                if (s.from != station || Departed(s).HasValue) continue;
                float gap = now - s.dep * 60f;
                if (gap < -Settings.matchBeforeMinutes || gap > Settings.matchAfterMinutes) continue;
                if (Mathf.Abs(gap) < bestGap) { bestGap = Mathf.Abs(gap); best = s; }
            }
            return best;
        }

        public static ServiceDef RecordDeparture(string station, float hour)
        {
            var s = MatchDeparture(station, hour); if (s == null) return null;
            InteractRecord.Add(Today + s.id + ".dep=" + Mathf.RoundToInt(hour * 60f - s.dep * 60f));
            Publish(); return s;
        }

        // arriving at `station`: the service that left for it and has not arrived yet
        public static ServiceDef RecordArrival(string station, float hour)
        {
            ServiceDef hit = null;
            foreach (var s in Services()) if (s.to == station && Departed(s).HasValue && !Arrived(s).HasValue) hit = s;
            if (hit == null) return null;
            InteractRecord.Add(Today + hit.id + ".arr=" + Mathf.RoundToInt(hour * 60f - hit.arr * 60f));
            Publish(); return hit;
        }

        // the next service from a station that has not left yet (null after the last one)
        public static ServiceDef NextFrom(string station, float hour)
        {
            ServiceDef best = null;
            foreach (var s in Services())
            {
                if (s.from != station || Departed(s).HasValue) continue;
                if (hour * 60f - s.dep * 60f > Settings.matchAfterMinutes) continue;   // given up on
                if (best == null || s.dep < best.dep) best = s;
            }
            return best;
        }

        // ---------------------------------------------------------------- punctuality
        // share of the services driven that day that left on time; -1 when none was driven.
        // Read from that day's own departure records, not today's plan: changing the dispatch plan must not rewrite past days.
        public static float OnTimeRate(int day)
        {
            var (run, ok) = DayCounts(day);
            return run == 0 ? -1f : ok / (float)run;
        }

        public static (int run, int onTime) TodayCounts() => DayCounts(DayReader());

        // every op.d<day>.<service>.dep=<minutes late> record of that day, whatever plan it was run under
        static (int run, int onTime) DayCounts(int day)
        {
            int run = 0, ok = 0; string head = Day(day);
            foreach (var id in InteractRecord.All)
            {
                if (!id.StartsWith(head, StringComparison.Ordinal)) continue;
                int at = id.IndexOf(".dep=", head.Length, StringComparison.Ordinal);
                if (at <= head.Length || id.IndexOf('.', head.Length, at - head.Length) >= 0) continue;   // a service id, then .dep=
                if (!int.TryParse(id.Substring(at + 5), out int late)) continue;
                run++; if (OnTime(late)) ok++;
            }
            return (run, ok);
        }

        // over the last `days` days that had any 3D service; -1 when none
        public static float RecentRate(int days = 7)
        {
            int today = DayReader(); float sum = 0f; int n = 0;
            for (int d = today; d > today - days; d--) { float r = OnTimeRate(d); if (r >= 0f) { sum += r; n++; } }
            return n == 0 ? -1f : sum / n;
        }

        // the factor on today's passenger flow at settlement: 0.9 when nothing left on time, 1.1 when everything did
        public static float PunctualityFactor()
        {
            float r = OnTimeRate(DayReader());
            return r < 0f ? 1f : Mathf.Lerp(Settings.factorAllLate, Settings.factorAllOnTime, r);
        }

        // ---------------------------------------------------------------- fares
        public static int SoldToday { get { Count(); return sold; } }
        public static int LostToday { get { Count(); return lost; } }
        public static int RefundedToday { get { Count(); return refunded; } }
        public static int FaresCollectedToday { get { Count(); return soldFare - refundedFare; } }
        public static int FaresLostToday { get { Count(); return lostFare; } }

        // fare < 0: the Wufeng–Chashan fare, the only section the 3D corridor has
        public static void Sell(int fare = -1) { fare = Fare(fare); InteractRecord.Add(Today + "sold." + SoldToday + "=" + fare); sold++; soldFare += fare; if (PayFares) GameData.AddMoney(fare); Publish(); }
        public static void Lose(int fare = -1) { fare = Fare(fare); InteractRecord.Add(Today + "lost." + LostToday + "=" + fare); lost++; lostFare += fare; Publish(); }
        public static void Refund(int fare = -1) { fare = Fare(fare); InteractRecord.Add(Today + "refund." + RefundedToday + "=" + fare); refunded++; refundedFare += fare; if (PayFares) GameData.AddMoney(-fare); Publish(); }

        static int Fare(int fare) => fare >= 0 ? fare : FareBetween("wufeng", "chashan");

        // station kilometres along the line (雾峰 0, 茶山 8, 松桥 15, 矿区 23); -1 when unknown
        public static float Km(string station)
        {
            foreach (var s in Settings.stations) if (s != null && s.id == station) return s.km;
            return -1f;
        }

        // the stage fare for a ride between two stations: the first stage whose distance covers it, the top stage beyond the table
        public static int FareBetween(string from, string to)
        {
            var stages = Settings.fareStages;
            if (stages == null || stages.Length == 0) return FullLineFare;
            float a = Km(from), b = Km(to);
            float km = a < 0f || b < 0f ? stages[stages.Length - 1].upToKm : Mathf.Abs(a - b);
            foreach (var st in stages) if (km <= st.upToKm + .01f) return st.fare;
            return stages[stages.Length - 1].fare;
        }

        // the settled single ticket for the whole 23 km line, as GameData.TicketPrice
        public const int FullLineFare = 35;

        static void Count()
        {
            int day = DayReader(); if (day == countsDay) return;
            countsDay = day; sold = lost = refunded = soldFare = lostFare = refundedFare = 0;
            string head = Day(day);
            foreach (var id in InteractRecord.All)
            {
                if (!id.StartsWith(head, StringComparison.Ordinal)) continue;
                string rest = id.Substring(head.Length);
                if (rest.StartsWith("sold.", StringComparison.Ordinal)) { sold++; soldFare += Amount(rest); }
                else if (rest.StartsWith("lost.", StringComparison.Ordinal)) { lost++; lostFare += Amount(rest); }
                else if (rest.StartsWith("refund.", StringComparison.Ordinal)) { refunded++; refundedFare += Amount(rest); }
            }
        }

        static int Amount(string rest)
        {
            int eq = rest.IndexOf('=');
            return eq > 0 && int.TryParse(rest.Substring(eq + 1), out int f) && f >= 0 ? f : Fare(-1);
        }

        // a save was loaded or the day turned: count again from the record
        public static void Recount() { countsDay = int.MinValue; Publish(); }

        // keeps the numbers the day's settlement reads up to date
        public static void Publish()
        {
            Count();
            GameData.WorldFaresCollectedToday = FaresCollectedToday;
            GameData.WorldFaresLostToday = FaresLostToday;
            GameData.WorldPunctualityFactor = PunctualityFactor();
            GameData.WorldOpsSummary = SoldToday + LostToday > 0 || TodayCounts().run > 0 ? Summary() : "";
            Changed?.Invoke();
        }

        public static string Summary()
        {
            var (run, ok) = TodayCounts();
            string s = run > 0 ? $"今日实跑 {run} 趟，准点 {ok} 趟" : "今日未实跑";
            s += $"；站台售票与补票 {SoldToday - RefundedToday} 张（已当场入账）";
            if (LostToday > 0) s += $"；流失乘客 {LostToday} 人";
            return s;
        }

        // keeps the last eight days
        static void Prune()
        {
            int today = DayReader(); var keep = new List<string>(); bool any = false;
            foreach (var id in InteractRecord.All)
            {
                if (id.StartsWith("op.d", StringComparison.Ordinal))
                {
                    int dot = id.IndexOf('.', 4);
                    if (dot > 4 && int.TryParse(id.Substring(4, dot - 4), out int d) && d < today - 7) { any = true; continue; }
                }
                keep.Add(id);
            }
            if (any) InteractRecord.Load(keep);
        }

        public static string Clock(float hour) { int m = Mathf.FloorToInt(Mathf.Repeat(hour, 24f) * 60f + .5f) % 1440; return (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); }
        public static string StationName(string id) => id switch { "wufeng" => "雾峰", "chashan" => "茶山", "songqiao" => "松桥", "kuangqu" => "矿区", _ => id };
    }

    [Serializable]
    public sealed class TimetableFile
    {
        public OpsSettings settings = new OpsSettings();
        public TimetablePlan[] plans = new TimetablePlan[0];
    }

    // Tunable numbers. Fares go by distance: stations[] gives each station's kilometre, fareStages[] the fare up to each distance.
    [Serializable]
    public sealed class OpsSettings
    {
        public float onTimeMinutes = 3f;          // up to this late (and at most 1 minute early) counts as on time
        public float matchBeforeMinutes = 40f;    // a departure this early still runs that service
        public float matchAfterMinutes = 150f;    // and this late; later the service is given up
        public float factorAllLate = .9f, factorAllOnTime = 1.1f;   // passenger flow factor at settlement
        public FareStation[] stations =
        {
            new FareStation { id = "wufeng", km = 0f }, new FareStation { id = "chashan", km = 8f },
            new FareStation { id = "songqiao", km = 15f }, new FareStation { id = "kuangqu", km = 23f },
        };
        public FareStage[] fareStages =           // 沙币 a ticket, by distance; the whole line is the settled 35
        {
            new FareStage { upToKm = 8f, fare = 13 }, new FareStage { upToKm = 15f, fare = 23 }, new FareStage { upToKm = 23f, fare = 35 },
        };
        public float cabDayMinutes = 960f;        // the 3D day while driving: 1.5× real time, so a 20-minute run takes about 13 real minutes
        public int passengersPerService = 6;      // base, before season, trust and punctuality
        public int maxWaiting = 14;               // figures on one platform
        public float arriveBeforeMinutes = 60f;   // passengers come in over the hour before their train
        public float giveUpMinutes = 25f;         // a train this late starts losing waiting passengers
        public float ticketShare = .35f;          // passengers who come with a ticket already
        public float clerkMinutes = 9f;           // at a staffed station the clerk sells one ticket in this many minutes on his own
        public float gateWaitMinutes = 20f;       // ticketless passengers wait this long at the gate after getting off
    }

    [Serializable]
    public sealed class FareStation { public string id; public float km; }

    [Serializable]
    public sealed class FareStage { public float upToKm; public int fare; }

    [Serializable]
    public sealed class TimetablePlan
    {
        public int trips;
        public ServiceDef[] services = new ServiceDef[0];
    }

    [Serializable]
    public sealed class ServiceDef
    {
        public string id = "";        // train number, shown as "<id> 次"
        public string from = "", to = "";
        public float dep, arr;        // hours of the 3D day
        public bool staffed;          // unused for now: every service is driven by the player
    }
}
