using System;
using System.Collections.Generic;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// A real computation behind the Pendolo sheet: the time-varying mesh stiffness of an involute spur pair by the potential-energy method, and the
    /// dynamic response of the pair to it over a sweep of running speed.
    ///
    /// Method (Yang and Lin 1987; Tian 2004; as set out in Y. Yang, J. Wang, Q. Zhou et al., "Mesh stiffness modeling considering actual tooth profile
    /// geometry for a spur gear pair", Mechanics &amp; Industry 19, 306 (2018), doi:10.1051/meca/2018026, eqs. 17-21, 26-32, 35-36):
    ///  - each tooth is a cantilever whose half-width at radius r is r sin(gamma), gamma = pi/(2Z) + inv(alpha) - inv(alpha_r);
    ///  - a load F at contact radius r_i, acting at the angle beta = alpha_i - gamma_i, stores bending, shear (factor 1.2) and axial energy, the
    ///    compliances of which are integrated along the tooth; the Hertzian contact stiffness is k_h = (pi b / 2) / ((1-v1^2)/E1 + (1-v2^2)/E2);
    ///  - one pair in contact: 1/k = 1/k_h + sum over both teeth of (1/k_b + 1/k_s + 1/k_a); pairs in contact together add in parallel (eq. 35, 36).
    /// Not included: the fillet-foundation deflection k_f (Sainsot-Velex coefficients) and the root-fillet geometry (the paper's full model is about 14 %
    /// softer than this base-circle model). The base-circle model is the one the paper compares against.
    ///
    /// Dynamics: the usual one-degree-of-freedom pair along the line of action, with the equivalent mass m_e = I1 I2 / (I1 rb2^2 + I2 rb1^2) and a
    /// backlash, in time scaled by the natural frequency: x'' + 2 zeta x' + kappa(Omega tau) g(x) = 1, where kappa = k(t) / mean k and g is the backlash
    /// function. A sweep of the speed gives the dynamic load factor (peak mesh force over the mean force) against mesh frequency / natural frequency.
    /// </summary>
    public sealed class GearPairPhysics
    {
        // ---- the pair (the pinion is the 20-tooth satellite, the wheel the 132-tooth rim of the sheet)
        public const int Z1 = 20, Z2 = 132;
        public const double Module = 5e-3, Width = 40e-3, Alpha = 20.0 * Math.PI / 180.0, Young = 206.8e9, Poisson = .3, Density = 7800.0;
        public const double Torque = 300.0, Zeta = .05, BacklashHalf = 20e-6;       // pinion torque N m, damping ratio (assumed), half backlash along the line of action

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
            double compliance = 1 / kh + Compliance(Z1, r1) + Compliance(Z2, r2);
            return 1 / compliance;
        }

        /// <summary>1/kb + 1/ks + 1/ka of one tooth loaded at radius ri (the cantilever starts at the base circle, or the root circle if that is larger).</summary>
        static double Compliance(int z, double ri)
        {
            double rp = z * Module / 2, rb = rp * Math.Cos(Alpha), rf = rp - 1.25 * Module, rs = Math.Max(rb, rf);
            double G = Young / (2 * (1 + Poisson));
            double Gam(double r) => Math.PI / (2 * z) + Inv(Alpha) - Inv(Math.Acos(Math.Min(1.0, rb / r)));
            double xs = rs * Math.Cos(Gam(rs));
            double gi = Gam(ri), d = ri * Math.Cos(gi) - xs, hi = ri * Math.Sin(gi), beta = Math.Acos(rb / ri) - gi;
            double cb = Math.Cos(beta), sb = Math.Sin(beta);
            double sumB = 0, sumS = 0, sumA = 0; const int N = 48;
            double rPrev = rs, xPrev = rs * Math.Cos(Gam(rs)) - xs;
            for (int n = 1; n <= N; n++)
            {
                double r = rs + (ri - rs) * n / N, x = r * Math.Cos(Gam(r)) - xs, dx = x - xPrev, rm = .5 * (r + rPrev), xm = .5 * (x + xPrev);
                double h = rm * Math.Sin(Gam(rm)), I = 2.0 / 3.0 * Width * h * h * h, A = 2 * h * Width, arm = cb * (d - xm) - sb * hi;
                sumB += arm * arm / (Young * I) * dx; sumS += 1.2 * cb * cb / (G * A) * dx; sumA += sb * sb / (Young * A) * dx;
                rPrev = r; xPrev = x;
            }
            return sumB + sumS + sumA;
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
