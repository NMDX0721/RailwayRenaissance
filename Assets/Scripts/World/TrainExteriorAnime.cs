using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 车外壳套站区同款室外新海诚画风（RailwayRenaissance/AnimeStation）。车内仍归列车自己的 AnimeInterior 管。
    /// 车壳内外是同一批网格，所以按视点切换：镜头在车里时还原，在车外时套上。
    /// 只在运行时给车外部件换材质副本，不改项目材质，也不改列车侧代码。开关与站区共用 "StationAnime"。
    /// </summary>
    public sealed class TrainExteriorAnime : MonoBehaviour
    {
        static readonly string[] Cars = { "CabInterior_Blockout", "Car2_Intermediate", "Car3_Tail" };
        // 车内专用材质：即使位置贴着车壳也不动
        static readonly string[] IndoorHints = { "Passenger", "Interior_Blockout", "Interior_Ceiling", "Toilet", "End_" };
        // 车壳外皮：合并网格横跨整节车，中心落在车内，只能按材质名认
        static readonly string[] ShellHints = { "_Exterior", "NF5_Red_Stripe", "Body_Painted", "Roof_", "Livery_", "Dest_Bezel", "Rain_Gutter" };

        Shader shader;
        readonly Dictionary<Material, Material> copies = new(), originals = new();
        readonly List<(Transform car, float from, float to)> spans = new();
        int frames;
        float again = -1f;
        bool carStyle;

        public bool Applied { get; private set; }
        public int Repainted => copies.Count;

        // 车内画风开关一变，先在它的 LateUpdate 之前把它的材质还回去，免得两边记混
        void Update()
        {
            if (carStyle == AnimeInterior.On) return;
            carStyle = AnimeInterior.On;
            Restore();
        }

        void LateUpdate()
        {
            if (!WufengAnimeInterior.On) { Restore(); return; }
            if (frames < 5) { frames++; return; }       // 等运行时生成的车身部件和车内画风就位
            var cam = Camera.main;
            if (cam != null) Follow(cam.transform.position);
        }

        /// <summary>按视点决定车壳穿哪身：车里还原，车外套室外画风。</summary>
        public void Follow(Vector3 eye)
        {
            if (Inside(eye)) { Restore(); return; }
            if (!Applied) { ApplyNow(); again = Time.unscaledTime + 3f; }
            else if (again >= 0f && Time.unscaledTime >= again) { again = -1f; ApplyNow(); }
        }

        public bool Inside(Vector3 eye)
        {
            if (spans.Count == 0) Measure();
            foreach (var (car, from, to) in spans)
            {
                if (car == null) continue;
                var p = car.InverseTransformPoint(eye);
                if (Mathf.Abs(p.x) < 1.42f && p.y > -.1f && p.y < 2.5f && p.z > from && p.z < to) return true;
            }
            return false;
        }

        void Measure()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (Array.IndexOf(Cars, root.name) < 0) continue;
                float from = float.MaxValue, to = float.MinValue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    float z = root.transform.InverseTransformPoint(r.bounds.center).z;
                    from = Mathf.Min(from, z); to = Mathf.Max(to, z);
                }
                if (to > from) spans.Add((root.transform, from, to));
            }
        }

        void OnDestroy()
        {
            Restore();
            foreach (var c in copies.Values) if (c != null) Destroy(c);
            copies.Clear();
            originals.Clear();
        }

        public void ApplyNow()
        {
            if (!WufengAnimeInterior.On) return;
            if (shader == null) shader = Resources.Load<Shader>("Shaders/AnimeStation");
            if (shader == null || !shader.isSupported) return;

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (Array.IndexOf(Cars, root.name) < 0) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var at = root.transform.InverseTransformPoint(r.bounds.center);
                    bool outside = Mathf.Abs(at.x) >= 1.36f || at.y <= -.02f || at.y >= 2.42f;
                    var size = r.bounds.size;
                    bool large = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > .45f;
                    var worn = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < worn.Length; i++)
                    {
                        var m = worn[i];
                        if (m == null || m.shader == null) continue;
                        // 车内画风可能先给外皮网格换过装，连它的副本一起认，还原时原样还回
                        if (m.shader.name != "Universal Render Pipeline/Lit" && m.shader.name != "RailwayRenaissance/AnimeInterior") continue;
                        if (m.renderQueue >= (int)RenderQueue.Transparent || m.IsKeywordEnabled("_EMISSION")) continue;
                        if (Has(IndoorHints, m.name)) continue;
                        if (!outside && !(large && Has(ShellHints, m.name))) continue;
                        if (!copies.TryGetValue(m, out var copy))
                        {
                            copy = new Material(m) { name = m.name + " (anime exterior)" };
                            int queue = copy.renderQueue;
                            copy.shader = shader;
                            copy.renderQueue = queue;
                            copies[m] = copy;
                            originals[copy] = m;
                        }
                        worn[i] = copy;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = worn;
                }
            }
            Applied = true;
        }

        static bool Has(string[] hints, string name) => Array.Exists(hints, h => name.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0);

        public void Restore()
        {
            if (!Applied) return;
            Applied = false;
            again = -1f;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var worn = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < worn.Length; i++)
                    if (worn[i] != null && originals.TryGetValue(worn[i], out var was)) { worn[i] = was; changed = true; }
                if (changed) r.sharedMaterials = worn;
            }
        }
    }
}
