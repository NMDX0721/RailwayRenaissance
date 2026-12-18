using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// R8-Preview.1 integration check. Compares the shared development prefab (Suiyue_R8_Preview1) with the frozen R7.2
    /// prefab (Suiyue_Base): skeleton / avatar / skin weights / blend shapes / materials / animator; then builds the
    /// test scene, captures screenshots (rest, Mouth_A five weights, open-close sweep, blink, body motion, head turn) and
    /// times loading and rendering. Output: Library/SuiyuePreview1 (report.txt + png). Lines start with "[Preview1]".
    /// </summary>
    public static class SuiyuePreview1
    {
        const string R72Path = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string PrePath = "Assets/Prefabs/Characters/Preview/Suiyue_R8_Preview1.prefab";
        const string ScenePath = "Assets/Scenes/Experimental/Suiyue_R8_Preview1_Test.unity";
        const string OutDir = "Library/SuiyuePreview1";
        static readonly StringBuilder Report = new StringBuilder();
        static int logErrors;
        static readonly List<string> errorSamples = new List<string>();

        static void R(string s) { Report.AppendLine(s); Debug.Log("[Preview1] " + s); }

        static void OnLog(string cond, string stack, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert)
            { logErrors++; if (errorSamples.Count < 8) errorSamples.Add(cond); }
        }

        static SkinnedMeshRenderer Body(GameObject go) => go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            Application.logMessageReceived += OnLog;
            try { RunInner(); }
            catch (Exception e) { R("EXCEPTION " + e); logErrors++; }
            Application.logMessageReceived -= OnLog;
            R($"console errors during run: {logErrors}");
            foreach (var s in errorSamples) R("  err: " + s);
            File.WriteAllText(OutDir + "/report.txt", Report.ToString());
            EditorApplication.Exit(logErrors == 0 ? 0 : 1);
        }

        static void RunInner()
        {
            var pre = AssetDatabase.LoadAssetAtPath<GameObject>(PrePath);
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(R72Path);
            if (pre == null || old == null) throw new Exception("missing prefab pre=" + (pre != null) + " old=" + (old != null));

            // ---------- scene
            Directory.CreateDirectory("Assets/Scenes/Experimental");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.34f);
            var sun = new GameObject("KeySun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1f; sun.color = new Color(1f, .96f, .9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(32f, 155f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = .28f; fill.color = new Color(.84f, .9f, 1f); fill.transform.rotation = Quaternion.Euler(20f, -45f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground"; ground.transform.localScale = new Vector3(.6f, 1f, .6f);
            var cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.92f, .92f, .94f); cam.nearClipPlane = .05f; cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0, 1.2f, 3f); cam.transform.LookAt(new Vector3(0, 1f, 0));
            var goPre = (GameObject)PrefabUtility.InstantiatePrefab(pre); goPre.name = "Suiyue_R8_Preview1";
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            R("test scene saved: " + ScenePath);
            UnityEngine.Object.DestroyImmediate(ground);   // ground only exists in the saved scene; screenshots use a clean backdrop

            // ---------- compatibility vs R7.2
            var goOld = (GameObject)PrefabUtility.InstantiatePrefab(old); goOld.transform.position = new Vector3(5, 0, 0);
            Compat(goOld, goPre);

            // ---------- captures
            goOld.SetActive(false);
            Capture(goPre, cam);
            goOld.SetActive(true); goPre.SetActive(false);
            CaptureRest(goOld, cam, "r72_");
            goPre.SetActive(true);

            // ---------- body animation parity + timing
            BodyMotion(goOld, goPre, cam);
            Perf(old, pre, cam);
        }

        // ------------------------------------------------------------------ compatibility
        static void Compat(GameObject o, GameObject p)
        {
            R("=== compatibility: R7.2 (Suiyue_Base) vs Preview.1 ===");
            var ao = o.GetComponent<Animator>(); var ap = p.GetComponent<Animator>();
            R($"Animator: controller same={ao.runtimeAnimatorController == ap.runtimeAnimatorController} ({ap.runtimeAnimatorController?.name}); avatar isHuman old={ao.avatar.isHuman} new={ap.avatar.isHuman}; avatar valid old={ao.avatar.isValid} new={ap.avatar.isValid}; rootMotion old={ao.applyRootMotion} new={ap.applyRootMotion}");
            int boneDiff = 0;
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var a = ao.GetBoneTransform((HumanBodyBones)i); var b = ap.GetBoneTransform((HumanBodyBones)i);
                string na = a ? a.name : "-", nb = b ? b.name : "-";
                if (na != nb) { boneDiff++; R($"  humanoid bone {(HumanBodyBones)i}: {na} vs {nb}"); }
            }
            R($"humanoid bone mapping differences: {boneDiff}");
            var co = o.GetComponents<Component>().Select(c => c.GetType().Name).ToList(); var cp = p.GetComponents<Component>().Select(c => c.GetType().Name).ToList();
            R($"root components identical: {co.SequenceEqual(cp)}  [{string.Join(",", cp)}]");
            var ro = o.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList(); var rp = p.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
            R($"transform hierarchy: old {ro.Count}, new {rp.Count}, same names/order={ro.SequenceEqual(rp)}");
            foreach (var n in ro.Except(rp)) R("  only in R7.2: " + n);
            foreach (var n in rp.Except(ro)) R("  only in Preview.1: " + n);

            foreach (var so in o.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var sp = p.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == so.name);
                if (sp == null) { R($"SMR {so.name}: MISSING in Preview.1"); continue; }
                var mo = so.sharedMesh; var mp = sp.sharedMesh;
                R($"SMR {so.name}: verts {mo.vertexCount} -> {mp.vertexCount}; tris {mo.triangles.Length / 3} -> {mp.triangles.Length / 3}; submeshes {mo.subMeshCount}->{mp.subMeshCount}; bones {so.bones.Length}->{sp.bones.Length}; boneNamesSame={so.bones.Select(b => b ? b.name : "").SequenceEqual(sp.bones.Select(b => b ? b.name : ""))}; rootBone {so.rootBone?.name}->{sp.rootBone?.name}");
                R($"   materials old=[{string.Join(",", so.sharedMaterials.Select(m => m ? m.name : "null"))}] new=[{string.Join(",", sp.sharedMaterials.Select(m => m ? m.name : "null"))}]");
                R($"   bounds old {so.localBounds.size.ToString("F3")} new {sp.localBounds.size.ToString("F3")}");
                SkinStats("old", mo); SkinStats("new", mp);
                var no = Enumerable.Range(0, mo.blendShapeCount).Select(mo.GetBlendShapeName).ToList(); var np = Enumerable.Range(0, mp.blendShapeCount).Select(mp.GetBlendShapeName).ToList();
                R($"   blendshapes {no.Count}->{np.Count}; names+order identical={no.SequenceEqual(np)}");
                if (no.Count > 0)
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < np.Count; i++)
                    {
                        float a = MaxDelta(mo, i), b = MaxDelta(mp, i);
                        sb.Append($"{i}:{np[i]} {a * 1000:F1}->{b * 1000:F1}mm; ");
                    }
                    R("   max delta per key (R7.2->Preview.1): " + sb);
                }
            }
            var fo = o.GetComponent<SuiyueFaceController>(); var fp = p.GetComponent<SuiyueFaceController>();
            R($"SuiyueFaceController present old={fo != null} new={fp != null}; enabled old={fo?.enabled} new={fp?.enabled}");
        }

        static float MaxDelta(Mesh m, int idx)
        {
            int f = m.GetBlendShapeFrameCount(idx) - 1;
            var dv = new Vector3[m.vertexCount]; m.GetBlendShapeFrameVertices(idx, f, dv, null, null);
            float mx = 0; foreach (var d in dv) mx = Mathf.Max(mx, d.magnitude); return mx;
        }

        static void SkinStats(string tag, Mesh m)
        {
            var bpv = m.GetBonesPerVertex(); var bw = m.GetAllBoneWeights();
            int pos = 0, zero = 0, maxB = 0, badIdx = 0; float minSum = 9, maxSum = 0;
            for (int v = 0; v < m.vertexCount; v++)
            {
                int c = bpv[v]; float s = 0; maxB = Mathf.Max(maxB, c); if (c == 0) zero++;
                for (int k = 0; k < c; k++) { var w = bw[pos + k]; s += w.weight; if (w.boneIndex >= m.bindposes.Length) badIdx++; }
                pos += c; if (c > 0) { minSum = Mathf.Min(minSum, s); maxSum = Mathf.Max(maxSum, s); }
            }
            R($"   skin[{tag}]: verts with no bones={zero}, max bones/vert={maxB}, weight sum {minSum:F3}..{maxSum:F3}, bone index out of range={badIdx}");
        }

        // ------------------------------------------------------------------ cameras / render
        static readonly Vector3 HeadPivot = new Vector3(0, 1.488f, .08f);
        static void Shot(Camera cam, string file, int w = 900, int h = 600)
        {
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
            var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
            var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            File.WriteAllBytes($"{OutDir}/{file}.png", t.EncodeToPNG());
            RenderTexture.active = prev; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
        }

        static void FaceCam(Camera cam, float yaw, float pitch, float fov = 12f, float dist = .5f)
        {
            float cp = Mathf.Cos(pitch * Mathf.Deg2Rad);
            cam.transform.position = HeadPivot + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * dist * cp, Mathf.Sin(pitch * Mathf.Deg2Rad) * dist, Mathf.Cos(yaw * Mathf.Deg2Rad) * dist * cp);
            cam.transform.LookAt(HeadPivot); cam.fieldOfView = fov;
        }

        static void SetW(SkinnedMeshRenderer b, string n, float v) { int i = b.sharedMesh.GetBlendShapeIndex(n); if (i >= 0) b.SetBlendShapeWeight(i, v); else R("MISSING blendshape " + n); }
        static void Clear(SkinnedMeshRenderer b) { for (int i = 0; i < b.sharedMesh.blendShapeCount; i++) b.SetBlendShapeWeight(i, 0); }

        static void CaptureRest(GameObject go, Camera cam, string pre)
        {
            var fc = go.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            var b = Body(go); Clear(b);
            var an = go.GetComponent<Animator>(); an.Play("Idle", 0, 0); an.Update(0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            // full body
            var root = go.transform.position;
            cam.transform.position = root + new Vector3(0.15f, 1.15f, 3.4f); cam.transform.LookAt(root + new Vector3(0, .88f, 0)); cam.fieldOfView = 22; Shot(cam, pre + "full_front", 600, 900);
            cam.transform.position = root + new Vector3(3.4f, 1.15f, 0.15f); cam.transform.LookAt(root + new Vector3(0, .88f, 0)); Shot(cam, pre + "full_side", 600, 900);
            foreach (var (nm, yaw, pitch) in new[] { ("front", 0f, 0f), ("deg45", 45f, 0f), ("deg90", 90f, 0f), ("low", 0f, -25f) })
            { FaceCam(cam, yaw, pitch, 14f, .6f); cam.transform.position += root; cam.transform.LookAt(HeadPivot + root); Shot(cam, pre + "rest_" + nm); }
        }

        // A fresh instance per pose: in edit mode a renderer that has already been drawn can keep its old blend shape state
        static GameObject Fresh(string path, out SkinnedMeshRenderer body, out Animator an)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            go.transform.position = Vector3.zero;
            var fc = go.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            body = Body(go); Clear(body);
            an = go.GetComponent<Animator>(); an.Play("Idle", 0, 0); an.Update(0f); an.enabled = false;
            return go;
        }

        static void Capture(GameObject keep, Camera cam)
        {
            keep.SetActive(false);
            SkinnedMeshRenderer b; Animator an; GameObject go;
            go = Fresh(PrePath, out b, out an); CaptureRest(go, cam, "p1_"); UnityEngine.Object.DestroyImmediate(go);
            foreach (var w in new[] { 0, 25, 50, 75, 100 })
            {
                go = Fresh(PrePath, out b, out an); SetW(b, "Mouth_A", w);
                foreach (var (nm, yaw, pitch) in new[] { ("front", 0f, 0f), ("deg45", 45f, 0f), ("deg90", 90f, 0f), ("low", 0f, -20f) })
                { FaceCam(cam, yaw, pitch, 9f, .5f); Shot(cam, $"p1_A{w:000}_{nm}", 600, 600); }
                UnityEngine.Object.DestroyImmediate(go);
            }
            int bad = 0;
            for (int f = 0; f < 16; f++)
            {
                float t = f / 15f; float w = 100f * (1f - Mathf.Abs(2f * t - 1f));
                go = Fresh(PrePath, out b, out an); SetW(b, "Mouth_A", w);
                var baked = new Mesh(); b.BakeMesh(baked); foreach (var v in baked.vertices) if (float.IsNaN(v.x) || float.IsInfinity(v.x)) { bad++; break; }
                UnityEngine.Object.DestroyImmediate(baked);
                FaceCam(cam, 30f, 0f, 9f, .5f); Shot(cam, $"p1_sweep_{f:00}", 450, 450);
                UnityEngine.Object.DestroyImmediate(go);
            }
            R($"open/close sweep: 16 frames, frames with non-finite vertices={bad}");
            foreach (var (nm, keys) in new[] { ("blink", new[] { ("Blink_L", 100f), ("Blink_R", 100f) }), ("blinkL", new[] { ("Blink_L", 100f) }), ("eyeSmile", new[] { ("Eye_Smile", 100f) }), ("eyeWide", new[] { ("Eye_Wide", 100f) }) })
            {
                go = Fresh(PrePath, out b, out an); foreach (var (k, v) in keys) SetW(b, k, v);
                cam.transform.position = new Vector3(0, 1.548f, .5f); cam.transform.LookAt(new Vector3(0, 1.548f, 0)); cam.fieldOfView = 12f; Shot(cam, "p1_eyes_" + nm);
                UnityEngine.Object.DestroyImmediate(go);
            }
            go = Fresh(PrePath, out b, out an); SetW(b, "Mouth_A", 100); SetW(b, "Blink_L", 100); SetW(b, "Blink_R", 100);
            FaceCam(cam, 0, 0, 12f, .5f); Shot(cam, "p1_A100_blink"); UnityEngine.Object.DestroyImmediate(go);
            foreach (var (nm, y, pch) in new[] { ("yawL", -40f, 0f), ("yawR", 40f, 0f), ("pitchUp", 0f, -20f), ("pitchDown", 0f, 20f) })
            {
                go = Fresh(PrePath, out b, out an); SetW(b, "Mouth_A", 60);
                var head = an.GetBoneTransform(HumanBodyBones.Head); head.localRotation = head.localRotation * Quaternion.Euler(pch, y, 0f);
                FaceCam(cam, 0, 0, 14f, .6f); Shot(cam, "p1_head_" + nm); UnityEngine.Object.DestroyImmediate(go);
            }
            keep.SetActive(true);
        }

        static void BodyMotion(GameObject o0, GameObject p0, Camera cam)
        {
            R("=== body animation parity (fresh instances, same state, same time; control = R7.2 vs second R7.2 copy) ===");
            o0.SetActive(false); p0.SetActive(false);
            var oldPf = AssetDatabase.LoadAssetAtPath<GameObject>(R72Path); var prePf = AssetDatabase.LoadAssetAtPath<GameObject>(PrePath);
            foreach (var (label, pfB) in new[] { ("control R7.2 vs R7.2", oldPf), ("R7.2 vs Preview.1", prePf) })
            {
                var o = (GameObject)PrefabUtility.InstantiatePrefab(oldPf); var p = (GameObject)PrefabUtility.InstantiatePrefab(pfB);
                o.transform.position = new Vector3(0, 0, 40); p.transform.position = new Vector3(0, 0, 60);
                foreach (var g in new[] { o, p }) { var f = g.GetComponent<SuiyueFaceController>(); if (f) f.enabled = false; }
                var ao = o.GetComponent<Animator>(); var ap = p.GetComponent<Animator>(); ao.Rebind(); ap.Rebind();
                foreach (var st in new[] { "Idle", "Walk", "Run", "Wave", "Talk", "Jump", "Inspect", "Sit_Idle", "Idle_LookAround" })
                {
                    ao.Play(st, 0, 0); ap.Play(st, 0, 0); ao.Update(0f); ap.Update(0f);
                    for (int s = 0; s < 6; s++) { ao.Update(.2f); ap.Update(.2f); }
                    float maxd = 0; string worst = ""; int n = 0;
                    foreach (HumanBodyBones hb in Enum.GetValues(typeof(HumanBodyBones)))
                    {
                        if (hb == HumanBodyBones.LastBone) continue;
                        var a = ao.GetBoneTransform(hb); var b = ap.GetBoneTransform(hb); if (!a || !b) continue;
                        float d = ((a.position - o.transform.position) - (b.position - p.transform.position)).magnitude; n++;
                        if (d > maxd) { maxd = d; worst = hb.ToString(); }
                    }
                    R($"[{label}] state {st}: {n} bones, max difference {maxd * 1000:F2} mm ({worst})");
                }
                UnityEngine.Object.DestroyImmediate(o); UnityEngine.Object.DestroyImmediate(p);
            }
            // body pose screenshots of Preview.1
            p0.SetActive(true); p0.transform.position = Vector3.zero; var ap0 = p0.GetComponent<Animator>(); ap0.Rebind();
            foreach (var st in new[] { "Idle", "Walk", "Run", "Wave", "Talk" })
            {
                ap0.Play(st, 0, 0); ap0.Update(0f); for (int s = 0; s < 6; s++) ap0.Update(.2f);
                cam.transform.position = new Vector3(0.2f, 1.2f, 3.6f); cam.transform.LookAt(new Vector3(0, .9f, 0)); cam.fieldOfView = 24; Shot(cam, "p1_body_" + st, 600, 900);
            }
        }

        static void Perf(GameObject old, GameObject pre, Camera cam)
        {
            R("=== load + render timing ===");
            foreach (var (nm, prefab) in new[] { ("R7.2", old), ("Preview.1", pre) })
            {
                var sw = Stopwatch.StartNew(); var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab); sw.Stop();
                inst.transform.position = new Vector3(0, 0, 20);
                int verts = 0, tris = 0; foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { verts += s.sharedMesh.vertexCount; for (int i = 0; i < s.sharedMesh.subMeshCount; i++) tris += (int)(s.sharedMesh.GetIndexCount(i) / 3); }
                var fc = inst.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
                var cp = new Vector3(0.065f, 1.55f, 20.96f); cam.transform.position = cp; cam.transform.LookAt(new Vector3(0f, 1.525f, 20f)); cam.fieldOfView = 23f;
                var hide = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Where(a => a.gameObject != inst).Select(a => a.gameObject).ToList();
                foreach (var h in hide) h.SetActive(false);
                var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(1920, 1080, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                cam.targetTexture = rt; for (int i = 0; i < 20; i++) cam.Render();
                var rd = RenderTexture.active; RenderTexture.active = rt; var t0 = new Texture2D(2, 2, TextureFormat.RGB24, false); t0.ReadPixels(new Rect(0, 0, 2, 2), 0, 0);
                var sw2 = Stopwatch.StartNew(); for (int i = 0; i < 100; i++) cam.Render(); t0.ReadPixels(new Rect(0, 0, 2, 2), 0, 0); sw2.Stop();
                RenderTexture.active = rd; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(t0);
                R($"{nm}: instantiate {sw.ElapsedMilliseconds} ms, vertices {verts}, triangles {tris}, closeup render {sw2.Elapsed.TotalMilliseconds / 100:F3} ms/frame (1080p, 4xMSAA)");
                UnityEngine.Object.DestroyImmediate(inst);
                foreach (var h in hide) h.SetActive(true);
            }
        }
    }
}
