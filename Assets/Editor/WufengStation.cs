using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 3D Wufeng (雾峰) station dressing around the existing ATO platform slab: red-tile station room, name boards, benches, lamp posts,
// sakura trees and tea-field rows behind (theme from docs/for-ai/EXPLORE_FIXTURES_AND_DISCOVERY.md section 11). Idempotent; visual only.
public static class WufengStation
{
    const string Root = "Wufeng_Station_v1";
    static Material Mat(string name, Color c, float smooth = .25f)
    {
        string path = "Assets/Materials/ATO/Wufeng_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0); EditorUtility.SetDirty(m); return m;
    }

    static GameObject Prim(Transform p, PrimitiveType t, string n, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null)
    {
        var o = GameObject.CreatePrimitive(t); o.name = n; o.transform.SetParent(p, false);
        o.transform.position = pos; o.transform.localScale = scale; if (rot.HasValue) o.transform.rotation = rot.Value;
        o.GetComponent<Renderer>().sharedMaterial = m; Object.DestroyImmediate(o.GetComponent<Collider>()); return o;
    }

    // Hip roof: rectangle base (w x d) at y, ridge length rl, height h, with eave overhang already included in w/d.
    static GameObject HipRoof(Transform p, string n, Vector3 center, float w, float d, float h, float ridge, Material m)
    {
        var mesh = new Mesh { name = n };
        float hw = w / 2, hd = d / 2, rl = ridge / 2;
        var v = new[] { new Vector3(-hw, 0, -hd), new Vector3(hw, 0, -hd), new Vector3(hw, 0, hd), new Vector3(-hw, 0, hd), new Vector3(0, h, -rl), new Vector3(0, h, rl) };
        int[][] faces = { new[] { 0, 4, 1 }, new[] { 1, 4, 5, 2 }, new[] { 2, 5, 3 }, new[] { 3, 5, 4, 0 } };
        var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>(); var uvs = new System.Collections.Generic.List<Vector2>();
        foreach (var f in faces)
        {
            int b = verts.Count;
            foreach (int i in f) { verts.Add(v[i]); uvs.Add(new Vector2(v[i].x * 2, v[i].z * 2 + v[i].y * 2)); }
            tris.AddRange(new[] { b, b + 1, b + 2 }); if (f.Length == 4) tris.AddRange(new[] { b, b + 2, b + 3 });
        }
        // underside so the eave is closed
        int u = verts.Count; verts.AddRange(new[] { v[0], v[1], v[2], v[3] }); uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
        tris.AddRange(new[] { u, u + 1, u + 2, u, u + 2, u + 3 });
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uvs); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(p, false); go.transform.position = center;
        go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = m; return go;
    }

    static TextMesh Text(Transform p, string text, Vector3 pos, float h, Color c, Font font, Quaternion rot)
    {
        var o = new GameObject("Text"); o.transform.SetParent(p, false); o.transform.position = pos; o.transform.rotation = rot;
        var tm = o.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.fontSize = 64; tm.characterSize = h / 6.4f; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
        o.GetComponent<MeshRenderer>().sharedMaterial = font.material; o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; return tm;
    }

    public static void Build()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var slabObj = GameObject.Find("Platform_Slab");
        if (slabObj == null) { Debug.LogError("WUFENG: Platform_Slab not found"); EditorApplication.Exit(1); return; }
        var old = GameObject.Find(Root); if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(Root).transform; root.SetParent(slabObj.transform.parent, false);
        var sb = slabObj.GetComponent<Renderer>().bounds;
        float top = sb.max.y, zc = sb.center.z, xL = sb.min.x, xR = sb.max.x;
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
        var wall = Mat("Wall", new Color(.88f, .84f, .74f), .15f); var tile = Mat("Roof_Tile", new Color(.55f, .14f, .10f), .35f);
        var wood = Mat("Wood", new Color(.30f, .20f, .12f), .2f); var steel = Mat("Steel", new Color(.30f, .32f, .34f), .5f);
        var board = Mat("Board", new Color(.10f, .26f, .46f), .3f); var trunk = Mat("Trunk", new Color(.25f, .17f, .12f), .1f);
        var sakura = Mat("Sakura", new Color(1f, .74f, .80f), .02f); var tea = Mat("Tea", new Color(.07f, .24f, .08f), .02f); var teaDark = Mat("Tea_Row", new Color(.12f, .18f, .07f), .02f);
        var glassM = Mat("Window", new Color(.16f, .22f, .26f), .8f); var white = Mat("White", new Color(.95f, .95f, .92f), .2f);

        // Station room on the far end of the platform (walls, door, windows, red hip roof with eaves).
        float hx = xR - 1.15f, hz = zc + 30f, hw = 1.9f, hd = 9f, hh = 3.0f;
        Prim(root, PrimitiveType.Cube, "Station_Walls", new Vector3(hx, top + hh / 2, hz), new Vector3(hw, hh, hd), wall);
        Prim(root, PrimitiveType.Cube, "Station_Plinth", new Vector3(hx, top + .15f, hz), new Vector3(hw + .08f, .3f, hd + .08f), Mat("Plinth", new Color(.45f, .44f, .42f), .1f));
        HipRoof(root, "Station_Roof", new Vector3(hx, top + hh, hz), hw + 1.1f, hd + 1.1f, 1.5f, hd - 1.2f, tile);
        Prim(root, PrimitiveType.Cube, "Station_Ridge_Cap", new Vector3(hx, top + hh + 1.5f, hz), new Vector3(.12f, .1f, hd - 1.2f), wood);
        float faceX = hx - hw / 2 - .02f;     // wall face toward the track (platform edge side)
        for (int i = 0; i < 4; i++)
        {
            float z = hz - 3.2f + i * 2.1f;
            Prim(root, PrimitiveType.Cube, "Window_Frame", new Vector3(faceX, top + 1.7f, z), new Vector3(.06f, 1.05f, 1.25f), wood);
            Prim(root, PrimitiveType.Cube, "Window_Glass", new Vector3(faceX - .01f, top + 1.7f, z), new Vector3(.05f, .95f, 1.1f), glassM);
        }
        Prim(root, PrimitiveType.Cube, "Door", new Vector3(faceX, top + 1.1f, hz + 4.0f), new Vector3(.07f, 2.1f, .95f), wood);
        // Station name board on the room's track-side wall, plus two free-standing name boards on the platform
        Prim(root, PrimitiveType.Cube, "Name_Board_Wall", new Vector3(faceX - .03f, top + 2.65f, hz), new Vector3(.05f, .42f, 2.6f), board);
        Text(root, "雾峰  WUFENG", new Vector3(faceX - .065f, top + 2.65f, hz), .25f, Color.white, font, Quaternion.Euler(0, -90, 0));
        foreach (float dz in new[] { -34f, 6f })
        {
            float bx = xL + 1.55f, bz = zc + dz;
            foreach (float oz in new[] { -.9f, .9f }) Prim(root, PrimitiveType.Cylinder, "Sign_Post", new Vector3(bx, top + 1.1f, bz + oz), new Vector3(.07f, 1.1f, .07f), steel);
            Prim(root, PrimitiveType.Cube, "Name_Board", new Vector3(bx, top + 2.0f, bz), new Vector3(.06f, .6f, 2.1f), board);
            foreach (float sd in new[] { -1f, 1f })
            {
                Text(root, "雾峰", new Vector3(bx + sd * .04f, top + 2.06f, bz), .3f, Color.white, font, Quaternion.Euler(0, sd > 0 ? -90 : 90, 0));
                Text(root, "WUFENG", new Vector3(bx + sd * .04f, top + 1.84f, bz), .12f, new Color(.85f, .92f, 1f), font, Quaternion.Euler(0, sd > 0 ? -90 : 90, 0));
            }
        }
        // Benches and lamp posts along the walkway
        for (float dz = -38; dz <= 2; dz += 8)
        {
            float bz = zc + dz, bx = xR - 1.0f;
            Prim(root, PrimitiveType.Cube, "Bench_Seat", new Vector3(bx, top + .46f, bz), new Vector3(.45f, .06f, 1.5f), wood);
            Prim(root, PrimitiveType.Cube, "Bench_Back", new Vector3(bx + .22f, top + .78f, bz), new Vector3(.05f, .38f, 1.5f), wood);
            foreach (float oz in new[] { -.65f, .65f }) Prim(root, PrimitiveType.Cube, "Bench_Leg", new Vector3(bx, top + .22f, bz + oz), new Vector3(.4f, .44f, .06f), steel);
        }
        for (float dz = -44; dz <= 4; dz += 12)
        {
            float lx = xL + .55f, lz = zc + dz;
            Prim(root, PrimitiveType.Cylinder, "Lamp_Pole", new Vector3(lx, top + 2.0f, lz), new Vector3(.08f, 2.0f, .08f), steel);
            Prim(root, PrimitiveType.Cube, "Lamp_Arm", new Vector3(lx + .22f, top + 3.95f, lz), new Vector3(.5f, .05f, .05f), steel);
            var head = Prim(root, PrimitiveType.Cube, "Lamp_Head", new Vector3(lx + .45f, top + 3.9f, lz), new Vector3(.3f, .08f, .16f), white);
            var l = new GameObject("Lamp_Light").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.position = head.transform.position + Vector3.down * .1f;
            l.type = LightType.Point; l.range = 9; l.intensity = 1.2f; l.color = new Color(1f, .86f, .64f); l.shadows = LightShadows.None;
        }
        // Behind the platform: sakura trees and tea-field rows
        var rng = new System.Random(7);
        for (int i = 0; i < 14; i++)
        {
            float tx = xR + 1.5f + (float)rng.NextDouble() * 3f, tz = zc - 46 + i * 7f + (float)rng.NextDouble() * 3f, gy = sb.min.y + .25f;
            float th = 2.2f + (float)rng.NextDouble() * 1.2f;
            Prim(root, PrimitiveType.Cylinder, "Sakura_Trunk", new Vector3(tx, gy + th / 2, tz), new Vector3(.22f, th / 2, .22f), trunk);
            for (int k = 0; k < 4; k++)
                Prim(root, PrimitiveType.Sphere, "Sakura_Bloom", new Vector3(tx + ((float)rng.NextDouble() - .5f) * 1.2f, gy + th + .3f + (float)rng.NextDouble() * .8f, tz + ((float)rng.NextDouble() - .5f) * 1.2f),
                    Vector3.one * (1.5f + (float)rng.NextDouble() * .9f), sakura);
        }
        for (int row = 0; row < 7; row++)
            Prim(root, PrimitiveType.Cube, "Tea_Row", new Vector3(xR + 7.5f + row * 1.8f, sb.min.y + .5f, zc - 10f), new Vector3(.9f, .55f, 100f), row % 2 == 0 ? tea : teaDark);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = slabObj.layer;
        Debug.Log("WUFENG built: top=" + top + " zc=" + zc + " x=" + xL + ".." + xR + " children=" + root.childCount);
        EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes();
        Review(root, top, zc, xL);
    }

    static void Review(Transform root, float top, float zc, float xL)
    {
        string dir = "tools/ato_track/review/station"; Directory.CreateDirectory(dir);
        var cam = Camera.main; cam.transform.SetParent(null); cam.farClipPlane = 3000;
        var day = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabDaylightEnvironment>(); if (day != null) { day.UseSkyInstance(); day.SetHour(10f); }
        var shots = new (string n, Vector3 p, Vector3 look, float fov)[]
        {
            ("platform_a", new Vector3(-1.0f, top + 1.6f, zc + 30f), new Vector3(6f, top + 1.5f, zc + 8f), 70),
            ("platform_b", new Vector3(1.0f, top + 1.5f, zc + 20f), new Vector3(6f, top + 2f, zc - 20f), 70),
            ("platform_c", new Vector3(-6f, top + 5f, zc + 55f), new Vector3(5f, top, zc), 65),
        };
        foreach (var s in shots) { cam.transform.position = s.p; cam.transform.rotation = Quaternion.LookRotation(s.look - s.p); cam.fieldOfView = s.fov; AtoLightReview.Shoot(cam, dir + "/" + s.n + ".png"); }
        EditorApplication.Exit(0);
    }
}
