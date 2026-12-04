using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // One place for the saloon's colour temperature. Change Kelvin here and rebuild (AtoLightReview.Rebuild) and every saloon, washroom and reading light follows.
    // Lights use Light.colorTemperature (Project Settings > Graphics > Lights Use Color Temperature is on); emissive materials cannot use a CCT, so they get the matching RGB.
    public static class CabLightPalette
    {
        public const float Kelvin = 3800f;        // all saloon luminaires, washroom, reading lights
        public const float WarmKelvin = 3100f;    // deliberate exception: far-end accent, warmer and dimmer
        public static readonly Color Emission = new Color(255f / 255f, 204f / 255f, 153f / 255f);   // emissive surfaces at 3800 K

        public static void Apply(Light l, float kelvin = Kelvin)
        {
            if (l == null) return;
            l.useColorTemperature = true; l.colorTemperature = kelvin; l.color = Color.white;
        }

        // Colour a light actually emits (runtime scripts that tint things from a light's colour must use this, not Light.color).
        public static Color Effective(Light l)
        {
            if (l == null) return Color.white;
            return l.useColorTemperature ? l.color * Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature) : l.color;
        }

        // Emissive-surface tint for a fixture: the hand-set RGB for CCT lights, the light's own colour otherwise.
        // A 3800 K light carries less blue/green than the old near-white tints, so the same intensity reads darker: compensate once here.
        public const float LuminanceComp = 1.0f;
        public static float Comp(Light l) => l != null && l.useColorTemperature ? LuminanceComp : 1f;

        public static Color EmissionTint(Light l) => l != null && l.useColorTemperature ? Emission : (l != null ? l.color : Color.white);
    }
}
