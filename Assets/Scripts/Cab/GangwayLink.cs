using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // Connection between two car ends: a bellows tunnel made of pleat rings that follows a curve between the two door frames, so it bends and stretches
    // with the relative motion of the cars, plus a two-part tread plate and the octagonal bridge plate in the middle.
    // End frames: position = floor centre of the door opening, forward = out of the car toward the other car (so the two forwards face each other).
    [ExecuteAlways]
    public sealed class GangwayLink : MonoBehaviour
    {
        public Transform endA, endB;
        public Transform[] rings;
        public Transform treadA, treadB, octagon;
        public float pitch = .10f;
        public float treadOverlap = .14f;
        public Renderer[] shaded;                 // bellows rings: lit with spherical-harmonics ambient set here, so the pleats read in the dark gap without any scene light
        public float lampFill = 1.2f;
        public Renderer[] glow;                   // thin wormhole-light shells just inside each ring (GangwayWormhole.shader), driven by GangwayWormholeFX
        public float glowIdle = 0f, glowLevel, glowPhase;   // idle 0: the bellows is a plain fabric bellows until GangwayWormholeFX pulses it
        MaterialPropertyBlock glowBlock;
        public Renderer lampDisc;                 // the visible downlight disc, switched with the lamp
        public Light lamp;                        // warm lamp in the gap: follows the passenger lights, so the tunnel and the door leaves are not left to ambient alone
        MaterialPropertyBlock block; readonly SphericalHarmonicsL2[] sample = new SphericalHarmonicsL2[1];
        CabInteriorLighting lighting;


        void LateUpdate() { Pose(); }

        void Shade()
        {
            if (shaded == null || shaded.Length == 0 || endA == null) return;
            if (lighting == null) lighting = FindAnyObjectByType<CabInteriorLighting>();
            bool lit = false;
            if (lighting != null) foreach (var f in lighting.Fixtures) if (f.light != null && f.light.isActiveAndEnabled && (f.circuit == InteriorLightCircuit.PassengerFront || f.circuit == InteriorLightCircuit.PassengerRear)) { lit = true; break; }
            if (lamp != null) lamp.enabled = lit; if (lampDisc != null) lampDisc.enabled = lit;
            float dim = Mathf.Lerp(1f, .08f, glowLevel);   // the warm car light gives way to the wormhole light as the camera nears the gap
            var warm = dim * (lit ? new Color(1f, .86f, .62f) * lampFill : new Color(1f, .86f, .62f) * .35f) * 1.1f;   // gap is never fully dark: it sits between two lit saloons
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(dim * new Color(.34f, .32f, .30f) + RenderSettings.ambientEquatorColor * .8f + warm * .22f);
            sh.AddDirectionalLight(Vector3.up, warm, .30f);
            // light spilling out of the two door openings along the link axis: pleat flanks facing one car are lit, the ones facing away fall off
            var axis = (endB != null ? (endB.position - endA.position) : endA.forward).normalized;
            sh.AddDirectionalLight(-axis, warm, .55f);
            sh.AddDirectionalLight(axis, warm, .40f);
            sh.AddDirectionalLight(Vector3.right, warm, .38f);     // the tunnel side walls face +-x: without these they only got ambient and read as one black slab
            sh.AddDirectionalLight(Vector3.left, warm, .38f);
            sh.AddDirectionalLight(Vector3.down, warm, .12f);
            sample[0] = sh; block ??= new MaterialPropertyBlock();
            foreach (var r in shaded) { if (r == null) continue; r.lightProbeUsage = LightProbeUsage.CustomProvided; r.GetPropertyBlock(block); block.CopySHCoefficientArraysFrom(sample); r.SetPropertyBlock(block); }
        }

        public void Pose()
        {
            if (endA == null || endB == null || rings == null || rings.Length == 0) return;
            Vector3 pA = endA.position, pB = endB.position;
            float dist = Mathf.Max(.05f, Vector3.Distance(pA, pB));
            Vector3 tA = endA.forward * dist, tB = -endB.forward * dist;             // heading at the start, heading on arrival
            Vector3 P(float s) { float s2 = s * s, s3 = s2 * s; return (2 * s3 - 3 * s2 + 1) * pA + (s3 - 2 * s2 + s) * tA + (-2 * s3 + 3 * s2) * pB + (s3 - s2) * tB; }
            Vector3 D(float s) { float s2 = s * s; return (6 * s2 - 6 * s) * pA + (3 * s2 - 4 * s + 1) * tA + (-6 * s2 + 6 * s) * pB + (3 * s2 - 2 * s) * tB; }
            Quaternion Rot(float s)
            {
                Vector3 f = D(s); if (f.sqrMagnitude < 1e-6f) f = endA.forward;
                Vector3 up = Vector3.Slerp(endA.up, endB.up, s);
                return Quaternion.LookRotation(f.normalized, up);
            }
            int n = Mathf.Clamp(Mathf.RoundToInt(dist / pitch), 1, rings.Length);
            float ringLen = dist / n;
            for (int i = 0; i < rings.Length; i++)
            {
                var r = rings[i]; if (r == null) continue;
                bool on = i < n; if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
                if (!on) continue;
                float s = (float)i / n;
                r.SetPositionAndRotation(P(s), Rot(s));
                r.localScale = new Vector3(1f, 1f, ringLen / pitch);
                if (glow != null && i < glow.Length && glow[i] != null)
                {
                    glowBlock ??= new MaterialPropertyBlock(); var g = glow[i]; g.GetPropertyBlock(glowBlock);
                    glowBlock.SetFloat("_Along", s); glowBlock.SetFloat("_Step", 1f / n); glowBlock.SetFloat("_Intensity", glowIdle + (1.7f - glowIdle) * glowLevel); glowBlock.SetFloat("_Phase", glowPhase);
                    g.SetPropertyBlock(glowBlock);
                }
            }
            // tread halves: each starts at its own door and runs past the middle so the pair always overlaps
            float half = dist * .5f + treadOverlap;
            if (treadA != null) { treadA.SetPositionAndRotation(pA, Rot(0f)); treadA.localScale = new Vector3(1f, 1f, half); }
            if (treadB != null) { treadB.SetPositionAndRotation(pB + Vector3.down * .004f, Quaternion.LookRotation(-(Rot(1f) * Vector3.forward), Vector3.up)); treadB.localScale = new Vector3(1f, 1f, half); }
            if (octagon != null) octagon.SetPositionAndRotation(P(.5f), Rot(.5f));
            Shade();
        }
    }
}
