#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>E1.2-G1 lab only (in-memory, no asset changes): job-file driven renders and skinned-mesh dumps of the F2 left eye for Blink x Eye_Wide (x Eye_Smile / Mouth_A) combinations.
    /// Job file Library/E12G1/jobs.txt: one line per state  name|Blink=100;Eye_Wide=85|views   views = comma list of rF,rL45,rCO,rTalk,pF,pL45,pSide,dump. Output Library/E12G1/shots and geo_G1.bin.</summary>
    public static class SuiyueEyeLabG1
    {
        const string Root = "Library/E12G1", Shots = Root + "/shots";
        public static void Run()
        {
            Directory.CreateDirectory(Shots);
            E11.Init();
            var k = E12.Kinds("E12F2").First(x => x.name == "B"); k.name = "F2"; k.mats[5] = k.mats[5];
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var jobs = File.ReadAllLines(Root + "/jobs.txt").Where(l => l.Trim().Length > 0).Select(l => l.Split('|')).ToList();
            (string, float)[] Parse(string s) => s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(t => { var a = t.Split('='); return (a[0], float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); }).ToArray();
            void Cam(string view) { E11.View(view); }
            void RenderView(string name, string v, (string, float)[] p)
            {
                bool part = v[0] == 'p'; var view = v.Substring(1);
                E11.Use(k, part, 0); hair.enabled = view == "Talk";
                Cam(view == "Talk" ? "Talk" : view); E12.Pose(p); SuiyueEyeLabAnatomy.Shot($"{Shots}/{name}_{v}.png", part ? 600 : 600, part ? 600 : 600);
            }
            var dumps = new List<(string, (string, float)[])>();
            foreach (var j in jobs)
            {
                var p = Parse(j[1]); var views = j[2].Split(',');
                foreach (var v in views) { if (v == "dump") { dumps.Add((j[0], p)); continue; } RenderView(j[0], v, p); }
            }
            if (dumps.Count > 0) DumpStates(k, dumps);
            hair.enabled = true; Debug.Log("[B3] E12G1 run done"); EditorApplication.Exit(0);
        }

        static void DumpStates(E11.Kind kind, List<(string, (string, float)[])> states)
        {
            var mesh = kind.mesh; E11.Use(kind, false, 0); var body = SuiyueEyeLabAnatomy.body;
            var sk = new SuiyueEyeLabE11Diag.Skin(body, mesh); var all = Enumerable.Range(0, mesh.vertexCount).ToArray(); sk.Pose(all, new (string, float)[0], out var w0, out _);
            var ec = new Vector3(-0.0481f, 1.5451f, 0.0595f); var tris = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++) { var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) if ((w0[t[i]] - ec).magnitude < 0.045f && (w0[t[i + 1]] - ec).magnitude < 0.045f && (w0[t[i + 2]] - ec).magnitude < 0.045f) tris.Add(new[] { t[i], t[i + 1], t[i + 2], s }); }
            var ids = tris.SelectMany(t => new[] { t[0], t[1], t[2] }).Distinct().ToArray(); var map = new Dictionary<int, int>(); for (int i = 0; i < ids.Length; i++) map[ids[i]] = i;
            using (var bw = new BinaryWriter(File.Create($"{Root}/geo_G1.bin")))
            {
                bw.Write(ids.Length); foreach (var u in ids) bw.Write(u);
                bw.Write(tris.Count); foreach (var t in tris) { bw.Write(map[t[0]]); bw.Write(map[t[1]]); bw.Write(map[t[2]]); bw.Write(t[3]); }
                bw.Write(states.Count);
                foreach (var (n, p) in states) { sk.Pose(ids, p, out var pos, out _); bw.Write(n); foreach (var q in pos) { bw.Write(q.x); bw.Write(q.y); bw.Write(q.z); } }
            }
        }
    }
}
#endif
