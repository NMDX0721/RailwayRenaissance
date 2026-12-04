using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds a soft halo around every exterior lamp and a faint light shaft in front of the main lamps, to the open scene. Idempotent. Batch: HeadlampGlowBuild.Apply
public static class HeadlampGlowBuild
{
    const string MatPath = "Assets/Resources/Cab/Lamp_Glow.mat", ShaftMatPath = "Assets/Resources/Cab/Lamp_Shaft.mat";
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Run();
        EditorSceneManager.SaveOpenScenes();
        EditorApplication.Exit(0);
    }
    public static void Run()
    {
        var sh = Shader.Find("RR/LampGlow");
        var halo = Mat(MatPath, sh, 0); var shaft = Mat(ShaftMatPath, sh, 1);
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); int n = 0;
        foreach (var ext in Object.FindObjectsByType<CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(ext); var beams = so.FindProperty("beams"); var marker = so.FindProperty("marker");
            var glows = so.FindProperty("glows"); var shafts = so.FindProperty("shafts"); glows.arraySize = shafts.arraySize = beams.arraySize;
            for (int i = 0; i < beams.arraySize; i++)
            {
                var beam = beams.GetArrayElementAtIndex(i).objectReferenceValue as Light; if (beam == null) continue;
                foreach (var old in new[] { "Lamp_Halo", "Lamp_Shaft" }) { var t = beam.transform.Find(old); if (t != null) Object.DestroyImmediate(t.gameObject); }
                bool small = marker.GetArrayElementAtIndex(i).boolValue; bool roof = i == 0;
                // the lit part is a round disc that fills the lens, not a small dot
                var em = ext.GetComponentsInChildren<Renderer>(true); Renderer emitter = so.FindProperty("emitters").GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                if (emitter != null && emitter.transform.parent != null)
                {
                    var ring = emitter.transform.parent.Find("Retaining_Ring_" + emitter.name.Substring("Lamp_Emitter_".Length)); 
                    if (ring != null && ring.TryGetComponent<MeshRenderer>(out var rr))
                    {
                        float radius = rr.bounds.extents.x / 1.10f / Mathf.Max(.0001f, emitter.transform.parent.lossyScale.x);
                        float d = radius * 2f * .86f; emitter.transform.localScale = new Vector3(d, d, .009f);
                    }
                }
                var g = new GameObject("Lamp_Halo"); g.layer = beam.gameObject.layer; g.transform.SetParent(beam.transform, false); g.transform.localPosition = new Vector3(0, 0, .05f);
                g.AddComponent<MeshFilter>().sharedMesh = quad; var gr = g.AddComponent<MeshRenderer>(); gr.sharedMaterial = halo; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; gr.receiveShadows = false;
                var pb = new MaterialPropertyBlock(); pb.SetFloat("_Size", small ? .13f : roof ? .8f : .27f); pb.SetColor("_Tint", new Color(1, .9f, .75f, 0)); gr.SetPropertyBlock(pb);
                glows.GetArrayElementAtIndex(i).objectReferenceValue = gr;
                if (!small)
                {
                    float len = roof ? 40f : 22f, rad = len * Mathf.Tan((roof ? 22f : 40f) * .5f * Mathf.Deg2Rad) * .55f;
                    var c = new GameObject("Lamp_Shaft"); c.layer = beam.gameObject.layer; c.transform.SetParent(beam.transform, false); c.transform.localPosition = new Vector3(0, 0, .1f);
                    c.AddComponent<MeshFilter>().sharedMesh = Cone(len, rad); var cr = c.AddComponent<MeshRenderer>(); cr.sharedMaterial = shaft; cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; cr.receiveShadows = false;
                    var pc = new MaterialPropertyBlock(); pc.SetColor("_Tint", new Color(1, .9f, .75f, 0)); cr.SetPropertyBlock(pc);
                    shafts.GetArrayElementAtIndex(i).objectReferenceValue = cr;
                }
                n++;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); ext.Refresh(); EditorUtility.SetDirty(ext);
        }
        RoundHousings();
        Debug.Log("HeadlampGlowBuild: halos/shafts for " + n + " lamps");
    }
    // the lower lamps sat in a rounded-rectangle box; each now has its own round housing and the box is hidden (switched off, not deleted)
    static void RoundHousings()
    {
        var rubber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Cab/Headlamp_Rubber.mat");
        int pods = 0, boxes = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Front_Lamp_Box_") && t.gameObject.activeSelf) { t.gameObject.SetActive(false); boxes++; }
        // the original glass cylinder of each small lamp moves with its assembly (renamed so it moves only once)
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.name == "Front_Lamp_Lens" && r.transform.lossyScale.x < .1f) { var q = r.transform.position; q.x -= Mathf.Sign(q.x) * .07f; r.transform.position = q; r.name = "Front_Lamp_Lens_S"; }
        foreach (var ext in Object.FindObjectsByType<CabExteriorLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(ext); var em = so.FindProperty("emitters"); var mk = so.FindProperty("marker");
            for (int i = 1; i < em.arraySize; i++)
            {
                var emitter = em.GetArrayElementAtIndex(i).objectReferenceValue as Renderer; if (emitter == null) continue;
                var asm = emitter.transform.parent; if (asm == null) continue;
                // pull the small inner lamp away from the big one so every lamp reads as its own unit (done once)
                if (mk.GetArrayElementAtIndex(i).boolValue && asm.Find("Lamp_Spread_Mark") == null)
                {
                    var p = asm.position; p.x -= Mathf.Sign(p.x) * .07f; asm.position = p;
                    new GameObject("Lamp_Spread_Mark").transform.SetParent(asm, false);
                }
                var old = asm.Find("Lamp_Round_Pod"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var ring = asm.Find("Retaining_Ring_" + emitter.name.Substring("Lamp_Emitter_".Length)); if (ring == null || !ring.TryGetComponent<MeshRenderer>(out var rr)) continue;
                float outer = rr.bounds.extents.x / Mathf.Max(.0001f, asm.lossyScale.x);
                var pod = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pod.name = "Lamp_Round_Pod"; pod.transform.SetParent(asm, false);
                Object.DestroyImmediate(pod.GetComponent<Collider>()); pod.layer = asm.gameObject.layer;
                pod.transform.localRotation = Quaternion.Euler(90, 0, 0); pod.transform.localPosition = new Vector3(0, 0, .021f);
                pod.transform.localScale = new Vector3(outer * 2.3f, .021f, outer * 2.3f);
                var r = pod.GetComponent<Renderer>(); if (rubber != null) r.sharedMaterial = rubber; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pods++;
            }
        }
        Debug.Log("HeadlampGlowBuild: round pods " + pods + ", boxes hidden " + boxes);
    }
    static Material Mat(string path, Shader sh, float mode)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh; m.SetFloat("_Mode", mode); m.SetColor("_Tint", new Color(1, 1, 1, 0)); EditorUtility.SetDirty(m); return m;
    }
    // open cone along +Z, tip at the origin; uv.y = distance fraction
    static Mesh Cone(float len, float rad)
    {
        const int seg = 24; var v = new Vector3[seg * 2]; var nrm = new Vector3[seg * 2]; var uv = new Vector2[seg * 2]; var tri = new int[seg * 6];
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            v[i] = Vector3.zero; v[seg + i] = dir * rad + Vector3.forward * len; uv[i] = new Vector2(i / (float)seg, 0); uv[seg + i] = new Vector2(i / (float)seg, 1);
            nrm[i] = nrm[seg + i] = (dir * len - Vector3.forward * rad).normalized;
            int j = (i + 1) % seg; int t = i * 6; tri[t] = i; tri[t + 1] = seg + i; tri[t + 2] = seg + j; tri[t + 3] = i; tri[t + 4] = seg + j; tri[t + 5] = j;
        }
        var m = new Mesh { name = "Lamp_Shaft_Cone", vertices = v, normals = nrm, uv = uv, triangles = tri }; m.RecalculateBounds(); return m;
    }
}
