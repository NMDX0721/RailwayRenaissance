using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-C (LEFT eye, lab only): blink TIMING study. Geometry, lash, crease B, textures and gaze are those of E1.2-B candidate A.
    /// A pose depends only on the Blink weight, so this renders one frame per weight (0..100 step 0.5) per view; the time curves are applied
    /// afterwards by tools/SuiyueHairV2/e12c/make.py, so every candidate uses identical camera, light, gaze and materials.
    /// Needs design.py ... E12B. Output: Library/E12C/shots.
    /// </summary>
    public static class SuiyueEyeLabE12C
    {
        const string Shots = "Library/E12C/shots";

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var k = E12.Kinds("E12B").First(x => x.name == "B");
            var body = SuiyueEyeLabAnatomy.body;
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            void Shot(string file, string view, float weight, int w, int h) { E11.View(view); E12.Pose(("Blink", weight)); SuiyueEyeLabAnatomy.Shot($"{Shots}/{file}.png", w, h); }

            E11.Use(k, false, 0);
            for (int i = 0; i <= 200; i++)
            {
                float wt = i * 0.5f;
                hair.enabled = false; Shot($"eyeF_{i:000}", "F", wt, 480, 480); Shot($"eyeL45_{i:000}", "L45", wt, 480, 480);
                hair.enabled = true; Shot($"talk_{i:000}", "Talk", wt, 960, 540); Shot($"face_{i:000}", "Face", wt, 480, 480);
            }
            var checkViews = new[] { "F", "L45", "R45", "Side", "CI", "CO" };
            var checkWeights = new[] { 85f, 88f, 90f, 92f, 94f, 95f, 96f, 98f, 100f };
            hair.enabled = false;
            foreach (var v in checkViews) foreach (var wt in checkWeights) Shot($"chk_{v}_{wt:0}", v, wt, 600, 600);
            // flat colours: eyeball (aperture height), lash (closing line)
            E11.Use(k, true, 0); hair.enabled = false;
            for (int i = 0; i <= 200; i++) Shot($"pF_{i:000}", "F", i * 0.5f, 900, 900);
            foreach (var v in checkViews) foreach (var wt in checkWeights) Shot($"pchk_{v}_{wt:0}", v, wt, 600, 600);
            hair.enabled = true;
            Debug.Log("[B3] E12C run done"); EditorApplication.Exit(0);
        }
    }
}
