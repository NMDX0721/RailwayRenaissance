using System;
using RailwayRenaissance.Cab.Simulation;

namespace RailwayRenaissance.Cab.Research
{
    // Automatic running on a posted line with grades (the Wufeng corridor) to the next station ahead.
    // It holds a little under each posted limit, brakes early for a lower one, and starts the final stop when a copy of the
    // simulation, run forward with the brake on and the line's grades, would come to rest at the stop mark. It therefore knows
    // the plant exactly: a driving aid for the game, not one of the research controllers and not comparable with them.
    public sealed class CorridorAtoPilot
    {
        const double Margin = 1.0;          // m/s under the posted limit
        const double EaseDecel = .25;       // m/s² planned for slowing to a lower limit
        const double Window = 5;            // m either side of the stop mark

        readonly double[] starts, limits;   // where each limit begins (line positions, ascending) and what it is (m/s)
        readonly Func<double, double> grade;
        readonly CabSimulation forecast;
        bool braking, stopping;

        public double Target { get; }
        public bool Arrived { get; private set; }
        public bool Intervention { get; private set; }

        public CorridorAtoPilot(double target, double[] starts, double[] limits, Func<double, double> grade, int seed, SimulationConfig config = null)
        {
            if (starts == null || limits == null || starts.Length == 0 || starts.Length != limits.Length) throw new ArgumentException("Invalid line limits");
            for (int i = 0; i < limits.Length; i++)
                if (!(limits[i] > Margin) || i > 0 && !(starts[i] > starts[i - 1])) throw new ArgumentException("Invalid line limits");
            Target = target; this.starts = (double[])starts.Clone(); this.limits = (double[])limits.Clone();
            this.grade = grade ?? (_ => 0);
            forecast = new CabSimulation(seed, config);
        }

        public double LimitAt(double position)
        {
            int i = 0; while (i + 1 < starts.Length && position >= starts[i + 1]) i++;
            return limits[i];
        }

        // the speed to hold here: under this limit, and low enough to ease down to every lower one ahead
        double Allowed(double position, double speed)
        {
            double allowed = LimitAt(position) - Margin;
            for (int i = 0; i < starts.Length; i++)
            {
                double ahead = starts[i] - position;
                if (ahead <= 0 || ahead > 1500) continue;
                double next = limits[i] - Margin, room = Math.Max(0, ahead - speed * 6);      // 6 s for the brake to build up
                allowed = Math.Min(allowed, Math.Sqrt(next * next + 2 * EaseDecel * room));
            }
            return allowed;
        }

        // where the train would stand if the common brake were put on now and left on
        double RestingPlace(SimulationState state, SimulationInput input)
        {
            forecast.Restore(state);
            var u = new SimulationInput
            {
                Master = input.Master, FuelPump = input.FuelPump, EngineRun = input.EngineRun, ParkingBrake = false,
                Direction = input.Direction, Throttle = 0, Brake = 2, RailGrip = input.RailGrip, AmbientC = input.AmbientC,
                AuxiliaryLoadW = input.AuxiliaryLoadW, CoolingFailure = input.CoolingFailure, CompressorFailure = input.CompressorFailure,
            };
            for (int i = 0; i < 6000; i++)
            {
                u.GradePermille = grade(forecast.State.PositionM);
                forecast.Step(u);
                if (forecast.State.SpeedMps < .01 && i > 25) break;
            }
            return forecast.State.PositionM;
        }

        AtoCommand Command(int throttle, int brake, string reason) => new AtoCommand(throttle, brake, reason);

        public AtoCommand Decide(SimulationState state, SimulationInput input)
        {
            double position = state.PositionM, speed = state.SpeedMps, remaining = Target - position;
            if (Intervention) return Command(0, 3, "保持全制动");
            if (speed < -.5 || remaining < -Window) { Intervention = true; return Command(0, 3, remaining < -Window ? "越过停车点，退出自动运行" : "列车后溜，退出自动运行"); }
            if (Arrived) return Command(0, 3, "停车窗内停稳");
            if (Math.Abs(speed) < .01 && Math.Abs(remaining) <= Window) { Arrived = true; return Command(0, 3, "停车窗内停稳"); }

            if (stopping)
            {
                if (Math.Abs(speed) >= .01) return Command(0, 2, "进站停车");
                stopping = false;                     // stood short of the mark: draw up to it
            }
            if (speed > .3 && remaining < speed * speed / (2 * EaseDecel) + 150 && RestingPlace(state, input) >= Target - Math.Max(.3, speed * .1))
            {
                stopping = true;
                return Command(0, 2, "进站停车");
            }

            // close to the mark after stopping short, or on the last metres, only creep
            double allowed = Math.Min(Allowed(position, speed), remaining < 60 ? 2.5 : double.MaxValue);
            if (braking && speed < allowed - .8) braking = false;
            if (!braking && speed > allowed + .4) braking = true;
            if (braking) return Command(0, speed > LimitAt(position) + .5 ? 3 : 2, "按限速减速");

            double lack = allowed - speed;
            int throttle = lack > 3 ? 8 : lack > 1.5 ? 5 : lack > .4 ? 3 : lack > -.1 && grade(position) > 3 ? 2 : 0;
            if (remaining < 60 && throttle > 2) throttle = 2;
            return Command(throttle, 1, $"按限速 {LimitAt(position) * 3.6:F0} km/h 运行，距停车点 {remaining:F0} m");
        }
    }
}
