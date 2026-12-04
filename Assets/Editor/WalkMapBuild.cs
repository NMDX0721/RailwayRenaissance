using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Draws the walk map of the train from the line scene's meshes into Assets/Resources/Cab/WalkMap.asset. The scene is not saved.
// Batch: -executeMethod WalkMapBuild.Run -quit
public static class WalkMapBuild
{
    const float FromX = -1.6f, ToX = 1.6f, FromZ = -.2f, ToZ = 61f, Cell = .04f;
    const float Shin = .12f, Chest = 1.1f, Step = .015f;
    const float FromY = .035f, ToY = 2.2f;      // the volume starts just above the floor: carpet and sills are stepped over

    [MenuItem("Railway/Cab/Build Walk Map")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + AtoLineLauncher.PrimarySceneName + ".unity", OpenSceneMode.Single);
        TeaStallLayout.Apply(scene);      // as the game lays it out (nothing is saved)
        var motion = Object.FindAnyObjectByType<CabRailMotion>(); var frame = motion.Vehicle;
        var map = ScriptableObject.CreateInstance<CabWalkMap>();
        map.fromX = FromX; map.fromZ = FromZ; map.cell = Cell;
        map.across = Mathf.CeilToInt((ToX - FromX) / Cell); map.along = Mathf.CeilToInt((ToZ - FromZ) / Cell);
        map.bits = new byte[(map.across * map.along + 7) / 8];
        map.fromY = FromY; map.up = Mathf.CeilToInt((ToY - FromY) / Cell);
        map.volume = new byte[(map.across * map.up * map.along + 7) / 8];
        map.cars = new Matrix4x4[CabWalkMap.Cars.Length];
        int meshes = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            int car = System.Array.IndexOf(CabWalkMap.Cars, root.name); if (car < 0) continue;
            map.cars[car] = frame.worldToLocalMatrix * root.transform.localToWorldMatrix;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var filter = r.GetComponent<MeshFilter>(); var t = r.transform;
                if (!r.enabled || filter == null || filter.sharedMesh == null || r.name == "Passenger_Seat_Base" || CabWalkMap.Moves(t)
                    || r.GetComponentInParent<CabPassageDoor>() != null || r.GetComponentInParent<CabSideDoor>() != null || r.GetComponentInParent<ToiletSlidingDoor>() != null
                    || r.GetComponentInParent<GangwayDoor>() != null || r.GetComponentInParent<MouseToy>() != null || r.GetComponentInParent<CabSideDoor>() != null) continue;
                var box = r.bounds; var low = frame.InverseTransformPoint(box.min); var high = frame.InverseTransformPoint(box.max);
                if (Mathf.Min(low.y, high.y) > ToY || Mathf.Max(low.y, high.y) < FromY) continue;
                var mesh = filter.sharedMesh; var v = mesh.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = frame.InverseTransformPoint(t.TransformPoint(v[i]));
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    var tri = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < tri.Length; i += 3) Draw(map, v[tri[i]], v[tri[i + 1]], v[tri[i + 2]]);
                }
                meshes++;
            }
        }
        const string path = "Assets/Resources/Cab/WalkMap.asset";
        var old = AssetDatabase.LoadAssetAtPath<CabWalkMap>(path);
        if (old != null) { EditorUtility.CopySerialized(map, old); old.name = "WalkMap"; EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(map, path);
        AssetDatabase.SaveAssets();
        Debug.Log($"WALKMAP_OK {meshes} meshes, {map.across}x{map.along} cells");
    }

    static void Draw(CabWalkMap map, Vector3 a, Vector3 b, Vector3 c)
    {
        if (a.y < FromY && b.y < FromY && c.y < FromY || a.y > ToY && b.y > ToY && c.y > ToY) return;
        float longest = Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude);
        int n = Mathf.Clamp(Mathf.CeilToInt(longest / Step), 1, 600);
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n - i; j++)
            {
                var p = a + (b - a) * (i / (float)n) + (c - a) * (j / (float)n);
                if (p.y < FromY || p.y > ToY) continue;
                int x = Mathf.FloorToInt((p.x - map.fromX) / map.cell), z = Mathf.FloorToInt((p.z - map.fromZ) / map.cell);
                if (x < 0 || z < 0 || x >= map.across || z >= map.along) continue;
                int y = Mathf.FloorToInt((p.y - map.fromY) / map.cell);
                if (y >= 0 && y < map.up) { int v = (z * map.up + y) * map.across + x; map.volume[v >> 3] |= (byte)(1 << (v & 7)); }
                if (p.y < Shin || p.y > Chest) continue;
                int k = z * map.across + x; map.bits[k >> 3] |= (byte)(1 << (k & 7));
            }
    }
}
