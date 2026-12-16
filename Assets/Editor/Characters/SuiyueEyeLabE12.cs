using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-A (LEFT eye, in memory only): E11 = the unchanged E1.1 Ds baseline; A = Ds line + refined lash; B = short tapered line that fades
    /// with the blink (multiply tint) + refined lash; C = no line + refined lash. Needs design.py ... E12 (Library/E11/E12.bin, crease_B_tint.png).
    /// Output: Library/E12/shots. No project asset is modified.
    /// </summary>
    public static class SuiyueEyeLabE12
    {
        const string Out = "Library/E12", Shots = Out + "/shots";
        static Material matTint;

        static float Fade(float blink) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 90f, blink));

        internal static List<E11.Kind> Kinds(string bin = "E12")
        {
            var info = new StringBuilder();
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            tex.LoadImage(File.ReadAllBytes("Library/E11/crease_B_tint.png"));
            var sh = Shader.Find("Hidden/RailwayRenaissance/Lab/E12Multiply") ?? throw new Exception("E12 shader missing");
            matTint = new Material(sh) { name = "lab_crease_fade" }; matTint.SetTexture("_BaseMap", tex);

            var baseline = E11.Kinds("Ds")[0]; baseline.name = "E11"; baseline.lab = true;
            var a = baseline;                                          // materials of Ds
            var mesh = E11.BuildD(bin, info);
            E11.Kind Make(string n, Mesh m, Material crease) { var mats = (Material[])a.mats.Clone(); if (crease != null) mats[5] = crease; return new E11.Kind { name = n, mesh = m, mats = mats, color = a.color, gazeSlots = a.gazeSlots, lab = true }; }
            // B draws one winding only (a multiply strip drawn twice would darken twice); C draws no strip at all
            var mb = UnityEngine.Object.Instantiate(mesh); mb.hideFlags = HideFlags.HideAndDontSave; var t = mesh.GetTriangles(5); mb.SetTriangles(t.Where((_, i) => i / 3 % 4 < 2).ToArray(), 5);
            var mc = UnityEngine.Object.Instantiate(mesh); mc.hideFlags = HideFlags.HideAndDontSave; mc.SetTriangles(new int[0], 5);
            return new List<E11.Kind> { baseline, Make("A", mesh, null), Make("B", mb, matTint), Make("C", mc, null) };
        }

        internal static void SetFade(float blink) => matTint.SetFloat("_Fade", Fade(blink));

        internal static void Pose(params (string n, float w)[] p)
        {
            SuiyueEyeLabAnatomy.Pose(p);
            matTint.SetFloat("_Fade", Fade(p.Where(x => x.n == "Blink" || x.n == "Blink_L").Select(x => x.w).DefaultIfEmpty(0f).Max()));
        }

        static void Shot(string file, int w = 600, int h = 600) => SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h);
        static float Smooth(float t) => Mathf.SmoothStep(0, 100, t);

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var kinds = Kinds(); var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var weights = new[] { 0f, 50f, 75f, 90f, 100f };
            var combos = new (string n, (string, float)[] p)[] { ("Wide85_B50", new[] { ("Eye_Wide", 85f), ("Blink", 50f) }), ("Wide85_B100", new[] { ("Eye_Wide", 85f), ("Blink", 100f) }), ("Smile44_B100", new[] { ("Eye_Smile", 44f), ("Blink", 100f) }), ("MouthA80_B100", new[] { ("Mouth_A", 80f), ("Blink", 100f) }) };
            foreach (var k in kinds)
            {
                E11.Use(k, false, 0);
                foreach (var v in new[] { "F", "L45", "R45", "Side", "Face" }) foreach (var w in weights) { E11.View(v); Pose(("Blink", w)); Shot($"n_{k.name}_{v}_{w:0}"); }
                foreach (var w in weights) { E11.View("Talk"); Pose(("Blink", w)); Shot($"n_{k.name}_Talk_{w:0}", 1280, 720); }
                foreach (var w in new[] { 25f, 85f, 95f }) foreach (var v in new[] { "F", "Side" }) { E11.View(v); Pose(("Blink", w)); Shot($"n_{k.name}_{v}_{w:0}"); }
                foreach (var c in combos) { E11.View("F"); Pose(c.p); Shot($"c_{k.name}_{c.n}"); }
                for (int i = 0; i <= 9; i++) foreach (var v in new[] { "F", "Talk" }) { float t = i / 60f, dur = 0.14f, half = dur * 0.45f; float w = t <= half ? Smooth(t / half) : t <= dur ? Smooth(1 - (t - half) / (dur - half)) : 0f; E11.View(v); Pose(("Blink", w)); if (v == "Talk") Shot($"an_{k.name}_{v}_{i:00}", 640, 360); else Shot($"an_{k.name}_{v}_{i:00}", 360, 360); }
                for (int i = 0; i <= 32; i++) foreach (var v in new[] { "F", "L45" }) { float s = i / 16f; if (s > 1) s = 2 - s; E11.View(v); Pose(("Blink", Smooth(s))); Shot($"as_{k.name}_{v}_{i:00}", 360, 360); }
                // diagnostics without hair
                hair.enabled = false;
                foreach (var v in new[] { "F", "L45", "Side", "CO" }) foreach (var w in weights) { E11.View(v); Pose(("Blink", w)); Shot($"nh_{k.name}_{v}_{w:0}"); }
                E11.Use(k, true, 0); foreach (var v in new[] { "F", "Side" }) foreach (var w in weights) { E11.View(v); Pose(("Blink", w)); Shot($"nhp_{k.name}_{v}_{w:0}"); }
                hair.enabled = true;
                Debug.Log($"[B3] E12 {k.name} renders done");
            }
            E11.Dump("E", kinds.First(k => k.name == "A").mesh); E11.Dump("D", kinds.First(k => k.name == "E11").mesh);
            E11.Protection(kinds.First(k => k.name == "A").mesh);
            File.WriteAllText(Out + "/run.txt", E11.Report); Debug.Log("[B3] E12 run done"); EditorApplication.Exit(0);
        }
    }
}
