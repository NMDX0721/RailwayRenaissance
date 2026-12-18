"""E1.2-E1: distance-from-the-lower-lid-margin weight for the lower-lid / cheek displacement field.
w = 1 up to geodesic distance G0 from the lower lid margin, then a smooth (smootherstep) fall to 0 at G1. The distance runs over the real skin surface
(edges of all skin triangles; vertices that coincide in the rest pose are welded so separate islands are connected where they touch), vertices not reached
that way (stacked islands) take distance from their nearest reached vertex, and the distance is then averaged over rest-pose neighbours (sigma 2 mm) so
overlapping layers get the same weight."""
import numpy as np, heapq
from scipy.spatial import cKDTree
def weights(P0, T, cls, src_mask, G0, G1, sigma=2.0):
    n = len(P0); skin = np.zeros(n, bool); skin[np.unique(T[cls != 1, :3])] = True
    key = {}; rep = np.arange(n)
    for v in range(n):
        k = tuple(np.round(P0[v] / 0.05).astype(int))
        if k in key: rep[v] = key[k]
        else: key[k] = v
    adj = [dict() for _ in range(n)]
    for t in T[cls != 1]:
        for a, b in ((0, 1), (1, 2), (2, 0)):
            u, w = rep[t[a]], rep[t[b]]
            if u != w: d = np.linalg.norm(P0[u] - P0[w]); adj[u][w] = d; adj[w][u] = d
    dist = np.full(n, np.inf); h = []
    for s in np.where(src_mask)[0]: dist[rep[s]] = 0; heapq.heappush(h, (0, rep[s]))
    while h:
        d, u = heapq.heappop(h)
        if d > dist[u]: continue
        for w, c in adj[u].items():
            if d + c < dist[w]: dist[w] = d + c; heapq.heappush(h, (d + c, w))
    G = dist[rep]; reached = np.isfinite(G) & skin
    miss = np.where(skin & ~reached)[0]
    if len(miss):
        tr = cKDTree(P0[reached]); dd, ii = tr.query(P0[miss]); G[miss] = G[np.where(reached)[0][ii]] + dd
    idx = np.where(skin)[0]; tr = cKDTree(P0[idx]); Gs = G.copy(); Gr = np.minimum(G, G1 + 15)[idx]
    for k, nb in enumerate(tr.query_ball_point(P0[idx], 3 * sigma)):
        wt = np.exp(-((P0[idx[nb]] - P0[idx[k]]) ** 2).sum(1) / (2 * sigma ** 2)); Gs[idx[k]] = (wt * Gr[nb]).sum() / wt.sum()
    Gf = np.where(G <= G0, G, Gs)
    t = np.clip((Gf - G0) / (G1 - G0), 0, 1); s = t ** 3 * (t * (6 * t - 15) + 10)
    return np.where(skin, 1 - s, 1.0), G, Gf, skin
