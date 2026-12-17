using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RailwayRenaissance.Cab.Research;
using RailwayRenaissance.Cab.Simulation;
static class FrozenUnseen
{
 sealed class Protocol {public string frozenUtc {get;set;} public int[] seeds {get;set;} public string[] scenarios {get;set;} public int repeats {get;set;} public string task {get;set;} public string scenarioDefinitions {get;set;} public string metrics {get;set;} public Dictionary<string,string> hashes {get;set;}}
 static string[] Sources={"Assets/Scripts/Cab/CabSimulation.cs","Assets/Scripts/Cab/CabSimulationCodec.cs","Assets/Scripts/Cab/Research/AtoRouteTask.cs","Assets/Scripts/Cab/Research/AtoTrajectoryPlanner.cs","Assets/Scripts/Cab/Research/CabAtoController.cs","Assets/Scripts/Cab/Research/CabAtoControllerV2.cs","Assets/Scripts/Cab/Research/CabAtoControllerV3.cs","research/ato-v3/unseen/FrozenUnseen.cs","research/ato-v3/unseen/AtoUnseen.csproj","research/ato-v3/unseen/Program.cs"};
 static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
 static string Digest(string path)=>Hash(File.ReadAllBytes(path));
 public static void Freeze(int version=1)
 {
  var p=new Protocol{frozenUtc=DateTime.UtcNow.ToString("O"),seeds=new[]{65001,65002,65003,65004,65005},scenarios=new[]{"nominal","moderate_wet","heavy_uphill","late_slip"},repeats=2,
   task="900m; 12/18/10 m/s; arrival 120 +/- 5s; stop +/-5m; 50Hz plant, 10Hz control",
   scenarioDefinitions="nominal: default; moderate_wet: mass 1.05, brakes 0.88, grip 0.55, grade -3; heavy_uphill: mass 1.12, brakes 1.0, grade +7; late_slip: mass 1.0, brakes 0.92, grade 0 then at t=35s grip 0.42 and grade -6. None of these parameter sets was used in any earlier protocol; seeds 65001-65005 are new.",
   metrics="success = no intervention, no timeout, zero ticks above limit+0.15 m/s, |stop error|<=5 m, arrival 115-125 s. Compared: V2 adaptive controller vs V3 with the corrected 25-tick brake dwell (control state version 3), same plant, same scenarios, same seeds. All 240 runs are reported whatever the outcome; no parameter or source is changed after this file is written.",
   hashes=new Dictionary<string,string>()};
  foreach(var path in Sources)p.hashes[path]=Digest(path);
  using var stream=new FileStream("research/ato-v3/unseen/protocol-unseen.json",FileMode.CreateNew,FileAccess.Write);JsonSerializer.Serialize(stream,p,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine("Unseen protocol frozen before test outputs");
 }
 public static void Run(int version=1)
 {
  var p=JsonSerializer.Deserialize<Protocol>(File.ReadAllText("research/ato-v3/unseen/protocol-unseen.json"));foreach(var pair in p.hashes)if(Digest(pair.Key)!=pair.Value)throw new Exception("Frozen source mismatch: "+pair.Key);
  string dir="research/ato-v3/unseen/runs/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");Directory.CreateDirectory(dir);File.Copy("research/ato-v3/unseen/protocol-unseen.json",dir+"/protocol.json");
  var results=new List<object>();var repeats=new Dictionary<string,string>();
  foreach(int seed in p.seeds)foreach(string scenario in p.scenarios)foreach(AtoObjective mode in Enum.GetValues(typeof(AtoObjective)))foreach(bool v3 in new[]{false,true})for(int repeat=0;repeat<p.repeats;repeat++)
  {
   var cfg=new SimulationConfig();if(scenario=="weak_wet"){cfg.TrainMassKg*=1.1;cfg.ServiceBrakeN*=.8;cfg.LocoBrakeN*=.8;}if(scenario=="changing_conditions"){cfg.TrainMassKg*=.95;cfg.ServiceBrakeN*=1.15;cfg.LocoBrakeN*=1.15;}if(scenario=="weak_wet_v2"){cfg.TrainMassKg*=1.07;cfg.ServiceBrakeN*=.77;cfg.LocoBrakeN*=.77;}if(scenario=="changing_conditions_v2"){cfg.TrainMassKg*=1.03;cfg.ServiceBrakeN*=1.10;cfg.LocoBrakeN*=1.10;}if(scenario=="moderate_wet"){cfg.TrainMassKg*=1.05;cfg.ServiceBrakeN*=.88;cfg.LocoBrakeN*=.88;}if(scenario=="heavy_uphill"){cfg.TrainMassKg*=1.12;}if(scenario=="late_slip"){cfg.ServiceBrakeN*=.92;cfg.LocoBrakeN*=.92;}
   var m=new CabSimulation(seed,cfg);var u=new SimulationInput{Master=true,FuelPump=true,EngineRun=true,Brake=1};for(int k=0;k<15000;k++)m.Step(u);u.ParkingBrake=false;u.Direction=1;if(scenario=="weak_wet"){u.RailGrip=.5;u.GradePermille=-4;}if(scenario=="changing_conditions")u.GradePermille=4;if(scenario=="weak_wet_v2"){u.RailGrip=.48;u.GradePermille=-5;}if(scenario=="changing_conditions_v2")u.GradePermille=5;if(scenario=="moderate_wet"){u.RailGrip=.55;u.GradePermille=-3;}if(scenario=="heavy_uphill")u.GradePermille=7;
   long start=m.State.Tick;var task=AtoRouteTask.Standard(m.State.PositionM);var old=new CabAtoControllerV2(task,start,mode,true);var planning=Stopwatch.StartNew();var next=new CabAtoControllerV3(task,start,mode);planning.Stop();double planningMs=planning.Elapsed.TotalMilliseconds;string key=$"{seed}-{scenario}-{mode}-{(v3?"v3":"v2")}";string id=key+"-r"+repeat;
   File.WriteAllText(dir+"/"+id+"-initial.json",JsonSerializer.Serialize(new{config=SimulationCodec.Encode(cfg),state=SimulationCodec.Encode(m.State),input=SimulationCodec.Encode(u),task=task.Encode()}));
   double fuel=m.State.FuelUsedL,air=m.State.ExhaustAirKpaL,arrival=-1,jerk=0,previous=m.State.Acceleration,maxOverspeed=0;int switches=0,lastT=0,lastB=1,violationTicks=0,violationEpisodes=0,dwell=0;bool intervention=false,timeout=true,previousViolation=false;string reason="";var trace=new List<string>();var durations=new List<double>();
   for(int i=0;i<18000;i++){
    if(scenario=="changing_conditions"&&i>=2000){u.RailGrip=.45;u.GradePermille=-4;}if(scenario=="changing_conditions_v2"&&i>=2250){u.RailGrip=.40;u.GradePermille=-5;}if(scenario=="late_slip"&&i>=1750){u.RailGrip=.42;u.GradePermille=-6;}
    if(i%5==0&&!intervention){var z=m.State;var observation=new AtoObservation{Tick=z.Tick,Position=z.PositionM,Speed=z.SpeedMps,Acceleration=z.Acceleration,PipeKpa=z.PipeKpa,ControlKpa=z.ControlKpa,CylinderKpa=z.TrainCylinderKpa};var sw=Stopwatch.StartNew();var command=v3?next.Decide(observation,u.Throttle,u.Brake):old.Decide(observation);sw.Stop();durations.Add(sw.Elapsed.TotalMilliseconds);reason=command.Reason;int requested=command.Throttle;u.Throttle=requested;u.Brake=command.Brake;if(z.TrainCylinderKpa>=20||z.PipeKpa<470||u.Brake>=2)u.Throttle=0;if(lastT!=u.Throttle||lastB!=u.Brake)switches++;lastT=u.Throttle;lastB=u.Brake;intervention=v3?next.Snapshot.Intervention:old.Intervention;arrival=v3?next.Snapshot.Arrival:old.Snapshot.ArrivalSeconds;trace.Add($"{z.Tick},{requested},{command.Brake},{u.Throttle},{u.Brake}");}
    m.Step(u);double excess=Math.Max(0,m.State.SpeedMps-task.LimitAt(m.State.PositionM));maxOverspeed=Math.Max(maxOverspeed,excess);bool violation=excess>.15;if(violation){violationTicks++;if(!previousViolation)violationEpisodes++;}previousViolation=violation;jerk+=Math.Pow((m.State.Acceleration-previous)/.02,2)*.02;previous=m.State.Acceleration;
    if(arrival>=0&&Math.Abs(m.State.SpeedMps)<.01)dwell++;else dwell=0;
    if(dwell>=100||intervention&&Math.Abs(m.State.SpeedMps)<.01){timeout=false;break;}
   }
   string final=SimulationCodec.Encode(m.State);string fingerprint=Hash(Encoding.UTF8.GetBytes(final+string.Join("\n",trace)));if(repeats.TryGetValue(key,out string previousFingerprint)){if(fingerprint!=previousFingerprint)throw new Exception("Repeat mismatch: "+key);}else repeats.Add(key,fingerprint);
   durations.Sort();double p95=durations.Count==0?0:durations[(int)Math.Floor((durations.Count-1)*.95)];double error=m.State.PositionM-task.Target;
   var result=new{id,seed,scenario,mode=mode.ToString(),controller=v3?"V3":"V2Adaptive",repeat,error,arrival,arrivalDeviation=arrival<0?(double?)null:arrival-task.TargetSeconds,success=!intervention&&!timeout&&violationTicks==0&&Math.Abs(error)<=5&&arrival>=115&&arrival<=125,intervention,timeout,violationEpisodes,violationTicks,violationSeconds=violationTicks*.02,maxOverspeed,switches,jerkIntegral=jerk,exhaustProxyKpaL=m.State.ExhaustAirKpaL-air,fuelL=m.State.FuelUsedL-fuel,controlP95Ms=p95,initialPlanningMs=v3?planningMs:0,reason,finalController=v3?SimulationCodec.Encode(next.Snapshot):SimulationCodec.Encode(old.Snapshot),finalState=final,fingerprint};results.Add(result);
   File.WriteAllLines(dir+"/"+id+"-commands.csv",new[]{"tick,requestedThrottle,requestedBrake,acceptedThrottle,acceptedBrake"}.ConcatCompat(trace));File.WriteAllText(dir+"/results.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
   Console.WriteLine($"{id} error={error:F2} arrival={arrival:F2} violation={violationTicks} intervention={intervention} timeout={timeout}");
  }
  File.WriteAllText(dir+"/COMPLETE.txt","All paired runs completed; exact repeat fingerprints match.\n");Console.WriteLine(dir);
 }
 static IEnumerable<string> ConcatCompat(this string[] header,List<string> trace){foreach(var h in header)yield return h;foreach(var line in trace)yield return line;}
}
