using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // The corridor hot-water bay flickered: its flange lay in the very plane of the partition behind it, and its buttons, lamp and dark
    // panel in the plane of the steel round them. Each layer is set a few millimetres proud of the one behind as the scene loads.
    public static class HotWaterBayFix
    {
        const string Done = "Bay_Layered";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Loaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        static void Loaded(Scene scene, LoadSceneMode mode) { if (scene.isLoaded) Apply(scene); }

        public static int Apply(Scene scene)
        {
            int done = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var bay in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Hot_Water_Bay").ToArray())
                {
                    var module = bay.parent; if (module == null || bay.Find(Done) != null) continue;
                    var back = module.Find("Partition_Rear_Low"); var steel = bay.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Bay_Steel");
                    if (back == null || steel == null) continue;
                    // out of the wall, towards the passage
                    var between = steel.bounds.center - back.GetComponent<Renderer>().bounds.center;
                    var out3 = module.TransformDirection(Vector3.right); if (Vector3.Dot(out3, between) < 0f) out3 = -out3;
                    void Proud(Transform t, float millimetres) => t.position += out3 * (millimetres * .001f);
                    Proud(bay, 2f);
                    foreach (var r in bay.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "Bay_Dark") Proud(r.transform, 3.5f);
                        else if (r.name.StartsWith("Bay_Button") || r.name == "Bay_Led_Amber") Proud(r.transform, 5.5f);
                    }
                    foreach (var text in module.GetComponentsInChildren<TextMesh>(true))
                        if (text.text == "开水" || text.text == "温水" || text.text == "100°C") Proud(text.transform, 4.5f);
                    new GameObject(Done).transform.SetParent(bay, false); done++;
                }
            return done;
        }
    }
}
