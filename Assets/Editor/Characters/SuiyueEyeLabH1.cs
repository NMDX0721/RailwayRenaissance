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
    /// EyeLab E1.2-H1 (LEFT eye): READ-ONLY diagnosis of the eye-corner layering. O = official geometry and materials, F2 = current lab baseline
    /// (E12 B with the F2 lid target), G2c applied to Eye_Wide. Exports posed geometry and material state for offline per-pixel attribution and
    /// renders the state x view matrix. Nothing in the project is modified. Output: Library/E12H1.
    /// </summary>
    public static class SuiyueEyeLabH1
    {
        const string Out = "Library/E12H1", Shots = Out + "/shots";
        static readonly Vector3 EC = new Vector3(-0.0481f, 1.5451f, 0.0595f);
        static readonly float[] Blinks = { 0, 25, 50, 75, 85, 90, 95, 100 };
        static readonly float[] Yaws = { 0, 30, 45, 60, 75, 85, -30, -45, -60, -75 };   // > 0 = outer side of the left eye

        static float G2c(float wide, float blink) => wide * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 92f, blink)));

        static IEnumerable<(string name, (string, float)[] pose, float blink)> States()
        {
            foreach (var w in new[] { 0f, 85f })
                foreach (var b in Blinks)
                    yield return ($"W{w:0}_B{b:0}", new[] { ("Blink", b), ("Eye_Wide", G2c(w, b)) }, b);
        }

        static void View(Vector3 target, float yaw, float fov)
        {
            var cam = SuiyueEyeLabAnatomy.cam;
            cam.transform.position = target + Quaternion.Euler(0f, -yaw, 0f) * Vector3.forward * 0.5f; cam.transform.LookAt(target); cam.fieldOfView = fov;
        }

        public static void Run()
        {
            E11.Init(); Directory.CreateDirectory(Shots);
            var body = SuiyueEyeLabAnatomy.body;
            var o = E11.Kinds("A")[0]; o.name = "O"; o.lab = false;
            var f2 = SuiyueEyeLabE12.Kinds("E12F2")[2]; f2.name = "F2";
            var hair = body.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
            var report = new StringBuilder();

            foreach (var k in new[] { o, f2 })
            {
                E11.Use(k, false, 0); hair.enabled = false;
                Materials(k, body.sharedMaterials, report);
                Export(k.name, body, k.mesh);
                foreach (var (name, pose, blink) in States())
                {
                    SuiyueEyeLabAnatomy.Pose(pose); if (k.name == "F2") SuiyueEyeLabE12.SetFade(blink);
                    foreach (var yaw in Yaws) { View(new Vector3(-0.050f, 1.546f, 0.085f), yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/{k.name}_{name}_y{yaw:0}.png", 700, 700); }
                    foreach (var yaw in new[] { 0f, 45f, 75f, -45f })
                    {
                        View(new Vector3(-0.064f, 1.548f, 0.082f), yaw, 3.2f); SuiyueEyeLabAnatomy.Shot($"{Shots}/co_{k.name}_{name}_y{yaw:0}.png", 700, 700);
                        View(new Vector3(-0.034f, 1.546f, 0.085f), yaw, 3.2f); SuiyueEyeLabAnatomy.Shot($"{Shots}/ci_{k.name}_{name}_y{yaw:0}.png", 700, 700);
                    }
                }
                // with hair, as in the game, for the states that matter most
                E11.Use(k, false, 0); hair.enabled = true;
                foreach (var (name, pose, blink) in States().Where(s => s.blink == 0 || s.blink == 75))
                {
                    SuiyueEyeLabAnatomy.Pose(pose); if (k.name == "F2") SuiyueEyeLabE12.SetFade(blink);
                    foreach (var yaw in new[] { 0f, 45f, 75f, -45f }) { View(new Vector3(-0.050f, 1.546f, 0.085f), yaw, 8f); SuiyueEyeLabAnatomy.Shot($"{Shots}/hair_{k.name}_{name}_y{yaw:0}.png", 700, 700); }
                }
                hair.enabled = false;
                Debug.Log($"[B3] H1 {k.name} done");
            }
            File.WriteAllText(Out + "/materials.txt", report.ToString());
            Debug.Log("[B3] H1 finish code 0"); EditorApplication.Exit(0);
        }

        // material and pass state actually in use (the render-factor audit reads this, not the source assets alone)
        static void Materials(E11.Kind k, Material[] mats, StringBuilder r)
        {
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i]; var s = m.shader;
                r.Append($"{k.name} submesh {i}: material '{m.name}' asset '{AssetDatabase.GetAssetPath(m)}' shader '{s.name}' queue {m.renderQueue}");
                foreach (var p in new[] { "_Cull", "_ZWrite", "_ZTest", "_Cutoff", "_Surface", "_AlphaClip", "_UseIris", "_Fade", "_OffsetFactor", "_OffsetUnits" }) if (m.HasProperty(p)) r.Append($" {p}={m.GetFloat(p)}");
                r.Append(" passes:"); for (int p = 0; p < m.passCount; p++) r.Append($" {m.GetPassName(p)}");
                r.AppendLine($" keywords: {string.Join(",", m.shaderKeywords)}");
                foreach (var tp in new[] { "_BaseMap", "_IrisMap" })
                {
                    if (!m.HasProperty(tp) || !(m.GetTexture(tp) is Texture t)) continue;
                    var file = $"{Out}/tex_{k.name}_{i}{tp}.png"; SaveTexture(t, file);
                    r.AppendLine($"    {tp} '{t.name}' {t.width}x{t.height} wrap {t.wrapMode} -> {file}");
                }
            }
        }

        static void SaveTexture(Texture t, string file)
        {
            var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
            Graphics.Blit(t, rt); RenderTexture.active = rt; var c = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); c.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); File.WriteAllBytes(file, c.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(c);
        }

        // all triangles within 45 mm of the left eye centre (whole body mesh, no cropped copy), posed exactly by Unity's skinning
        static void Export(string name, SkinnedMeshRenderer body, Mesh mesh)
        {
            var sk = new SuiyueEyeLabE11Diag.Skin(body, mesh); var all = Enumerable.Range(0, mesh.vertexCount).ToArray(); sk.Pose(all, new (string, float)[0], out var w0, out _);
            var tris = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++) { var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) if ((w0[t[i]] - EC).magnitude < 0.045f || (w0[t[i + 1]] - EC).magnitude < 0.045f || (w0[t[i + 2]] - EC).magnitude < 0.045f) tris.Add(new[] { t[i], t[i + 1], t[i + 2], s, i / 3 }); }
            var ids = tris.SelectMany(t => new[] { t[0], t[1], t[2] }).Distinct().ToArray(); var map = new Dictionary<int, int>(); for (int i = 0; i < ids.Length; i++) map[ids[i]] = i;
            var uv = mesh.uv; var states = States().ToList();
            using (var bw = new BinaryWriter(File.Create($"{Out}/geo_{name}.bin")))
            {
                bw.Write(ids.Length); foreach (var u in ids) { bw.Write(u); bw.Write(uv[u].x); bw.Write(uv[u].y); }
                bw.Write(tris.Count); foreach (var t in tris) { bw.Write(map[t[0]]); bw.Write(map[t[1]]); bw.Write(map[t[2]]); bw.Write(t[3]); bw.Write(t[4]); }
                bw.Write(states.Count);
                foreach (var (n, p, _) in states)
                {
                    sk.Pose(ids, p, out var pos, out _); bw.Write(n);
                    foreach (var q in pos) { bw.Write(q.x); bw.Write(q.y); bw.Write(q.z); }
                }
            }
            Debug.Log($"[B3] H1 {name}: exported {ids.Length} verts, {tris.Count} tris");
        }
    }
}
