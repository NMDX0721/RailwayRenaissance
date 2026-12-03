using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Ambient light in the air-conditioning outlet slits above the luggage shelves: a soft warm glow that stays on whenever the saloon lights are on (not in emergency).
    // Collects every "Vent_Ambient_Glow" renderer of every car.
    public sealed class SaloonAmbientGlow : MonoBehaviour
    {
        [SerializeField] Color color = new Color(1f, .42f, .16f); [SerializeField] float strength = .22f;
        readonly List<Renderer> renderers = new List<Renderer>(); MaterialPropertyBlock block; CabInteriorLighting lighting; float last = -1;
        void Start() { Scan(); }
        void Scan() { renderers.Clear(); last = -1; foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include)) if (r.name == "Vent_Ambient_Glow") renderers.Add(r); lighting = FindAnyObjectByType<CabInteriorLighting>(); }
        public void Refresh() { if (renderers.Count == 0) Scan(); last = -1; Update(); }
        void Update()
        {
            if (lighting == null) return;
            bool on = lighting.MainPower && (lighting.PassengerZoneOn(0) || lighting.PassengerZoneOn(1)) && lighting.SaloonMode != SaloonLightMode.Emergency;
            float k = on ? lighting.SaloonBrightness : 0f; if (Mathf.Abs(k - last) < .01f) return; last = k;
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in renderers) { if (r == null) continue; r.GetPropertyBlock(block); block.SetColor("_EmissionColor", color * strength * k); r.SetPropertyBlock(block); }
        }
    }
}
