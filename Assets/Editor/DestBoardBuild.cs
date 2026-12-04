using System;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Exterior destination indicator: one LED display per side with a moulded, rounded housing, holding the NF-5K badge and the next station (Chinese, English) as lit LED dots.
// Rebuilds every board on the head and tail cars. Batch: DestBoardBuild.Apply
public static class DestBoardBuild
{
    const string Dir = "Assets/Resources/Cab/";
    // housing: outer W x H with rounded corners, opening OW x OH, front rim at ZF, screen recessed to ZS (local -Z points out of the car)
    const float W = .98f, H = .30f, R = .045f, OW = .90f, OH = .22f, OR = .026f, ZB = .006f, ZF = -.042f, ZS = -.024f, Bev = .007f;
    public static void Apply()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Run();
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        EditorApplication.Exit(0);
    }
    public static void Run()
    {
        var screen = LedMat("Dest_LED_Screen", "RR/LedMatrix");
        var ledText = LedMat("Dest_LED_Text", "RR/LedText");
        var bezel = Mat("Dest_Bezel", new Color(.07f, .075f, .085f), .55f, .75f);
        var blue = Mat("Dest_Badge_Cream", new Color(.04f, .09f, .27f), .35f, 0f);
        var flagCream = Mat("Dest_Flag_White", new Color(.94f, .91f, .82f), .3f, 0f); var flagRed = Mat("Dest_Flag_Red", new Color(.78f, .07f, .10f), .3f, 0f); var flagBlue = Mat("Dest_Flag_Blue", new Color(.05f, .16f, .52f), .3f, 0f);
        foreach (var fm in new[] { flagCream, flagRed, flagBlue, blue }) { fm.EnableKeyword("_EMISSION"); fm.SetColor("_EmissionColor", fm.GetColor("_BaseColor") * (fm == blue ? .6f : 1.3f)); fm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(fm); }
        var flagLed = LedMat("Dest_Flag_Led", "RR/FlagLed"); var flagHalo = LedMat("Dest_Flag_Halo", "RR/FlagLed"); flagLed.SetFloat("_Mode", 0); flagLed.SetFloat("_SrcB", 1); flagLed.SetFloat("_DstB", 0); flagHalo.SetFloat("_Mode", 1); flagHalo.SetFloat("_SrcB", 5); flagHalo.SetFloat("_DstB", 1); flagHalo.renderQueue = 3010; EditorUtility.SetDirty(flagLed); EditorUtility.SetDirty(flagHalo);
        var steel = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Interior_NF5_Hardware.mat") ?? bezel;
        var glass = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Headlamp_Optical_Glass.mat");
        var font = Resources.Load<Font>("Fonts/SarasaMonoSC-Regular");
        foreach (var o in new List<GameObject>(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Destination_Board" || t.name == "Side_Number").Select(t => t.gameObject)))
            if (o != null && o.name == "Destination_Board") UnityEngine.Object.DestroyImmediate(o); else if (o != null) o.SetActive(false);
        var housing = Housing();
        int n = 0;
        foreach (var livery in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Reference_Livery" && (t.position.z < 10f || t.position.z > 50f)).ToList())
            foreach (int side in new[] { -1, 1 })
            {
                var root = new GameObject("Destination_Board").transform; root.SetParent(livery, false);
                root.localPosition = new Vector3(side * 1.474f, .92f, 2.88f); root.localRotation = side > 0 ? Quaternion.Euler(0, -90, 0) : Quaternion.Euler(0, 90, 0);
                var h = new GameObject("Dest_Housing"); h.transform.SetParent(root, false); h.AddComponent<MeshFilter>().sharedMesh = housing; var hr = h.AddComponent<MeshRenderer>(); hr.sharedMaterial = bezel; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var plate = Box("Dest_Plate", root, new Vector3(0, 0, ZS - .001f), new Vector3(OW - .004f, OH - .004f, .002f), screen);
                Box("Dest_Badge", root, new Vector3(-.30f, 0, ZS - .0022f), new Vector3(.30f, .19f, .0024f), blue);
                Box("Dest_Divider", root, new Vector3(-.14f, 0, ZS - .0016f), new Vector3(.004f, .17f, .0016f), bezel);
                // DPRK flag on the badge: a glowing LED panel (own shader) with a soft halo behind it
                float fx = -.30f, fy = .050f, fz = ZS - .0040f;
                Quad("Flag_Halo", root, new Vector3(fx, fy, fz + .0006f), new Vector3(.215f, .130f, 1f), flagHalo);
                Quad("Flag_Led", root, new Vector3(fx, fy, fz - .0008f), new Vector3(.135f, .080f, 1f), flagLed);
                if (glass != null) Box("Dest_Glass", root, new Vector3(0, 0, ZF + .010f), new Vector3(OW - .002f, OH - .002f, .0015f), glass);
                foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 })
                { var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.name = "Dest_Screw"; b.transform.SetParent(root, false); b.transform.localPosition = new Vector3(sx * .472f, sy * .132f, ZF - .001f); b.transform.localScale = Vector3.one * .012f; b.GetComponent<Renderer>().sharedMaterial = steel; UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>()); }
                var live = new List<TextMesh>(); var still = new List<TextMesh>();
                live.Add(Text(root, font, "茶山", new Vector3(.155f, .026f, ZS - .0036f), .052f, new Color(1f, .5f, .1f), ledText));
                live.Add(Text(root, font, "Chashan", new Vector3(.155f, -.060f, ZS - .0036f), .024f, new Color(.92f, .96f, 1f), ledText));
                still.Add(Text(root, font, "NF-5K", new Vector3(-.30f, -.055f, ZS - .0045f), .042f, new Color(.93f, .89f, .76f), null));
                root.gameObject.AddComponent<DestinationBoard>().Bind(live.ToArray(), new[] { plate.GetComponent<Renderer>() }, still.ToArray());
                n++;
            }
        EditorUtility.SetDirty(screen); EditorUtility.SetDirty(ledText); AssetDatabase.SaveAssets();
        AtoTextDepth.Apply();
        Debug.Log("DestBoardBuild: boards " + n);
    }
    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m; g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>()); return g;
    }
    static GameObject Quad(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
        g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return g;
    }
    static TextMesh Text(Transform parent, Font font, string s, Vector3 pos, float size, Color c, Material led)
    {
        var go = new GameObject("Dest_Text"); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
        var t = go.AddComponent<TextMesh>(); t.text = s; t.font = font; t.fontSize = 64; t.characterSize = size * .4f; t.anchor = TextAnchor.MiddleCenter; t.color = c;
        var mr = go.GetComponent<MeshRenderer>();
        if (led != null) { mr.sharedMaterial = led; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; go.AddComponent<CabWorldLabel>(); }
        else if (font != null) mr.sharedMaterial = font.material;
        return t;
    }
    static Material Mat(string name, Color c, float smooth, float metal)
    {
        string path = Dir + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); EditorUtility.SetDirty(m); return m;
    }
    static Material LedMat(string name, string shader)
    {
        string path = Dir + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find(shader); m.SetFloat("_Cell", .0032f); if (shader == "RR/LedText") m.SetFloat("_Gain", 2.0f); EditorUtility.SetDirty(m); return m;
    }

    // ---- housing mesh: outer wall, bevel, flat rim, inner wall down to the screen -------------------------------------------------------------
    static List<Vector2> Contour(float w, float h, float r)
    {
        var pts = new List<Vector2>(); const int n = 8; r = Mathf.Min(r, Mathf.Min(w, h) * .5f - .001f);
        var cs = new[] { new Vector2(w * .5f - r, h * .5f - r), new Vector2(-w * .5f + r, h * .5f - r), new Vector2(-w * .5f + r, -h * .5f + r), new Vector2(w * .5f - r, -h * .5f + r) };
        for (int c = 0; c < 4; c++) for (int i = 0; i <= n; i++) { float a = (c * 90 + i * 90f / n) * Mathf.Deg2Rad; pts.Add(cs[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
        return pts;
    }
    static Mesh Housing()
    {
        var v = new List<Vector3>(); var t = new List<int>();
        var outer = Contour(W, H, R); var bevel = Contour(W - 2 * Bev, H - 2 * Bev, R - Bev); var inner = Contour(OW, OH, OR);
        Strip(v, t, outer, ZB, outer, ZF + Bev, p => new Vector3(p.x, p.y, 0));
        Strip(v, t, outer, ZF + Bev, bevel, ZF, p => new Vector3(p.x, p.y, -1.2f));
        Strip(v, t, bevel, ZF, inner, ZF, p => new Vector3(0, 0, -1));
        Strip(v, t, inner, ZF, inner, ZS, p => new Vector3(-p.x, -p.y, 0));
        var m = new Mesh { name = "Dest_Housing" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
    static void Strip(List<Vector3> v, List<int> t, List<Vector2> a, float za, List<Vector2> b, float zb, Func<Vector2, Vector3> expected)
    {
        int n = a.Count, o = v.Count;
        for (int i = 0; i < n; i++) { v.Add(new Vector3(a[i].x, a[i].y, za)); v.Add(new Vector3(b[i].x, b[i].y, zb)); }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; int a0 = o + i * 2, b0 = o + i * 2 + 1, a1 = o + j * 2, b1 = o + j * 2 + 1;
            var nrm = Vector3.Cross(v[b0] - v[a0], v[a1] - v[a0]); bool flip = Vector3.Dot(nrm, expected(a[i])) < 0;
            if (!flip) { t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1); } else { t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0); }
        }
    }
}
