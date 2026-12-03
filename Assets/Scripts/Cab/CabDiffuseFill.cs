using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // Smooth diffuse irradiance approximation; not baked or ray-traced GI.
    public sealed class CabDiffuseFill : MonoBehaviour
    {
        [SerializeField] Renderer[] receivers;
        CabInteriorLighting lighting;
        MaterialPropertyBlock block;
        readonly SphericalHarmonicsL2[] sample = new SphericalHarmonicsL2[1];
        int previous = int.MinValue;
        LightProbeUsage[] originalUsage;
        [SerializeField, Range(.5f, 6f)] float saloonLampFill = 1.5f;   // multiplier on the lamp-driven ambient in the saloon (seat backs between rows only see this)
        public float SaloonLampFill { get => saloonLampFill; set { saloonLampFill = value; previous = int.MinValue; } }
        public void Configure(Renderer[] surfaces) { receivers = surfaces; }
        public void AddReceivers(Renderer[] extra) { var l = new System.Collections.Generic.List<Renderer>(receivers ?? new Renderer[0]); l.AddRange(extra); receivers = l.ToArray(); originalUsage = null; previous = int.MinValue; }
        public Renderer[] Receivers => receivers;
        public Renderer[] CellReceivers => cellReceivers;
        // Washroom cell: a small room lit by one ceiling lamp. Its surfaces get an even, non-directional lift whenever that lamp is on,
        // so the walls read as evenly lit instead of showing the spot's falloff as scallops.
        [SerializeField] Renderer[] cellReceivers;
        [SerializeField] Light cellLight;
        [SerializeField, Range(0f, 4f)] float cellFill = 1.3f;
        public void ConfigureCell(Renderer[] surfaces, Light lamp, float fill) { cellReceivers = surfaces; cellLight = lamp; cellFill = fill; previous = int.MinValue; }
        void OnEnable() { previous = int.MinValue; }
        void LateUpdate() { Refresh(); }
        static int Q(Color c) => Mathf.RoundToInt(c.r * 32f) * 1089 + Mathf.RoundToInt(c.g * 32f) * 33 + Mathf.RoundToInt(c.b * 32f);   // quantised so a drifting time of day does not rebuild every frame
        public void Refresh()
        {
            if (!isActiveAndEnabled || receivers == null) return;
            lighting ??= GetComponent<CabInteriorLighting>();
            if (lighting == null) return;
            int signature = Q(RenderSettings.ambientSkyColor) ^ (Q(RenderSettings.ambientEquatorColor) * 7);
            var env = CabDaylightEnvironment.Current;
            var skylight = env != null ? env.InteriorSkylight : Color.black;
            signature ^= Q(skylight) * 13;
            if (cellLight != null) signature ^= cellLight.isActiveAndEnabled ? 0x5bd1e995 : 0;
            unchecked { foreach (var f in lighting.Fixtures) signature = signature * 31 + (f.light != null && f.light.isActiveAndEnabled ? f.light.intensity.GetHashCode() : 0); }
            if (signature == previous) return;
            previous = signature; block ??= new MaterialPropertyBlock();
            RefreshCell(block);
            if(originalUsage==null) { originalUsage=new LightProbeUsage[receivers.Length]; for(int i=0;i<receivers.Length;i++) if(receivers[i]!=null)originalUsage[i]=receivers[i].lightProbeUsage; }
            foreach (var surface in receivers)
            {
                if (surface == null) continue;
                if (surface.name.StartsWith("Saloon_Vault_") && surface.sharedMaterial != null && !surface.sharedMaterial.IsKeywordEnabled("_EMISSION")) surface.sharedMaterial.EnableKeyword("_EMISSION");   // the lining's emission floor keeps the vault cream; the keyword does not survive asset import
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(RenderSettings.ambientEquatorColor);
                sh.AddDirectionalLight(Vector3.up, RenderSettings.ambientSkyColor, .35f);
                // Skylight through the windows: soft from both sides plus a little from above, so ceilings, seat backs and walls read as
                // daylit rather than dark. Window position in the vehicle frame decides nothing here: the saloon is long and evenly glazed.
                sh.AddAmbientLight(skylight * .45f);
                sh.AddDirectionalLight(Vector3.right, skylight, .28f);
                sh.AddDirectionalLight(Vector3.left, skylight, .28f);
                sh.AddDirectionalLight(Vector3.down, skylight * .6f, .08f);   // floor bounce lifts ceilings and undersides
                // Receiver and lamp positions must share the vehicle frame: the
                // rail-motion review can translate and rotate the complete car.
                var center = transform.InverseTransformPoint(surface.transform.TransformPoint(surface.localBounds.center));
                foreach (var f in lighting.Fixtures)
                {
                    if (f.light == null || f.bounce == null || !f.light.isActiveAndEnabled) continue;
                    bool passenger = f.circuit == InteriorLightCircuit.PassengerFront || f.circuit == InteriorLightCircuit.PassengerRear;
                    // Partition separates cab/passenger energy; no inverse-square point hot spots.
                    var fixturePosition = transform.InverseTransformPoint(f.light.transform.position);
                    if ((center.z > 2.05f) != passenger) continue;
                    float dz = center.z - fixturePosition.z;
                    float weight = Mathf.Exp(-dz * dz / (passenger ? 5.0f : 1.8f));
                    float energy = weight * (passenger ? saloonLampFill : .7f);
                    sh.AddAmbientLight(CabLightPalette.Effective(f.light) * energy * .50f);
                    sh.AddDirectionalLight(Vector3.up, CabLightPalette.Effective(f.light), energy * .14f);
                    sh.AddDirectionalLight(Vector3.down, new Color(1,.95f,.86f), energy * .03f);
                }
                if (surface.name.StartsWith("Saloon_Vault_")) sh.AddAmbientLight(new Color(.34f, .31f, .26f));   // the vault lining only gets grazing beams; this keeps it the same cream as the walls
                sample[0] = sh;
                surface.lightProbeUsage = LightProbeUsage.CustomProvided;
                surface.GetPropertyBlock(block); block.CopySHCoefficientArraysFrom(sample); surface.SetPropertyBlock(block);
            }
        }
        void RefreshCell(MaterialPropertyBlock b)
        {
            if (cellReceivers == null || cellLight == null) return;
            bool on = cellLight.isActiveAndEnabled;
            var env = CabDaylightEnvironment.Current; var skylight = env != null ? env.InteriorSkylight : Color.black;
            foreach (var surface in cellReceivers)
            {
                if (surface == null) continue;
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(RenderSettings.ambientEquatorColor);
                sh.AddDirectionalLight(Vector3.up, RenderSettings.ambientSkyColor, .35f);
                sh.AddAmbientLight(skylight * .25f);
                if (on)
                {
                    float e = cellFill;
                    sh.AddAmbientLight(CabLightPalette.Effective(cellLight) * e * .50f);
                    sh.AddDirectionalLight(Vector3.up, CabLightPalette.Effective(cellLight), e * .34f);   // light comes from the ceiling lamp: mostly from above
                    sh.AddDirectionalLight(Vector3.down, new Color(1, .95f, .86f), e * .08f);   // only a little floor bounce (a strong one made the light look like it rose from the ground)
                }
                sample[0] = sh;
                surface.lightProbeUsage = LightProbeUsage.CustomProvided;
                surface.GetPropertyBlock(b); b.CopySHCoefficientArraysFrom(sample); surface.SetPropertyBlock(b);
            }
        }
        void OnDisable()
        {
            if (receivers == null) return;
            for(int i=0;i<receivers.Length;i++)if(receivers[i]!=null&&originalUsage!=null)receivers[i].lightProbeUsage=originalUsage[i];
        }
    }
}
