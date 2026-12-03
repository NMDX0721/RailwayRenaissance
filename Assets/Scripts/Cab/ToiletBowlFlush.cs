using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Toilet flush as a real cycle (about 9 s): rim wash + inflow lifts the level a little, the siphon pulls the surface down into the trap while a vortex forms,
    // air gurgles through the last of the water, the trap reseals, and the cistern refills the bowl to the standing water level. Pressing again mid-cycle is ignored.
    // The water surface is the runtime disc (the Blender cap is hidden); it shrinks with the bowl as it drops. While a flush runs, ToiletVortexSim swaps in a real
    // displaced mesh (funnel + waves) and a flow texture (foam, flecks); the level, rim jets and siphon timeline below drive that simulation.
    public sealed class ToiletBowlFlush : MonoBehaviour
    {
        public Transform surface;                    // disc, pivot at the bowl centre, mesh is a unit superellipse in xz
        public Renderer surfaceRenderer;
        public float fullY = .290f, trapY = .165f, floodY = .296f;
        public float tRise = .9f, tDrain = 3.0f, tGurgle = .9f, tRefill = 4.2f;
        public Vector3 centre = new Vector3(.89f, .29f, 18.703f);
        // bowl inner radii (x, z) by height, from the Blender rings (y: .140 .160 .190 .225 .262 .290 .330)
        static readonly float[] Ys = { .140f, .160f, .190f, .225f, .262f, .290f, .303f };
        static readonly float[] Rx = { .030f, .046f, .075f, .098f, .114f, .122f, .126f };
        static readonly float[] Rz = { .046f, .072f, .115f, .147f, .172f, .190f, .195f };

        float start = -1f; MaterialPropertyBlock block; float lastLevel = -1f;
        ToiletVortexSim sim; MeshFilter mf; Mesh idleMesh; float simT; bool simOn;
        static readonly int SwirlId = Shader.PropertyToID("_Swirl"), VisId = Shader.PropertyToID("_Visible"), SimOnId = Shader.PropertyToID("_SimOn"), FlowId = Shader.PropertyToID("_FlowTex"), VortexId = Shader.PropertyToID("_Vortex");

        public bool Busy => start >= 0f;
        public float Total => tRise + tDrain + tGurgle + tRefill;
        public void Flush() { if (start < 0f) start = Now(); }
        public void SnapIdle() { start = -1f; EndSim(); Apply(fullY, 0f, 1f, true); }
        public void SnapAt(float seconds) { start = Now() - seconds; if (sim != null) sim.Reset(); simT = 0f; Step(100000); }   // review hook: step the sim offline up to this time (deterministic)
        float Now() => Time.realtimeSinceStartup;

        void OnEnable() { if (surface != null) Apply(fullY, 0f, 1f, true); }
        void OnDestroy() { if (sim != null) sim.Release(); }

        void Update()
        {
            if (start < 0f) return;
            if (!ToiletWaterSlosh.ShouldSimulate(transform, surfaceRenderer != null ? new[] { surfaceRenderer } : null)) { if (Now() - start > Total) { start = -1f; EndSim(); } return; }   // asleep: the cycle's clock keeps running, nothing is simulated or drawn
            Step(4);
        }

        // Plumbing timeline for the simulation: rim jets, siphon draw, air gurgle (all 0..1)
        static float Sm(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3f - 2f * t); }
        static void Phase(float t, out float jet, out float sink, out float gur)
        {
            jet = Sm(0f, .4f, t) * (1f - Sm(3.0f, 4.0f, t)) + .12f * Sm(4.6f, 5.2f, t) * (1f - Sm(7.0f, 8.4f, t));
            sink = Sm(.7f, 1.8f, t) * (1f - Sm(3.6f, 4.4f, t));
            gur = Sm(3.5f, 3.9f, t) * (1f - Sm(4.5f, 5.0f, t));
        }

        void Step(int maxSteps)
        {
            float t = Now() - start;
            if (t >= Total) { start = -1f; EndSim(); Apply(fullY, 0f, 1f, true); return; }
            float y = fullY, vis = 1f;
            if (t < tRise) { float k = t / tRise; y = Mathf.Lerp(fullY, floodY, Mathf.SmoothStep(0, 1, k)); }
            else if (t < tRise + tDrain)
            {   // siphon: slow start, accelerating, then the last of the water rushes out
                float k = (t - tRise) / tDrain; y = Mathf.Lerp(floodY, trapY, k * k * (3f - 2f * k) * .5f + k * k * k * .5f);
            }
            else if (t < tRise + tDrain + tGurgle)
            {   // gurgle: a thin film left in the sump
                float k = (t - tRise - tDrain) / tGurgle; y = trapY; vis = Mathf.Lerp(.75f, .25f, k);
            }
            else
            {   // refill: slow and steady from the cistern
                float k = (t - tRise - tDrain - tGurgle) / tRefill; y = Mathf.Lerp(trapY, fullY, 1f - (1f - k) * (1f - k)); vis = Mathf.Lerp(.25f, 1f, Mathf.Min(1f, k * 2.5f));
            }
            if (surface == null) return;
            if (sim == null) sim = new ToiletVortexSim();
            if (!simOn) BeginSim();
            int n = 0; if (t - simT > maxSteps * ToiletVortexSim.Dt && maxSteps < 1000) simT = t - maxSteps * ToiletVortexSim.Dt;   // fell behind (asleep or slow frame): skip, do not spiral
            while (simT + ToiletVortexSim.Dt <= t && n < maxSteps + 2000) { simT += ToiletVortexSim.Dt; Phase(simT, out float j, out float s, out float g); sim.Step(j, s, g); n++; }
            sim.Upload(y - .150f);
            Apply(y, sim.Swirl, vis, false);
        }

        void BeginSim()
        {
            if (mf == null) mf = surface.GetComponent<MeshFilter>();
            if (mf != null) { if (mf.sharedMesh != sim.Mesh) idleMesh = mf.sharedMesh; mf.sharedMesh = sim.Mesh; }
            simOn = true;
        }

        void EndSim()
        {
            if (!simOn) return; simOn = false;
            if (mf != null && idleMesh != null) mf.sharedMesh = idleMesh;
            simT = 0f; if (sim != null) sim.Reset();
        }

        void Apply(float y, float swirl, float vis, bool force)
        {
            if (surface == null) return;
            if (force || Mathf.Abs(y - lastLevel) > 1e-4f) { lastLevel = y; Place(y); }
            if (surfaceRenderer == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            surfaceRenderer.GetPropertyBlock(block);
            block.SetFloat(SwirlId, swirl); block.SetFloat(VisId, vis); block.SetFloat(SimOnId, simOn ? 1f : 0f);
            if (simOn && sim != null) { block.SetTexture(FlowId, sim.Tex); block.SetVector(VortexId, new Vector4(sim.Spin, .22f, 0f, 0f)); }
            surfaceRenderer.SetPropertyBlock(block);
        }

        void Place(float y)
        {
            float rx = Eval(Rx, y), rz = Eval(Rz, y);
            surface.localPosition = new Vector3(centre.x, y, centre.z); surface.localScale = new Vector3(rx * .985f, 1f, rz * .985f);
        }

        static float Eval(float[] v, float y)
        {
            if (y <= Ys[0]) return v[0]; if (y >= Ys[Ys.Length - 1]) return v[v.Length - 1];
            for (int i = 1; i < Ys.Length; i++) if (y <= Ys[i]) return Mathf.Lerp(v[i - 1], v[i], (y - Ys[i - 1]) / (Ys[i] - Ys[i - 1]));
            return v[v.Length - 1];
        }
    }
}
