#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>E1.2-G2 lab only (in-memory; no asset changes). Job file Library/E12G2/jobs.txt, one job per line:
    ///   name|Blink=..;Eye_Wide=..|rF,rL45,rCO,rTalk,pF,pL45,pSide      real / flat-partition renders (as G1)
    ///   vis|name|weights          ray visibility of the points in Library/E12G2/pts_name.txt (lab mm, one "x y z" per line) against the FULL baked body mesh (MeshCollider, back faces ignored)
    ///   full|name|weights         per-vertex displacement of the FULL body mesh relative to the rest pose (Library/E12G2/full_name.bin)</summary>
    public static class SuiyueEyeLabG2
    {
        const string Root = "Library/E12G2", Shots = Root + "/shots";
        static readonly Vector3 EC = new Vector3(-0.0481f, 1.5451f, 0.0595f);
        static (string, float)[] Parse(string s) => s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(t => { var a = t.Split('='); return (a[0], float.Parse(a[1], CultureInfo.InvariantCulture)); }).ToArray();

        public static void Run()
        {
            Directory.CreateDirectory(Shots); E11.Init();
            var k = E12.Kinds("E12F2").First(x => x.name == "B"); k.name = "F2";
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var jobs = File.ReadAllLines(Root + "/jobs.txt").Where(l => l.Trim().Length > 0).Select(l => l.Split('|')).ToList();
            var yaws = new[] { -85f, -65f, -45f, -25f, 0f, 25f, 45f, 65f, 85f };
            var dirs = new List<Vector3>(); foreach (var y in yaws) dirs.Add(Quaternion.Euler(0, -y, 0) * Vector3.forward);
            foreach (var pitch in new[] { 25f, -25f }) foreach (var y in new[] { 0f, 45f, -45f }) dirs.Add(Quaternion.Euler(-pitch, -y, 0) * Vector3.forward);
            foreach (var j in jobs)
            {
                if (j[0] == "vis")
                {
                    E11.Use(k, false, 0); hair.enabled = true; E12.Pose(Parse(j[2]));
                    var m = new Mesh(); body.BakeMesh(m, false); m.RecalculateBounds();
                    var go = new GameObject("g2tmp") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation); go.transform.localScale = Vector3.one;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = m; Physics.SyncTransforms();
                    Debug.Log($"[B3] G2dbg bounds {mc.bounds} bodyBounds {body.bounds} bodyPos {body.transform.position} lossy {body.transform.lossyScale} meshBounds {m.bounds} verts {m.vertexCount} root {body.rootBone}");
                    var lines = File.ReadAllLines($"{Root}/pts_{j[1]}.txt").Where(l => l.Trim().Length > 0).ToArray(); var res = new List<string>();
                    foreach (var l in lines)
                    {
                        var c = l.Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray(); var p = EC + new Vector3(c[0], c[1], c[2]) * 0.001f; var sb = new System.Text.StringBuilder();
                        foreach (var d in dirs)
                        {
                            float back = 0.05f; var ray = new Ray(p + d * back, -d); bool vis = false;
                            if (mc.Raycast(ray, out var hit, back + 0.0005f)) vis = hit.distance >= back - 0.0002f; if (res.Count < 2) Debug.Log($"[B3] G2dbg p {p:F4} d {d} hit {mc.Raycast(ray, out var h2, 1f)} dist {(mc.Raycast(ray, out var h3, 1f) ? h3.distance : -1f)}");
                            sb.Append(vis ? '1' : '0');
                        }
                        res.Add(sb.ToString());
                    }
                    File.WriteAllLines($"{Root}/vis_{j[1]}.txt", res); UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(m); continue;
                }
                if (j[0] == "full")
                {
                    DumpFull(k, j[1], Parse(j[2])); continue;
                }
                var p2 = Parse(j[1]);
                foreach (var v in j[2].Split(','))
                {
                    bool part = v[0] == 'p'; var view = v.Substring(1);
                    E11.Use(k, part, 0); hair.enabled = view == "Talk"; E11.View(view); E12.Pose(p2); SuiyueEyeLabAnatomy.Shot($"{Shots}/{j[0]}_{v}.png", 600, 600);
                }
            }
            hair.enabled = true; Debug.Log("[B3] E12G2 run done"); EditorApplication.Exit(0);
        }

        static void DumpFull(E11.Kind kind, string name, (string, float)[] p)
        {
            E11.Use(kind, false, 0); var body = SuiyueEyeLabAnatomy.body; var mesh = kind.mesh;
            var sk = new SuiyueEyeLabE11Diag.Skin(body, mesh); var all = Enumerable.Range(0, mesh.vertexCount).ToArray();
            sk.Pose(all, new (string, float)[0], out var w0, out _); sk.Pose(all, p, out var w1, out _);
            var moved = all.Where(i => (w1[i] - w0[i]).sqrMagnitude > 1e-12f).ToArray();
            using (var bw = new BinaryWriter(File.Create($"{Root}/full_{name}.bin")))
            {
                bw.Write(all.Length); bw.Write(moved.Length);
                foreach (var i in moved) { var r = (w0[i] - EC) * 1000f; var d = (w1[i] - w0[i]) * 1000f; bw.Write(i); bw.Write(r.x); bw.Write(r.y); bw.Write(r.z); bw.Write(d.x); bw.Write(d.y); bw.Write(d.z); }
            }
        }
    }
}
#endif
