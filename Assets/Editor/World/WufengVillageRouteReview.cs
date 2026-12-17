#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RailwayRenaissance.World.VillageDraft;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static RailwayRenaissance.World.VillageDraft.WufengRouteLayout;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WufengVillageRouteReview
    {
        const string Menu = "Railway/World/Village route/";
        const string TogglePath = Menu + "Enable for Play Mode";
        [MenuItem(TogglePath)]
        public static void Toggle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            WufengVillageRoute.EnabledForSession = !WufengVillageRoute.EnabledForSession;
            Debug.Log("[WF_ROUTE] " + (WufengVillageRoute.EnabledForSession ? "ON" : "OFF") +
                      " for this Editor session. Re-enter Play Mode to rebuild.");
        }

        [MenuItem(TogglePath, true)]
        static bool ValidateToggle()
        {
            UnityEditor.Menu.SetChecked(TogglePath, WufengVillageRoute.EnabledForSession);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        [MenuItem(Menu + "Check in Play Mode", true)]
        static bool CanCheck() => EditorApplication.isPlaying && !WufengSite.Building;

        [MenuItem(Menu + "Check in Play Mode")]
        public static void Check()
        {
            if (!CanCheck()) throw new InvalidOperationException("Start the corridor and wait for WufengSite.");
            var scene = SceneManager.GetSceneByName("WufengCorridor_V1");
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("No live corridor.");
            WufengVillageRoute route = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<WufengVillageRoute>(out var instance)) continue;
                if (route) throw new InvalidOperationException("Duplicate route roots.");
                route = instance;
            }
            if (!route || !route.Surface || !route.Crossing)
                throw new InvalidOperationException("Route missing. Check the opt-in, WufengSite hook and [WF_ROUTE] log.");
            Physics.SyncTransforms();
            Vector3 Pos(Point p) => WufengVillageRoute.World(route.Alignment, p);
            foreach (var dock in Docks)
            {
                var t = route.transform.Find(dock.name);
                var pos = Pos(At(dock.s).Inside);
                if (!t || Vector3.Distance(t.position, pos) > .001f ||
                    Vector3.Dot(t.forward, -route.Alignment.SampleAt(dock.s).Right) < .9999f)
                    throw new InvalidOperationException("Moved or missing dock: " + dock.name);
                var center = Pos(At(dock.s).C);
                if (WufengSite.Clear(center.x, center.z, .15f))
                    throw new InvalidOperationException("Deck not registered for ecology at S=" + dock.s);
            }

            // These are collider probes, not input simulation. No avatar teleport, role switch or save writes.
            var main = new List<Point>();
            foreach (var a in Approach) main.Add(a.C);
            for (int i = 1; i < Path.Length; ++i) main.Add(Path[i].C);
            main.Add(new Point(182.6f, 19.7f, Path[Path.Length - 1].C.Y)); // 30 cm on the existing slab only
            var lower = new List<Point> { new Point(17.25f, 17, Stairs[0].C.Y) };
            foreach (var s in Stairs) lower.Add(s.C);
            lower.Add(Path[2].C);
            var trials = new List<(string name, List<Point> points, float requireFrom)>
            {
                ("platform", main, 14.51f),
                ("last-stair", lower, 17.51f)
            };
            foreach (var offset in new[] { -.55f, .55f })
            {
                var lane = new List<Point>();
                foreach (var row in Path)
                    lane.Add(new Point(row.C.S, row.C.R + offset, row.C.Y));
                lane.Add(new Point(182.6f, 19.7f + offset, Path[Path.Length - 1].C.Y));
                trials.Add(("lane" + offset, lane, 14.51f));
            }
            int failed = 0, passed = 0, samples = 0;
            foreach (var trial in trials)
            foreach (bool mouse in new[] { false, true })
            foreach (bool reverse in new[] { false, true })
            {
                var path = new List<Point>(trial.points);
                if (reverse) path.Reverse();
                try
                {
                    samples += Walk(route, path, trial.requireFrom, mouse);
                    passed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Debug.LogError($"[WF_ROUTE] {trial.name}, mouse={mouse}, reverse={reverse}: {ex.Message}");
                }
            }
            if (failed != 0) throw new InvalidOperationException($"[WF_ROUTE] {failed} failed / {passed} passed.");
            Debug.Log($"WF_ROUTE_PROBE_OK: {passed} collider sweeps, {samples} samples, five docks. Manual play still required.");
        }

        static int Walk(WufengVillageRoute route, List<Point> path, float requireFrom, bool mouse)
        {
            Vector3 Pos(Point p) => WufengVillageRoute.World(route.Alignment, p);
            float scale = mouse ? CorridorMouseAvatar.TraversalScale : 1f;
            float maxStep = .13f * scale;
            float lift = mouse ? 1.8f : .23f;
            int samples = 0;
            var feet = Pos(path[0]);
            for (int i = 1; i < path.Count; ++i)
            {
                var a = path[i - 1];
                var b = path[i];
                var start = Pos(a);
                var end = Pos(b);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / .05f));
                for (int j = i == 1 ? 0 : 1; j <= n; ++j)
                {
                    float f = j / (float)n;
                    float s = Mathf.Lerp(a.S, b.S, f);
                    var at = Vector3.Lerp(start, end, f);
                    var delta = at - feet;
                    delta.y = 0;
                    Vector3 moved = mouse ? CorridorBodyClearance.MoveSmall(feet, delta, scale) :
                        CorridorBodyClearance.Move(feet, delta, false, false, out _);
                    if (Vector3.Distance(delta, moved) > .0005f)
                        throw new InvalidOperationException($"blocked S={s:F3}, feet={feet:F3}");
                    feet += moved;
                    if (!Physics.Raycast(feet + Vector3.up * lift, Vector3.down, out var hit, 40, ~0, QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException($"ground missing S={s:F3}");
                    if (Mathf.Abs(hit.point.y - feet.y) > maxStep + .0005f)
                        throw new InvalidOperationException($"step S={s:F3}, dy={hit.point.y - feet.y:F4}, {hit.collider.name}");
                    if (s >= requireFrom && s < 182.295f && hit.collider != route.Surface)
                        throw new InvalidOperationException($"unexpected surface S={s:F3}: {hit.collider.name}");
                    if (s > 182.305f && hit.collider != route.Crossing)
                        throw new InvalidOperationException($"expected existing slab S={s:F3}: {hit.collider.name}");
                    if (s >= requireFrom && Mathf.Abs(at.y - hit.point.y) > .004f)
                        throw new InvalidOperationException($"bad elevation S={s:F3}: {hit.point.y:F4} vs {at.y:F4}");
                    feet.y = hit.point.y;
                    if (!CorridorBodyClearance.CanStand(feet, scale))
                        throw new InvalidOperationException($"body overlap S={s:F3}, feet={feet:F3}");
                    samples++;
                }
            }
            return samples;
        }
    }
}
#endif
