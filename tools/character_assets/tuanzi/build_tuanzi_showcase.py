"""团子中华杯精修：从 Meshy 原模（v0）生成比例粗改（v1）与精修（v2）。

    python3 tools/character_assets/tuanzi/build_tuanzi_showcase.py <v0.fbx> <v0_albedo.png> <输出目录>

v0 取自提交 65ba4ee7 的 Assets/Models/Meshy/Tuanzi/Tuanzi.fbx 与 Tuanzi.png（git show 导出）。
输出 Tuanzi_v1_proportion.fbx、Tuanzi_v2_refine.fbx、Tuanzi_v2_albedo.png 和三版四视图 compare.jpg。
只移动顶点、重写法线和改贴图：拓扑、UV、骨骼、蒙皮权重和动作都不动，顶点数不变；
重合的接缝顶点按同一位置移动，TuanziSurfaceImport 的焊接与表面细化照常叠在上面。
需要 numpy、scipy、Pillow。"""
import sys, os, pickle
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image
import fbxload, shape, headfix, texclean, writefbx, weights
from render import render

def main(src_fbx, src_png, out):
    os.makedirs(out, exist_ok=True)
    Image.MAX_IMAGE_PIXELS = None
    m = fbxload.load(src_fbx)
    V, F, UV, FU, clus = m['V'], m['F'], m['UV'], m['FU'], m['clusters']
    names, W = weights.dominant(len(V), clus)
    tex = np.asarray(Image.open(src_png).convert('RGB'))
    # v1：圆梨形肚、收肩、细臂（只动躯干与手臂，头不动，左右对称）
    V1, _ = shape.apply(V, W, names, clus, F)
    writefbx.write(src_fbx, os.path.join(out, 'Tuanzi_v1_proportion.fbx'), V1, F)
    # v2：后脑 Meshy 镜像出来的刘海和嘴压平成后脑勺，贴图同处涂成毛色
    V2, info = headfix.apply(V1, F, UV, FU, tex)
    writefbx.write(src_fbx, os.path.join(out, 'Tuanzi_v2_refine.fbx'), V2, F)
    T2, rep = texclean.clean(tex, V, F, UV, FU)
    Image.fromarray(T2).save(os.path.join(out, 'Tuanzi_v2_albedo.png'))
    lo = np.minimum(V.min(0), V1.min(0)); hi = np.maximum(V.max(0), V1.max(0)); c = (lo + hi) / 2
    span = max(hi[1] - lo[1], 2 * np.abs(np.r_[V[:, [0, 2]].ravel(), V1[:, [0, 2]].ravel()]).max()) * 1.04
    res = 520; sheet = Image.new('RGB', (res * 4, res * 3), 'white')
    for r, (X, Tx) in enumerate(((V, tex), (V1, tex), (V2, T2))):
        for k, a in enumerate((0, 35, 90, 180)):
            sheet.paste(render(X, F, UV, FU, Tx, a, res=res, center=c, span=span), (k * res, r * res))
    sheet.save(os.path.join(out, 'compare.jpg'), quality=92)
    print('v1 max move', float(np.abs(V1 - V).max()), 'v2 head patch', info['count'], rep)

if __name__ == '__main__':
    main(*sys.argv[1:4])
