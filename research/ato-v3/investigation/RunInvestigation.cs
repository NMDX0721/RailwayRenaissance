using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using RailwayRenaissance.Cab.Research;
using RailwayRenaissance.Cab.Simulation;

class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("=== Starting ATO Investigation Experiments ===");
        RunTimeWeightExploration();
        RunSensitivityScan();
        Console.WriteLine("=== ATO Investigation Experiments Completed ===");
    }

    struct SimResult
    {
        public double error { get; set; }
        public double arrival { get; set; }
        public int violationTicks { get; set; }
        public bool intervention { get; set; }
        public bool timeout { get; set; }
        public bool success { get; set; }
    }

    static SimResult ExecuteRun(int seed, double massMultiplier, double brakeMultiplier, double railGrip, double gradePermille, AtoObjective mode, double timeWeight = 0.01)
    {
        var cfg = new SimulationConfig();
        cfg.TrainMassKg *= massMultiplier;
        cfg.ServiceBrakeN *= brakeMultiplier;
        cfg.LocoBrakeN *= brakeMultiplier;

        var m = new CabSimulation(seed, cfg);
        var u = new SimulationInput { Master = true, FuelPump = true, EngineRun = true, Brake = 1 };
        for (int k = 0; k < 15000; k++) m.Step(u);
        u.ParkingBrake = false;
        u.Direction = 1;
        u.RailGrip = railGrip;
        u.GradePermille = gradePermille;

        long start = m.State.Tick;
        var task = AtoRouteTask.Standard(m.State.PositionM);
        var ctl = new CabAtoControllerV3Parametric(task, start, mode, timeWeight);

        double arrival = -1;
        int violationTicks = 0, dwell = 0;
        bool intervention = false, timeout = true, previousViolation = false;

        for (int i = 0; i < 18000; i++)
        {
            if (i % 5 == 0 && !intervention)
            {
                var z = m.State;
                var obs = new AtoObservation
                {
                    Tick = z.Tick,
                    Position = z.PositionM,
                    Speed = z.SpeedMps,
                    Acceleration = z.Acceleration,
                    PipeKpa = z.PipeKpa,
                    ControlKpa = z.ControlKpa,
                    CylinderKpa = z.TrainCylinderKpa
                };
                var cmd = ctl.Decide(obs, u.Throttle, u.Brake);
                u.Throttle = cmd.Throttle;
                u.Brake = cmd.Brake;
                if (z.TrainCylinderKpa >= 20 || z.PipeKpa < 470 || u.Brake >= 2) u.Throttle = 0;
                intervention = ctl.Snapshot.Intervention;
                arrival = ctl.Snapshot.Arrival;
            }
            m.Step(u);
            double excess = Math.Max(0, m.State.SpeedMps - task.LimitAt(m.State.PositionM));
            bool violation = excess > 0.15;
            if (violation) violationTicks++;
            if (arrival >= 0 && Math.Abs(m.State.SpeedMps) < 0.01) dwell++; else dwell = 0;
            if (dwell >= 100 || (intervention && Math.Abs(m.State.SpeedMps) < 0.01)) { timeout = false; break; }
        }

        double error = m.State.PositionM - task.Target;
        bool success = !intervention && !timeout && violationTicks == 0 && Math.Abs(error) <= 5 && arrival >= 115 && arrival <= 125;
        return new SimResult { error = error, arrival = arrival, violationTicks = violationTicks, intervention = intervention, timeout = timeout, success = success };
    }

    static void RunTimeWeightExploration()
    {
        Console.WriteLine("\n--- Part 1: Time Weight Exploration on Heavy Uphill ---");
        int[] seeds = { 65001, 65002, 65003, 65004, 65005 };
        double[] weights = { 0.01, 0.05, 0.1, 0.5, 1.0, 2.0, 5.0, 10.0, 20.0 };

        var records = new List<object>();

        foreach (double w in weights)
        {
            int succCount = 0;
            double avgArrival = 0, avgError = 0;
            foreach (int seed in seeds)
            {
                var r = ExecuteRun(seed, massMultiplier: 1.12, brakeMultiplier: 1.0, railGrip: 0.70, gradePermille: 7.0, mode: AtoObjective.Punctual, timeWeight: w);
                if (r.success) succCount++;
                avgArrival += r.arrival;
                avgError += r.error;
                records.Add(new { weight = w, seed = seed, arrival = r.arrival, error = r.error, violationTicks = r.violationTicks, intervention = r.intervention, success = r.success });
            }
            avgArrival /= seeds.Length;
            avgError /= seeds.Length;
            Console.WriteLine($"Weight: {w,5:F2} | Success: {succCount}/{seeds.Length} | Avg Arrival: {avgArrival:F2} s | Avg Error: {avgError:F2} m");
        }

        File.WriteAllText("time_weight_results.json", JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
    }

    static void RunSensitivityScan()
    {
        Console.WriteLine("\n--- Part 2: Systematic 1-at-a-time Sensitivity Scan ---");
        int[] seeds = { 65001, 65002, 65003 };
        AtoObjective[] modes = { AtoObjective.Smooth, AtoObjective.AirSaving, AtoObjective.Punctual };

        var paramRanges = new Dictionary<string, (string paramName, double[] values)>
        {
            ["mass"] = ("质量倍率", new double[] { 0.90, 1.00, 1.10, 1.20, 1.30 }),
            ["brake"] = ("制动力倍率", new double[] { 0.70, 0.85, 1.00, 1.15, 1.30 }),
            ["grip"] = ("黏着系数", new double[] { 0.35, 0.45, 0.55, 0.65, 0.75 }),
            ["grade"] = ("坡度(‰)", new double[] { -10.0, -5.0, 0.0, 5.0, 10.0 })
        };

        var records = new List<object>();

        foreach (var kvp in paramRanges)
        {
            string pKey = kvp.Key;
            string pDesc = kvp.Value.paramName;
            double[] vals = kvp.Value.values;

            Console.WriteLine($"\n[Sensitivity: {pDesc}]");
            foreach (double val in vals)
            {
                foreach (var mode in modes)
                {
                    int succCount = 0;
                    double sumArrival = 0, sumError = 0;
                    int totalViolTicks = 0;

                    foreach (int seed in seeds)
                    {
                        double m = (pKey == "mass") ? val : 1.0;
                        double b = (pKey == "brake") ? val : 1.0;
                        double g = (pKey == "grip") ? val : 0.70;
                        double gr = (pKey == "grade") ? val : 0.0;

                        var res = ExecuteRun(seed, m, b, g, gr, mode);
                        if (res.success) succCount++;
                        sumArrival += res.arrival;
                        sumError += res.error;
                        totalViolTicks += res.violationTicks;

                        records.Add(new { parameter = pKey, value = val, mode = mode.ToString(), seed = seed, arrival = res.arrival, error = res.error, violationTicks = res.violationTicks, intervention = res.intervention, success = res.success });
                    }
                    double avgArrival = sumArrival / seeds.Length;
                    double avgError = sumError / seeds.Length;
                    Console.WriteLine($"  {pKey}={val,5:F2} | Mode: {mode,-9} | Succ: {succCount}/{seeds.Length} | Arr: {avgArrival:F2}s | Err: {avgError:F2}m | Viol: {totalViolTicks}");
                }
            }
        }

        File.WriteAllText("sensitivity_results.json", JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
    }
}
