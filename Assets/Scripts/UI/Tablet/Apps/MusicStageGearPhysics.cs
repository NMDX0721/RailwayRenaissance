using System;
using System.Collections.Generic;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// A real computation behind the Interlock sheet: the time-varying mesh stiffness of an involute spur pair by the potential-energy method, and the
    /// dynamic response of the pair to it over a sweep of running speed.
    ///
    /// The pair and the method are those of Y. Yang, J. Wang, Q. Zhou et al., "Mesh stiffness modeling considering actual tooth profile geometry for a spur
    /// gear pair", Mechanics &amp; Industry 19, 306 (2018), doi:10.1051/meca/2018026 -- Table 2: pinion Z1 = 19, wheel Z2 = 48, m = 4 mm, b = 16 mm,
    /// alpha = 20 deg, ha* = 1, c* = 0.25, rho* = 0.38, E = 206.8 GPa, nu = 0.3 (bores 20 mm and 30 mm):
    ///  - each tooth is a cantilever whose half-width at radius r is r sin(gamma), gamma = pi/(2Z) + inv(alpha) - inv(alpha_r); below the base circle (the pinion's
    ///    root circle is smaller) the flanks are radial; a load F at radius r_i acts at beta = alpha_i - gamma_i, and bending, shear (1.2) and axial
    ///    compliances are integrated along the tooth (eqs 17-21, 26-32);
    ///  - Hertz contact k_h = (pi b / 2) / ((1-v1^2)/E1 + (1-v2^2)/E2) (eq 32);
    ///  - the fillet-foundation deflection of Sainsot and Velex (eq 33, polynomial coefficients of Table 1, h_f = r_int / r_f);
    ///  - one pair: 1/k = 1/k_h + sum over both teeth of (1/k_b + 1/k_s + 1/k_a + 1/k_f); pairs in contact together add in parallel (eqs 35, 36).
    /// Not reproduced exactly: the trochoidal root fillet of the rack-cutter (Fig. 6), which fixes S_f and theta_f. Here theta_f is taken between the radial-flank
    /// value and the cutter-rack value, with the weight 0.35 fitted so that the single pair stiffness matches the paper's Fig. 8 (FEM 1.46e8 at the start,
    /// 2.06e8 at the middle, 1.54e8 at the end, N/m; the paper's model 1.49e8, 2.18e8, 1.49e8; this model 1.54e8, 2.25e8, 1.45e8).
    ///
    /// Dynamics (not in the paper): the usual one-degree-of-freedom pair along the line of action, with the equivalent mass m_e = I1 I2 / (I1 rb2^2 + I2 rb1^2)
    /// and a backlash, in time scaled by the natural frequency: x'' + 2 zeta x' + kappa(Omega tau) g(x) = 1, where kappa = k(t) / mean k and g is the backlash
    /// function. The torque, damping ratio and backlash are assumed. A sweep of the speed gives the dynamic load factor against mesh frequency / natural frequency.
    /// </summary>
    public sealed class GearPairPhysics
    {
        // ---- the pair of the paper's Table 2 (the pinion is the 19-tooth satellite, the wheel the 48-tooth rim of the sheet)
        public const int Z1 = 19, Z2 = 48;
        public const double Module = 4e-3, Width = 16e-3, Alpha = 20.0 * Math.PI / 180.0, Young = 206.8e9, Poisson = .3, Density = 7800.0;
        public const double RootFilletRatio = .38, BoreRadius1 = 10e-3, BoreRadius2 = 15e-3, FilletWeight = .35;
        public const double Torque = 100.0, Zeta = .05, BacklashHalf = 20e-6;       // pinion torque N m, damping ratio, half backlash along the line of action (assumed)

        public readonly double rb1, rb2, ra1, ra2, pb, uA, uB, contactRatio, kMean, kMin, kMax, me, Fm, fn, deltaM, backlashHat;
        public readonly double[] kTable = new double[256];                           // k(s) / kMean over one mesh period, s in [0, 1)
        public readonly double[] pairU = new double[64], pairK = new double[64];      // single pair stiffness along the line of action (N/m)

        // ---- sweep of speed
        public const int Points = 120;
        public const double OmegaFrom = .15, OmegaTo = 1.35;
        public readonly double[] omega = new double[Points], dlf = new double[Points], ppUm = new double[Points], lostPct = new double[Points];
        public int done; public int impactsLast; public double xLast, vLast; public readonly List<float> trace = new List<float>();

        static double Inv(double a) => Math.Tan(a) - a;

        public GearPairPhysics()
        {
            double rp1 = Z1 * Module / 2, rp2 = Z2 * Module / 2;
            rb1 = rp1 * Math.Cos(Alpha); rb2 = rp2 * Math.Cos(Alpha); ra1 = rp1 + Module; ra2 = rp2 + Module; pb = Math.PI * Module * Math.Cos(Alpha);
            double t1t2 = (rp1 + rp2) * Math.Sin(Alpha);
            uA = t1t2 - Math.Sqrt(ra2 * ra2 - rb2 * rb2); uB = Math.Sqrt(ra1 * ra1 - rb1 * rb1);
            contactRatio = (uB - uA) / pb;
            for (int i = 0; i < pairU.Length; i++) { pairU[i] = uA + (uB - uA) * i / (pairU.Length - 1); pairK[i] = PairStiffness(pairU[i], t1t2); }
            double sum = 0; kMin = double.MaxValue; kMax = 0;
            var k = new double[kTable.Length];
            for (int i = 0; i < k.Length; i++)
            {
                double s = (double)i / k.Length, total = 0;
                for (int j = 0; ; j++) { double u = uA + (s + j) * pb; if (u > uB + 1e-12) break; total += PairStiffness(u, t1t2); }
                k[i] = total; sum += total; kMin = Math.Min(kMin, total); kMax = Math.Max(kMax, total);
            }
            kMean = sum / k.Length;
            for (int i = 0; i < k.Length; i++) kTable[i] = k[i] / kMean;
            double i1 = .5 * Density * Math.PI * Width * Math.Pow(rp1, 4), i2 = .5 * Density * Math.PI * Width * Math.Pow(rp2, 4);
            me = i1 * i2 / (i1 * rb2 * rb2 + i2 * rb1 * rb1);
            Fm = Torque / rb1; double wn = Math.Sqrt(kMean / me); fn = wn / (2 * Math.PI);
            deltaM = Fm / kMean; backlashHat = BacklashHalf / deltaM;
            for (int i = 0; i < Points; i++) omega[i] = OmegaFrom + (OmegaTo - OmegaFrom) * i / (Points - 1);
        }

        double PairStiffness(double u, double t1t2)
        {
            double r1 = Math.Sqrt(rb1 * rb1 + u * u), r2 = Math.Sqrt(rb2 * rb2 + (t1t2 - u) * (t1t2 - u));
            double kh = (Math.PI * Width / 2) / (2 * (1 - Poisson * Poisson) / Young);
            double compliance = 1 / kh + Compliance(Z1, r1, BoreRadius1) + Compliance(Z2, r2, BoreRadius2);
            return 1 / compliance;
        }

        // Sainsot-Velex coefficients (Table 1 of the paper): A, B, C, D, E, F for L*, M*, P*, Q*
        static readonly double[][] Poly =
        {
            new[] { -5.574e-5, -1.9986e-3, -2.3015e-4, 4.7702e-3, 0.0271, 6.8045 },
            new[] { 60.111e-5, 28.100e-3, -83.431e-4, -9.9256e-3, 0.1624, 0.9086 },
            new[] { -50.952e-5, 185.50e-3, 0.0538e-4, 53.300e-3, 0.2895, 0.9236 },
            new[] { -6.2042e-5, 9.0889e-3, -4.0964e-4, 7.8297e-3, -0.1472, 0.6904 },
        };
        static double PolyX(int k, double hf, double th) { var c = Poly[k]; return c[0] / (th * th) + c[1] * hf * hf + c[2] * hf / th + c[3] / th + c[4] * hf + c[5]; }

        /// <summary>1/kb + 1/ks + 1/ka + 1/kf of one tooth loaded at radius ri; the cantilever starts at the root circle.</summary>
        static double Compliance(int z, double ri, double rint)
        {
            double rp = z * Module / 2, rb = rp * Math.Cos(Alpha), rf = rp - 1.25 * Module, G = Young / (2 * (1 + Poisson));
            double Gam(double r) => Math.PI / (2 * z) + Inv(Alpha) - Inv(Math.Acos(Math.Min(1.0, rb / r)));
            bool below = rf < rb;                                                  // R-B tooth: radial flanks between the root and base circles
            double thRadial = below ? Gam(rb) : Gam(rf), rs = rf, rho = RootFilletRatio * Module;
            double delta = Math.PI * Module / 4 - (1.25 * Module - (1 - Math.Sin(Alpha)) * rho) * Math.Tan(Alpha) - rho * Math.Cos(Alpha);
            double thRack = Math.PI * Module / (2 * rf) - delta / rf, thF = thRadial + FilletWeight * (thRack - thRadial);
            double Half(double r) => below && r < rb ? r * Math.Sin(thRadial) : r * Math.Sin(Gam(r));
            double Ax(double r) => below && r < rb ? r * Math.Cos(thRadial) : r * Math.Cos(Gam(r));
            double xs = Ax(rs), gi = Gam(ri), d = Ax(ri) - xs, hi = ri * Math.Sin(gi), beta = Math.Acos(rb / ri) - gi, cb = Math.Cos(beta), sb = Math.Sin(beta);
            double sumB = 0, sumS = 0, sumA = 0; const int N = 120;
            double rPrev = rs, xPrev = xs;
            for (int n = 1; n <= N; n++)
            {
                double r = rs + (ri - rs) * n / N, x = Ax(r), dx = x - xPrev, rm = .5 * (r + rPrev), xm = .5 * (x + xPrev);
                double h = Half(rm), I = 2.0 / 3.0 * Width * h * h * h, A = 2 * h * Width, arm = cb * (d - (xm - xs)) - sb * hi;
                sumB += arm * arm / (Young * I) * dx; sumS += 1.2 * cb * cb / (G * A) * dx; sumA += sb * sb / (Young * A) * dx;
                rPrev = r; xPrev = x;
            }
            double sf = 2 * rf * Math.Sin(thF), uf = d, hfr = rint / rf, q = uf / sf;
            double kfComp = cb * cb / (Young * Width) * (PolyX(0, hfr, thF) * q * q + PolyX(1, hfr, thF) * q + PolyX(2, hfr, thF) * (1 + PolyX(3, hfr, thF) * Math.Tan(beta) * Math.Tan(beta)));
            return sumB + sumS + sumA + kfComp;
        }

        public double Kappa(double s) { s -= Math.Floor(s); double f = s * kTable.Length; int i = (int)f; double t = f - i; return kTable[i % kTable.Length] * (1 - t) + kTable[(i + 1) % kTable.Length] * t; }

        double Gap(double x) => x > backlashHat ? x - backlashHat : x < -backlashHat ? x + backlashHat : 0.0;

        /// <summary>Computes the next speed point of the sweep (about 3500 Runge-Kutta steps).</summary>
        public bool ComputeNext()
        {
            if (done >= Points) return false;
            double W = omega[done], period = 2 * Math.PI / W, h = period / 80; double tau = 0, x = 1 + backlashHat, v = 0;
            double Acc(double t, double xx, double vv) => 1.0 - 2 * Zeta * vv - Kappa(W * t / (2 * Math.PI)) * Gap(xx);
            int total = 60 * 80, measureFrom = 36 * 80; double xmax = double.MinValue, xmin = double.MaxValue, fmax = 0; int lost = 0, samples = 0, impacts = 0, flank = 1;
            trace.Clear();
            for (int n = 0; n < total; n++)
            {
                double k1x = v, k1v = Acc(tau, x, v);
                double k2x = v + .5 * h * k1v, k2v = Acc(tau + .5 * h, x + .5 * h * k1x, v + .5 * h * k1v);
                double k3x = v + .5 * h * k2v, k3v = Acc(tau + .5 * h, x + .5 * h * k2x, v + .5 * h * k2v);
                double k4x = v + h * k3v, k4v = Acc(tau + h, x + h * k3x, v + h * k3v);
                x += h / 6 * (k1x + 2 * k2x + 2 * k3x + k4x); v += h / 6 * (k1v + 2 * k2v + 2 * k3v + k4v); tau += h;
                if (n >= measureFrom)
                {
                    xmax = Math.Max(xmax, x); xmin = Math.Min(xmin, x); fmax = Math.Max(fmax, Kappa(W * tau / (2 * Math.PI)) * Gap(x)); samples++;
                    if (Math.Abs(x) <= backlashHat) lost++;
                    int f = x > backlashHat ? 1 : x < -backlashHat ? -1 : 0; if (f != 0 && f != flank) impacts++; if (f != 0) flank = f;
                    if (n >= total - 3 * 80 && n % 2 == 0) trace.Add((float)x);
                }
            }
            dlf[done] = fmax; ppUm[done] = (xmax - xmin) * deltaM * 1e6; lostPct[done] = 100.0 * lost / Math.Max(1, samples);
            xLast = x; vLast = v; impactsLast = impacts; done++;
            return true;
        }

        public void Restart() { done = 0; trace.Clear(); }
        public double SpeedRpm(double w) => 60.0 * w * fn / Z1;
        public double MeshHz(double w) => w * fn;
    }
}
