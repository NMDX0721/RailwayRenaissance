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
    /// EyeLab E1.2-F2 (LEFT eye, in memory only): D0 = current eye (E12B.bin), F2 = same eye with the outer-canthus part of the LOWER lid's closed target refined (design.py ... E12F2).
    /// Real URP materials, gaze 0. Output: Library/E12F/shots, Library/E11/geo_{D0,F2}.bin.
    /// </summary>
    public static class SuiyueEyeLabE12F
    {
        const string Out = "Library/E12F", Shots = Out + "/shots";
        static readonly (string name, string bin)[] Variants = { ("D0", "E12B"), ("F2", "E12F2") };
        static readonly float[] Samples = { 0f, 25f, 50f, 75f, 85f, 90f, 95f, 100f };

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var R = new StringBuilder();
            var kinds = Variants.Select(v => { var k = E12.Kinds(v.bin).First(x => x.name == "B"); k.name = v.name; return k; }).ToList();
            foreach (var k in kinds) k.mats[5] = kinds[kinds.Count - 1].mats[5];
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            void Shot(string file, string view, int w, int h, params (string, float)[] pose)
            {
                if (view.StartsWith("COY"))      // outer-corner close-up from an explicit yaw (character's left side positive)
                {
                    E11.View("CO"); var c = SuiyueEyeLabAnatomy.cam; var t = new Vector3(-0.064f, 1.556f, 0.085f); float yaw = float.Parse(view.Substring(3));
                    var dir = Quaternion.Euler(0, -yaw, 0) * Vector3.forward; c.transform.position = t + dir * 0.5f; c.transform.LookAt(t); c.fieldOfView = 3.2f;
                }
                else if (view.StartsWith("Y"))   // whole-eye view from an explicit yaw
                {
                    E11.View("F"); var c = SuiyueEyeLabAnatomy.cam; var t = new Vector3(-0.050f, 1.546f, 0.085f); float yaw = float.Parse(view.Substring(1));
                    var dir = Quaternion.Euler(0, -yaw, 0) * Vector3.forward; c.transform.position = t + dir * 0.5f; c.transform.LookAt(t);
                }
                else E11.View(view);
                E12.Pose(pose); SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h);
            }

            var posed = new Dictionary<string, Vector3[]>();
            foreach (var k in kinds)
            {
                E11.Use(k, false, 0);
                E12.Pose(("Blink", 100f)); var bake = new Mesh(); body.BakeMesh(bake, true); posed[k.name] = bake.vertices;
                var open = new Mesh(); E12.Pose(); body.BakeMesh(open, true); var o = open.vertices; int n = k.mesh.vertexCount;
                var moved = Enumerable.Range(0, n).Where(u => (posed[k.name][u] - o[u]).magnitude > 1e-7f).ToArray();
                int diff = Enumerable.Range(0, n).Count(u => (posed[k.name][u] - posed[kinds[0].name][u]).magnitude * body.transform.lossyScale.x > 5e-5f);
                R.AppendLine($"{k.name}: renderer mesh '{body.sharedMesh.name}', {n} verts; Blink 100 moves {moved.Length} verts (both eyes), re-skinned vertices differing from D0 by > 0.05 mm: {diff}");
                if (k.name != kinds[0].name)
                {   // rest pose (weight 0) must equal D0's rest pose
                    E12.Pose(); var rest = new Mesh(); body.BakeMesh(rest, true); R.AppendLine($"  rest pose baked ({rest.vertexCount} verts)");
                }

                hair.enabled = false;
                foreach (var w in Samples)
                {
                    var p = ("Blink", w);
                    foreach (var v in new[] { "F", "L45", "R45", "Side", "CI", "CO", "COY85", "COY60" }) Shot($"{k.name}_chk{v}_{w:0}", v, 600, 600, p);
                }
                for (int w = 84; w <= 100; w++) foreach (var v in new[] { "F", "L45", "Side", "COY85" }) Shot($"{k.name}_s{v}_{w:000}", v, 480, 480, ("Blink", (float)w));
                hair.enabled = true;
                foreach (var w in new[] { 0f, 50f, 85f, 95f, 100f }) { var p = ("Blink", w); Shot($"{k.name}_face_{w:0}", "Face", 600, 600, p); Shot($"{k.name}_talk_{w:0}", "Talk", 960, 540, p); }
                hair.enabled = false;
                foreach (var key in new[] { ("Eye_Smile", 44f), ("Eye_Wide", 85f), ("Mouth_A", 80f) })
                    foreach (var w in new[] { 0f, 50f, 100f }) foreach (var v in new[] { "F", "L45", "Side", "COY85" }) Shot($"{k.name}_combo_{key.Item1}_{v}_{w:0}", v, 600, 600, key, ("Blink", w));

                E11.Use(k, true, 0);           // flat partition colours (eyeball green, lash orange ...)
                for (int w = 84; w <= 100; w++) foreach (var v in new[] { "F", "L45", "R45", "Side", "Y75", "Y95", "COY85" }) Shot($"{k.name}_pchk{v}_{w:000}", v, 600, 600, ("Blink", (float)w));
                foreach (var w in new[] { 0f, 25f, 50f, 75f }) foreach (var v in new[] { "F", "L45", "R45", "Side" }) Shot($"{k.name}_pchk{v}_{w:000}", v, 600, 600, ("Blink", w));
                hair.enabled = true;
                E11.Dump(k.name, k.mesh);
                E11.Protection(k.mesh);
                Debug.Log($"[B3] E12F {k.name} done");
            }
            File.WriteAllText(Out + "/run.txt", R.ToString() + E11.Report); Debug.Log("[B3] E12F run done"); EditorApplication.Exit(0);
        }

        /// <summary>Close-ups on the outer-end slit (lab point x -12.5, y -1.2, z -5 mm from the eye centre) from three fixed yaws, real materials, hair off.</summary>
        public static void RunClose()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var kinds = Variants.Select(v => { var k = E12.Kinds(v.bin).First(x => x.name == "B"); k.name = v.name; return k; }).ToList();
            foreach (var k in kinds) k.mats[5] = kinds[kinds.Count - 1].mats[5];
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var target = new Vector3(-0.0481f - 0.0125f, 1.5451f - 0.0012f, 0.0595f - 0.005f);
            foreach (var k in kinds)
            {
                E11.Use(k, false, 0); hair.enabled = false;
                foreach (var yaw in new[] { 0f, 45f, 85f })
                    foreach (var w in new[] { 0f, 50f, 75f, 85f, 90f, 95f, 98f, 100f })
                    {
                        E11.View("F"); var c = SuiyueEyeLabAnatomy.cam; var dir = Quaternion.Euler(0, -yaw, 0) * Vector3.forward;
                        c.transform.position = target + dir * 0.5f; c.transform.LookAt(target); c.fieldOfView = 3.4f;
                        E12.Pose(("Blink", w)); SuiyueEyeLabAnatomy.Shot($"{Shots}/{k.name}_slit{yaw:0}_{w:0}.png", 600, 600);
                    }
                Debug.Log($"[B3] E12F close {k.name} done");
            }
            Debug.Log("[B3] E12F close done"); EditorApplication.Exit(0);
        }

        /// <summary>E1.2-F3-A (read-only diagnosis): inner-side view scan of F2 (and D0 for equality). Output Library/E12F3/shots.</summary>
        public static void RunF3()
        {
            const string O3 = "Library/E12F3", S3 = O3 + "/shots"; Directory.CreateDirectory(S3);
            E11.Init();
            var kinds = Variants.Select(v => { var k = E12.Kinds(v.bin).First(x => x.name == "B"); k.name = v.name; return k; }).ToList();
            foreach (var k in kinds) k.mats[5] = kinds[kinds.Count - 1].mats[5];
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var target = new Vector3(-0.050f, 1.546f, 0.085f);
            void Shot(string file, float yaw, float w, int size = 600, float fov = 8f, float dist = 0.5f, Vector3? tg = null, params (string, float)[] extra)
            {
                E11.View("F"); var c = SuiyueEyeLabAnatomy.cam; var t = tg ?? target; var dir = Quaternion.Euler(0, -yaw, 0) * Vector3.forward;
                c.transform.position = t + dir * dist; c.transform.LookAt(t); c.fieldOfView = fov;
                E12.Pose(extra.Concat(new[] { ("Blink", w) }).ToArray()); SuiyueEyeLabAnatomy.Shot($"{S3}/{file}.png", size, size);
            }
            var angles = new[] { 30, 45, 50, 55, 60, 65, 70, 75, 85 }; var ws = new[] { 0f, 50f, 75f, 85f, 90f, 95f, 98f, 100f };
            foreach (var k in kinds)
            {
                bool full = k.name == "F2";
                E11.Use(k, false, 0); hair.enabled = false;
                foreach (var a in angles) foreach (var w in (full ? ws : new[] { 100f })) Shot($"{k.name}_real_in{a}_{w:0}", -a, w);
                if (full)
                {
                    foreach (var g in new[] { -4.5f, 4.5f }) { E11.Use(k, false, g); foreach (var a in new[] { 45, 60, 75 }) foreach (var w in new[] { 0f, 95f, 100f }) Shot($"{k.name}_real_g{(g < 0 ? "m" : "p")}_in{a}_{w:0}", -a, w); }
                    E11.Use(k, false, 0);
                    // diagnostic only: skin / eye-socket materials with culling switched off on in-memory copies (official materials untouched)
                    var orig = body.sharedMaterials; var copy = orig.Select(m => { var c = new Material(m); if (c.HasProperty("_Cull")) c.SetFloat("_Cull", 0f); return c; }).ToArray(); body.sharedMaterials = copy;
                    foreach (var a in new[] { 45, 60, 75 }) foreach (var w in new[] { 95f, 100f }) Shot($"{k.name}_cull0_in{a}_{w:0}", -a, w);
                    body.sharedMaterials = orig;
                    hair.enabled = true;   // conversation distance, hair on
                    foreach (var a in new[] { 45, 60, 75 }) foreach (var w in new[] { 0f, 100f }) Shot($"{k.name}_talk_in{a}_{w:0}", -a, w, 800, 18f, 1.4f, new Vector3(-0.045f, 1.50f, 0.085f));
                    hair.enabled = false;
                }
                E11.Use(k, true, 0);
                foreach (var a in angles) foreach (var w in (full ? ws : new[] { 95f, 100f })) Shot($"{k.name}_part_in{a}_{w:0}", -a, w);
                if (full)
                    foreach (var g in new[] { -4.5f, 4.5f }) { E11.Use(k, true, g); foreach (var a in new[] { 45, 60, 75 }) foreach (var w in new[] { 0f, 95f, 100f }) Shot($"{k.name}_part_g{(g < 0 ? "m" : "p")}_in{a}_{w:0}", -a, w); }
                hair.enabled = true; Debug.Log($"[B3] E12F3 {k.name} done");
            }
            Debug.Log("[B3] E12F3 run done"); EditorApplication.Exit(0);
        }
    }
}
