using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Small CPU flow simulation for the flushing bowl surface, in the surface disc's normalised coordinates (x, z in [-1, 1], superellipse mask).
    //  - Background flow: Lamb-Oseen/Burgers vortex (circulation G, driven by the rim jets, decaying by drag) plus a radial sink at the drain (strength S).
    //  - Perturbation flow u' on a 40x40 grid: injected by the rim nozzles as tangential jets, advected semi-Lagrangian (RK2 backtrace) by the total flow, damped.
    //  - Foam density and a damped shallow-water wave field (height + velocity) are advected by the same flow; waves are kicked by jet slap and by gurgle bursts.
    //  - Free surface: cyclostrophic balance d(eta)/d(r) = v^2/(g r) integrated from the rim gives a real funnel dip, soft-capped by the water depth above the trap.
    //  - A real polar mesh (26 rings x 56 segments) is displaced by funnel + waves with analytic-from-neighbours normals; a 40x40 flow texture carries foam/flecks/depth.
    // Deterministic (own RNG, fixed 1/60 s step), so the review shots can step it offline. Cost is a few tenths of a millisecond per step, only while a flush runs.
    public sealed class ToiletVortexSim
    {
        public const int N = 40, Rings = 26, Segs = 56, Flecks = 40;
        public const float Dt = 1f / 60f;
        const float H = 2f / (N - 1), InvH = 1f / H;
        const float FunnelK = .0028f, MaxDip = .095f, WaveC2 = 1232f;

        public Mesh Mesh; public Texture2D Tex;
        public float G, Spin, Sink, Core = .30f;

        readonly float[] ux = new float[N * N], uz = new float[N * N], w = new float[N * N], wv = new float[N * N], foam = new float[N * N];
        readonly float[] ux2 = new float[N * N], uz2 = new float[N * N], w2 = new float[N * N], wv2 = new float[N * N], foam2 = new float[N * N];
        readonly bool[] mask = new bool[N * N]; readonly float[] rho2 = new float[N * N], nz = new float[N * N];
        readonly float[] fx = new float[Flecks], fz = new float[Flecks], fl = new float[Flecks]; readonly byte[] fleckImg = new byte[N * N];
        readonly Color32[] pix = new Color32[N * N];
        readonly Vector3[] verts = new Vector3[1 + Rings * Segs], norms = new Vector3[1 + Rings * Segs];
        readonly int[] vi = new int[1 + Rings * Segs]; readonly float[] vfx = new float[1 + Rings * Segs], vfz = new float[1 + Rings * Segs], vr2 = new float[1 + Rings * Segs];
        readonly Vector2[] vxz = new Vector2[1 + Rings * Segs];
        uint rng = 12345u; float time;
        const int Nozzles = 5;

        public ToiletVortexSim()
        {
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; float x = -1f + i * H, z = -1f + j * H;
                mask[k] = Mathf.Pow(Mathf.Abs(x), 2.4f) + Mathf.Pow(Mathf.Abs(z), 2.4f) <= 1.02f; rho2[k] = x * x + z * z; nz[k] = Hash(k);
            }
            BuildMesh();
            Tex = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "ToiletFlow", hideFlags = HideFlags.DontSave };
            Reset();
        }

        static float Hash(int k) { uint h = (uint)k * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFFFF) / 16777216f; }
        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        public void Reset()
        {
            System.Array.Clear(ux, 0, ux.Length); System.Array.Clear(uz, 0, uz.Length); System.Array.Clear(w, 0, w.Length); System.Array.Clear(wv, 0, wv.Length); System.Array.Clear(foam, 0, foam.Length);
            for (int i = 0; i < Flecks; i++) fl[i] = 0f;
            G = 0f; Spin = 0f; Sink = 0f; Core = .30f; time = 0f; rng = 12345u;
        }

        void BuildMesh()
        {
            Mesh = new Mesh { name = "ToiletFlowSurface", hideFlags = HideFlags.DontSave }; Mesh.MarkDynamic();
            vxz[0] = Vector2.zero;
            for (int r = 1; r <= Rings; r++)
            {
                float kk = Mathf.Pow(r / (float)Rings, 1.45f);   // denser rings toward the drain so the funnel stays smooth
                for (int s = 0; s < Segs; s++)
                {
                    float a = s * Mathf.PI * 2f / Segs, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    vxz[1 + (r - 1) * Segs + s] = new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / 2.4f) * kk, Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f / 2.4f) * kk);
                }
            }
            for (int v = 0; v < vxz.Length; v++)
            {
                float gx = (vxz[v].x + 1f) * .5f * (N - 1), gz = (vxz[v].y + 1f) * .5f * (N - 1);
                int i0 = Mathf.Clamp((int)gx, 0, N - 2), j0 = Mathf.Clamp((int)gz, 0, N - 2);
                vi[v] = j0 * N + i0; vfx[v] = gx - i0; vfz[v] = gz - j0; vr2[v] = vxz[v].sqrMagnitude;
            }
            var tris = new System.Collections.Generic.List<int>();
            for (int s = 0; s < Segs; s++) { tris.Add(0); tris.Add(1 + (s + 1) % Segs); tris.Add(1 + s); }
            for (int r = 1; r < Rings; r++) for (int s = 0; s < Segs; s++)
            {
                int a0 = 1 + (r - 1) * Segs + s, a1 = 1 + (r - 1) * Segs + (s + 1) % Segs, b0 = 1 + r * Segs + s, b1 = 1 + r * Segs + (s + 1) % Segs;
                tris.Add(a0); tris.Add(a1); tris.Add(b1); tris.Add(a0); tris.Add(b1); tris.Add(b0);
            }
            for (int v = 0; v < verts.Length; v++) { verts[v] = new Vector3(vxz[v].x, 0f, vxz[v].y); norms[v] = Vector3.up; }
            Mesh.SetVertices(verts); Mesh.SetNormals(norms); Mesh.SetTriangles(tris, 0); Mesh.bounds = new Bounds(new Vector3(0f, -.05f, 0f), new Vector3(2.4f, .4f, 2.4f));
        }

        // Background velocity (Lamb-Oseen swirl + free-sink inflow with the same core) at normalised position (x, z)
        void Bg(float x, float z, out float vx, out float vz)
        {
            float q = 1f / (x * x + z * z + Core * Core);
            vx = (-G * z - Sink * x) * q; vz = (G * x - Sink * z) * q;
        }

        // One fixed step of Dt. jet 0..1 (rim wash), sink 0..1 (siphon pulling the water into the trap), gurgle 0..1 (air bursting through the last of the water)
        public void Step(float jet, float sink, float gurgle)
        {
            time += Dt;
            float drag = .70f + .5f * sink;
            G += (2.6f * jet - drag * G) * Dt;   // the rim jets spin the water up, bowl friction spins it down
            Sink = Mathf.Lerp(Sink, 1.25f * sink, 1f - Mathf.Exp(-6f * Dt));
            Core = Mathf.Lerp(.30f, .19f, Mathf.Clamp01(sink * 1.2f));
            Spin += G * Dt;

            // advect everything by the total flow
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; if (!mask[k]) { ux2[k] = uz2[k] = w2[k] = wv2[k] = foam2[k] = 0f; continue; }
                float x = -1f + i * H, z = -1f + j * H, bx, bz; Bg(x, z, out bx, out bz);
                Bg(x - .5f * Dt * (bx + ux[k]), z - .5f * Dt * (bz + uz[k]), out float mx, out float mz);   // midpoint backtrace: the core spins fast
                float px = x - Dt * (mx + ux[k]), pz = z - Dt * (mz + uz[k]);
                if (px * px + pz * pz > .55f)
                {   // stay inside the superellipse wall
                    float sx = Mathf.Pow(Mathf.Abs(px), 2.4f) + Mathf.Pow(Mathf.Abs(pz), 2.4f);
                    if (sx > .98f) { float sc = Mathf.Pow(.98f / sx, 1f / 2.4f); px *= sc; pz *= sc; }
                }
                float gx = Mathf.Clamp((px + 1f) * InvH, 0f, N - 1.001f), gz = Mathf.Clamp((pz + 1f) * InvH, 0f, N - 1.001f);
                int i0 = (int)gx, j0 = (int)gz; float fxx = gx - i0, fzz = gz - j0; int a = j0 * N + i0, b = a + 1, c = a + N, d = c + 1;
                float w00 = (1f - fxx) * (1f - fzz), w10 = fxx * (1f - fzz), w01 = (1f - fxx) * fzz, w11 = fxx * fzz;
                ux2[k] = ux[a] * w00 + ux[b] * w10 + ux[c] * w01 + ux[d] * w11; uz2[k] = uz[a] * w00 + uz[b] * w10 + uz[c] * w01 + uz[d] * w11;
                w2[k] = w[a] * w00 + w[b] * w10 + w[c] * w01 + w[d] * w11; wv2[k] = wv[a] * w00 + wv[b] * w10 + wv[c] * w01 + wv[d] * w11;
                foam2[k] = foam[a] * w00 + foam[b] * w10 + foam[c] * w01 + foam[d] * w11;
            }
            System.Array.Copy(ux2, ux, ux.Length); System.Array.Copy(uz2, uz, uz.Length); System.Array.Copy(w2, w, w.Length); System.Array.Copy(wv2, wv, wv.Length); System.Array.Copy(foam2, foam, foam.Length);

            // rim nozzles: tangential jets with a white wash and a little slap on the surface
            if (jet > .01f)
            {
                for (int n = 0; n < Nozzles; n++)
                {
                    float ang = .6f + n * Mathf.PI * 2f / Nozzles, nxp = Mathf.Cos(ang) * .9f, nzp = Mathf.Sin(ang) * .9f, tx = -Mathf.Sin(ang), tz = Mathf.Cos(ang);
                    float str = jet * (.75f + .25f * Mathf.Sin(time * 7f + n * 2.1f));
                    int ci = Mathf.RoundToInt((nxp + 1f) * InvH), cj = Mathf.RoundToInt((nzp + 1f) * InvH);
                    for (int dj = -4; dj <= 4; dj++) for (int di = -4; di <= 4; di++)
                    {
                        int i = ci + di, j = cj + dj; if (i < 0 || j < 0 || i >= N || j >= N) continue; int k = j * N + i; if (!mask[k]) continue;
                        float ddx = -1f + i * H - nxp, ddz = -1f + j * H - nzp, g = Mathf.Exp(-(ddx * ddx + ddz * ddz) * 28f);
                        ux[k] += tx * 9f * str * g * Dt; uz[k] += tz * 9f * str * g * Dt; foam[k] += 5f * str * g * Dt;
                    }
                    if (Rand() < .35f * jet) wv[Mathf.Clamp(cj, 0, N - 1) * N + Mathf.Clamp(ci, 0, N - 1)] += (Rand() - .3f) * .06f;
                }
            }
            if (gurgle > .01f)
            {   // air bursting up through the film: random bubbles pop near the drain
                if (Rand() < .35f * gurgle)
                {
                    float a = Rand() * 6.2832f, r = .05f + Rand() * .45f; int i = Mathf.Clamp(Mathf.RoundToInt((Mathf.Cos(a) * r + 1f) * InvH), 1, N - 2), j = Mathf.Clamp(Mathf.RoundToInt((Mathf.Sin(a) * r + 1f) * InvH), 1, N - 2);
                    for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) { int k = (j + dj) * N + i + di; if (mask[k]) { foam[k] += .9f; wv[k] += (di == 0 && dj == 0 ? .10f : -.03f) * gurgle; } }
                }
            }

            // per-cell sources, damping, waves
            float dampU = Mathf.Exp(-1.8f * Dt), fdec = Mathf.Exp(-Dt / 1.5f), swall = Mathf.Exp(-8f * Dt * Mathf.Clamp01(sink + .25f));
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; if (!mask[k]) continue;
                ux[k] *= dampU; uz[k] *= dampU;
                float r2 = rho2[k], f = foam[k] * fdec;
                if (r2 > .72f) f += Dt * jet * 1.4f * Mathf.Clamp01((r2 - .72f) * 6f) * (.5f + .5f * Mathf.Sin(6.2832f * (nz[k] + time * 3.1f)));   // thin white wash all along the rim
                f += Dt * 1.2f * Mathf.Min(1f, Mathf.Sqrt(ux[k] * ux[k] + uz[k] * uz[k]) * .15f);   // shear whitening where the jets stir the surface
                if (r2 < .06f) f *= swall;   // swallowed by the drain
                foam[k] = Mathf.Min(f, 1.5f);
                int l = i > 0 && mask[k - 1] ? k - 1 : k, r = i < N - 1 && mask[k + 1] ? k + 1 : k, d = j > 0 && mask[k - N] ? k - N : k, u = j < N - 1 && mask[k + N] ? k + N : k;
                float lap = w[l] + w[r] + w[d] + w[u] - 4f * w[k];
                wv[k] += (WaveC2 * lap - 3f * wv[k]) * Dt;
            }
            for (int k = 0; k < w.Length; k++) if (mask[k]) { w[k] = Mathf.Clamp((w[k] + wv[k] * Dt) * (1f - .6f * Dt), -.012f, .012f); }

            // debris flecks ride the flow toward the drain
            bool active = jet > .08f || sink > .1f;
            for (int p = 0; p < Flecks; p++)
            {
                if (fl[p] <= 0f)
                {
                    if (!active || Rand() > .08f) continue;
                    float a = .6f + Mathf.Floor(Rand() * Nozzles) * Mathf.PI * 2f / Nozzles + (Rand() - .5f) * .5f, r = .78f + Rand() * .16f; fx[p] = Mathf.Cos(a) * r; fz[p] = Mathf.Sin(a) * r; fl[p] = 1f; continue;
                }
                Bg(fx[p], fz[p], out float bx, out float bz); Bg(fx[p] - .5f * Dt * bx, fz[p] - .5f * Dt * bz, out float mx, out float mz);
                fx[p] -= -Dt * mx; fz[p] -= -Dt * mz;
                if (fx[p] * fx[p] + fz[p] * fz[p] < .006f || Mathf.Pow(Mathf.Abs(fx[p]), 2.4f) + Mathf.Pow(Mathf.Abs(fz[p]), 2.4f) > 1f) fl[p] = 0f; else fl[p] -= Dt * .12f;
            }
        }

        // Write the displaced mesh and the flow texture. levelAboveTrap = surface height above the sump (limits how deep the funnel can dip).
        public void Upload(float levelAboveTrap)
        {
            float dm = Mathf.Clamp(levelAboveTrap, .004f, MaxDip), c2 = Core * Core, rimInv = 1f / (1f + c2), g2k = FunnelK * G * G;
            System.Array.Clear(fleckImg, 0, fleckImg.Length);
            for (int p = 0; p < Flecks; p++) if (fl[p] > 0f)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt((fx[p] + 1f) * InvH), 0, N - 1), j = Mathf.Clamp(Mathf.RoundToInt((fz[p] + 1f) * InvH), 0, N - 1); fleckImg[j * N + i] = (byte)Mathf.Min(255, fleckImg[j * N + i] + 200);
            }
            for (int k = 0; k < pix.Length; k++)
            {
                float raw = g2k * (1f / (rho2[k] + c2) - rimInv), dep = mask[k] ? 1f - Mathf.Exp(-raw / dm) : 0f;
                pix[k] = new Color32((byte)Mathf.Clamp(foam[k] * 255f, 0, 255), fleckImg[k], 0, (byte)Mathf.Clamp(dep * 255f, 0, 255));
            }
            Tex.SetPixels32(pix); Tex.Apply(false, false);

            for (int v = 0; v < verts.Length; v++)
            {
                int a = vi[v]; float fxx = vfx[v], fzz = vfz[v];
                float wh = w[a] * (1f - fxx) * (1f - fzz) + w[a + 1] * fxx * (1f - fzz) + w[a + N] * (1f - fxx) * fzz + w[a + N + 1] * fxx * fzz;
                float raw = g2k * (1f / (vr2[v] + c2) - rimInv), h = -dm * (1f - Mathf.Exp(-raw / dm)) + wh * Mathf.Clamp01(vr2[v] * 4f);
                verts[v].y = h;
            }
            norms[0] = Vector3.up;
            for (int r = 1; r <= Rings; r++) for (int s = 0; s < Segs; s++)
            {
                int v = 1 + (r - 1) * Segs + s, sp = 1 + (r - 1) * Segs + (s + 1) % Segs, sm = 1 + (r - 1) * Segs + (s + Segs - 1) % Segs;
                int rp = r < Rings ? v + Segs : v, rm = r > 1 ? v - Segs : 0;
                Vector3 t = verts[sp] - verts[sm], rad = verts[rp] - verts[rm];
                Vector3 n = Vector3.Cross(t, rad); norms[v] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up; if (norms[v].y < 0f) norms[v] = -norms[v];
            }
            Mesh.SetVertices(verts); Mesh.SetNormals(norms);
        }

        // Smoothed funnel depth at the centre, 0..1, for the shader's air-core tint
        public float Swirl => Mathf.Clamp01(G / 2.2f);

        public void Release() { if (Mesh != null) Object.DestroyImmediate(Mesh); if (Tex != null) Object.DestroyImmediate(Tex); Mesh = null; Tex = null; }
    }
}
