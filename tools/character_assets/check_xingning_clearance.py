"""Blender -b -P check_xingning_clearance.py -- Library/XN/contacts"""
import sys
from pathlib import Path
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

folder = Path(sys.argv[-1])
actions = ('Idle','Walk','Run','Idle_LookAround','Inspect')
labels = [f'{action}{frame}' for action in actions for frame in range(14,105,30)]
labels += [f'wind{frame}' for frame in range(77,468,30)]
labels += ['pose'+name for name in ('Normal','Excited','Curious','Serious','Worried')]
paths = [folder/(name+'.bin') for name in labels]
calm = folder/'calm.bin'
if any(path.stat().st_size != calm.stat().st_size for path in paths):
    raise ValueError("Incomplete samples or mesh size mismatch")
indices = np.fromfile(folder/'skin.idx','<i4').reshape(-1,3)
def sample(path, ids=None):
    def read(f):
        n = int(np.fromfile(f,'<i4',1)[0])
        return np.fromfile(f,'<f4',3*n).reshape(n,3)
    with path.open('rb') as f:
        skin, hair = read(f), read(f)
    tri = indices[skin[indices,1].min(1)>-.25]
    a,b,c = skin[tri].transpose(1,0,2)
    if ((a-[0,.06,0])*np.cross(b-a,c-a)).sum()<0:
        tri = tri[:,::-1]
    tree = BVHTree.FromPolygons(skin.tolist(),tri.tolist(),all_triangles=True)
    if ids is None:
        ids = np.flatnonzero(hair[:,1]<.145)
    def inside(v):
        # Cast above the open lower cut. Majority voting avoids isolated
        # reversed triangles and near-tangent contacts on the remeshed face.
        votes = 0
        for direction in rays:
            origin = v
            for count in range(64):
                point,_,_,_ = tree.ray_cast(origin,direction)
                if point is None:
                    break
                origin = point + direction*.000005
            votes += count % 2
        return votes >= 2
    rays = [Vector(d).normalized() for d in ((1,.21,.31),(-.42,.12,1),(-.63,.24,-1))]
    def signed(v):
        p,n,_,d = tree.find_nearest(v,.035)
        if p is None:
            return .035
        point = Vector(v)
        if n.dot(point-p)>=0:
            return d
        return -d if inside(point) else d
    return ids, np.fromiter(map(signed,hair[ids].tolist()),float),hair

ids,base,hair = sample(calm)
ids = ids[base>.001]
print('eligible',len(ids),'of',len(base),'calm recessed',sum(base<-.001),flush=True)
failures = 0
for path in paths:
    _,dist,hair = sample(path,ids)
    failures += int(dist.min()<-.001)
    print(path.stem, int(sum(dist<-.001)), round(max(0,-dist.min()*1000),2),
          np.round(hair[ids[dist.argmin()]]*1000).astype(int),flush=True)
print('Samples with new penetration >1 mm:',failures,'/',len(paths))
if failures:
    raise ValueError('Hair clearance regression')
