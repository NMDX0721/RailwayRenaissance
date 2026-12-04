using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Noon close-ups and space survey for the mouse fittings (diagnostic, scene is not saved). Batch: CabMouseShots.Run / CabMouseShots.Survey
public static class CabMouseShots
{
    static void Dump(string tag, Bounds box)
    {
        Debug.Log("SURVEY " + tag + " box " + box.min.ToString("F2") + " .. " + box.max.ToString("F2"));
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                     .Where(r => r.enabled && r.bounds.Intersects(box) && r.bounds.size.x < 2.9f && r.bounds.size.z < 6f).OrderBy(r => r.bounds.min.z))
            Debug.Log("SURVEY " + tag + " " + r.transform.parent?.parent?.name + "/" + r.transform.parent?.name + "/" + r.name + " " + r.bounds.min.ToString("F2") + " .. " + r.bounds.max.ToString("F2"));
    }

    public static void Survey()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Dump("door", new Bounds(new Vector3(-.85f, .25f, 2.35f), new Vector3(1.1f, .4f, .9f)));
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.name.StartsWith("Toilet_Module") || t.name == "Cab_Mouse_Traces")
            {
                var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log("SURVEY group " + t.root.name + "/" + t.parent?.name + "/" + t.name + " pos=" + t.position.ToString("F2") + " rot=" + t.eulerAngles.ToString("F0") + " " + b.min.ToString("F2") + " .. " + b.max.ToString("F2"));
                if (t.name.StartsWith("Toilet_Module") && b.center.z > 20f && b.center.z < 41f)
                {
                    foreach (Transform c in t) { var cr = c.GetComponentsInChildren<Renderer>(); if (cr.Length == 0) continue; var cb = cr[0].bounds; foreach (var r in cr) cb.Encapsulate(r.bounds); Debug.Log("SURVEY toiletchild " + c.name + " " + cb.min.ToString("F2") + " .. " + cb.max.ToString("F2")); }
                }
            }
    }

    // which surface faces +z in front of the gnawed fascia (triangle ray cast, no colliders needed)
    public static void Fascia()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Dump("fascia", new Bounds(new Vector3(-.085f, .70f, .33f), new Vector3(.14f, .10f, .10f)));
        var mf = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (float x in new[] { -.14f, -.085f, -.03f })
            foreach (float y in new[] { .668f, .69f })
            {
                float best = 9f; string hit = "none"; var ray = new Ray(new Vector3(x, y, .60f), Vector3.back);
                foreach (var f in mf)
                {
                    var r = f.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || f.sharedMesh == null || !r.bounds.IntersectRay(ray) || f.name.StartsWith("Gnaw")) continue;
                    var v = f.sharedMesh.vertices; var t = f.sharedMesh.triangles; var m = f.transform.localToWorldMatrix;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(v[t[i]]), e1 = m.MultiplyPoint3x4(v[t[i + 1]]) - a, e2 = m.MultiplyPoint3x4(v[t[i + 2]]) - a, p = Vector3.Cross(ray.direction, e2);
                        float det = Vector3.Dot(e1, p); if (Mathf.Abs(det) < 1e-9f) continue; var s = ray.origin - a; float u = Vector3.Dot(s, p) / det; if (u < 0 || u > 1) continue;
                        var q = Vector3.Cross(s, e1); float w = Vector3.Dot(ray.direction, q) / det; if (w < 0 || u + w > 1) continue; float d = Vector3.Dot(e2, q) / det; if (d > 0 && d < best) { best = d; hit = f.name; }
                    }
                }
                Debug.Log("SURVEY ray x " + x + " y " + y + " hits " + hit + " at z " + (.60f - best).ToString("F4"));
            }
    }

    // renderers whose bounds touch a built mouse group (candidates for clipping)
    public static void Touching()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t.name != "Mouse_Work_Platform" && t.name != "Mouse_Door_Trim" && t.name != "Mouse_Toilet") continue;
            var mine = t.GetComponentsInChildren<Renderer>(); if (mine.Length == 0) continue; var b = mine[0].bounds; foreach (var r in mine) b.Encapsulate(r.bounds);
            b.Expand(-.006f);
            foreach (var r in all)
                if (r.enabled && r.bounds.Intersects(b) && !r.transform.IsChildOf(t) && r.bounds.size.x < 2.4f && r.bounds.size.z < 6f)
                    Debug.Log("SURVEY touch " + t.name + " @" + t.position.ToString("F2") + " <- " + r.transform.parent?.name + "/" + r.name + " " + r.bounds.min.ToString("F3") + " .. " + r.bounds.max.ToString("F3"));
        }
    }

    public static void Washroom()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Dump("wc", new Bounds(new Vector3(0f, .2f, 18.4f), new Vector3(2.7f, .3f, 3.4f)));
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        string dir = "tools/ato_track/review/cabmouse/washroom"; Directory.CreateDirectory(dir);
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); for (int i = 0; i < 2; i++) lamps.SetPassengerZone(i, true); day.SetHour(12f);
        var views = new (string n, Vector3 p, Vector3 l)[] { ("from_saloon", new Vector3(0f, 1.6f, 15.9f), new Vector3(0f, .4f, 18.4f)), ("from_rear", new Vector3(0f, 1.6f, 20.0f), new Vector3(0f, .3f, 17.4f)),
            ("left", new Vector3(.2f, 1.5f, 19.7f), new Vector3(-1.0f, .2f, 18.0f)), ("right", new Vector3(-.2f, 1.5f, 19.7f), new Vector3(1.0f, .2f, 18.0f)) };
        foreach (var v in views) { cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.l - v.p); cam.fieldOfView = 75; AtoLightReview.Shoot(cam, dir + "/" + v.n + ".png"); }
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        string dir = "tools/ato_track/review/cabmouse/" + (System.Environment.GetEnvironmentVariable("MOUSE_TAG") ?? ""); Directory.CreateDirectory(dir);
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetCabPreset(0); day.SetHour(12f);
        var views = new (string n, Vector3 p, Vector3 l, float f)[]
        {
            ("platform", new Vector3(-.95f, .92f, .72f), new Vector3(-.44f, .36f, .05f), 55),
            ("tower_side", new Vector3(-.66f, .30f, .58f), new Vector3(-.46f, .27f, .05f), 68),
            ("tower_rear", new Vector3(-.92f, .70f, -.62f), new Vector3(-.40f, .34f, .05f), 55),
            ("flags_gnaw", new Vector3(-.16f, .98f, .74f), new Vector3(-.08f, .74f, .30f), 42),
            ("gnaw", new Vector3(-.02f, .76f, .62f), new Vector3(-.085f, .665f, .32f), 32),
            ("car2_flags", new Vector3(.45f, .62f, 39.05f), new Vector3(1.07f, .13f, 39.76f), 45),
            ("door", new Vector3(-.36f, .42f, 2.56f), new Vector3(-.58f, .17f, 2.07f), 55),
            ("tail_tower", new Vector3(.95f, .92f, 59.86f), new Vector3(.44f, .36f, 60.53f), 55),
            ("toilet", new Vector3(.52f, .52f, 16.72f), new Vector3(.80f, .17f, 17.38f), 45),
            ("toilet_front", new Vector3(.80f, .30f, 16.70f), new Vector3(.80f, .19f, 17.40f), 38),
            ("toilet_far", new Vector3(0f, 1.6f, 15.9f), new Vector3(.45f, .35f, 17.6f), 62),
        };
        foreach (var v in views)
        {
            cam.transform.position = v.p; cam.transform.rotation = Quaternion.LookRotation(v.l - v.p); cam.fieldOfView = v.f;
            AtoLightReview.Shoot(cam, dir + "/" + v.n + ".png");
        }
        foreach (var n in new[] { "Mouse_Work_Platform", "Gnaw_Marks", "Signal_Flags", "Mouse_Door", "Mouse_Toilet", "Mouse_Nest" })
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.name != n) continue; var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log("SURVEY built " + n + " " + b.min.ToString("F3") + " .. " + b.max.ToString("F3"));
            }
        EditorApplication.Exit(0);
    }
}
