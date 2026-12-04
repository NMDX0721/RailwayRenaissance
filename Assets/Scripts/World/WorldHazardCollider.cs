using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    public enum WorldHazardKind
    {
        SolidStructure = 0,
        RetainingWall = 1,
        PlatformEdge = 2,
        CulvertWall = 3,
        BreakableGate = 4,
        BreakableSign = 5,
        BreakablePole = 6,
        TerrainEmbankment = 7
    }

    /// <summary>
    /// 场景碰撞体物理契约载体，供后续列车脱轨、倾覆与碰撞动力学模块查询周边障碍物材质与可撞断冲量阈值。
    /// </summary>
    public sealed class WorldHazardCollider : MonoBehaviour
    {
        public WorldHazardKind kind = WorldHazardKind.SolidStructure;
        public float breakImpulseN = 0f; // 0 表示刚性不可破坏建筑/挡墙

        static readonly List<WorldHazardCollider> Registered = new();

        public static IReadOnlyList<WorldHazardCollider> All => Registered;

        void OnEnable()
        {
            if (!Registered.Contains(this)) Registered.Add(this);
        }

        void OnDisable()
        {
            Registered.Remove(this);
        }

        public static int FindInRadius(Vector3 worldPos, float radius, List<WorldHazardCollider> results)
        {
            results.Clear();
            float r2 = radius * radius;
            for (int i = 0; i < Registered.Count; i++)
            {
                var h = Registered[i];
                if (h == null) continue;
                if ((h.transform.position - worldPos).sqrMagnitude <= r2)
                    results.Add(h);
            }
            return results.Count;
        }
    }
}
