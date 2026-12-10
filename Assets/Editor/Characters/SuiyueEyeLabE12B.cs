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
    /// EyeLab E1.2-B (LEFT eye, lab only): the same blink (E1.2-A candidate B line, lash without the outer retraction) with 0 / 1 / 2 degrees of
    /// blink-related eye movement, done ONLY by shifting the iris UVs (_GazeL). The eyeball mesh does not move and nothing is scaled.
    /// A degree is converted with an effective rotation radius that keeps the human ratio of iris travel to iris size:
    /// 12 mm x (iris diameter 25.7 mm / 11.8 mm) = 26 mm, so shift = 26 mm x sin(angle). Direction: mostly down, partly towards the nose.
    /// Needs design.py ... E12B. Output: Library/E12B/shots.
    /// </summary>
    public static class SuiyueEyeLabE12B
    {
        const string Out = "Library/E12B", Shots = Out + "/shots";
        const float Duration = 0.14f, Half = Duration * 0.45f;                 // SuiyueFaceController's blink curve
        const float EyeRadiusMm = 26f; const float UvPerMmX = 0.01004f, UvPerMmY = 0.02008f;
        static readonly Vector2 Dir = new Vector2(-0.45f, -0.893f);            // gaze mm: -x = towards the nose (left eye), -y = down
        static readonly (string name, float deg)[] Cands = { ("A", 0f), ("B", 1f), ("C", 2f) };

        static float LidWeight(float t) => t <= 0f || t >= Duration ? 0f : t <= Half ? Mathf.SmoothStep(0f, 100f, t / Half) : Mathf.SmoothStep(100f, 0f, (t - Half) / (Duration - Half));

        /// <summary>Eye movement envelope: starts with the lid, peaks slightly before closure is complete, back well before the lid is fully open.</summary>
        static float Envelope(float t)
        {
            float peak = Half * 0.85f, back = Half + (Duration - Half) * 0.75f;
            return t <= 0f || t >= back ? 0f : t <= peak ? Mathf.SmoothStep(0f, 1f, t / peak) : Mathf.SmoothStep(1f, 0f, (t - peak) / (back - peak));
        }

        static Vector2 OffsetMm(float deg, float envelope) => Dir * (EyeRadiusMm * Mathf.Sin(deg * Mathf.Deg2Rad) * envelope);

        static void Gaze(E11.Kind k, Vector2 mm)
        {
            var pb = new MaterialPropertyBlock(); pb.SetVector("_GazeR", Vector4.zero); pb.SetVector("_GazeL", new Vector4(mm.x * UvPerMmX, mm.y * UvPerMmY, 0f, 0f));
            foreach (var i in k.gazeSlots) SuiyueEyeLabAnatomy.body.SetPropertyBlock(pb, i);
        }

        // closing-phase / opening-phase time at which the lid has a given weight
        static float TimeOf(float weight, bool opening)
        {
            float lo = opening ? Half : 0f, hi = opening ? Duration : Half;
            for (int i = 0; i < 40; i++) { float mid = (lo + hi) * 0.5f; if ((LidWeight(mid) < weight) != opening) lo = mid; else hi = mid; }
            return (lo + hi) * 0.5f;
        }

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var k = E12.Kinds("E12B").First(x => x.name == "B");
            var R = new StringBuilder();
            void Frame(string file, string view, float deg, float t, int w = 600, int h = 600)
            {
                E11.View(view); E12.Pose(("Blink", LidWeight(t))); Gaze(k, OffsetMm(deg, Envelope(t))); SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h);
            }
            E11.Use(k, false, 0);
            foreach (var (n, deg) in Cands)
            {
                // blink samples, closing and opening side
                foreach (var w in new[] { 0f, 50f, 75f, 85f, 90f, 95f, 100f })
                    foreach (var v in new[] { "F", "L45", "R45" })
                    {
                        float tc = w >= 100f ? Half : w <= 0f ? 0f : TimeOf(w, false);
                        Frame($"w_{n}_{v}_{w:0}", v, deg, tc);
                        if (w > 0f && w < 100f) Frame($"o_{n}_{v}_{w:0}", v, deg, TimeOf(w, true));
                    }
                // normal speed (50 fps, the shortest frame GIF viewers honour) and slow motion (same curve, 34 samples)
                for (int i = 0; i <= 8; i++) { float t = i * 0.02f; foreach (var v in new[] { "F", "L45" }) Frame($"an_{n}_{v}_{i:00}", v, deg, t, 360, 360); Frame($"an_{n}_Face_{i:00}", "Face", deg, t, 480, 480); Frame($"an_{n}_Talk_{i:00}", "Talk", deg, t, 640, 360); }
                for (int i = 0; i <= 33; i++) { float t = Duration * i / 33f; foreach (var v in new[] { "F", "L45" }) Frame($"as_{n}_{v}_{i:00}", v, deg, t, 360, 360); Frame($"as_{n}_Face_{i:00}", "Face", deg, t, 480, 480); }
                // calibration: the full offset held on the OPEN eye (never happens in the animation) to measure travel and iris size
                E11.View("F"); E12.Pose(); Gaze(k, OffsetMm(deg, 1f)); SuiyueEyeLabAnatomy.Shot($"{Shots}/cal_{n}.png", 900, 900);
                var mm = OffsetMm(deg, 1f); R.AppendLine($"{n}: {deg} deg -> {mm.magnitude:F3} mm (nasal {-mm.x:F3}, down {-mm.y:F3}); _GazeL uv ({mm.x * UvPerMmX:F5}, {mm.y * UvPerMmY:F5})");
            }
            // which pixels belong to the eyeball (flat colours), to check the movement changes nothing outside the visible eyeball
            E11.Use(k, true, 0);
            foreach (var w in new[] { 0f, 50f, 75f, 85f, 90f, 95f, 100f }) foreach (var v in new[] { "F", "L45", "R45" }) { E11.View(v); E12.Pose(("Blink", w)); SuiyueEyeLabAnatomy.Shot($"{Shots}/p_{v}_{w:0}.png", 600, 600); }
            R.AppendLine("time samples (ms): lid weight / envelope");
            for (int i = 0; i <= 14; i++) R.AppendLine($"  {i * 10,3}: {LidWeight(i * 0.01f),6:F1} / {Envelope(i * 0.01f):F2}");
            E11.Dump("E", k.mesh); E11.Dump("D", E11.Kinds("Ds")[0].mesh);
            E11.Protection(k.mesh);
            File.WriteAllText(Out + "/run.txt", R.ToString() + E11.Report); Debug.Log("[B3] E12B run done"); EditorApplication.Exit(0);
        }
    }
}
