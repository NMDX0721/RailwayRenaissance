using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // The tea stall at the end of car 2: the drinks fridge stood across the only way in behind the counter. It is drawn a size smaller
    // and moved along the wall towards the entry door, with what stands on it, leaving a way in of about 45 cm. Laid out as the scene
    // loads (the scene file is left as it is); the walk map is drawn with the same layout.
    public static class TeaStallLayout
    {
        const float Size = .82f, Along = .43f;
        const string Moved = "Fridge_Moved";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Loaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        static void Loaded(Scene scene, LoadSceneMode mode) { if (scene.isLoaded) Apply(scene); }

        public static bool Apply(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var stall = root.name == "Car2_Tail_Counter" ? root.transform : Find(root.transform, "Car2_Tail_Counter");
                if (stall == null) continue;
                Transform fridge = stall.Find("Fridge"), goods = stall.Find("Souvenirs"), counter = stall.Find("Counter");
                if (fridge == null || counter == null || stall.Find(Moved) != null) return false;
                var body = Find(fridge, "Fridge_Body__white"); var desk = Find(counter, "Counter_Carcass__wood");
                if (body == null || desk == null) return false;
                // everything in the stall's own frame, so that it holds however the car stands
                var box = Local(stall, body.GetComponent<MeshFilter>()); var other = Local(stall, desk.GetComponent<MeshFilter>());
                var away = box.center - other.center;
                var wall = new Vector3(Mathf.Sign(away.x), 0f, 0f); var door = new Vector3(0f, 0f, Mathf.Sign(away.z));
                var pivot = new Vector3(box.center.x + wall.x * box.extents.x, box.min.y, box.center.z);     // on the floor against the wall
                foreach (var t in new[] { fridge, goods })
                {
                    if (t == null) continue;
                    var at = stall.InverseTransformPoint(t.position);
                    t.position = stall.TransformPoint(pivot + door * Along + (at - pivot) * Size);
                    t.localScale *= Size;
                }
                new GameObject(Moved).transform.SetParent(stall, false);
                return true;
            }
            return false;
        }

        static Transform Find(Transform under, string name)
        {
            foreach (var t in under.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static Bounds Local(Transform frame, MeshFilter filter)
        {
            var b = filter.sharedMesh.bounds; var result = new Bounds(); bool any = false;
            for (int i = 0; i < 8; i++)
            {
                var p = frame.InverseTransformPoint(filter.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; } else result.Encapsulate(p);
            }
            return result;
        }
    }
}
