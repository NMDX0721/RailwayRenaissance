using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>站台限界元数据载体，供列车登车梯收纳与接驳查询最近站台几何参数。</summary>
    public sealed class PlatformClearanceVolume : MonoBehaviour
    {
        public StationPlatformSpec spec;

        static readonly List<PlatformClearanceVolume> Registered = new();

        void OnEnable()
        {
            if (!Registered.Contains(this)) Registered.Add(this);
        }

        void OnDisable()
        {
            Registered.Remove(this);
        }

        public static PlatformClearanceVolume FindNearest(Vector3 worldPos, float maxDistance = 80f)
        {
            PlatformClearanceVolume best = null;
            float bestSq = maxDistance * maxDistance;
            for (int i = 0; i < Registered.Count; i++)
            {
                var item = Registered[i];
                if (item == null) continue;
                float sq = (item.transform.position - worldPos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = item;
                }
            }
            return best;
        }
    }
}
