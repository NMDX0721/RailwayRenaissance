using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>R8-T1 Unity acceptance renders. -executeMethod ...SuiyueT1Review.Run</summary>
    public static class SuiyueT1Review
    {
        static string Out = System.Environment.GetEnvironmentVariable("T1_OUT") ?? "docs/for-ai/r8_t1/unity";
        static string Variant = System.Environment.GetEnvironmentVariable("T1_VARIANT");
        static bool Short = System.Environment.GetEnvironmentVariable("T1_SHORT") == "1";
        static readonly string[] ShortList = { "ext_front_A100", "ext_front_A50", "den_front_A100", "inside_front_teeth_A100", "single_front_tooth", "junction_upper_front", "single_back_tooth" };
        static GameObject Fresh(out SkinnedMeshRenderer body)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SuiyueT1Setup.PrefabPath));
            go.transform.position = Vector3.zero;
            var fc = go.GetComponent<SuiyueFaceController>(); if (fc) fc.enabled = false;
            var mir = go.GetComponent<SuiyueBlendShapeMirror>(); if (mir) mir.enabled = false;
            body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Suiyue_Body");
            for (int i = 0; i < body.sharedMesh.blendShapeCount; i++) body.SetBlendShapeWeight(i, 0);
            var an = go.GetComponent<Animator>(); if (an) { an.Play("Idle", 0, 0); an.Update(0f); an.enabled = false; }
            return go;
        }
        static GameObject cur;
        // blendshape weights only take effect on a freshly instantiated prefab in batch mode (same rule as the Preview.1a diag) -> new instance per pose
        static void Pose(GameObject go, float a)
        {
            if (cur != null) Object.DestroyImmediate(cur);
            SkinnedMeshRenderer nb; cur = Fresh(out nb); go = cur;
            if (!string.IsNullOrEmpty(Variant))
                foreach (var sm in cur.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sm.name.StartsWith("Suiyue_Teeth") || sm.name.StartsWith("Suiyue_Gum")) { var mc = new Material(sm.sharedMaterial); SuiyueT1Setup.Apply(mc, sm.name.StartsWith("Suiyue_Teeth") ? "Teeth" : "Gum", Variant); sm.sharedMaterial = mc; }
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null) continue; int i = s.sharedMesh.GetBlendShapeIndex("Mouth_A");
                if (i >= 0) s.SetBlendShapeWeight(i, a * 100f);
            }
        }
        static void Show(GameObject go, params string[] hide)
        {
            go = cur;
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.enabled = !hide.Any(h => s.name.StartsWith(h));
        }
        public static void Run()
        {
            Directory.CreateDirectory(Out); if (!string.IsNullOrEmpty(Variant)) Debug.Log("[T1Review] variant " + Variant);
            EditorSceneManager.OpenScene("Assets/Scenes/Experimental/Suiyue_R8_T1_Test.unity");
            var existing = GameObject.Find("Suiyue_R8_T1"); if (existing) Object.DestroyImmediate(existing);
            var cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.nearClipPlane = 0.005f; cam.farClipPlane = 20f;
            SkinnedMeshRenderer b; var go = Fresh(out b); cur = go;
            var tu = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == "Suiyue_Teeth_Upper");
            var bake = new Mesh(); tu.BakeMesh(bake); var bb = bake.bounds; var mc = tu.transform.TransformPoint(bb.center); if (mc.y > 10f) mc *= 0.01f; mc += new Vector3(0, -0.004f, 0f);
            Debug.Log("[T1Review] teeth centre " + mc + " fwd? bodyForward " + go.transform.forward);
            string R = Out + "/";
            // helper: OutDir in Diag is fixed, so use our own writer
            void Snap(string name, int w = 640, int h = 480)
            {
                if (Short && System.Array.IndexOf(ShortList, name) < 0) return;
                var rt = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4; var o = RenderTexture.GetTemporary(w, h, 0);
                cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o);
                var prev = RenderTexture.active; RenderTexture.active = o; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                File.WriteAllBytes(Out + "/" + name + ".png", t.EncodeToPNG()); RenderTexture.active = prev; cam.targetTexture = null;
                Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o);
            }
            foreach (float a in new[] { 0f, .25f, .5f, .75f, 1f })
            {
                Pose(go, a); Show(go);
                SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 7f, .4f); Snap($"ext_front_A{(int)(a * 100)}");
                SuiyuePreview1aDiag.MouthCam(cam, mc, 45, 7f, .4f); Snap($"ext_45_A{(int)(a * 100)}");
            }
            // low-angle + 90
            Pose(go, 1f); SuiyuePreview1aDiag.MouthCam(cam, mc, 90, 7f, .4f); Snap("ext_90_A100");
            SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 7f, .4f, -25f); Snap("ext_low_A100");
            // body hidden: dentition views (character-local frame; instance at origin)
            Pose(go, 0f); Show(go, "Suiyue_Body", "Suiyue_Hair", "Suiyue_Underwear");
            SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 8f, .35f); Snap("den_front_A0");
            SuiyuePreview1aDiag.MouthCam(cam, mc, 35, 8f, .35f); Snap("den_34_A0");
            Pose(go, 1f); SuiyuePreview1aDiag.MouthCam(cam, mc, 0, 8f, .35f); Snap("den_front_A100");
            // inside looking at front teeth (camera behind arch, body shown, near clip small)
            Pose(go, 1f); Show(go, "Suiyue_Hair");
            cam.transform.position = mc + new Vector3(0, -0.004f, 0.034f); cam.transform.LookAt(mc + new Vector3(0, 0.0f, -0.07f + 0.0f)); cam.fieldOfView = 38f; Snap("inside_front_teeth_A100");
            // inside looking at back teeth (left side)
            cam.transform.position = mc + new Vector3(-0.016f, 0.0f, 0.012f); cam.transform.LookAt(mc + new Vector3(0.028f, 0f, -0.044f)); cam.fieldOfView = 34f; Snap("inside_back_teeth_A100");
            // occlusal super-close: upper from below (lower hidden), lower from above (upper hidden)
            Pose(go, 0f); Show(go, "Suiyue_Body", "Suiyue_Hair", "Suiyue_Underwear", "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower");
            cam.transform.position = new Vector3(0, mc.y - 0.12f, mc.z + 0.0f) + new Vector3(0, 0, 0.0f); cam.transform.position = new Vector3(0, mc.y - 0.09f, mc.z); cam.transform.LookAt(new Vector3(0, mc.y, mc.z), Vector3.back); cam.fieldOfView = 24f; Snap("occlusal_upper");
            Pose(go, 0f); Show(go, "Suiyue_Body", "Suiyue_Hair", "Suiyue_Underwear", "Suiyue_Teeth_Upper", "Suiyue_Gum_Upper");
            cam.transform.position = new Vector3(0, mc.y + 0.09f, mc.z); cam.transform.LookAt(new Vector3(0, mc.y - 0.004f, mc.z), Vector3.back); cam.fieldOfView = 24f; Snap("occlusal_lower");
            // tooth-gum junction & single teeth close-ups
            Show(go, "Suiyue_Body", "Suiyue_Hair", "Suiyue_Underwear", "Suiyue_Teeth_Lower", "Suiyue_Gum_Lower");
            SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0, 0.006f, -0.006f), 0, 3.5f, .35f); Snap("junction_upper_front");
            SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0.0035f, 0.002f, -0.012f), 20, 2.2f, .35f); Snap("single_front_tooth");
            SuiyuePreview1aDiag.MouthCam(cam, mc + new Vector3(0.026f, 0.002f, 0.0f), 60, 2.6f, .35f); Snap("single_back_tooth");
            if (cur != null) Object.DestroyImmediate(cur);
            Debug.Log("[T1Review] done");
            EditorApplication.Exit(0);
        }
    }
}
