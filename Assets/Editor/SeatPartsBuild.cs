using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Cuts the saloon seat meshes into still and moving halves (tray leaf, armrest arm, backrest shell and grab handle), island by island,
// and keeps them in Resources/Cab/SeatParts. The scene is only read. Run again after the seat model changes.
public static class SeatPartsBuild
{
    const string Folder = "Assets/Resources/Cab", Store = Folder + "/SeatParts.asset";

    [MenuItem("Tools/ATO/Build moving seat parts")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Cab");
        var library = AssetDatabase.LoadAssetAtPath<SeatPartsLibrary>(Store);
        if (library == null) { library = ScriptableObject.CreateInstance<SeatPartsLibrary>(); AssetDatabase.CreateAsset(library, Store); }
        var old = AssetDatabase.LoadAllAssetsAtPath(Store).OfType<Mesh>().ToDictionary(m => m.name);
        library.splits.Clear();

        var done = new HashSet<Mesh>();
        foreach (var swivel in Object.FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None).OrderBy(s => s.transform.parent.name).ThenBy(s => s.transform.GetSiblingIndex()))
            foreach (var filter in swivel.GetComponentsInChildren<MeshFilter>())
            {
                SeatPart kind;
                if (filter.name == "Passenger_Closed_Tray") kind = SeatPart.Tray;
                else if (filter.name == "Passenger_Armrest") kind = SeatPart.Armrest;
                else if (filter.name == "Passenger_Seat_Shell") kind = SeatPart.Shell;
                else if (filter.name == "Passenger_Seat_Frame") kind = SeatPart.Frame;
                else continue;
                var mesh = filter.sharedMesh; if (mesh == null || !done.Add(mesh)) continue;
                var seat = swivel.transform; var part = filter.transform;
                bool Moves(Vector3 c)      // c: middle of one island, in the seat's own frame (y up, z toward the back)
                {
                    if (kind == SeatPart.Armrest) return c.y > .685f;
                    if (kind == SeatPart.Shell) return c.y > .62f;
                    if (kind == SeatPart.Frame) return c.y > .9f;
                    // the tray stows tilted 8 degrees with the back: measure along and across that plane
                    float s = Mathf.Sin(8f * Mathf.Deg2Rad), k = Mathf.Cos(8f * Mathf.Deg2Rad), dy = c.y - .86f;
                    float y = .86f + dy * k + c.z * s, z = -dy * s + c.z * k;
                    return z > .278f && y > .75f || z > .297f && y > .718f;
                }
                var v = mesh.vertices; var root = Islands(mesh, v);
                var boxes = new Dictionary<int, Bounds>();
                for (int i = 0; i < v.Length; i++)
                {
                    var at = seat.InverseTransformPoint(part.TransformPoint(v[i]));
                    if (boxes.TryGetValue(root[i], out var b)) { b.Encapsulate(at); boxes[root[i]] = b; } else boxes[root[i]] = new Bounds(at, Vector3.zero);
                }
                var moves = boxes.ToDictionary(p => p.Key, p => Moves(p.Value.center));
                if (!moves.Values.Any(m => m)) { Debug.Log("SEATPARTS " + kind + " " + mesh.name + ": nothing moves"); continue; }
                int n = done.Count;
                Mesh Take(bool want, string tag)
                {
                    var name = kind + "_" + n + "_" + tag;
                    var cut = Cut(mesh, root, moves, want); cut.name = name;
                    if (old.TryGetValue(name, out var was)) { EditorUtility.CopySerialized(cut, was); Object.DestroyImmediate(cut); return was; }
                    AssetDatabase.AddObjectToAsset(cut, library); return cut;
                }
                var split = new SeatPartsLibrary.Split { kind = kind, source = mesh, still = Take(false, "still"), moving = Take(true, "moving") };
                library.splits.Add(split);
                var moved = boxes.Where(p => moves[p.Key]).Select(p => p.Value).ToList(); var all = moved[0]; foreach (var b in moved) all.Encapsulate(b);
                Debug.Log($"SEATPARTS {kind} {mesh.name} in {swivel.transform.parent.name}: islands moving {moved.Count} of {moves.Count}, triangles {split.moving.triangles.Length / 3} / {split.still.triangles.Length / 3}, moving box {all.min.ToString("F3")}..{all.max.ToString("F3")}");
            }
        EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
        Debug.Log("SEATPARTS wrote " + library.splits.Count + " splits");
    }

    public static void Run() { EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); Build(); EditorApplication.Exit(0); }

    static int[] Islands(Mesh mesh, Vector3[] v)
    {
        var parent = Enumerable.Range(0, v.Length).ToArray();
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var same = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 5000f); if (same.TryGetValue(k, out var j)) parent[Root(i)] = Root(j); else same[k] = i; }
        var t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3) { parent[Root(t[i + 1])] = Root(t[i]); parent[Root(t[i + 2])] = Root(t[i]); }
        return Enumerable.Range(0, v.Length).Select(Root).ToArray();
    }

    // the same mesh with only the wanted islands, sub-mesh order kept so the materials still fit
    static Mesh Cut(Mesh from, int[] root, Dictionary<int, bool> moves, bool want)
    {
        var v = from.vertices; var n = from.normals; var tan = from.tangents; var uv = from.uv; var uv2 = from.uv2;
        var map = Enumerable.Repeat(-1, v.Length).ToArray(); var keep = new List<int>();
        var subs = new List<int[]>();
        for (int s = 0; s < from.subMeshCount; s++)
        {
            var tri = from.GetTriangles(s); var list = new List<int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (moves[root[tri[i]]] != want) continue;
                for (int c = 0; c < 3; c++) { int a = tri[i + c]; if (map[a] < 0) { map[a] = keep.Count; keep.Add(a); } list.Add(map[a]); }
            }
            subs.Add(list.ToArray());
        }
        var mesh = new Mesh { vertices = keep.Select(i => v[i]).ToArray() };
        if (n.Length == v.Length) mesh.normals = keep.Select(i => n[i]).ToArray();
        if (tan.Length == v.Length) mesh.tangents = keep.Select(i => tan[i]).ToArray();
        if (uv.Length == v.Length) mesh.uv = keep.Select(i => uv[i]).ToArray();
        if (uv2.Length == v.Length) mesh.uv2 = keep.Select(i => uv2[i]).ToArray();
        mesh.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
        mesh.RecalculateBounds(); return mesh;
    }
}
