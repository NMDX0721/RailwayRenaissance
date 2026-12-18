import json
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
mv = np.where(marg_d)[0]
for vn, w in (("side", 100), ("side", 98), ("side", 95), ("outer45", 98), ("outer45", 95), ("front", 95)):
    a, em, Zs, Is = eye_stats(pose(P_D0, w), VIEWS2[vn]); lab, n = ndimage.label(em); print(f"== {vn} {w}% area {a:.2f} comps {n}")
    P = pose(P_D0, w)
    for L in range(1, n + 1):
        jj, ii = np.nonzero(lab == L); ar = len(jj) * PX * PX
        if ar < 0.03: continue
        x, y = pix2mm(jj, ii); p = unproject(x, y, Zs[jj, ii], VIEWS2[vn]); c = p.mean(0)
        # triangles of the disc hit + what is behind: nearest upper / lower margin vertex ids
        tri = np.unique(Is[jj, ii]); vs = np.unique(T[tri])
        mu = mv[up_d[mv]]; ml = mv[lo_d[mv]]
        iu = mu[np.argmin(np.linalg.norm(P[mu] - c, axis=1))]; il = ml[np.argmin(np.linalg.norm(P[ml] - c, axis=1))]
        print(f" frag {ar:.2f} mm2 centre {c.round(1)} extent x {p[:,0].min():.1f}..{p[:,0].max():.1f} y {p[:,1].min():.1f}..{p[:,1].max():.1f} z {p[:,2].min():.1f}..{p[:,2].max():.1f} | near upper-margin id {ids[iu]} d {np.linalg.norm(P[iu]-c):.1f} at {P[iu].round(1)} | lower-margin id {ids[il]} d {np.linalg.norm(P[il]-c):.1f} at {P[il].round(1)}")
