using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    /// <summary>
    /// Folds the many tiny renderers of purely decorative groups (livery sakura, lineside markers, luggage-bin trim) into one mesh per
    /// material and shadow mode under the group's own transform, so a car costs a handful of draw calls instead of thousands.
    /// Meshes are combined in the group's local space, so the group can still move with the train. Only plain mesh objects are folded:
    /// anything with another component (collider, script, light) is left alone.
    /// </summary>
    public static class DecorMerger
    {
        static readonly string[] Names = { "Reference_Livery", "Saloon_Luggage_Bins_v1", "Saloon_Details_v1", "Lineside_Telegraph_And_Markers" };

        // underbody and small fittings: their shadows are never seen but each one is drawn again for every cascade
        static readonly string[] NoShadowPrefix = { "Running_Gear", "Powered_Bogie", "Car2_Bogie", "Extinguisher_Removable_Assembly", "CabRear_Group_CabinetLow" };

        public static int MergeScene(UnityEngine.SceneManagement.Scene scene)
        {
            int before = 0, after = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (System.Array.IndexOf(Names, t.name) < 0 || t.GetComponent<MeshRenderer>() != null) continue;
                    before += t.GetComponentsInChildren<MeshRenderer>(true).Length;
                    after += Merge(t);
                }
            int off = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    bool match = false; foreach (var pre in NoShadowPrefix) if (t.name.StartsWith(pre)) { match = true; break; }
                    if (!match) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; off++; }
                }
            Debug.Log($"DECOR_SHADOWS_OFF {off}");
            if (before > 0)
            {
                Debug.Log($"DECOR_MERGED {before} renderers into {after}");
                var glow = Object.FindAnyObjectByType<SakuraGlow>(); if (glow != null) glow.Rescan();
            }
            return before - after;
        }

        // moved, hidden or swapped by a controller higher up (the same set AtoBake leaves out)
        static bool Dynamic(Renderer r) =>
            r.GetComponentInParent<ToiletSlidingDoor>(true) != null || r.GetComponentInParent<ToiletTap>(true) != null
            || r.GetComponentInParent<ToiletSoap>(true) != null || r.GetComponentInParent<SaloonBinStow>(true) != null
            || r.GetComponentInParent<PlanarMirror>(true) != null || r.GetComponentInParent<HoloAction>(true) != null
            || r.GetComponentInParent<MouseToy>(true) != null || r.GetComponentInParent<CabHatch>(true) != null;

        /// <summary>Returns the number of renderers that now stand for the group.</summary>
        static int Merge(Transform group)
        {
            var buckets = new Dictionary<(Material, ShadowCastingMode, int), List<CombineInstance>>();
            var done = new List<GameObject>();
            var toLocal = group.worldToLocalMatrix;
            foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = r.gameObject; var mf = go.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || !r.enabled || !go.activeInHierarchy) continue;
                if (go.GetComponents<Component>().Length != 3) continue;           // transform, filter, renderer and nothing else
                if (Dynamic(r)) continue;
                if (r.GetComponentInParent<LODGroup>() != null) continue;
                var mats = r.sharedMaterials; var mesh = mf.sharedMesh; if (mats.Length > mesh.subMeshCount) continue;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    var key = (mats[s], r.shadowCastingMode, go.layer);
                    if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = toLocal * go.transform.localToWorldMatrix });
                }
                done.Add(go);
            }
            if (done.Count < 8) return done.Count;
            foreach (var go in done) Object.Destroy(go);
            int made = 0;
            foreach (var kv in buckets)
            {
                var (mat, shadow, layer) = kv.Key; var list = kv.Value;
                for (int from = 0; from < list.Count;)
                {
                    int count = 0, verts = 0;
                    while (from + count < list.Count && verts + list[from + count].mesh.vertexCount < 65000) { verts += list[from + count].mesh.vertexCount; count++; }
                    if (count == 0) count = 1;
                    var combined = new Mesh { name = "Merged_" + mat.name, indexFormat = verts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    combined.CombineMeshes(list.GetRange(from, count).ToArray(), true, true);
                    var holder = new GameObject("Merged_" + mat.name) { layer = layer };
                    holder.transform.SetParent(group, false);
                    holder.AddComponent<MeshFilter>().sharedMesh = combined;
                    var mr = holder.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = shadow;
                    from += count; made++;
                }
            }
            return made;
        }
    }
}
