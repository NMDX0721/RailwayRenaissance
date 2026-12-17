using System;

namespace RailwayRenaissance.World.EditorTools.Crossing185
{
    // Game presentation only. Neither train authority nor a route/interlocking solver.
    internal sealed class CrossingSequence
    {
        internal enum Zone { Unknown, Clear, Approaching, Occupied }
        internal enum Phase { Open, Warning, Lowering, Down, Waiting, Raising }
        internal const float Raised = 82f;
        internal const double PrewarnSeconds = 1.35, ClearSeconds = 1.8;
        internal const double LowerDegreesPerSecond = 42, RaiseDegreesPerSecond = 34;

        internal Zone Track { get; private set; }
        internal Phase Road { get; private set; } = Phase.Down;
        internal double Degrees { get; private set; }
        internal bool Held { get; private set; }
        internal bool Flashing => Road != Phase.Open;
        internal bool LeftFlash => Flashing && beaconTime % .96 < .48;
        internal bool RightFlash => Flashing && !LeftFlash;
        internal bool CanCrossRoad => Road == Phase.Open;
        internal double RemainingSeconds => Road switch
        {
            Phase.Warning => PrewarnSeconds - warningTime,
            Phase.Lowering => Degrees / LowerDegreesPerSecond,
            Phase.Waiting => ClearSeconds - clearTime,
            Phase.Raising => (Raised - Degrees) / RaiseDegreesPerSecond,
            _ => 0
        };
        double warningTime, clearTime, beaconTime;
        bool initialized;

        internal static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        static double Spend(ref double elapsed,double target,double step)
        {
            double remaining=Math.Max(0,target-elapsed);
            if(step>=remaining)
            {
                // Snap exactly to the boundary rather than losing the unused portion of a tick
                // to elapsed + (target - elapsed) rounding just below target.
                elapsed=target;
                return step-remaining;
            }
            elapsed+=step;
            return 0;
        }

        // 'station' is the leading vehicle's CENTRE, not the nose. The body extends
        // backwards by the actual last follower offset even when running in reverse.
        internal static Zone Read(double station, double trailing, double speed,
            double crossing, double halfRoad, double halfCar)
        {
            if (!Finite(station) || !Finite(trailing) || !Finite(speed) || !Finite(crossing) ||
                !Finite(halfRoad) || !Finite(halfCar) || trailing < 0 || halfRoad <= 0 || halfCar <= 0)
                return Zone.Unknown;
            double noseGap = crossing - halfRoad - (station + halfCar);
            double tailGap = (station - trailing - halfCar) - (crossing + halfRoad);
            if (noseGap <= 0 && tailGap <= 0) return Zone.Occupied;
            // Approaching in either direction. Keep the gate down if stopped nearby.
            bool forward = noseGap > 0;
            double signedSpeed = forward ? speed : -speed;
            double band = signedSpeed < -.05 ? 3.0 : Math.Max(56.0, signedSpeed * 5.2);
            return (forward ? noseGap : tailGap) <= band ? Zone.Approaching : Zone.Clear;
        }

        internal void Step(Zone track, bool held, double dt)
        {
            if (!Finite(dt) || dt < 0) { track = Zone.Unknown; dt = 0; }
            if ((int)track < (int)Zone.Unknown || (int)track > (int)Zone.Occupied) track = Zone.Unknown;
            double elapsed = dt;
            Track = track;
            Held = held;
            bool demand = held || track != Zone.Clear;
            if (!initialized)
            {
                initialized = true;
                Degrees = demand ? 0 : Raised;
                Road = demand ? Phase.Down : Phase.Open;
            }
            if (demand)
            {
                clearTime = 0;
                // A missing train, a teleported car or a discontinuity is never interpreted as release.
                if (track == Zone.Occupied || track == Zone.Unknown)
                    Degrees = 0;
                if (Degrees == 0) Road = Phase.Down;
                else
                {
                    if (Road == Phase.Open || Road == Phase.Warning || (Road == Phase.Waiting && Degrees >= Raised))
                    {
                        dt = Spend(ref warningTime,PrewarnSeconds,dt);
                    }
                    if (Degrees >= Raised && warningTime < PrewarnSeconds) Road = Phase.Warning;
                    else
                    {
                        Degrees = Math.Max(0, Degrees - dt * LowerDegreesPerSecond);
                        Road = Degrees == 0 ? Phase.Down : Phase.Lowering;
                    }
                }
            }
            else
            {
                if (Road != Phase.Open)
                {
                    dt = Spend(ref clearTime,ClearSeconds,dt);
                    if (clearTime < ClearSeconds) Road = Phase.Waiting;
                    else
                    {
                        Degrees = Math.Min(Raised, Degrees + dt * RaiseDegreesPerSecond);
                        Road = Degrees >= Raised ? Phase.Open : Phase.Raising;
                    }
                }
                if (Road == Phase.Open) warningTime = 0;
            }
            if (!Flashing) beaconTime = 0;
            else beaconTime = (beaconTime + elapsed % .96) % .96;
        }
    }

    // Pose stream for the opt-in game review. It must never command the train or an actual signal.
    internal sealed class CrossingTrace
    {
        internal enum Fault { None, Source, Cars, OffRoute, Pose, BadSample, Jump, Recovering }
        internal const double SettleSeconds = .40;
        internal const double SpeedDeadband = .12;
        internal const double ExitMargin = 3.0;
        bool hasSample, settling, departed;
        int side;
        double lastStation, lastSpeed, exitPeak, recovery;
        internal CrossingSequence.Zone Zone { get; private set; }
        internal Fault Error { get; private set; }
        internal double NearEnd { get; private set; } = double.NaN;
        internal double FarEnd { get; private set; } = double.NaN;
        internal double Gap { get; private set; } = double.NaN;
        internal bool Stopped => Math.Abs(lastSpeed) <= SpeedDeadband;
        internal bool FromStation => side < 0;
        internal bool Forward => lastSpeed>SpeedDeadband;
        internal bool Leaving => side*lastSpeed>SpeedDeadband;

        internal CrossingSequence.Zone Lose(Fault error)
        {
            hasSample=departed=false;
            settling=true;
            recovery=0;
            Error=error;
            NearEnd=FarEnd=Gap=double.NaN;
            return Zone=CrossingSequence.Zone.Unknown;
        }

        internal void RebaseReview() // only the test harness reposes the scene between captures
        {
            hasSample=settling=departed=false;
            recovery=0;
        }

        internal CrossingSequence.Zone Observe(double station,double trailing,double speed,
            double crossing,double halfRoad,double halfCar,double dt)
        {
            var raw=CrossingSequence.Read(station,trailing,speed,crossing,halfRoad,halfCar);
            if(raw==CrossingSequence.Zone.Unknown || !CrossingSequence.Finite(dt) || dt<0)
                return Lose(Fault.BadSample);
            double nose=station+halfCar, rear=station-trailing-halfCar;
            if(!CrossingSequence.Finite(nose) || !CrossingSequence.Finite(rear))
                return Lose(Fault.BadSample);
            if(hasSample && Math.Abs(station-lastStation)>.9+Math.Min(.35,dt)*Math.Max(Math.Abs(lastSpeed),Math.Abs(speed)))
                return Lose(Fault.Jump);

            if(settling) recovery += hasSample ? Math.Min(dt,.12) : 0;
            lastStation=station;
            lastSpeed=speed;
            hasSample=true;
            NearEnd=rear;FarEnd=nose;
            int region=nose<crossing-halfRoad?-1:rear>crossing+halfRoad?1:0;
            bool sameSide=region==side && CrossingSequence.Finite(Gap);
            double priorGap=Gap;
            if(!sameSide)
            {
                side=region;
                departed=false;
            }
            Gap=region<0 ? crossing-halfRoad-nose : region>0 ? rear-crossing-halfRoad : 0;

            if(settling && recovery<SettleSeconds)
            {
                Error=Fault.Recovering;
                return Zone=CrossingSequence.Zone.Unknown;
            }
            settling=false;
            Error=Fault.None;
            if(region==0)
            {
                departed=false;
                return Zone=CrossingSequence.Zone.Occupied;
            }

            // Avoid bouncing into "approaching" merely because a departing train stopped.
            // Only latch after real outward travel past the buffer; cancel on an actual reverse
            // or even a slow continuous increase in proximity.
            double outward=side*speed;
            bool compression=departed && Gap<exitPeak-.36;
            if(outward < -SpeedDeadband || Gap<=ExitMargin || compression)
                departed=false;
            if(outward > SpeedDeadband && Gap>ExitMargin+.45 && sameSide && Gap>priorGap+.001)
            {
                if(!departed) exitPeak=Gap;
                departed=true;
            }
            if(compression && !departed && Gap<=56)
                return Zone=CrossingSequence.Zone.Approaching;
            if(departed)
            {
                exitPeak=Math.Max(exitPeak,Gap);
                return Zone=CrossingSequence.Zone.Clear;
            }
            if(outward < -SpeedDeadband)
            {
                double band=Math.Max(56,-outward*5.2)+(Zone==CrossingSequence.Zone.Approaching?4:0);
                return Zone=Gap<=band ? CrossingSequence.Zone.Approaching : CrossingSequence.Zone.Clear;
            }
            if(outward > SpeedDeadband)
                return Zone=Gap<=ExitMargin+.45 ? CrossingSequence.Zone.Approaching : CrossingSequence.Zone.Clear;
            return Zone=Gap<=56 ? CrossingSequence.Zone.Approaching : CrossingSequence.Zone.Clear;
        }
    }

    // The same debouncer is used by in-world P and the editor preview button.
    internal sealed class CrossingDeskInput
    {
        internal const double Cooldown = .32;
        double last = double.NegativeInfinity;
        bool needsRelease;
        internal bool Ready(double now) => CrossingSequence.Finite(now) && now-last>=Cooldown;
        internal bool Request(double now)
        {
            if(!Ready(now)) return false;
            last=now;
            return true;
        }
        internal bool Poll(bool down,bool pressed,bool atDesk,double now)
        {
            if(!down) { needsRelease=false; return false; }
            if(!pressed || needsRelease) { needsRelease=true; return false; }
            needsRelease=true;
            return atDesk && Request(now);
        }
    }
}
