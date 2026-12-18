using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-E1 (LEFT eye, in memory only): D0 = current eye (E12B.bin), E1 = same eye with the lower-lid / cheek displacement falling off with skin-surface distance (design.py ... E12E1).
    /// Real URP materials, gaze 0. Output: Library/E12E/shots, Library/E11/geo_{D0,E1}.bin.
    /// </summary>
    public static class SuiyueEyeLabE12E
    {
        const string Out = "Library/E12E", Shots = Out + "/shots";
        static readonly (string name, string bin)[] Variants = { ("D0", "E12B"), ("E1", "E12E1") };
        static readonly float[] Samples = { 0f, 25f, 50f, 75f, 85f, 90f, 95f, 100f };

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var R = new StringBuilder();
            var kinds = Variants.Select(v => { var k = E12.Kinds(v.bin).First(x => x.name == "B"); k.name = v.name; return k; }).ToList();
            foreach (var k in kinds) k.mats[5] = kinds[kinds.Count - 1].mats[5];          // E12.Pose fades the most recently created line material
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            void Shot(string file, string view, int w, int h, params (string, float)[] pose) { E11.View(view); if (view.StartsWith("Cheek")) { var c = SuiyueEyeLabAnatomy.cam; var t = new Vector3(-0.050f, 1.516f, 0.085f); var dir = Quaternion.Euler(0, view == "CheekL45" ? -45 : 0, 0) * Vector3.forward; c.transform.position = t + dir * 0.5f; c.transform.LookAt(t); c.fieldOfView = 14f; } E12.Pose(pose); SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h); }

            // which eye: the character's own bones and the vertices the modified key moves, in Unity world space
            var root = body.transform.root;
            R.AppendLine($"character forward {root.forward}, right {root.right} (so the character's LEFT is world -x)");
            foreach (var b in body.bones.Where(b => b && (b.name.Contains("Left") || b.name.Contains("Right") || b.name.EndsWith(".L") || b.name.EndsWith(".R") || b.name.EndsWith("_L") || b.name.EndsWith("_R")) && (b.name.Contains("Eye") || b.name.Contains("Hand") || b.name.Contains("Shoulder"))))
                R.AppendLine($"  bone {b.name}: world x {b.position.x:F3}");

            var posed = new Dictionary<string, Vector3[]>();
            foreach (var k in kinds)
            {
                E11.Use(k, false, 0);
                E12.Pose(("Blink", 100f)); var bake = new Mesh(); body.BakeMesh(bake, true); posed[k.name] = bake.vertices;
                var open = new Mesh(); E12.Pose(); body.BakeMesh(open, true); var o = open.vertices; int n = k.mesh.vertexCount;
                var moved = Enumerable.Range(0, n).Where(u => (posed[k.name][u] - o[u]).magnitude > 1e-7f).ToArray();
                var mean = Vector3.zero; foreach (var u in moved) mean += body.transform.TransformPoint(o[u]); mean /= moved.Length;
                int diff = Enumerable.Range(0, n).Count(u => (posed[k.name][u] - posed[kinds[0].name][u]).magnitude * body.transform.lossyScale.x > 5e-5f);
                R.AppendLine($"{k.name}: renderer mesh '{body.sharedMesh.name}', {n} verts; Blink 100 moves {moved.Length} verts (both eyes), re-skinned vertices differing from D0 by > 0.05 mm: {diff}");

                for (int i = 0; i <= 100; i++)
                {
                    var p = ("Blink", (float)i);
                    hair.enabled = false; Shot($"{k.name}_eyeF_{i:000}", "F", 480, 480, p); Shot($"{k.name}_eyeL45_{i:000}", "L45", 480, 480, p); Shot($"{k.name}_eyeSide_{i:000}", "Side", 480, 480, p);
                    Shot($"{k.name}_cheekF_{i:000}", "CheekF", 600, 600, p); Shot($"{k.name}_cheekL45_{i:000}", "CheekL45", 600, 600, p);
                    hair.enabled = true; Shot($"{k.name}_talk_{i:000}", "Talk", 960, 540, p);
                }
                foreach (var w in Samples)
                {
                    var p = ("Blink", w);
                    Shot($"{k.name}_face_{w:0}", "Face", 600, 600, p); Shot($"{k.name}_hairF_{w:0}", "F", 600, 600, p); hair.enabled = false; Shot($"{k.name}_cheekF_s{w:0}", "CheekF", 600, 600, p); Shot($"{k.name}_cheekL45_s{w:0}", "CheekL45", 600, 600, p); hair.enabled = true;
                    hair.enabled = false; foreach (var v in new[] { "F", "L45", "R45", "Side", "CI", "CO" }) Shot($"{k.name}_chk{v}_{w:0}", v, 600, 600, p); hair.enabled = true;
                }
                hair.enabled = false;
                foreach (var key in new[] { ("Eye_Smile", 44f), ("Eye_Wide", 85f), ("Mouth_A", 80f) })
                    foreach (var w in new[] { 0f, 50f, 100f }) { Shot($"{k.name}_combo_{key.Item1}_{w:0}", "F", 600, 600, key, ("Blink", w)); Shot($"{k.name}_comboface_{key.Item1}_{w:0}", "Face", 600, 600, key, ("Blink", w)); }
                E11.Use(k, true, 0); hair.enabled = false;
                for (int i = 0; i <= 100; i++) Shot($"{k.name}_pF_{i:000}", "F", 900, 900, ("Blink", (float)i));
                foreach (var w in Samples) foreach (var v in new[] { "F", "L45", "R45", "Side" }) Shot($"{k.name}_pchk{v}_{w:0}", v, 600, 600, ("Blink", w));
                hair.enabled = true;
                E11.Dump(k.name, k.mesh);
                E11.Protection(k.mesh);
                Debug.Log($"[B3] E12E {k.name} done");
            }
            File.WriteAllText(Out + "/run.txt", R.ToString() + E11.Report); Debug.Log("[B3] E12E run done"); EditorApplication.Exit(0);
        }
    }
}
