using UnityEngine;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    // Per-seat gooseneck reading lamps: each lamp is a small emissive head plus a narrow spot that lights only its own seat.
    // They follow the saloon light mode (faint at normal night, dim in Sleep, full in Reading, off in Emergency / day); a lamp can also be switched
    // on or off by hand through its hologram card, which holds until the light mode changes.
    public sealed class SaloonReadingLights : MonoBehaviour
    {
        public Light[] spots; public Renderer[] discs; public Renderer[] leds; public CabInteriorLighting lighting;   // leds: the small indicator dot on each lamp's own button, same index as spots
        public float spotIntensity = 4.5f; public Color emission = new Color(5f, 4.1f, 2.7f);
        [SerializeField] byte[] manual;      // per lamp: 0 follow mode, 1 forced off, 2 forced on
        MaterialPropertyBlock block; float cur = -1; int version, seenVersion = -1; SaloonLightMode lastMode; bool haveMode;

        static readonly Color Warm = new Color(1f, .82f, .60f);

        float Target()
        {
            if (lighting == null) return 0;
            if (!lighting.PassengerZoneOn(0) && !lighting.PassengerZoneOn(1)) return 0;
            switch (lighting.SaloonMode)
            {
                case SaloonLightMode.Reading: return 1f;
                                case SaloonLightMode.Sleep: return .12f;   // night step: faint reading glow
                case SaloonLightMode.Emergency: return 0f;
                default: return 0f;   // normal night: lamps stay off until a passenger (or the Reading mode) turns them on
            }
        }

        public void Toggle(int i)
        {
            if (spots == null || i < 0 || i >= spots.Length) return;
            if (manual == null || manual.Length != spots.Length) manual = new byte[spots.Length];
            bool lit = spots[i] != null && spots[i].enabled && spots[i].intensity > .05f;
            manual[i] = (byte)(lit ? 1 : 2); version++;
        }

        // R in the saloon: master switch for every reading lamp
        void Update()
        {
            var kb = InteractPanel.ExternalShown ? null : UnityEngine.InputSystem.Keyboard.current;      // the tablet is up over the world: its keys are not the saloon's
            if (kb != null && kb.rKey.wasPressedThisFrame && CabInteriorLighting.PlayerEnd() == 0 && spots != null)
            {
                CabHands.Flick();
                if (manual == null || manual.Length != spots.Length) manual = new byte[spots.Length];
                bool anyOn = false; foreach (var l in spots) if (l != null && l.enabled && l.intensity > .05f) { anyOn = true; break; }
                for (int i = 0; i < manual.Length; i++) manual[i] = (byte)(anyOn ? 1 : 2);
                version++;
            }
        }
        void LateUpdate() { Refresh(); }

        public void Refresh()
        {
            if (lighting == null) lighting = FindAnyObjectByType<CabInteriorLighting>();
            if (lighting != null && (!haveMode || lighting.SaloonMode != lastMode)) { lastMode = lighting.SaloonMode; haveMode = true; if (manual != null) System.Array.Clear(manual, 0, manual.Length); version++; }
            float t = Target(); if (Mathf.Approximately(t, cur) && version == seenVersion) return;
            cur = t; seenVersion = version;
            if (block == null) block = new MaterialPropertyBlock();
            if (discs != null && discs.Length > 0 && discs[0] != null && discs[0].sharedMaterial != null) discs[0].sharedMaterial.EnableKeyword("_EMISSION");   // property-block emission is ignored without the keyword
            int n = spots != null ? spots.Length : 0;
            for (int i = 0; i < n; i++)
            {
                float ti = manual != null && i < manual.Length && manual[i] == 1 ? 0f : manual != null && i < manual.Length && manual[i] == 2 ? 1f : t;
                var l = spots[i];
                if (l != null)
                {
                    // a warm, soft-edged pool on the seat: clearly seen arriving, without burning out the cloth or the wall
                    l.intensity = spotIntensity * 1.7f * ti; l.color = Warm; l.range = Mathf.Max(l.range, 2.4f); l.spotAngle = Mathf.Max(l.spotAngle, 68f); l.innerSpotAngle = 22f; l.enabled = ti > .01f;
                }
                if (discs != null && i < discs.Length && discs[i] != null) { var r = discs[i]; r.GetPropertyBlock(block); block.SetColor("_EmissionColor", emission * .55f * ti); r.SetPropertyBlock(block); }
                if (leds != null && i < leds.Length && leds[i] != null) { var r = leds[i]; r.GetPropertyBlock(block); block.SetColor("_EmissionColor", emission * .35f * ti); r.SetPropertyBlock(block); }
            }
        }
    }
}
