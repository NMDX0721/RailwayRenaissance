#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;
using H2 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabH2;
using Lab = RailwayRenaissance.Characters.Lab;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-H2-B2-A (LEFT eye, lab only). Independent candidates built from the same F2 base:
    ///   B1    the committed H2-B1 asset (control, loaded, never rewritten)
    ///   B20   H2-B1 without the skirt
    ///   B24r  B20 with the wall extended (rim_b2.txt), no motion changes (internal control)
    ///   B24   extended wall + per-quad diagonal choice + back edge folding towards the front edge while blinking
    /// Run = build checks, geometry export, render matrix, lab assets; Sweep = leak renders for several fold weights;
    /// Lights = real materials under other light directions; Play = real Play Mode recordings. Output: Library/E12H2B.
    /// </summary>
    public static class SuiyueEyeLabH2B
    {
        const string Out = "Library/E12H2B", Shots = Out + "/shots", Spec = "tools/SuiyueHairV2/e12h2b/rim_b2.txt", AssetDir = "Assets/Experimental/EyeLabE12";
        const float FoldUpper = 0.5f, FoldLower = 0.0f;     // chosen from the Sweep (see REPORT.md)
        static readonly float[] Yaws = { 0, 45, 60, 75, 85, -45, -50, -55, -60, -65, -70, -75 };
        static readonly Vector3 Main = new Vector3(-0.050f, 1.546f, 0.085f);

        static H2.Opts Extended(string name, float up, float low) => new H2.Opts { rim = Spec, name = name, skirt = false, pickDiagonal = true, retract = up, retractLower = low };

        class Set { public List<H2.Variant> v = new List<H2.Variant>(); public Dictionary<string, H2.Built> built = new Dictionary<string, H2.Built>(); public E11.Kind f2; public Material[] mats; }

        static Set Base()
        {
            var s = new Set { f2 = E12.Kinds("E12F2")[2] }; s.f2.name = "F2"; E11.Use(s.f2, false, 0);
            s.mats = s.f2.mats.Concat(new[] { s.f2.mats[0], s.f2.mats[0], s.f2.mats[0] }).ToArray();
            s.v.Add(new H2.Variant { name = "F2", mesh = s.f2.mesh, mats = s.f2.mats });
            return s;
        }

        static H2.Built Add(Set s, string name, H2.Opts o)
        {
            H2.Log($"---- building {name}");
            var b = H2.Build(s.f2.mesh, o); var text = H2.R.ToString(); H2.R.Clear();
            File.AppendAllText(Out + "/run.txt", $"==== {name}\n{text}");
            s.built[name] = b; s.v.Add(new H2.Variant { name = name, mesh = b.mesh, mats = s.mats }); return b;
        }

        static Set Candidates()
        {
            Directory.CreateDirectory(Shots); File.WriteAllText(Out + "/run.txt", "");
            var s = Base();
            var b1 = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDir + "/Suiyue_Body_H2_B1.asset") ?? throw new Exception("H2-B1 asset missing");
            // the refactored builder with default options must still produce the committed H2-B1 mesh
            var again = H2.Build(s.f2.mesh); H2.R.Clear();
            File.AppendAllText(Out + "/run.txt", $"builder with default options reproduces the committed H2-B1 asset: {Same(again.mesh, b1)}\n");
            s.v.Add(new H2.Variant { name = "B1", mesh = b1, mats = s.mats });
            Add(s, "B20", new H2.Opts { skirt = false, name = "Suiyue_Body_H2_B2_0" });
            Add(s, "B24r", new H2.Opts { rim = Spec, skirt = false, name = "Suiyue_Body_H2_B2_4raw" });
            Add(s, "B24", Extended("Suiyue_Body_H2_B2_4", FoldUpper, FoldLower));
            return s;
        }

        static bool Same(Mesh a, Mesh b)
        {
            if (a.vertexCount != b.vertexCount || !a.vertices.SequenceEqual(b.vertices) || !a.normals.SequenceEqual(b.normals) || !a.uv.SequenceEqual(b.uv) || a.subMeshCount != b.subMeshCount || a.blendShapeCount != b.blendShapeCount) return false;
            for (int i = 0; i < a.subMeshCount; i++) if (!a.GetTriangles(i).SequenceEqual(b.GetTriangles(i))) return false;
            var x = new Vector3[a.vertexCount]; var y = new Vector3[a.vertexCount]; var n = new Vector3[a.vertexCount]; var m = new Vector3[a.vertexCount]; var t = new Vector3[a.vertexCount];
            for (int k = 0; k < a.blendShapeCount; k++)
            {
                a.GetBlendShapeFrameVertices(k, 0, x, n, t); b.GetBlendShapeFrameVertices(k, 0, y, m, t);
                for (int i = 0; i < x.Length; i++) if ((x[i] - y[i]).sqrMagnitude > 0f || (n[i] - m[i]).magnitude > 1e-6f) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- rendering
        class Studio
        {
            public SkinnedMeshRenderer body, hair; public Camera cam; public Material id, strip; public Material[] flats; public Color bg;
            public Studio()
            {
                body = SuiyueEyeLabAnatomy.body; cam = SuiyueEyeLabAnatomy.cam; bg = cam.backgroundColor;
                hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
                var bf = Shader.Find("Hidden/RailwayRenaissance/Lab/H2Backface") ?? throw new Exception("H2 shader missing");
                id = new Material(bf); strip = new Material(bf); strip.SetColor("_BackColor", Color.white);
                Func<Color, Material> flat = SuiyueEyeLabAnatomy.Flat;
                flats = new[] { flat(new Color(.6f, .6f, .6f)), flat(new Color(.3f, .3f, .35f)), flat(new Color(0, 1, 0)), flat(new Color(1, .5f, 0)), flat(new Color(1, 0, 1)), flat(new Color(0, 1, 1)), flat(new Color(0, 0, 1)), flat(new Color(1, 1, 0)), flat(new Color(.5f, 0, .5f)) };
                flats[3].SetFloat("_Cull", 0f);
            }
            public void Real(H2.Variant v, (string, float)[] pose, float blink) { H2.Apply(v, v.mats); SuiyueEyeLabAnatomy.Pose(pose); E12.SetFade(blink); hair.enabled = false; }
            public void Shot(float yaw, string path) { H2.View(Main, yaw, 8f); SuiyueEyeLabAnatomy.Shot(path, 700, 700); }
            /// <summary>no culling anywhere, red = first surface seen from behind; the transparent multiply strip is removed</summary>
            public void Leak(H2.Variant v, (string, float)[] pose, string dir, string name)
            {
                var lm = H2.Without(v.mesh, 5); body.sharedMesh = lm; SuiyueEyeLabAnatomy.Pose(pose);
                body.sharedMaterials = Enumerable.Range(0, v.mats.Length).Select(i => i == 3 ? strip : id).ToArray(); cam.backgroundColor = Color.black;
                foreach (var yaw in Yaws) Shot(yaw, $"{dir}/leak_{v.name}_{name}_y{yaw:0}.png");
                cam.backgroundColor = bg; UnityEngine.Object.DestroyImmediate(lm);
            }
        }

        static void Save(Mesh mesh, string name)
        {
            var copy = UnityEngine.Object.Instantiate(mesh); copy.hideFlags = HideFlags.None; copy.name = name;
            var path = $"{AssetDir}/{name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(copy, path); old = copy; } else { EditorUtility.CopySerialized(copy, old); EditorUtility.SetDirty(old); }
            AssetDatabase.SaveAssetIfDirty(old); Debug.Log("[B3] H2B lab asset written " + path);
        }

        static void Map(H2.Built b, string file) => File.WriteAllLines(file, new[] { "newVertex\trole\tsources (F2 vertex:coefficient)\tuv source" }.Concat(b.map));

        public static void Run()
        {
            E11.Init();
            var s = Candidates(); var st = new Studio();
            var all = new List<H2.Variant>(s.v);
            foreach (var n in new[] { "F2", "B1", "B20", "B24" }) { var v = s.v.First(x => x.name == n); all.Add(new H2.Variant { name = n + "nb", mesh = H2.Without(v.mesh, 4), mats = v.mats }); }
            foreach (var v in s.v) H2.Export(v.name, v.mesh, Out);
            foreach (var n in new[] { "B20", "B24" }) Map(s.built[n], $"{Out}/vertex_map_{n}.tsv");
            foreach (var (name, pose, blink) in H2.States())
            {
                foreach (var v in all)
                {
                    st.Real(v, pose, blink);
                    foreach (var yaw in Yaws) st.Shot(yaw, $"{Shots}/{v.name}_{name}_y{yaw:0}.png");
                    st.Leak(v, pose, Shots, name);
                    if (v.name == "F2" || v.name == "B1" || v.name == "B20" || v.name == "B24")
                    {
                        H2.Apply(v, st.flats.Take(v.mats.Length).ToArray()); SuiyueEyeLabAnatomy.Pose(pose); st.cam.backgroundColor = Color.black;
                        foreach (var yaw in Yaws) st.Shot(yaw, $"{Shots}/flat_{v.name}_{name}_y{yaw:0}.png");
                        st.cam.backgroundColor = st.bg;
                        if (blink == 0f || blink == 75f || blink == 100f) { st.Real(v, pose, blink); st.hair.enabled = true; foreach (var yaw in new[] { 0f, 45f, -45f }) st.Shot(yaw, $"{Shots}/hair_{v.name}_{name}_y{yaw:0}.png"); st.hair.enabled = false; }
                    }
                }
                Debug.Log($"[B3] H2B state {name} done");
            }
            Save(s.built["B20"].mesh, "Suiyue_Body_H2_B2_0"); Save(s.built["B24"].mesh, "Suiyue_Body_H2_B2_4");
            Debug.Log("[B3] H2B finish code 0"); EditorApplication.Exit(0);
        }

        public static void Sweep()
        {
            E11.Init(); Directory.CreateDirectory(Out + "/sweep"); Directory.CreateDirectory(Out); File.WriteAllText(Out + "/run.txt", "");
            var s = Base(); var st = new Studio();
            foreach (var (n, up, low) in new[] { ("S00", 0f, 0f), ("S35", .35f, 0f), ("S50", .5f, 0f), ("S65", .65f, 0f), ("A35", .35f, .35f), ("A65", .65f, .65f) }) Add(s, n, Extended(n, up, low));
            foreach (var v in s.v) H2.Export(v.name, v.mesh, Out + "/sweep");
            foreach (var (name, pose, blink) in H2.States().Where(x => x.name.StartsWith("W0_") || x.name.StartsWith("W85_")))
            {
                foreach (var v in s.v) { st.Real(v, pose, blink); foreach (var yaw in Yaws) st.Shot(yaw, $"{Out}/sweep/{v.name}_{name}_y{yaw:0}.png"); st.Leak(v, pose, Out + "/sweep", name); }
                Debug.Log($"[B3] H2B sweep {name} done");
            }
            Debug.Log("[B3] H2B sweep finish code 0"); EditorApplication.Exit(0);
        }

        public static void Lights()
        {
            E11.Init(); var s = Candidates(); var st = new Studio(); Directory.CreateDirectory(Out + "/lights");
            var sun = UnityEngine.Object.FindObjectsByType<Light>().First(l => l.name == "Sun"); var keep = sun.transform.rotation;
            var states = H2.States().Where(x => new[] { "W0_B0", "W85_B0", "W0_B50", "W0_B75", "W0_B100" }.Contains(x.name)).ToList();
            foreach (var (ln, rot) in new[] { ("base", keep), ("outer", Quaternion.Euler(15f, 100f, 0f)), ("inner", Quaternion.Euler(15f, 260f, 0f)), ("top", Quaternion.Euler(70f, 180f, 0f)), ("below", Quaternion.Euler(-40f, 180f, 0f)) })
            {
                sun.transform.rotation = rot;
                foreach (var v in s.v.Where(x => x.name != "B24r"))
                    foreach (var (name, pose, blink) in states) { st.Real(v, pose, blink); foreach (var yaw in new[] { 0f, 45f, -45f, -60f }) st.Shot(yaw, $"{Out}/lights/{ln}_{v.name}_{name}_y{yaw:0}.png"); }
                Debug.Log($"[B3] H2B light {ln} done");
            }
            Debug.Log("[B3] H2B lights finish code 0"); EditorApplication.Exit(0);
        }

        public static void Play()
        {
            Directory.CreateDirectory(Out + "/logs"); Directory.CreateDirectory(Out + "/rec"); E11.Init();
            var which = File.ReadAllText(Out + "/variant.txt").Trim(); var s = Candidates(); var v = s.v.First(x => x.name == which);
            var body = SuiyueEyeLabAnatomy.body; var root = body.transform.root.gameObject;
            var hair = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair"); hair.enabled = false;
            H2.Apply(v, v.mats); SuiyueEyeLabAnatomy.Pose();
            foreach (var b in root.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;
            var ctl = root.AddComponent<Lab.SuiyueFaceControllerLab>(); ctl.Bind(body); ctl.onBlinkFade = E12.SetFade;
            var r = new GameObject("g3runner").AddComponent<Lab.G3Runner>(); r.root = Out; r.ctl = ctl; r.body = body; r.captureFn = Capture; r.finishFn = Finish;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            Debug.Log($"[B3] H2B entering play mode with {which}"); EditorApplication.EnterPlaymode();
        }

        static void Finish(int code)
        {
            EditorSettings.enterPlayModeOptionsEnabled = false; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
            Debug.Log("[B3] H2B play finish code " + code); EditorApplication.Exit(code);
        }

        static void Capture(string dir, string view, int f)
        {
            H2.View(Main, view == "F" ? 0f : view == "L45" ? 45f : view == "R60" ? -60f : -45f, 8f); SuiyueEyeLabAnatomy.Shot($"{dir}/{view}_{f:000}.png", 480, 480);
        }
    }
}
#endif
