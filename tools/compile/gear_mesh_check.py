import numpy as np, math
from matplotlib.path import Path

ALPHA = math.radians(20)
def inv(a): return math.tan(a) - a

def gear_outline(Z, m, phase, backlash=0.0, n=10):
    """Points (x,y) of a full external involute gear, tooth i centred at angle (phase + i/Z) turns."""
    rp = Z * m / 2; rb = rp * math.cos(ALPHA); ra = rp + m; rf = rp - 1.25 * m
    half0 = math.pi / (2 * Z) - backlash / (2 * rp)           # half tooth angle at the pitch circle
    def gamma(r):                                              # half tooth angle at radius r (involute)
        ar = math.acos(min(1.0, rb / r))
        return half0 + inv(ALPHA) - inv(ar)
    r_start = max(rb, rf)
    rs = np.linspace(r_start, ra, n)
    pts = []
    for i in range(Z):
        c = 2 * math.pi * (phase + i / Z)
        right = []; left = []
        if rf < rb:                                            # radial line below the base circle
            gb = gamma(rb)
            left.append((rf, -gb)); right.append((rf, gb))
        for r in rs:
            g = gamma(r)
            left.append((r, -g)); right.append((r, g))
        seq = left + [(ra, 0.0)] + right[::-1]                  # up the left flank, over the tip, down the right
        for r, a in seq: pts.append((r * math.cos(c + a), r * math.sin(c + a)))
        # root land to the next tooth
        g_here = gamma(r_start) if rf >= rb else gamma(rb)
        a0 = c + g_here; a1 = c + 2 * math.pi / Z - g_here
        for t in np.linspace(0, 1, 3)[1:-1]:
            a = a0 + (a1 - a0) * t; pts.append((rf * math.cos(a), rf * math.sin(a)))
    return np.array(pts)

def mesh_phase(phA, zA, a, zB):
    uA = (a - phA) * zA
    return a + .5 - (.5 - uA) / zB

def overlap(Za, Zb, m, phA, a, backlash=0.0):
    A = gear_outline(Za, m, phA, backlash)
    phB = mesh_phase(phA, Za, a, Zb)
    B = gear_outline(Zb, m, phB, backlash)
    d = (Za + Zb) * m / 2
    B = B + np.array([d * math.cos(2 * math.pi * a), d * math.sin(2 * math.pi * a)])
    pa = Path(A); pb = Path(B)
    lo = np.minimum(A.min(0), B.min(0)); hi = np.maximum(A.max(0), B.max(0))
    # sample the lens between the pitch circles
    xs = np.linspace(lo[0], hi[0], 700); ys = np.linspace(lo[1], hi[1], 700)
    X, Y = np.meshgrid(xs, ys); P = np.c_[X.ravel(), Y.ravel()]
    ia = pa.contains_points(P); ib = pb.contains_points(P)
    cell = (xs[1] - xs[0]) * (ys[1] - ys[0])
    return (ia & ib).sum() * cell, ia.sum() * cell

if __name__ == '__main__':
    for (Za, Zb, a) in [(24, 14, .07), (20, 30, -.10), (132, 20, -.085), (132, 14, .085)]:
        res = []
        for ph in np.linspace(0, 1.0 / Za, 6):
            ov, area = overlap(Za, Zb, 1.0, ph, a, backlash=0.05)
            res.append(ov)
        print(Za, Zb, 'overlap areas (m^2 units):', ['%.4f' % r for r in res])
    # deliberately wrong phase for comparison
    A = gear_outline(24, 1.0, 0.0, 0.05); B = gear_outline(14, 1.0, mesh_phase(0.0, 24, .07, 14) + .5 / 14, 0.05)
    d = 19.0
    B = B + np.array([d * math.cos(2 * math.pi * .07), d * math.sin(2 * math.pi * .07)])
    pa = Path(A); pb = Path(B)
    xs = np.linspace(-14, 26, 700); ys = np.linspace(-14, 26, 700); X, Y = np.meshgrid(xs, ys); P = np.c_[X.ravel(), Y.ravel()]
    print('half-tooth-shifted overlap:', (pa.contains_points(P) & pb.contains_points(P)).sum() * (xs[1] - xs[0]) * (ys[1] - ys[0]))
