using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // The painted, Makoto Shinkai look inside the train, and only there: the sky, the line side and the outside of the cars are left
    // exactly as they are. While the game runs the interior renderers wear copies of their materials with the AnimeInterior shader,
    // and take the originals back when the switch (time-and-weather panel) is off. A project material is never itself changed: the
    // editor writes changed assets to disk when it closes.
    public sealed class AnimeInterior : MonoBehaviour
    {
        const string Key = "AnimeInterior";
        public static bool On
        {
            get => PlayerPrefs.GetInt(Key, 1) != 0;
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static AnimeInterior Current { get; private set; }
        public bool Applied { get; private set; }
        public int Repainted => copies.Count;

        Shader toon;
        readonly Dictionary<Material, Material> copies = new(), originals = new();
        int frames; float again = -1f;
        Transform car; Texture2D panes; float sill = 1f, head = 1.85f, wall = 1.32f;
        public int Panes { get; private set; }
        public Vector4 Beams { get; private set; }      // sun across the car, daylight, beam strength, sill height

        void Awake() => Current = this;
        void OnDestroy() { Take(); if (Current == this) Current = null; foreach (var m in copies.Values) Destroy(m); if (panes != null) Destroy(panes); }

        void LateUpdate()
        {
            if (!On) { if (Applied) Take(); return; }
            if (++frames < 4) return;               // after the fittings have built their parts
            if (!Applied) { Put(); again = Time.unscaledTime + 3f; }
            else if (again >= 0f && Time.unscaledTime >= again) { again = -1f; Put(); }
            if (Applied) Sunbeams();
        }

        // The slanting light follows the real sun's side, colour and strength, but always comes in low, as in the paintings. It fades
        // out while the sun is ahead or behind, so it never jumps from one side to the other.
        void Sunbeams()
        {
            if (car == null) return;
            var sun = RenderSettings.sun;
            if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type == LightType.Directional) { sun = l; break; }
            float across = sun != null && sun.isActiveAndEnabled ? Vector3.Dot(-sun.transform.forward, car.right) : 0f;
            float day = sun != null ? Mathf.Clamp01(sun.color.linear.grayscale * sun.intensity) * Mathf.Clamp01(-sun.transform.forward.y * 4f) : 0f;
            Shader.SetGlobalMatrix("_AnimeCar", car.worldToLocalMatrix);
            // the blue of the shade is a daytime thing: after dark it is held back, or the whole car turns ink blue
            Shader.SetGlobalVector("_AnimeInteriorShade", Vector4.Lerp(new Vector4(.78f, .84f, 1.20f, 1.65f), new Vector4(.50f, .72f, 1.52f, 1.65f), day));
            Shader.SetGlobalVector("_AnimeInteriorTone", new Vector4(.2f, 1.34f, Mathf.Lerp(.35f, 1.4f, day), .3f));
            Shader.SetGlobalVector("_AnimeBeam", new Vector4(across >= 0f ? 1f : -1f, sill, head, wall));
            Color tint = sun != null ? Color.Lerp(new Color(1f, .72f, .40f), sun.color.linear, .25f) : Color.black;
            float strength = day * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, .3f, Mathf.Abs(across)));
            Shader.SetGlobalColor("_AnimeBeamColor", new Color(tint.r, tint.g, tint.b, strength).gamma);
            Beams = new Vector4(across, day, strength, sill);
        }

        // where the side panes are, drawn once along the length of the train
        void FindWindows()
        {
            const int Texels = 1024; const float Length = 64f;
            var row = new Color32[Texels * 2]; var sills = new List<float>(); var heads = new List<float>(); var walls = new List<float>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var m = r.sharedMaterial;
                if (m == null || m.renderQueue < (int)RenderQueue.Transparent || m.name.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var b = r.localBounds; Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    var p = car.InverseTransformPoint(r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                }
                var size = max - min; var mid = (max + min) * .5f;
                if (size.x > .25f || Mathf.Abs(mid.x) < 1.15f || Mathf.Abs(mid.x) > 1.6f || mid.y < 1f || mid.y > 2f || size.y < .35f || size.z < .35f || size.z > 3f) continue;
                sills.Add(min.y); heads.Add(max.y); walls.Add(Mathf.Abs(mid.x));
                int from = Mathf.Max(0, Mathf.CeilToInt(min.z / Length * Texels)), to = Mathf.Min(Texels - 1, Mathf.FloorToInt(max.z / Length * Texels));
                for (int i = from; i <= to; i++) row[(mid.x > 0f ? Texels : 0) + i] = new Color32(255, 255, 255, 255);
            }
            Panes = walls.Count;
            if (panes == null) panes = new Texture2D(Texels, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            panes.SetPixels32(row); panes.Apply();
            if (walls.Count > 0)
            {
                sills.Sort(); heads.Sort(); walls.Sort();
                sill = sills[sills.Count / 2]; head = heads[heads.Count / 2]; wall = walls[walls.Count / 2];
            }
            Shader.SetGlobalTexture("_AnimeWindows", panes);
        }

        void Put()
        {
            if (toon == null) toon = Resources.Load<Shader>("Shaders/AnimeInterior");
            var motion = FindAnyObjectByType<CabRailMotion>();
            if (toon == null || !toon.isSupported || motion == null) return;
            // how far the tones gather into steps, saturation, blue held in the shade, grain kept
            Shader.SetGlobalVector("_AnimeInteriorTone", new Vector4(.2f, 1.34f, 1.4f, .3f));
            Shader.SetGlobalVector("_AnimeInteriorShade", new Vector4(.50f, .72f, 1.52f, 1.65f));      // colour of the shade, how far it is opened
            Shader.SetGlobalVector("_AnimeInteriorSun", new Vector4(1.18f, 1.02f, .82f, 1.5f));       // colour of lit surfaces, how much the sun is raised
            var frame = car = motion.Vehicle;
            FindWindows();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "CabInterior_Blockout" && root.name != "Car2_Intermediate" && root.name != "Car3_Tail") continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // within the body shell, in the frame of the car it belongs to
                    var at = r.bounds.center;
                    var local = root.name == "CabInterior_Blockout" ? frame.InverseTransformPoint(at) : root.transform.InverseTransformPoint(at);
                    if (Mathf.Abs(local.x) >= 1.36f || local.y <= -.02f || local.y >= 2.42f) continue;
                    var worn = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < worn.Length; i++)
                    {
                        var m = worn[i];
                        if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit" || m.renderQueue >= (int)RenderQueue.Transparent) continue;
                        if (!copies.TryGetValue(m, out var copy)) { copies[m] = copy = new Material(m) { name = m.name + " (anime)" }; originals[copy] = m; Dress(copy); }
                        worn[i] = copy; changed = true;
                    }
                    if (changed) r.sharedMaterials = worn;
                }
            }
            Applied = true;
        }

        // cloth, carpet and timber carry their grain in the texture: painted surfaces do not
        static readonly string[] Grainy = { "Woven", "Fabric", "Carpet", "Cloth", "Leather", "Wood", "Floor", "Vinyl", "Seat" };
        void Dress(Material m)
        {
            int queue = m.renderQueue; var name = m.name; m.shader = toon; m.renderQueue = queue;
            m.SetFloat("_AnimeSoft", System.Array.Exists(Grainy, g => name.IndexOf(g, System.StringComparison.OrdinalIgnoreCase) >= 0) ? 1.4f : 0f);
        }

        void Take()
        {
            if (!Applied) return;
            Applied = false; again = -1f;
            // by what is worn now, so that parts built later from a copy go back too
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var worn = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < worn.Length; i++) if (worn[i] != null && originals.TryGetValue(worn[i], out var was)) { worn[i] = was; changed = true; }
                if (changed) r.sharedMaterials = worn;
            }
        }
    }
}
