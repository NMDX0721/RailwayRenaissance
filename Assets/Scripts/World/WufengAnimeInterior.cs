using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰站区的新海诚画风：室外用 RailwayRenaissance/AnimeStation（天空补光、地面反光、金色日照），
    /// 名为 Interior 的室内部分只读复用列车同款 RailwayRenaissance/AnimeInterior。
    /// 仅在运行时替换材质实例副本，绝不修改磁盘上的共享材质资产，也不修改列车侧 Cab 代码。
    /// 开关独立于“车内新海诚画风”：PlayerPrefs "StationAnime"（默认开）。
    /// </summary>
    public sealed class WufengAnimeInterior : MonoBehaviour
    {
        public enum Style { Outdoor, TrainEverywhere }

        /// <summary>TrainEverywhere 只供对照出图用。</summary>
        public static Style Current = Style.Outdoor;

        public static bool On
        {
            get => PlayerPrefs.GetInt("StationAnime", 1) != 0;
            set { PlayerPrefs.SetInt("StationAnime", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        static readonly string[] GrainyHints = { "Timber", "Wood", "Plaster", "Terracotta", "Brick", "Cloth", "Floor", "Seat" };

        Shader trainShader, stationShader;
        readonly Dictionary<(Material, Shader), Material> copies = new();
        readonly Dictionary<Material, Material> originals = new();
        bool applied;

        // 上级已经挂了同一组件时，由上级统一处理
        bool Covered => transform.parent != null && transform.parent.GetComponentInParent<WufengAnimeInterior>() != null;

        void Start()
        {
            ApplyIfReady();
        }

        void LateUpdate()
        {
            if (!On)
            {
                if (applied) Restore();
                return;
            }
            if (!applied) ApplyIfReady();
            if (applied) UpdateLightingGlobals();
        }

        void OnDestroy()
        {
            Restore();
            foreach (var c in copies.Values)
            {
                if (c != null) Destroy(c);
            }
            copies.Clear();
            originals.Clear();
        }

        public void ApplyIfReady()
        {
            if (applied || !On || Covered) return;
            if (trainShader == null) trainShader = Resources.Load<Shader>("Shaders/AnimeInterior");
            if (stationShader == null) stationShader = Resources.Load<Shader>("Shaders/AnimeStation");
            if (trainShader == null || !trainShader.isSupported) return;

            UpdateLightingGlobals();

            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                bool outdoor = Current == Style.Outdoor && stationShader != null && stationShader.isSupported && !Indoors(mr.transform);
                Shader shader = outdoor ? stationShader : trainShader;
                // 仅替换不透明 Lit 材质（避开透明玻璃与发光灯球）
                var mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null) continue;
                    if (m.shader.name != "Universal Render Pipeline/Lit") continue;
                    if (m.renderQueue >= (int)RenderQueue.Transparent) continue;
                    // 发光材质保持原样；站房窗玻璃例外：室外画风下白天映天空、入夜仍亮灯
                    bool pane = outdoor && m.name.IndexOf("ExtGlass", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (m.IsKeywordEnabled("_EMISSION") && !pane) continue;

                    if (!copies.TryGetValue((m, shader), out Material copy))
                    {
                        copy = new Material(m) { name = m.name + " (StationAnime)" };
                        int q = copy.renderQueue;
                        copy.shader = shader;
                        copy.renderQueue = q;
                        bool grainy = Array.Exists(GrainyHints, h => m.name.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0);
                        copy.SetFloat("_AnimeSoft", grainy ? 1.35f : 0.15f);
                        if (pane) copy.SetFloat("_AnimeGlass", 1f);
                        if (outdoor) copy.SetFloat("_WorldTone", 1f);   // 与地面、植被同一套阳光和阴影
                        copies[(m, shader)] = copy;
                        originals[copy] = m;
                    }
                    mats[i] = copy;
                    changed = true;
                }
                if (changed) mr.sharedMaterials = mats;
            }
            applied = true;
        }

        bool Indoors(Transform t)
        {
            for (; t != null && t != transform; t = t.parent)
                if (t.name == "Interior") return true;
            return false;
        }

        void UpdateLightingGlobals()
        {
            var sun = RenderSettings.sun;
            float day = sun != null && sun.isActiveAndEnabled
                ? Mathf.Clamp01(sun.color.linear.grayscale * sun.intensity) * Mathf.Clamp01(-sun.transform.forward.y * 4f)
                : 0.4f;

            Shader.SetGlobalFloat("_AnimeStationDay", day);

            // 当列车自身开启 AnimeInterior 时会主动接管 _AnimeInterior*；若列车未启用则由站房兜底设置同款全局参数
            if (AnimeInterior.Current == null || !AnimeInterior.Current.Applied)
            {
                Shader.SetGlobalVector("_AnimeInteriorTone", new Vector4(0.20f, 1.30f, Mathf.Lerp(0.45f, 1.35f, day), 0.30f));
                Shader.SetGlobalVector("_AnimeInteriorShade", Vector4.Lerp(
                    new Vector4(0.80f, 0.85f, 1.18f, 1.60f),
                    new Vector4(0.56f, 0.75f, 1.46f, 1.60f),
                    day));
                Shader.SetGlobalVector("_AnimeInteriorSun", new Vector4(1.16f, 1.02f, 0.84f, 1.45f));
            }
        }

        public void Restore()
        {
            if (!applied) return;
            applied = false;
            foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && originals.TryGetValue(mats[i], out Material orig))
                    {
                        mats[i] = orig;
                        changed = true;
                    }
                }
                if (changed) mr.sharedMaterials = mats;
            }
        }
    }
}
