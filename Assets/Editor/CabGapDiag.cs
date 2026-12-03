using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Diagnostic: see-through slots along the floor-to-wall joint of the whole train. Batch: CabGapDiag.Run (add -quit)
// A ray starts 15 cm inboard of the wall, 30 cm up, and aims at the joint; it leaks when no visible surface (front face or two-sided) lies within 3 m.
public static class CabGapDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        var info = new Dictionary<Collider, (string n, bool two)>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>(); var b = r.bounds;
            if (!r.enabled || mf == null || mf.sharedMesh == null || b.size.x > 8f || b.size.z > 30f || Mathf.Abs(b.center.x) > 2.5f || b.max.y < -2f) continue;
            var g = new GameObject("DIAG"); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); g.transform.localScale = r.transform.lossyScale;
            var c = g.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh;
            var m = r.sharedMaterial; info[c] = (r.transform.parent?.name + "/" + r.name, m != null && m.HasProperty("_Cull") && m.GetFloat("_Cull") == 0f);
        }
        Physics.SyncTransforms(); Physics.queriesHitBackfaces = true;
        var shots = new List<(Vector3 from, Vector3 to)>();
        foreach (int s in new[] { -1, 1 })
        {
            float start = 0, last = -9, worst = 0; int count = 0;
            void Flush()
            {
                if (count == 0) return;
                Debug.Log("GAPSCAN side x" + (s > 0 ? "+" : "-") + " open z " + start.ToString("F2") + " .. " + last.ToString("F2") + " samples=" + count + " x=" + worst.ToString("F2"));
                float zc = (start + last) * .5f; if (count >= 3) shots.Add((new Vector3(s * .75f, .75f, zc - .55f), new Vector3(s * worst, 0f, zc)));
                count = 0;
            }
            for (float z = -.2f; z <= 60.8f; z += .05f)
            {
                var from = new Vector3(s * 1.28f, .30f, z); float at = 0; bool leak = false;
                for (float x = 1.31f; x <= 1.50f && !leak; x += .01f)
                {
                    var dir = (new Vector3(s * x, 0f, z) - from).normalized;
                    if (!Physics.RaycastAll(from, dir, 3f).Any(h => info.ContainsKey(h.collider) && (info[h.collider].two || Vector3.Dot(h.normal, dir) < 0f))) { leak = true; at = x; }
                }
                if (!leak) continue;
                if (count > 0 && z - last > .12f) Flush();
                if (count == 0) start = z; last = z; worst = at; count++;
            }
            Flush();
        }
        // photograph the longer runs so they can be checked by eye
        var cam = Camera.main; cam.transform.SetParent(null); cam.nearClipPlane = .03f; cam.fieldOfView = 62;
        string dirOut = "tools/ato_track/review/gaps"; Directory.CreateDirectory(dirOut);
        var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<RailwayRenaissance.Cab.CabInteriorLighting>();
        day.UseSkyInstance(); AtoRenderQualityAccess.Set(true); day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); day.SetHour(12f);
        for (int i = 0; i < shots.Count && i < 12; i++)
        {
            cam.transform.position = shots[i].from; cam.transform.rotation = Quaternion.LookRotation(shots[i].to - shots[i].from);
            Debug.Log("GAPSCAN shot " + i + " target " + shots[i].to.ToString("F2")); AtoLightReview.Shoot(cam, dirOut + "/gap_" + i + ".png");
        }
    }
}
