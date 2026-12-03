using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The livery sakura glow: faint by day, bright at night (driven by CabDaylightEnvironment.NightFactor). Collects every renderer in the scene that uses a Livery_Sakura material
    // (car 1, 2 and 3) and sets their emission through a property block.
    public sealed class SakuraGlow : MonoBehaviour
    {
        [SerializeField] float dayGlow = .35f, nightGlow = 1.6f;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Color> baseColors = new List<Color>();
        MaterialPropertyBlock block;
        float last = -1f, nextScan;

        void Start() { Scan(); }
        public void Rescan() => Scan();

        void Scan()
        {
            renderers.Clear(); baseColors.Clear(); last = -1f;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                var m = r.sharedMaterial; if (m == null || !(m.name.StartsWith("Livery_Sakura") || m.name == "Livery_Branch")) continue;
                renderers.Add(r); baseColors.Add(m.GetColor("_BaseColor"));
            }
        }

        void Update()
        {
            var env = CabDaylightEnvironment.Current;
            float night = env != null ? env.NightFactor : 0f;
            if (Mathf.Abs(night - last) < .02f) return;
            last = night;
            if (block == null) block = new MaterialPropertyBlock();
            float k = Mathf.Lerp(dayGlow, nightGlow, night);
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(block);
                block.SetColor("_EmissionColor", baseColors[i] * k);
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
