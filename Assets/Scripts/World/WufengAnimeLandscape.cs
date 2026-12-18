using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 走廊地形与树、石套站区同款新海诚画风：地形换 RailwayRenaissance/AnimeTerrain，
    /// Meshy 树丛与岩石换 AnimeStation。只在运行时换材质，不改 TerrainData 与项目材质。
    /// 场景载入后自动挂到地形管理对象上；开关与站区共用 "StationAnime"。
    /// </summary>
    public sealed class WufengAnimeLandscape : MonoBehaviour
    {
        const string TerrainMaterialPath = "Shaders/AnimeTerrain";
        const float NoBasemap = 20000f;     // 画风着色器不走底图通道

        readonly List<(Terrain terrain, Material material, float basemap)> lands = new();
        readonly Dictionary<Material, Material> copies = new(), originals = new();
        readonly List<MeshRenderer> repainted = new();
        Material land;
        bool applied;

        public bool Applied => applied;
        public int Terrains => lands.Count;
        public int Plants => repainted.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var streamer in root.GetComponentsInChildren<CorridorTerrainStreamer>(true))
                    if (streamer.GetComponent<WufengAnimeLandscape>() == null)
                        streamer.gameObject.AddComponent<WufengAnimeLandscape>();
        }

        void Start() => Apply();

        void LateUpdate()
        {
            if (WufengAnimeInterior.On) Apply();
            else Restore();
        }

        void OnDestroy()
        {
            Restore();
            foreach (var c in copies.Values) if (c != null) Destroy(c);
            copies.Clear();
            originals.Clear();
            if (land != null) Destroy(land);
        }

        public void Apply()
        {
            if (applied || !WufengAnimeInterior.On) return;
            if (land == null)
            {
                var source = Resources.Load<Material>(TerrainMaterialPath);
                if (source == null || source.shader == null || !source.shader.isSupported) return;
                land = new Material(source);
            }

            foreach (var tile in GetComponent<CorridorTerrainStreamer>().Tiles)
            {
                var t = tile.terrain;
                if (t == null) continue;
                lands.Add((t, t.materialTemplate, t.basemapDistance));
                t.materialTemplate = land;
                t.basemapDistance = NoBasemap;
            }
            PaintPlants();
            applied = true;
        }

        void PaintPlants()
        {
            var shader = Resources.Load<Shader>("Shaders/AnimeStation");
            if (shader == null || !shader.isSupported) return;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var worn = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < worn.Length; i++)
                {
                    var m = worn[i];
                    if (m == null || m.shader == null) continue;
                    // 站区组件可能已经给樱花换过装：只补上风
                    if (m.shader == shader) { if (Natural(m.name)) Sway(m); continue; }
                    if (m.shader.name != "Universal Render Pipeline/Lit") continue;
                    if (m.renderQueue >= (int)RenderQueue.Transparent || !(Natural(m.name) || Masonry(m.name) && !AtStation(r.transform))) continue;
                    if (!copies.TryGetValue(m, out var copy))
                    {
                        copy = new Material(m) { name = m.name + " (anime land)" };
                        int queue = copy.renderQueue;
                        copy.shader = shader;
                        copy.renderQueue = queue;
                        copy.SetFloat("_AnimeSoft", 1.6f);      // 叶片、石面纹理抹成块面
                        copy.SetFloat("_WorldTone", 1f);
                        if (m.name.StartsWith("Wufeng_Rock_", StringComparison.Ordinal))
                            copy.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.92f, 1.02f, 1.18f, 1f)); // 暖日照下石头偏棕，往冷灰拉
                        if (Masonry(m.name))
                        {
                            copy.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.47f, 0.49f, 0.52f, 1f));  // 旧石墙：深灰
                            copy.SetFloat("_Moss", 0.9f);
                        }
                        Sway(copy);
                        copies[m] = copy;
                        originals[copy] = m;
                    }
                    worn[i] = copy;
                    changed = true;
                }
                if (!changed) continue;
                r.sharedMaterials = worn;
                repainted.Add(r);
            }
        }

        static void Sway(Material m)
        {
            if (!m.name.StartsWith("Wufeng_Meshy_", StringComparison.Ordinal)) return;      // 石头不动
            bool low = m.name.IndexOf("Canola", StringComparison.Ordinal) >= 0;
            m.SetFloat("_WindSway", low ? 0.07f : 0.17f);
            m.SetFloat("_WindFrom", low ? 0.05f : 1.0f);
            m.SetFloat("_WindOver", low ? 0.9f : 5.0f);
        }

        static bool Masonry(string name) => name.StartsWith("Wufeng_Granite", StringComparison.Ordinal);

        static bool AtStation(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.IndexOf("Station", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static bool Natural(string name)
            => name.StartsWith("Wufeng_Meshy_", StringComparison.Ordinal) || name.StartsWith("Wufeng_Rock_", StringComparison.Ordinal);

        public void Restore()
        {
            if (!applied) return;
            applied = false;
            foreach (var (t, material, basemap) in lands)
            {
                if (t == null) continue;
                t.materialTemplate = material;
                t.basemapDistance = basemap;
            }
            lands.Clear();
            foreach (var r in repainted)
            {
                if (r == null) continue;
                var worn = r.sharedMaterials;
                for (int i = 0; i < worn.Length; i++)
                    if (worn[i] != null && originals.TryGetValue(worn[i], out var was)) worn[i] = was;
                r.sharedMaterials = worn;
            }
            repainted.Clear();
        }
    }
}
