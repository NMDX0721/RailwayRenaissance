using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 2 km x 2 km 多地块流式地形邻接管理与全球坐标统一采样组件，支持后续无缝扩建至 23 km 全线。
    /// </summary>
    public sealed class CorridorTerrainStreamer : MonoBehaviour
    {
        [Serializable]
        public struct TileEntry
        {
            public int tx;
            public int tz;
            public float tileSizeM;
            public Terrain terrain;
        }

        [SerializeField] List<TileEntry> tiles = new();

        public IReadOnlyList<TileEntry> Tiles => tiles;

        public void SetTiles(IEnumerable<TileEntry> entries)
        {
            tiles.Clear();
            tiles.AddRange(entries);
            StitchNeighbors();
        }

        void Awake()
        {
            StitchNeighbors();
        }

        void Start()
        {
            StitchNeighbors();
            ApplyMobilePerformanceBudgets();
        }

        void ApplyMobilePerformanceBudgets()
        {
            if (!Application.isMobilePlatform) return;
            QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, 0.65f);
            foreach (var t in tiles)
            {
                if (t.terrain == null) continue;
                t.terrain.detailObjectDistance = Mathf.Min(t.terrain.detailObjectDistance, 85f);
                t.terrain.detailObjectDensity = Mathf.Min(t.terrain.detailObjectDensity, 0.55f);
                t.terrain.heightmapPixelError = Mathf.Max(t.terrain.heightmapPixelError, 8f);
            }
        }

        public void StitchNeighbors()
        {
            var map = new Dictionary<(int, int), Terrain>();
            foreach (var t in tiles)
            {
                if (t.terrain != null)
                    map[(t.tx, t.tz)] = t.terrain;
            }
            foreach (var t in tiles)
            {
                if (t.terrain == null) continue;
                t.terrain.allowAutoConnect = true;
                t.terrain.groupingID = 0;
                map.TryGetValue((t.tx - 1, t.tz), out var left);
                map.TryGetValue((t.tx + 1, t.tz), out var right);
                map.TryGetValue((t.tx, t.tz + 1), out var top);
                map.TryGetValue((t.tx, t.tz - 1), out var bottom);
                t.terrain.SetNeighbors(left, top, right, bottom);
            }
            foreach (var t in tiles)
            {
                if (t.terrain != null)
                    t.terrain.Flush();
            }
        }

        public bool TrySampleHeight(Vector3 worldPos, out float heightY)
        {
            foreach (var t in tiles)
            {
                if (t.terrain == null) continue;
                Vector3 tp = t.terrain.transform.position;
                float size = t.tileSizeM > 0f ? t.tileSizeM : 2000f;
                if (worldPos.x >= tp.x && worldPos.x <= tp.x + size && worldPos.z >= tp.z && worldPos.z <= tp.z + size)
                {
                    heightY = t.terrain.SampleHeight(worldPos) + tp.y;
                    return true;
                }
            }
            heightY = 0f;
            return false;
        }
    }
}
