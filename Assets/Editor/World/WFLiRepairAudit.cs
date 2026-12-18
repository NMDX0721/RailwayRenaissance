#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools
{
    public static partial class WufengVillageWhitebox
    {
        // Use the game's real movement/capsule contract; do not substitute a custom navigation mesh.
        // Run after "2 Place in Play". No scene or save writes.
        [MenuItem(Menu + "H01 - Walk gate and all rooms")]
        public static void AuditLiAccess()
        {
            if (!EditorApplication.isPlaying || !built) throw new InvalidOperationException("Place homes in Play first.");
            var plot = built.transform.Find("H01");
            Physics.SyncTransforms();
            CheckUnassignedCottage();
            VerifyRepair(plot.Find(RepairNode));
            var routes = new Dictionary<string, Vector2[]> {
                ["street/hall/bed"] = new[] { new Vector2(0,-.32f), new Vector2(0,7.41f), new Vector2(-3.43f,7.41f),
                    new Vector2(-3.43f,6.18f), new Vector2(-4.62f,6.18f) },
                ["street/workshop"] = new[] { new Vector2(0,-.32f), new Vector2(0,1.68f), new Vector2(2.07f,1.68f),
                    new Vector2(2.07f,2.685f), new Vector2(1.954f,3.49f) },
                ["street/engine"] = new[] { new Vector2(0,-.32f),new Vector2(0,1.48f),
                    new Vector2(3.881f,1.48f), new Vector2(3.881f,3.257f),
                    new Vector2(4.038f,3.58f), new Vector2(4.038f,5.772f), new Vector2(4.776f,5.772f) },
                ["street/kennel"] = new[] { new Vector2(0,-.32f),new Vector2(0,2.43f),new Vector2(-1.52f,2.43f) },
            };
            int failed = 0, passed = 0, samples = 0;
            foreach (var entry in routes)
            foreach (bool mouse in new[] { false, true })
            foreach (bool reverse in new[] { false, true })
            {
                var path = new List<Vector2>(entry.Value);
                if (reverse) path.Reverse();
                try
                {
                    samples += WalkLiRoute(plot, path, mouse);
                    passed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Debug.LogError($"[WF H01] {entry.Key} mouse={mouse}, reverse={reverse}: {ex.Message}");
                }
            }
            if (failed > 0) throw new InvalidOperationException($"[WF H01] {failed} failed / {passed} passed.");
            Debug.Log($"[WF H01] LI_ROUTE_OK: {passed} two-way standing/mouse sweeps, {samples} samples.");
        }

        static int WalkLiRoute(Transform plot, List<Vector2> path, bool mouse)
        {
            float scale = mouse ? CorridorMouseAvatar.TraversalScale : 1f;
            Vector3 Pos(Vector2 q) => plot.TransformPoint(q.x, 0, q.y);
            int count = 0;
            Vector3 feet = Pos(path[0]);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = Pos(path[i - 1]), b = Pos(path[i]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .035f));
                for (int j = i == 1 ? 0 : 1; j <= steps; j++)
                {
                    Vector3 delta = Vector3.Lerp(a, b, j / (float)steps) - feet;
                    delta.y = 0;
                    var moved = mouse ? CorridorBodyClearance.MoveSmall(feet, delta, scale)
                        : CorridorBodyClearance.Move(feet, delta, false, false, out _);
                    if (Vector3.Distance(moved, delta) > .0005f)
                        throw new InvalidOperationException("Body blocked at local " + plot.InverseTransformPoint(feet).ToString("F3"));
                    feet += moved;
                    if (!Physics.Raycast(feet + Vector3.up * .23f, Vector3.down, out var hit, .68f, ~0, QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException("Ground missing at " + plot.InverseTransformPoint(feet).ToString("F3"));
                    if (Mathf.Abs(hit.point.y - feet.y) > .13f * scale + .0005f ||
                        Mathf.Abs(hit.point.y - plot.position.y) > .021f)
                        throw new InvalidOperationException($"Invalid step at {plot.InverseTransformPoint(feet):F3}, {hit.collider.name}, delta={hit.point.y-feet.y:F4}.");
                    feet.y = hit.point.y;
                    if (!CorridorBodyClearance.CanStand(feet, scale))
                        throw new InvalidOperationException("Overlap at " + plot.InverseTransformPoint(feet).ToString("F3"));
                    count++;
                }
            }
            return count;
        }
    }
}
#endif
