using UnityEngine;

namespace RailwayRenaissance.Cab
{
    public enum TutorStep
    {
        InsertKey, Master, FuelPump, NeutralForStart, StartEngine, Cranking,
        Charging,
        CloseDoors, Forward, ReleaseBrake, ReleaseIndependent, ReleaseParking, CylinderRelease, Traction,
        Accelerate, Cruise, CutPower, TooFast, Brake, Stopping,
        Secure, Neutral, StopEngine, MasterOff, RemoveKey,
        Done
    }

    // why the same step is being asked for, where it changes what is worth saying
    public enum TutorWhy { Usual, ForStart, ForStop, OverLimit, StoppedShort, BrakedEarly, Creeping, Overshot }

    public struct TutorSnapshot
    {
        public CabSnapshot cab;          // forward = the reverser set forwards as seen from the driving end
        public float distance;           // metres to the stop point
        public bool overshot;            // the nose is past it
    }

    // The whole run, from a cold locomotive to the key back in the pocket, as a rule over what the cab looks like now: no script to fall
    // out of step with. Whatever the driver skips, undoes or does early, the next thing asked for is the next thing actually needed.
    // Free of the scene, so it can be tested on its own.
    public sealed class DriveTutor
    {
        public static readonly string[] Chapters = { "上电启机", "充风", "发车准备", "行车进站", "收车" };
        public static readonly int[] Slots = { 4, 1, 6, 4, 5 };
        public const float StopWindow = 15f, CreepWithin = 150f, Deceleration = .55f;

        public TutorStep Step { get; private set; }
        public TutorWhy Why { get; private set; }
        public int Chapter { get; private set; }
        public int Slot { get; private set; }
        public bool Departed => departed;
        public bool Arrived => arrived;
        bool departed, arrived, finished, freeRun, braking, slowing;     // slowing: braking off an overspeed, held until well under

        public void Reset() { departed = arrived = finished = freeRun = braking = slowing = false; Step = TutorStep.InsertKey; Why = TutorWhy.Usual; Chapter = Slot = 0; }

        // where the driver should start braking for a stop at this speed (one notch of the automatic brake, with time to act and for air to move)
        public static float BrakePoint(float speedKmh) { float v = speedKmh / 3.6f; return v * 2.5f + v * v / (2f * Deceleration); }

        TutorStep Say(TutorStep step, int slot, TutorWhy why = TutorWhy.Usual) { Step = step; Slot = slot; Why = why; return step; }

        public TutorStep Tick(in TutorSnapshot t)
        {
            var s = t.cab;
            if (finished) { Chapter = 4; return Say(TutorStep.Done, Slots[4]); }
            bool still = Mathf.Abs(s.speedKmh) < .36f;
            if (departed && still && !arrived && (t.distance <= StopWindow || t.overshot || freeRun)) arrived = true;
            if (arrived) return Secure(s, still, t.overshot);
            if (!s.key || !s.master || !s.started || !s.running) { if (still) departed = false; Chapter = 0; return Start(s); }
            if (!still && Mathf.Abs(s.speedKmh) > 3f && !departed) { departed = true; freeRun = t.distance <= StopWindow; }
            if (!still) return Run(t);
            braking = false;
            return Depart(s);
        }

        TutorStep Start(in CabSnapshot s)
        {
            if (!s.key) return Say(TutorStep.InsertKey, 0);
            if (!s.master) return Say(TutorStep.Master, 1);
            if (s.started) return Say(TutorStep.Cranking, 3);
            if (!s.pump) return Say(TutorStep.FuelPump, 2);
            if (s.throttle > 0) return Say(TutorStep.CutPower, 3, TutorWhy.ForStart);
            if (s.reverserSet) return Say(TutorStep.NeutralForStart, 3);
            return Say(TutorStep.StartEngine, 3);
        }

        TutorStep Depart(in CabSnapshot s)
        {
            var why = departed ? TutorWhy.StoppedShort : TutorWhy.Usual;
            bool air = s.mainKpa >= 600f && s.pipeKpa >= 470f;
            Chapter = departed ? 3 : air ? 2 : 1;
            // the train pipe only fills with the automatic brake released, so that comes before any waiting for air
            if (s.brake > 1) return Say(TutorStep.ReleaseBrake, departed ? 3 : air ? 2 : 0, why);
            if (!air) return Say(TutorStep.Charging, 0);
            if (s.doorsOpen) return Say(TutorStep.CloseDoors, departed ? 0 : 0, why);
            if (!s.forward) return Say(TutorStep.Forward, departed ? 0 : 1, why);
            if (s.independent > .01f) return Say(TutorStep.ReleaseIndependent, departed ? 0 : 3, why);
            if (s.parking) return s.throttle > 0 ? Say(TutorStep.CutPower, departed ? 0 : 4) : Say(TutorStep.ReleaseParking, departed ? 0 : 4, why);
            if (s.cylinderKpa >= 20f) return Say(TutorStep.CylinderRelease, departed ? 0 : 5, why);
            if (s.throttle == 0) return Say(TutorStep.Traction, departed ? 0 : 5, why);
            return Say(TutorStep.Accelerate, departed ? 0 : 5, why);
        }

        TutorStep Run(in TutorSnapshot t)
        {
            var s = t.cab; Chapter = 3;
            float speed = Mathf.Abs(s.speedKmh), point = BrakePoint(speed);
            // with no stop ahead (the run began at it) the lesson is simply: get going, then bring it to a stand
            bool near = freeRun ? speed >= 20f || braking : t.overshot || t.distance <= point;
            if (near) braking = true;
            // an overspeed is braked off to a few under the limit before anything is said about letting go
            if (s.limitKmh <= 0f || speed <= s.limitKmh - 4f) slowing = false;
            else if (speed > s.limitKmh + 1f) slowing = true;
            if (s.brake >= 2)
            {
                if (slowing && !near) return Say(TutorStep.TooFast, 1, TutorWhy.OverLimit);
                // braking well short of the point: let it off and roll nearer
                bool early = !freeRun && !t.overshot && speed > 6f && t.distance - point > 45f;     // off again once it has done its work
                if (early) { braking = false; return Say(TutorStep.ReleaseBrake, 1, s.limitKmh > 0f && speed > s.limitKmh - 8f ? TutorWhy.OverLimit : TutorWhy.BrakedEarly); }
                return Say(TutorStep.Stopping, 3, t.overshot ? TutorWhy.Overshot : TutorWhy.ForStop);
            }
            if (near)
            {
                if (s.throttle > 0) return Say(TutorStep.CutPower, 2, TutorWhy.ForStop);
                return Say(TutorStep.Brake, 2, t.overshot ? TutorWhy.Overshot : TutorWhy.ForStop);
            }
            braking = false;
            if (s.limitKmh > 0f && speed > s.limitKmh + 1f) return s.throttle > 0 ? Say(TutorStep.CutPower, 1, TutorWhy.OverLimit) : Say(TutorStep.TooFast, 1, TutorWhy.OverLimit);
            if (!freeRun && t.distance < CreepWithin)
            {
                if (s.throttle > 0 && speed > 8f) return Say(TutorStep.CutPower, 1, TutorWhy.Creeping);
                return s.throttle == 0 && speed < 3f ? Say(TutorStep.Traction, 1, TutorWhy.Creeping) : Say(TutorStep.Cruise, 1, TutorWhy.Creeping);
            }
            float aim = s.limitKmh > 0f ? Mathf.Min(25f, s.limitKmh - 8f) : 25f;
            return speed < aim ? Say(TutorStep.Accelerate, 0) : Say(TutorStep.Cruise, 1);
        }

        TutorStep Secure(in CabSnapshot s, bool still, bool overshot)
        {
            Chapter = 4;
            if (!still) return s.throttle > 0 ? Say(TutorStep.CutPower, 0, TutorWhy.ForStop) : Say(TutorStep.Brake, 0, TutorWhy.ForStop);
            var why = overshot ? TutorWhy.Overshot : TutorWhy.Usual;
            // once the engine is stopping nothing earlier is asked for again
            if (s.started)
            {
                if (s.throttle > 0) return Say(TutorStep.CutPower, 0, TutorWhy.ForStop);
                if (!s.parking) return Say(TutorStep.Secure, 0, why);
                if (s.reverserSet) return Say(TutorStep.Neutral, 1, why);
                return Say(TutorStep.StopEngine, 2, why);
            }
            if (!s.parking) return Say(TutorStep.Secure, 0, why);
            if (s.reverserSet) return Say(TutorStep.Neutral, 1, why);
            if (s.master) return Say(TutorStep.MasterOff, 3);
            if (s.key) return Say(TutorStep.RemoveKey, 4);
            finished = true; return Say(TutorStep.Done, Slots[4]);
        }
    }
}
