using System;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // How much of the driving the mice and 岁月 take on.
    public enum DriveMode { Hardcore, Assist, Learn, Auto }

    // The jobs that can be done for the driver, most urgent first. The two at the top protect the train; the rest are errands.
    public enum Chore { SafeBrake, CutPower, InsertKey, Master, FuelPump, StartEngine, CloseDoors, SetForward, ReleaseParking, ReleaseIndependent, ReleaseBrake, EngageAuto, ApplyParking }

    // What the cab looks like at one moment, as far as the jobs care.
    public struct CabSnapshot
    {
        public bool key, master, pump, started, running, forward, reverserSet, parking, doorsOpen, autoActive;
        public float speedKmh, limitKmh, pipeKpa, mainKpa, cylinderKpa, independent;
        public int throttle, brake;          // brake: 0 缓解, 1 运转, 2 初制, 3 全制, 4 紧急
        public bool noAuto;                  // the automatic run cannot drive from here (tail cab)
    }

    // How the driver has handled one job so far.
    [Serializable] public sealed class ChoreHabit
    {
        public int player, mouse, vetoes, samples;
        public float mean, dev;              // seconds from the job falling due to the driver doing it
    }

    [Serializable] public sealed class DrivingHabits
    {
        public ChoreHabit[] jobs = Array.Empty<ChoreHabit>();
        public ChoreHabit this[Chore c]
        {
            get
            {
                int n = Enum.GetValues(typeof(Chore)).Length;
                if (jobs == null || jobs.Length != n) { var old = jobs; jobs = new ChoreHabit[n]; for (int i = 0; i < n; i++) jobs[i] = old != null && i < old.Length && old[i] != null ? old[i] : new ChoreHabit(); }
                return jobs[(int)c];
            }
        }
    }

    // The decision rules, free of the scene so they can be tested on their own.
    //   Hardcore  nothing is done for the driver.
    //   Assist    the errands are done as they fall due; power and brake stay with the driver.
    //   Learn     a job becomes the mice's once the driver has done it Repeats times, or keeps leaving it for longer than Reluctant
    //             seconds. Until then they only step in when it is overdue by more than this driver usually takes. Overspeed is caught.
    //   Auto      everything, from the key to the automatic run and the parking brake at the end; any manual input pauses it.
    // In every mode: a job the driver undoes soon after the mice did it is left alone until the driver does it again themselves.
    public sealed class DrivingAssist
    {
        public const float Walk = 1.2f, VetoWindow = 20f, Reluctant = 12f, Unknown = 15f, Soonest = 6f, Latest = 30f, SecureAfter = 8f;
        public const int Repeats = 3, GiveUp = 2;
        static readonly int Count = Enum.GetValues(typeof(Chore)).Length;
        public DriveMode mode;
        public bool suspended;               // Auto only: the driver has taken over
        public DrivingHabits habits = new DrivingHabits();
        public event Action<Chore> Learned, Vetoed, PlayerDid;
        readonly float[] due = new float[Count]; readonly float[] since = new float[Count]; readonly bool[] held = new bool[Count], was = new bool[Count];
        bool ran, moved, finished; float standing; Chore? walking; float walked;

        public bool Finished => finished;
        public bool Held(Chore c) => held[(int)c];
        public void Reset() { ran = moved = finished = suspended = false; standing = 0f; walking = null; for (int i = 0; i < Count; i++) { due[i] = 0f; since[i] = 1000f; held[i] = was[i] = false; } }
        public DrivingAssist() => Reset();
        public void AutoRunEnded() => finished = true;

        static bool Safety(Chore c) => c == Chore.SafeBrake || c == Chore.CutPower;

        bool Due(Chore c, in CabSnapshot s)
        {
            bool still = Mathf.Abs(s.speedKmh) < .36f, ready = s.running && s.reverserSet && still && s.throttle == 0;
            bool stay = s.noAuto && mode == DriveMode.Auto;      // nothing to drive off with: leave the train held
            switch (c)
            {
                case Chore.SafeBrake: return s.limitKmh > 0f && s.speedKmh > s.limitKmh + 8f && s.brake < 2;
                case Chore.CutPower: return s.limitKmh > 0f && s.speedKmh > s.limitKmh + 3f && s.throttle > 0;
                case Chore.InsertKey: return !s.key && !ran;
                case Chore.Master: return s.key && !s.master && !ran;
                case Chore.FuelPump: return s.master && !s.pump && !s.started && !ran;
                case Chore.StartEngine: return s.key && s.master && s.pump && !s.started && !ran && !s.reverserSet && s.throttle == 0 && still;
                case Chore.CloseDoors: return s.doorsOpen && ready && s.brake <= 1;
                case Chore.SetForward: return s.running && !s.reverserSet && !moved && still && s.throttle == 0;
                case Chore.ReleaseParking: return ready && !stay && s.parking && s.brake <= 1 && s.pipeKpa >= 470f && s.mainKpa >= 600f;
                case Chore.ReleaseIndependent: return ready && !s.parking && s.brake <= 1 && s.independent > .01f;
                case Chore.ReleaseBrake: return ready && !finished && !stay && s.forward && s.brake > 1;      // the parking brake may still be holding
                case Chore.EngageAuto: return ready && !finished && !s.noAuto && !s.parking && s.forward && s.brake <= 1 && !s.autoActive && !s.doorsOpen && s.independent <= .01f && s.pipeKpa >= 470f && s.mainKpa >= 600f && s.cylinderKpa < 20f;
                default: return moved && standing >= SecureAfter && !s.parking && s.brake >= 3 && s.running && s.throttle == 0 && !s.autoActive;
            }
        }

        static bool Done(Chore c, in CabSnapshot s)
        {
            switch (c)
            {
                case Chore.SafeBrake: return s.brake >= 2;
                case Chore.CutPower: return s.throttle == 0;
                case Chore.InsertKey: return s.key;
                case Chore.Master: return s.master;
                case Chore.FuelPump: return s.pump;
                case Chore.StartEngine: return s.started;
                case Chore.CloseDoors: return !s.doorsOpen;
                case Chore.SetForward: return s.reverserSet;
                case Chore.ReleaseParking: return !s.parking;
                case Chore.ReleaseIndependent: return s.independent <= .01f;
                case Chore.ReleaseBrake: return s.brake <= 1;
                case Chore.EngageAuto: return s.autoActive;
                default: return s.parking;
            }
        }

        public bool IsLearned(Chore c)
        {
            var h = habits[c];
            return !Safety(c) && h.vetoes < GiveUp && (h.player >= Repeats * (1 + h.vetoes) || h.vetoes == 0 && h.samples >= 2 && h.mean > Reluctant);
        }

        public float Patience(Chore c) { var h = habits[c]; return Mathf.Clamp(h.samples > 0 ? h.mean + 2f * h.dev : Unknown, Soonest, Latest); }

        // how long a job must have been due before the mice go for it; negative = never
        public float Wait(Chore c)
        {
            if (mode == DriveMode.Hardcore || !Safety(c) && held[(int)c]) return -1f;
            bool core = c == Chore.InsertKey || c == Chore.ReleaseBrake || c == Chore.EngageAuto;
            switch (mode)
            {
                case DriveMode.Assist: return core || Safety(c) ? -1f : 0f;
                case DriveMode.Learn:
                    if (c == Chore.SafeBrake) return 8f;
                    if (c == Chore.CutPower) return 6f;
                    if (core || habits[c].vetoes >= GiveUp) return -1f;
                    return IsLearned(c) ? 0f : Patience(c);
                default: return suspended ? -1f : Safety(c) ? 4f : 0f;
            }
        }

        // one step of time; returns the job the mice have just arrived at, which the caller now performs and confirms with MouseDid
        public Chore? Tick(in CabSnapshot s, float dt)
        {
            if (!s.key) ran = moved = finished = false;
            if (s.running) ran = true;
            if (Mathf.Abs(s.speedKmh) > 5f) moved = true;
            standing = Mathf.Abs(s.speedKmh) < .36f && s.brake >= 3 ? standing + dt : 0f;
            Chore? next = null;
            for (int i = 0; i < Count; i++)
            {
                var c = (Chore)i; since[i] += dt;
                bool now = Due(c, s);
                if (was[i] && !now && Done(c, s))
                {
                    if (since[i] > Walk) Mine(c, due[i]);          // the driver did it
                    held[i] = false; due[i] = 0f;
                }
                if (now)
                {
                    if (!was[i] && since[i] < VetoWindow && !Safety(c)) { held[i] = true; habits[c].vetoes++; since[i] = 1000f; Vetoed?.Invoke(c); }
                    due[i] += dt;
                }
                else due[i] = 0f;
                was[i] = now;
                if (now && next == null) { float wait = Wait(c); if (wait >= 0f && due[i] >= wait) next = c; }
            }
            if (next == null) { walking = null; walked = 0f; return null; }
            if (walking != next) { walking = next; walked = 0f; }
            walked += dt;
            if (walked < Walk) return null;
            walked = 0f; walking = null; return next;
        }

        void Mine(Chore c, float delay)
        {
            if (mode == DriveMode.Auto) return;
            bool before = IsLearned(c); var h = habits[c];
            h.player++;
            if (h.samples == 0) { h.mean = delay; h.dev = delay * .5f; }
            else { h.dev = Mathf.Lerp(h.dev, Mathf.Abs(delay - h.mean), .3f); h.mean = Mathf.Lerp(h.mean, delay, .3f); }
            h.samples++;
            PlayerDid?.Invoke(c);
            if (!before && IsLearned(c) && mode == DriveMode.Learn) Learned?.Invoke(c);
        }

        // the caller carried the job out (or tried to); a job that worked is remembered so undoing it counts as "leave that to me"
        public void MouseDid(Chore c, bool worked)
        {
            int i = (int)c; due[i] = 0f;
            if (!worked) return;
            since[i] = 0f; was[i] = false; habits[c].mouse++;
        }
    }
}
