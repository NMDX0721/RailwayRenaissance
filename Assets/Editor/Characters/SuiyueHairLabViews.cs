using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    // Review renders of the lab hair. studio = neutral background views (full / grey / cap only / locks only / wireframe),
    // station = same-camera comparison original vs lab in the Wufeng corridor.
    public static class SuiyueHairLabViews
    {
        const string Out = "Library/SuiyueHairLab";
        static string Arg(string n, string d) { var a = System.Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1]; return d; }

        static void Shot(Camera cam, string file, int w = 1920, int h = 1080)
        {
            Directory.CreateDirectory(Out);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; for (int k = 0; k < 6; k++) { cam.Render(); System.Threading.Thread.Sleep(600); }
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(Out + "/" + file + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }

        static Material Grey(float v, string shader = "Universal Render Pipeline/Lit")
        {
            var m = new Material(Shader.Find(shader)); m.SetColor("_BaseColor", new Color(v, v, v, 1)); m.SetFloat("_Smoothness", 0.25f); m.SetFloat("_Cull", 2); return m;
        }

        public static void Studio()
        {
            string tag = Arg("-tag", "v1");
            string prefabPath = Arg("-labPrefab", SuiyueHairLabGen.PrefabPath);
            string modes = Arg("-modes", "full,grey,cap,locks,wire");
            string viewsArg = Arg("-views", "front,side,back,q45,top,bottom");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lg = new GameObject("Sun").AddComponent<Light>(); lg.type = LightType.Directional; lg.intensity = 1.1f; lg.transform.rotation = Quaternion.Euler(40, -35, 0); lg.shadows = LightShadows.Soft;
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f; fill.transform.rotation = Quaternion.Euler(20, 150, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.56f, 0.62f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.78f, 0.80f, 0.84f); cam.fieldOfView = 26f; cam.nearClipPlane = 0.05f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            foreach (var mode in modes.Split(','))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var an = go.GetComponentInChildren<Animator>(); var head = an.GetBoneTransform(HumanBodyBones.Head);
                Vector3 C = head.position + Vector3.up * 0.075f;
                var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair");
                foreach (var hb in go.GetComponentsInChildren<SuiyueHairBlend>(true)) hb.Apply();
                if (Arg("-orig", "0") == "1") { hair.sharedMesh = AssetDatabase.LoadAllAssetsAtPath(SuiyueHairLabGen.Fbx).OfType<Mesh>().First(m => m.name == "Suiyue_Hair"); }
                var mesh = hair.sharedMesh; bool lab = mesh.subMeshCount == 3;
                GameObject wireGo = null;
                if (mode != "full")
                {
                    foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r != hair) { var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = Grey(0.88f); r.sharedMaterials = ms; }
                    if (mode == "zones")
                    {
                        var zm = AssetDatabase.LoadAssetAtPath<Mesh>(SuiyueHairLabGen.ZonesPath); var m3 = Object.Instantiate(mesh); m3.colors = zm.colors; hair.sharedMesh = m3;
                        var zmat = new Material(Shader.Find("Sprites/Default")); hair.sharedMaterials = new[] { zmat, zmat, zmat };
                    }
                    else if (mode == "cap" || mode == "locks")
                    {
                        // keep only that submesh; hide the body so the isolated geometry is readable
                        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r != hair) r.enabled = false;
                        var m2 = Object.Instantiate(mesh); var tris = mesh.GetTriangles(mode == "cap" ? 1 : 2); m2.subMeshCount = 1; m2.SetTriangles(tris, 0);
                        hair.sharedMesh = m2; hair.sharedMaterials = new[] { Grey(mode == "cap" ? 0.62f : 0.72f) };
                    }
                    else
                    {
                        var ms = new Material[hair.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = Grey(i == 0 ? 0.9f : 0.62f); hair.sharedMaterials = ms;
                    }
                    if (mode == "wire")
                    {
                        var bm = new Mesh(); hair.BakeMesh(bm); var l2w = hair.transform.localToWorldMatrix;
                        var bv = bm.vertices; var bn = bm.normals; var edges = new HashSet<long>(); var idx = new List<int>();
                        for (int s = 1; s < bm.subMeshCount; s++)       // skip the bow submesh (0)
                        {
                            var t = bm.GetTriangles(s);
                            for (int i = 0; i < t.Length; i += 3) for (int e = 0; e < 3; e++)
                            { int a = t[i + e], b2 = t[i + (e + 1) % 3]; long key = a < b2 ? ((long)a << 32) | (uint)b2 : ((long)b2 << 32) | (uint)a; if (edges.Add(key)) { idx.Add(a); idx.Add(b2); } }
                        }
                        var wm = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                        wm.vertices = bv.Select((p, i) => l2w.MultiplyPoint3x4(p + bn[i] * 0.0008f)).ToArray(); wm.SetIndices(idx.ToArray(), MeshTopology.Lines, 0);
                        wireGo = new GameObject("wire"); wireGo.AddComponent<MeshFilter>().sharedMesh = wm;
                        var mr = wireGo.AddComponent<MeshRenderer>(); var wmat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); wmat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 1)); mr.sharedMaterial = wmat;
                    }
                }
                foreach (var v in viewsArg.Split(','))
                {
                    Vector3 tgt = C + new Vector3(0, -0.11f, 0); float dist = 1.25f; float yaw = 0, pitch = 8;
                    switch (v) { case "front": yaw = 0; break; case "side": yaw = 90; break; case "back": yaw = 180; break; case "q45": yaw = 135; pitch = 14; break; case "top": pitch = 82; yaw = 180; tgt = C + new Vector3(0, 0, -0.02f); dist = 0.9f; break; case "bottom": pitch = -55; yaw = 160; dist = 1.2f; break; case "q45f": yaw = 40; pitch = 10; break; case "fc": tgt = C + new Vector3(0, -0.03f, 0); dist = 0.6f; pitch = 4; break; case "l45": yaw = 40; tgt = C + new Vector3(0, -0.03f, 0); dist = 0.6f; pitch = 6; break; case "r45": yaw = -40; tgt = C + new Vector3(0, -0.03f, 0); dist = 0.6f; pitch = 6; break; case "ls": yaw = 90; tgt = C + new Vector3(0, -0.06f, 0); dist = 0.8f; pitch = 4; break; case "rs": yaw = -90; tgt = C + new Vector3(0, -0.06f, 0); dist = 0.8f; pitch = 4; break; case "bangs": yaw = 0; pitch = 28; tgt = C + new Vector3(0, 0.04f, 0.02f); dist = 0.5f; break; case "temple": yaw = 70; pitch = 8; tgt = C + new Vector3(0.02f, 0.0f, 0); dist = 0.5f; break; case "bow": yaw = 160; pitch = 12; tgt = C + new Vector3(0, 0.0f, -0.1f); dist = 0.55f; break; case "tail": yaw = 180; pitch = 0; tgt = C + new Vector3(0, -0.22f, 0); dist = 1.1f; break; case "nape": yaw = 180; pitch = 0; tgt = C + new Vector3(0, -0.18f, 0); dist = 0.8f; break; }
                    var dir = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;       // camera sits at +dir from the target, looking back
                    cam.transform.position = tgt + dir * dist; cam.transform.LookAt(tgt);
                    Shot(cam, $"{mode}_{v}_{tag}");
                }
                Object.DestroyImmediate(go); if (wireGo != null) Object.DestroyImmediate(wireGo);
            }
            Debug.Log("HAIRLAB_VIEWS_DONE");
            EditorApplication.Exit(0);
        }

        public static void Station()
        {
            string tag = Arg("-tag", "v1");
            string prefabPath = Arg("-labPrefab", SuiyueHairLabGen.PrefabPath);
            EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity", OpenSceneMode.Single);
            var go = new GameObject("SuiyueScenePresence"); var p = go.AddComponent<SuiyueScenePresence>();
            Physics.SyncTransforms();
            if (!p.TrySpawn()) { Debug.Log("HAIRLAB_STATION spawn failed"); EditorApplication.Exit(2); return; }
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>(FindObjectsInactive.Include);
            cam.gameObject.SetActive(true); cam.enabled = true; cam.nearClipPlane = .05f; cam.farClipPlane = 600f; cam.fieldOfView = 40f;
            var t0 = p.Actor; Vector3 pos = t0.position; Quaternion rot = t0.rotation;
            var views = new[] { ("hairA", 1.5f, 120f), ("hairB", 1.5f, 200f), ("hairC", 1.5f, 40f), ("hairD", 0.8f, 100f), ("hairG", 0.8f, 180f), ("faceF", 1.0f, 25f) };
            for (int pass = 0; pass < 2; pass++)
            {
                Transform t = t0;
                if (pass == 1)
                {
                    Object.DestroyImmediate(t0.gameObject);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
                    inst.transform.SetPositionAndRotation(pos, rot); t = inst.transform;
                    var pr = inst.GetComponent<SuiyueUnderwearPrint>(); if (pr != null) pr.SetVisible(false);
                }
                foreach (var hb in t.GetComponentsInChildren<SuiyueHairBlend>(true)) hb.Apply();
                foreach (var (name, dist, yaw) in views)
                {
                    if (name.StartsWith("hair")) { cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.5f; cam.transform.LookAt(t.position + Vector3.up * 1.4f); }
                    else { cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.55f; cam.transform.LookAt(t.position + Vector3.up * 1.5f); }
                    Shot(cam, $"station_{(pass == 0 ? "orig" : "lab")}_{name}_{tag}", 1600, 900);
                }
            }
            Debug.Log("HAIRLAB_STATION_DONE");
            EditorApplication.Exit(0);
        }
    }
}
