using System.IO;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailwayRenaissance.Characters.EditorTools
{
    public static class SuiyueScenePresenceSetup
    {
        const string Source = "Assets/Prefabs/Characters/Suiyue_Base.prefab";
        const string Target = "Assets/Resources/World/SuiyueNpc.prefab";

        [MenuItem("Tools/Suiyue/Build Scene NPC Prefab")]
        public static void Run()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (src == null) { Debug.LogError("missing " + Source); return; }
            var baseRoot = PrefabUtility.LoadPrefabContents(Source);
            if (baseRoot.GetComponent<SuiyueHairBlend>() == null) { baseRoot.AddComponent<SuiyueHairBlend>(); PrefabUtility.SaveAsPrefabAsset(baseRoot, Source); }
            PrefabUtility.UnloadPrefabContents(baseRoot);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = "SuiyueNpc";
            var print = inst.GetComponent<SuiyueUnderwearPrint>();
            if (print != null) print.SetVisible(false);
            var v = PrefabUtility.SaveAsPrefabAsset(inst, Target);
            Object.DestroyImmediate(inst);
            AssetDatabase.SaveAssets();
            Debug.Log("SUIYUE_NPC_PREFAB " + (v != null ? Target : "FAILED"));
        }

        static string Tag() { var a = System.Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-tag") return "_" + a[i + 1]; return ""; }

        // Batch check: open the corridor scene, spawn her in edit mode, render a view of her.
        public static void Verify()
        {
            Run();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity", OpenSceneMode.Single);
            var go = new GameObject("SuiyueScenePresence");
            var p = go.AddComponent<SuiyueScenePresence>();
            Physics.SyncTransforms();
            bool ok = p.TrySpawn();
            Debug.Log("SUIYUE_NPC_SPAWN ok=" + ok + (ok ? " pos=" + p.Actor.position + " yaw=" + p.Actor.eulerAngles.y : ""));
            if (!ok) { EditorApplication.Exit(2); return; }
            foreach (var hb in p.Actor.GetComponentsInChildren<SuiyueHairBlend>(true)) { hb.Apply(); var an = p.Actor.GetComponentInChildren<Animator>(); var hd = an.GetBoneTransform(HumanBodyBones.Head); Debug.Log("SUIYUE_HEAD scale=" + hd.lossyScale + " pos=" + hd.position + " actor=" + p.Actor.position + " animScale=" + an.transform.lossyScale); }
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>(FindObjectsInactive.Include);
            if (cam == null) cam = new GameObject("VerifyCam").AddComponent<Camera>();
            cam.gameObject.SetActive(true); cam.enabled = true;
            foreach (var r in p.Actor.GetComponentsInChildren<Renderer>()) Debug.Log("SUIYUE_NPC_R " + r.name + " en=" + r.enabled + " b=" + r.bounds.center + " lights=" + Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length);
            cam.nearClipPlane = .05f; cam.farClipPlane = 600f; cam.fieldOfView = 40f;
            Directory.CreateDirectory("Library/SuiyueCloseup");
            foreach (var (name, dist, yaw) in new[] { ("near", 3.0f, 100f), ("far", 2.2f, 140f), ("hairA", 1.5f, 120f), ("hairB", 1.5f, 200f), ("hairC", 1.5f, 40f), ("hairD", 0.8f, 100f), ("hairE", 0.8f, 140f), ("hairF", 0.8f, 65f), ("hairG", 0.8f, 180f), ("earA", 0.45f, 90f), ("earB", 0.45f, 60f), ("earC", 0.45f, 120f), ("earD", 0.45f, 30f), ("skinF", 2.8f, 20f), ("skinS", 2.8f, 110f), ("faceF", 1.0f, 25f) })
            {
                var t = p.Actor;
                cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.35f;
                cam.transform.LookAt(t.position + Vector3.up * (name.StartsWith("hair") ? 1.45f : 0.95f));
                if (name == "skinF" || name == "skinS") { cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.1f; cam.transform.LookAt(t.position + Vector3.up * 0.95f); }
                if (name == "faceF") { cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.55f; cam.transform.LookAt(t.position + Vector3.up * 1.5f); }
                if (name.StartsWith("ear")) { var hp = t.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.075f; cam.transform.position = hp + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist; cam.transform.LookAt(hp); }
                if (name.StartsWith("hair")) { cam.transform.position = t.position + Quaternion.Euler(0, t.eulerAngles.y + yaw, 0) * Vector3.forward * dist + Vector3.up * 1.5f; cam.transform.LookAt(t.position + Vector3.up * 1.4f); }
                var rt = new RenderTexture(1600, 900, 24);
                cam.targetTexture = rt; for (int k = 0; k < 6; k++) { cam.Render(); System.Threading.Thread.Sleep(700); }
                RenderTexture.active = rt;
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                File.WriteAllBytes("Library/SuiyueCloseup/scene_" + name + Tag() + ".png", tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
            }
            Debug.Log("SUIYUE_NPC_VERIFY_DONE");
            EditorApplication.Exit(0);
        }
    }
}
