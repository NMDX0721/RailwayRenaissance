#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World.EditorTools
{
    // Survey only. Sourced from the Dec 16 placement plan and active Wufeng
    // grade, independent from the sun's historical +X east convention.
    public static class WufengHomesGeographicReview
    {
        const string StationName = "Wufeng_Station_Building";
        const string CrossingName = "Crossing_Road_Slab";
        const string LiPrefab = "Assets/Prefabs/World/LiRepair/WF_H01_LiRepair.prefab";
        const string XiulanPrefab = "Assets/Prefabs/World/AuntLi/WF_AuntLi.prefab";

        readonly struct Site
        {
            public readonly string id;
            public readonly double s;
            public readonly float north;
            public readonly bool backFacesNorth;
            public readonly float yaw;
            public readonly string prefab;
            public readonly Vector2 corner0, corner1;
            public readonly Vector2 entry;
            public readonly float floorDepth;

            public Site(string name, double along, float lat, bool toNorth, float angle,
                string asset, Vector2 lo, Vector2 hi, Vector2 gate, float foundation)
            {
                id = name; s = along; north = lat; backFacesNorth = toNorth; yaw = angle;
                prefab = asset; corner0 = lo; corner1 = hi; entry = gate; floorDepth = foundation;
            }
        }

        static Vector3 Planar(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up).normalized;
        static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

        static readonly Site[] Sites =
        {
            new Site("H01-A", 205.5, 14.1f, false, 0f, LiPrefab,
                new Vector2(-7.15f,.04f),new Vector2(6.45f,9.045f),new Vector2(0,.505f),.65f),
            new Site("H01-B", 206.0, 15.0f, false, 8f, LiPrefab,
                new Vector2(-7.15f,.04f),new Vector2(6.45f,9.045f),new Vector2(0,.505f),.65f),
            new Site("H01-C", 208.5, 14.0f, false, 0f, LiPrefab,
                new Vector2(-7.15f,.04f),new Vector2(6.45f,9.045f),new Vector2(0,.505f),.65f),
            new Site("Xiu-A", -22.0, 14.2f, true, 0f, XiulanPrefab,
                new Vector2(-9.05f,.11f),new Vector2(8.79f,9.93f),new Vector2(1.402f,.438f),.642f),
            new Site("Xiu-B", -25.0, 14.1f, true, 0f, XiulanPrefab,
                new Vector2(-9.05f,.11f),new Vector2(8.79f,9.93f),new Vector2(1.402f,.438f),.642f),
            new Site("Xiu-C", -29.0, 14.0f, true, 0f, XiulanPrefab,
                new Vector2(-9.05f,.11f),new Vector2(8.79f,9.93f),new Vector2(1.402f,.438f),.642f)
        };

        [MenuItem("Railway/World/Wufeng Whitebox/Geographic Homes/1 Survey live candidate sites")]
        public static void Survey()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!EditorApplication.isPlaying || scene.name != "WufengCorridor_V1")
                throw new InvalidOperationException("Open WufengCorridor_V1 in Play before surveying.");

            var alignment = SceneComponents<RailwayCorridorAlignment>(scene).Single();
            var terrain = SceneComponents<CorridorTerrainStreamer>(scene).Single();
            var station = Named(scene,StationName);
            var xing = Named(scene,CrossingName);
            var w = alignment.Stations.Single(v => v.stationId == "wufeng");
            var q = alignment.SampleAt(w.stopS);
            var east = Planar(q.Forward);
            var north = Planar(q.Right * w.lateralSign);
            var delta = xing.position - station.position;
            float run = Vector3.Dot(delta,east);
            if (Mathf.Abs(run-185f) > 10f || Vector3.Dot(station.position-q.Position,north) <= 0f)
                throw new InvalidOperationException("Cannot verify East from Wu1 -> Wu1 village crossing.");
            Debug.Log($"[WF PLACE] live axis East={east} North={north}; house -> crossing {F(run)} m; current scene is unmodified.");
            Physics.SyncTransforms();

            foreach (var s in Sites)
                SurveySite(s,scene,alignment,terrain,north);
        }

        static IEnumerable<T> SceneComponents<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true));

        static Transform Named(Scene scene,string n)
        {
            var found = SceneComponents<Transform>(scene).Where(t => t.name == n && t.gameObject.activeInHierarchy).ToArray();
            if (found.Length != 1) throw new InvalidOperationException($"Expected one live {n}, found {found.Length}.");
            return found[0];
        }

        static float Height(CorridorTerrainStreamer terrain,Vector3 p)
        {
            if (!terrain.TrySampleHeight(p,out float y) || float.IsNaN(y) || float.IsInfinity(y))
                throw new InvalidOperationException($"No finite terrain sample at {p}");
            return y;
        }

        static string NodePath(Transform t)
        {
            var parts = new List<string>();
            while (t) { parts.Add(t.name); t=t.parent; }
            parts.Reverse();
            return string.Join("/",parts);
        }

        static void SurveySite(Site s,Scene scene,RailwayCorridorAlignment a,CorridorTerrainStreamer t,Vector3 north)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(s.prefab);
            if (!prefab) { Debug.LogWarning("[WF PLACE] missing actual prefab: " + s.prefab); return; }

            var refp = a.SampleAt(s.s);
            var origin = refp.Position+Planar(refp.Right)*a.Stations.Single(v=>v.stationId=="wufeng").lateralSign*s.north;
            var rot = Quaternion.AngleAxis(s.yaw,Vector3.up) * Quaternion.LookRotation(north*(s.backFacesNorth?1:-1),Vector3.up);
            var min = float.PositiveInfinity;
            var max = float.NegativeInfinity;
            float fMin = float.PositiveInfinity;
            int cells = 0;
            const float m = .22f;
            int nx = Mathf.CeilToInt((s.corner1.x-s.corner0.x+2*m)/.22f);
            int nz = Mathf.CeilToInt((s.corner1.y-s.corner0.y+2*m)/.22f);
            for(int x=0;x<=nx;x++)
            for(int z=0;z<=nz;z++)
            {
                float u=Mathf.Lerp(s.corner0.x-m,s.corner1.x+m,x/(float)nx);
                float v=Mathf.Lerp(s.corner0.y-m,s.corner1.y+m,z/(float)nz);
                var p=origin+rot*new Vector3(u,0,v);
                float y=Height(t,p);
                min=Mathf.Min(y,min); max=Mathf.Max(y,max);
                fMin=Mathf.Min(fMin,Vector3.Dot(p-refp.Position,north));cells++;
            }

            // y is a test reference, not an applied datum or approval of a
            // continuous plinth. Examine any unsupported edge in Play.
            float yCandidate=max+.034f;
            origin.y=yCandidate;
            Vector3 mid=origin+rot*new Vector3((s.corner0.x+s.corner1.x)*.5f,0,
                                             (s.corner0.y+s.corner1.y)*.5f);
            Vector3 gate=origin+rot*new Vector3(s.entry.x,0,s.entry.y);
            float halfW=(s.corner1.x-s.corner0.x)*.5f+m;
            float halfD=(s.corner1.y-s.corner0.y)*.5f+m;
            var solid=Physics.OverlapBox(mid+Vector3.up*2.45f,
                new Vector3(halfW,2.48f,halfD),rot,Physics.AllLayers,QueryTriggerInteraction.Ignore)
                .Where(c=>c is not TerrainCollider && c.gameObject.scene==scene)
                .Select(c=>NodePath(c.transform)).Distinct().OrderBy(n=>n).ToArray();
            // Large World/Terrain bounds are excluded from this foliage-only
            // advisory; collider checks above remain independent.
            var foliage=SceneComponents<Renderer>(scene).Where(r=>r.enabled && r.gameObject.activeInHierarchy)
                .Where(r=>r.name.Contains("Sakura",StringComparison.OrdinalIgnoreCase) ||
                          r.name.Contains("Tree",StringComparison.OrdinalIgnoreCase))
                .Where(r=>r.bounds.Contains(new Vector3(mid.x,r.bounds.center.y,mid.z)) ||
                    ProjectAabbToParcel(r.bounds,mid,rot,halfW,halfD,yCandidate))
                .Select(r=>NodePath(r.transform)).Distinct().Take(24).ToArray();
            Debug.Log($"[WF PLACE] {s.id}: chainage={s.s}, North={F(s.north)}, clearance rail-side={F(fMin)}m, grade {F(min)}..{F(max)}, n={cells}, plane candidate={F(yCandidate)}, lowest existing foundation gap={F(Mathf.Max(0,yCandidate-s.floorDepth-min))}, gate={gate}");
            Debug.Log($"[WF PLACE] {s.id}: blockers[{solid.Length}] {string.Join(" | ",solid)}, tree renderers[{foliage.Length}] {string.Join(" | ",foliage)}");
        }

        static bool ProjectAabbToParcel(Bounds b,Vector3 c,Quaternion rot,float width,float depth,float floor)
        {
            if(b.max.y<floor || b.min.y>floor+5.5f)return false;
            var local=Quaternion.Inverse(rot)*(b.center-c);
            var u=rot*Vector3.right;var v=rot*Vector3.forward;
            var x=Mathf.Abs(u.x)*b.extents.x+Mathf.Abs(u.z)*b.extents.z;
            var z=Mathf.Abs(v.x)*b.extents.x+Mathf.Abs(v.z)*b.extents.z;
            return Mathf.Abs(local.x)<width+x && Mathf.Abs(local.z)<depth+z;
        }
    }
}
#endif
