using System;
using System.Collections.Generic;
class Program {
    Dictionary<string,bool> variables = new Dictionary<string,bool>();
    public bool GetVariable(string name)
    {
        if (variables.TryGetValue(name, out bool val)) return val;
        // Old saves used driving-strategy names for this dialogue-only choice.
        if (name == "first_run_briefing_vehicle")
            return variables.TryGetValue("first_run_conservative", out val) && val;
        if (name == "first_run_briefing_return")
            return variables.TryGetValue("first_run_aggressive", out val) && val;
        return false;
    }
    static void Main() {
        var p = new Program();
        foreach (var pair in new[]{("first_run_briefing_vehicle","first_run_conservative"),("first_run_briefing_return","first_run_aggressive")}) {
            p.variables.Clear(); Check(!p.GetVariable(pair.Item1),"absent stays false");
            p.variables[pair.Item2]=true; Check(p.GetVariable(pair.Item1),"old save true resolves");
            p.variables[pair.Item1]=false; Check(!p.GetVariable(pair.Item1),"new explicit false overrides legacy true");
            p.variables[pair.Item1]=true; p.variables[pair.Item2]=false; Check(p.GetVariable(pair.Item1),"new true overrides legacy false");
        }
        p.variables.Clear();p.variables["unrelated"]=true;Check(p.GetVariable("unrelated"),"unrelated true");Check(!p.GetVariable("unknown"),"unknown false");
        Console.WriteLine("BRIEFING_FLAG_COMPATIBILITY_OK cases=10 actual_GetVariable_source");
    }
    static void Check(bool passed,string label) {if(!passed)throw new Exception(label);}
}
