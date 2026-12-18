using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    /// <summary>
    /// R8-T1 experimental: copies the weights of the Body renderer's blend shapes (Mouth_A, Mouth_I ...) onto other skinned
    /// meshes that carry blend shapes with the SAME names (lower teeth / lower gum, which replay the rigid jaw motion).
    /// No jaw bone is added; the future oral-cavity system may replace this component with its own jaw controller.
    /// Targets are auto-discovered by name when not assigned.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class SuiyueBlendShapeMirror : MonoBehaviour
    {
        public SkinnedMeshRenderer source;
        public List<SkinnedMeshRenderer> targets = new List<SkinnedMeshRenderer>();
        public string keyPrefix = "Mouth_";

        void Reset() { Resolve(); }
        void Awake() { Resolve(); }

        void Resolve()
        {
            var all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (source == null) foreach (var s in all) if (s.name == "Suiyue_Body") source = s;
            if (targets == null) targets = new List<SkinnedMeshRenderer>();
            if (targets.Count == 0)
                foreach (var s in all)
                    if (s != source && s.sharedMesh != null && s.sharedMesh.blendShapeCount > 0 && (s.name.StartsWith("Suiyue_Teeth") || s.name.StartsWith("Suiyue_Gum"))) targets.Add(s);
        }

        void LateUpdate()
        {
            if (source == null || source.sharedMesh == null) return;
            var sm = source.sharedMesh;
            foreach (var t in targets)
            {
                if (t == null || t.sharedMesh == null) continue;
                var tm = t.sharedMesh;
                for (int i = 0; i < tm.blendShapeCount; i++)
                {
                    string n = tm.GetBlendShapeName(i);
                    if (!n.StartsWith(keyPrefix)) continue;
                    int si = sm.GetBlendShapeIndex(n);
                    if (si >= 0) t.SetBlendShapeWeight(i, source.GetBlendShapeWeight(si));
                }
            }
        }
    }
}
