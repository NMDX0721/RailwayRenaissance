using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Does the rolling ladder reach the desk, and can it still move? Pictures the raised ladder at noon. Batch: MouseReachDiag.Run (scene is not saved)
public static class MouseReachDiag
{
    static void Check(string what, bool ok, string detail) => Debug.Log("REACH " + (ok ? "PASS " : "FAIL ") + what + " " + detail);

    public static void Run()
    {
        EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath);
        Physics.SyncTransforms();
        var carts = Object.FindObjectsByType<MouseCartToy>(FindObjectsSortMode.None).OrderBy(c => c.transform.position.z).ToArray();
        foreach (var cart in carts)
        {
            string tag = "cart z " + cart.transform.position.z.ToString("F1");
            var p = cart.transform.localPosition; float yaw = cart.yaw;
            cart.SetHeight(MouseCartToy.MaxHeight);
            Check(tag + " raises", Mathf.Abs(cart.height - MouseCartToy.MaxHeight) < .001f, "height " + cart.height.ToString("F3") + " blocker " + cart.Blocker(p, yaw, MouseCartToy.MaxHeight));
            for (float h = 0f; h <= MouseCartToy.MaxHeight + .001f; h += .04f)
            {
                int k = cart.Blocker(p, yaw, Mathf.Min(h, MouseCartToy.MaxHeight)); if (k < 0) continue;
                var b = cart.obstacles[k]; var world = cart.transform.parent.TransformPoint(b.center);
                var names = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.transform.IsChildOf(cart.transform) && (r.bounds.center - world).magnitude < .002f).Select(r => r.name);
                Debug.Log("REACH block at h " + h.ToString("F2") + " box " + b.center.ToString("F3") + " " + b.size.ToString("F3") + " = " + string.Join(",", names));
                break;
            }
            var planks = cart.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.Contains("Deck_Plank")).Select(r => r.bounds).ToArray();
            Check(tag + " deck", Mathf.Abs(planks[0].max.y - .839f) < .008f, "top " + planks[0].max.y.ToString("F3") + " desk 0.839, x " + planks[0].min.x.ToString("F3") + " .. " + planks[0].max.x.ToString("F3"));
        }
        var cam = Camera.main; var day = Object.FindAnyObjectByType<CabDaylightEnvironment>(); var lamps = Object.FindAnyObjectByType<CabInteriorLighting>();
        cam.transform.SetParent(null); cam.farClipPlane = 3000; cam.nearClipPlane = .02f; day.UseSkyInstance(); AtoRenderQualityAccess.Set(true);
        day.SetHour(12f); day.SetView(2); lamps.AllOff(); lamps.SetPassengerZone(0, true); lamps.SetPassengerZone(1, true); lamps.SetSaloonMode(SaloonLightMode.Standard); lamps.SetCabPreset(0); day.SetHour(12f);
        string dir = "tools/ato_track/review/toyui"; Directory.CreateDirectory(dir);
        void Shot(string name, Vector3 eye, Vector3 look, float fov) { cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(look - eye); cam.fieldOfView = fov; AtoLightReview.Shoot(cam, dir + "/" + name + ".png"); }
        Shot("reach_top", new Vector3(-1.02f, 1.22f, .78f), new Vector3(-.30f, .62f, .04f), 54);
        Shot("reach_level", new Vector3(-.52f, .98f, .80f), new Vector3(-.23f, .81f, .02f), 36);
        foreach (var cart in carts)
        {
            string tag = "cart z " + cart.transform.position.z.ToString("F1");
            var p = cart.transform.localPosition; float yaw = cart.yaw;
            cart.SetHeight(MouseCartToy.MinHeight); Check(tag + " lowers", cart.height < -.1f, "height " + cart.height.ToString("F3"));
            cart.SetHeight(0f);
            float far = 0f; var handle = p + Quaternion.Euler(0, yaw, 0) * new Vector3(-.49f, 0, 0); var away = Quaternion.Euler(0, yaw, 0) * Vector3.left;
            for (int i = 1; i <= 60; i++) { cart.Pull(handle + away * (i * .012f) + Vector3.forward * (i * .006f)); far = Mathf.Max(far, (cart.transform.localPosition - p).magnitude); }
            Check(tag + " pulls", far > .1f, "moved " + far.ToString("F2") + " m");
            float before = cart.yaw; cart.Turn(60f); Check(tag + " turns", Mathf.Abs(Mathf.DeltaAngle(before, cart.yaw)) > 10f, "turned " + Mathf.DeltaAngle(before, cart.yaw).ToString("F0"));
            cart.Click(MouseCartToy.Coil); for (int i = 0; i < 1500; i++) cart.Step(.02f);
            Check(tag + " returns", (cart.transform.localPosition - p).magnitude < .01f && Mathf.Abs(Mathf.DeltaAngle(cart.yaw, yaw)) < 1f, "off by " + (cart.transform.localPosition - p).magnitude.ToString("F3"));
        }
        EditorApplication.Exit(0);
    }
}
