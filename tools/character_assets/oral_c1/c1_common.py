# R8-C1 / 03-A shared loader. Reads the frozen FBX only; never writes into Assets/.
# World: Blender, Z up, metres, face looks -Y. All reported lengths in mm.
import bpy, os, hashlib, math, numpy as np, collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))
FBX = os.path.join(ROOT, 'Assets', 'Models', 'Characters', 'Suiyue', 'T1', 'Suiyue_R8_T1.fbx')
FBX_SHA = 'd17b1e6d727feb18ce46bb60f94acb25b7ca3d52d9468828958d7a495b95329c'
INTERFACE = os.path.join(ROOT, 'docs', 'for-ai', 'r8_t2_2', 'interface.json')
Z0 = 1.4843                      # occlusal plane
ORAL_OBJS = ['Suiyue_Teeth_Upper', 'Suiyue_Teeth_Lower', 'Suiyue_Gum_Upper', 'Suiyue_Gum_Lower']
LEVELS = [0, 25, 50, 75, 100]


def sha256(p):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        for c in iter(lambda: f.read(1 << 20), b''):
            h.update(c)
    return h.hexdigest()


def load():
    assert sha256(FBX) == FBX_SHA, 'frozen FBX changed'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX, use_anim=False)
    return {o.name: o for o in bpy.data.objects if o.type == 'MESH'}


class Mesh:
    """World-space arrays of one frozen object with Mouth_A evaluated linearly."""
    def __init__(self, o):
        me = o.data
        self.name = o.name
        M = np.array(o.matrix_world)
        w = lambda d: np.array([v.co for v in d], dtype=float) @ M[:3, :3].T + M[:3, 3]
        keys = me.shape_keys.key_blocks if me.shape_keys else None
        self.base = w(keys['Basis'].data) if keys else w(me.vertices)
        self.a = w(keys['Mouth_A'].data) - self.base if keys and 'Mouth_A' in keys else np.zeros_like(self.base)
        self.faces = [tuple(p.vertices) for p in me.polygons]
        self.mat = np.array([p.material_index for p in me.polygons])
        uv = me.uv_layers.active.data if me.uv_layers else None
        self.uv0 = np.array([uv[p.loop_start].uv for p in me.polygons]) if uv else None

    def at(self, level):
        return self.base + self.a * (level / 100.0)


def body_class(m):
    """Per body face: 'cav' / 'tongue' / 'oldteeth' / 'lip' / 'skin' from the UV blocks used by the perioral build."""
    px = m.uv0[:, 0] * 4096
    py = (1 - m.uv0[:, 1]) * 4096
    out = np.full(len(m.faces), 'skin', dtype='<U8')
    band = (py >= 160) & (py <= 224) & (m.mat == 0)
    out[band & (px >= 1264) & (px < 1284)] = 'cav'
    out[band & (px >= 1284) & (px < 1304)] = 'oldteeth'
    out[band & (px >= 1316) & (px < 1328)] = 'tongue'
    out[(px >= 2176) & (px <= 2368) & (py >= 1760) & (py <= 1840) & (m.mat == 0)] = 'lip'
    return out


def head_faces(m, zlo=1.40, zhi=1.60, ylim=0.06, xlim=0.10):
    c = np.array([m.base[list(f)].mean(0) for f in m.faces])
    return np.where((c[:, 2] > zlo) & (c[:, 2] < zhi) & (c[:, 1] < ylim) & (np.abs(c[:, 0]) < xlim))[0]


def tris(faces, idx=None):
    out = []
    for i in (range(len(faces)) if idx is None else idx):
        f = faces[i]
        for k in range(1, len(f) - 1):
            out.append((f[0], f[k], f[k + 1]))
    return np.array(out, dtype=int)


def sub(V, T):
    """compact (verts, tris) to the used vertices; returns V2, T2, original ids"""
    ids = np.unique(T)
    remap = -np.ones(len(V), dtype=int)
    remap[ids] = np.arange(len(ids))
    return V[ids], remap[T], ids


def bvh(V, T):
    return BVHTree.FromPolygons([Vector(p) for p in V], [tuple(map(int, t)) for t in T], all_triangles=True)
