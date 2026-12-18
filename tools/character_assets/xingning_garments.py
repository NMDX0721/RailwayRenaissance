"""Separate the fitted outfits while retaining a continuous cloth lining."""

import bpy
import numpy as np


def split_garments(body, rig, texture):
    mesh = body.data
    count = len(mesh.vertices)
    xyz = np.empty((count, 3), 'f')
    mesh.vertices.foreach_get("co", xyz.ravel())
    matrix = np.array(body.matrix_world)
    world = xyz @ matrix[:3, :3].T + matrix[:3, 3]
    faces = np.array([tuple(f.vertices) for f in mesh.polygons])
    uv = np.empty((len(mesh.loops), 2), 'f')
    mesh.uv_layers[0].uv.foreach_get("vector", uv.ravel())
    uv = uv.reshape(-1, 3, 2)
    image = bpy.data.images.load(str(texture))
    image.colorspace_settings.name = 'Non-Color'
    w,h = image.size
    pixels = np.empty((h,w,4), 'f')
    image.pixels.foreach_get(pixels.ravel())
    sample = (uv.mean(1)*[w,h]).astype(int).clip(0,[w-1,h-1])
    rgb = pixels[sample[:,1],sample[:,0],:3].copy()
    del pixels
    bpy.data.images.remove(image)
    height = world[faces,2].mean(1)
    cloth = (rgb[:,0]-rgb[:,1] < 12/255) & (height>.82) & (height<1.415)

    # Vote across shared edges including UV splits, keep thin trim intact.
    _, weld = np.unique(world.round(5),axis=0,return_inverse=True)
    weld = weld.ravel()
    tri = weld[faces]
    edge = np.sort(np.stack((tri,np.roll(tri,1,axis=1)),axis=2),axis=2)
    codes = (edge[:,:,0]*count+edge[:,:,1]).ravel()
    order = np.argsort(codes)
    pairs = codes[order[1:]] == codes[order[:-1]]
    a,b = order[1:][pairs]//3, order[:-1][pairs]//3
    for _ in range(3):
        votes = np.bincount(a,cloth[b],len(faces))+np.bincount(b,cloth[a],len(faces))
        cloth = (votes>=2) | (cloth & (votes==1))
    # The sculpt's raised forearm lies close to the band. Remove arm leakage
    # before copying the lining so both surfaces retain identical weights.
    # Use a welded surface solve rather than a hard fabric mask. A hard
    # cut would pull the adjacent armpit skin away from the strap.
    groups = body.vertex_groups
    patch = ((height>1.06)&(height<1.415))
    ids = np.unique(faces[patch])
    local, idx = np.unique(weld[ids],return_inverse=True)
    idx = idx.ravel()
    n = len(local)
    lookup = np.full(len(world),-1)
    lookup[ids] = idx
    pts = np.zeros((n,3))
    pts[idx] = world[ids]
    weights = np.zeros((n,len(groups)))
    for i,j in zip(ids,idx):
        for g in mesh.vertices[int(i)].groups:
            weights[j,g.group] += g.weight
    weights /= np.maximum(1e-9,weights.sum(axis=1,keepdims=True))
    upper = [groups["mixamorig:"+side+"Arm"].index for side in ("Left","Right")]
    lower = [groups["mixamorig:"+side+"ForeArm"].index for side in ("Left","Right")]
    spine = groups["mixamorig:Spine2"].index
    x,y,z = pts.T
    band = np.zeros(n)
    band[lookup[faces[cloth & (height>1.1)]]] = 1
    a = lookup[faces[patch]].ravel()
    b = np.roll(lookup[faces[patch]],1,axis=1).ravel()
    degree = np.maximum(1,np.bincount(a,minlength=n))
    def ramp(value):
        f = np.clip(value,0,1)
        return f*f*(3-2*f)
    # Pin the bent left elbow to the arm chain, away from the spine.
    arm = upper+lower
    total = weights[:,arm].sum(1)
    rigid = ramp((1.22-z)/.075)*ramp((x-.14)/.032)*ramp(total/.68)
    isolated = np.zeros_like(weights)
    isolated[:,arm] = weights[:,arm]/np.maximum(total[:,None],1e-8)
    weights += (isolated-weights)*rigid[:,None]
    for k in lower+upper:
        loss = weights[:,k]*band*(1 if k in lower else .75*ramp((1.36-z)/.055))
        weights[:,k] -= loss
        weights[:,spine] += loss
    # Continue through both underarms. The previous negative-X cutoff
    # ended inside the right axillary fold when the arm was raised.
    region = ramp((1.405-z)/.05)*ramp((z-1.095)/.04)*ramp((.226-abs(x))/.042)
    # The torso is offset and tilted in the scan. The right strap actually
    # passes through x=-36 mm, well inside the previous central exclusion.
    strap = ramp((-x-.008)/.023)*ramp((z-1.19)/.048)*ramp((-y-.018)/.032)
    region *= np.maximum(ramp((abs(x)-.045)/.062),strap)
    # Relax small ridges along the armhole before duplicating the clothing.
    # Apply the identical displacement to every shape key, including Seated.
    strength = strap*ramp((x+.092)/.030)*ramp((1.38-z)/.035)*ramp((y+.14)/.05)
    relaxed = pts.copy()
    for _ in range(6):
        mean = np.column_stack([np.bincount(a,relaxed[b,k],n)/degree for k in range(3)])
        relaxed += .4*strength[:,None]*(mean-relaxed)
    shift = (relaxed-pts)[idx] @ np.linalg.inv(matrix[:3,:3]).T
    xyz[ids] += shift
    for key in mesh.shape_keys.key_blocks:
        points = np.empty_like(xyz)
        key.data.foreach_get("co",points.ravel())
        points[ids] += shift
        key.data.foreach_set("co",points.ravel())
    mesh.vertices.foreach_set("co",xyz.ravel())
    mesh.update()
    active = np.flatnonzero(weights.max(axis=0)>0)
    for _ in range(36):
        for k in active:
            avg = np.bincount(a,weights[b,k],n)/degree
            weights[:,k] += .65*region*(avg-weights[:,k])
        for k in lower:
            loss = weights[:,k]*band
            weights[:,k] -= loss
            weights[:,spine] += loss
    # Fade tied minor influences before Unity's four-weight limit.
    cutoff = np.partition(weights,-5,axis=1)[:,-5,None]
    weights *= 1-region[:,None]*(1-ramp((weights-cutoff)/np.maximum(cutoff,1e-8)))
    for i,j in zip(ids,idx):
        if region[j]+rigid[j]+band[j]<1e-5:
            continue
        row=weights[j]
        keep=row.argsort()[-4:]
        for g in list(mesh.vertices[int(i)].groups):
            groups[g.group].remove([int(i)])
        for k in keep:
            if row[k]>1e-6:
                groups[int(k)].add([int(i)],float(row[k]/row[keep].sum()),"REPLACE")
    # Share the original boundary exactly. Only recess interior backing vertices.
    # A continuous seam field on both sides of the split follows the animated
    # surface even at UV islands. Alpha is 1 on skin and 0 inside the fabric.
    corner = tri.ravel()
    valence = np.maximum(1,np.bincount(corner))
    seam = np.bincount(corner,np.repeat(~cloth,3))/valence
    adjacent = np.roll(tri,1,axis=1).ravel()
    for _ in range(4):
        seam = .45*seam+.55*np.bincount(corner,seam[adjacent])/valence
    rgba = np.empty((count,4),np.float32)
    colors = mesh.color_attributes["Mask"]
    colors.data.foreach_get("color",rgba.ravel())
    rgba[:,3] = seam[weld]
    colors.data.foreach_set("color",rgba.ravel())
    inner = np.ones(weld.max()+1, bool)
    inner[tri[~cloth]] = False
    depth = inner.astype(float)
    for _ in range(3):
        next_depth = depth.copy()
        np.minimum.at(next_depth,tri.ravel(),np.roll(depth[tri],1,axis=1).ravel()+.27)
        depth = np.minimum(depth,next_depth)
    normals = np.empty_like(xyz)
    mesh.vertices.foreach_get("normal",normals.ravel())
    averaged = np.zeros((len(inner),3))
    np.add.at(averaged,weld,normals)
    averaged /= np.maximum(np.linalg.norm(averaged,axis=1,keepdims=True),1e-7)
    scale = np.linalg.norm(matrix[:3,:3],axis=0)
    inset = (averaged[weld]*depth[weld,None]*.0016/scale).astype('f')
    # Copy the surface before moving the inner layer. Preserve original indices
    # for all weights and morphs, including the duplicated atlas seam vertices.
    for name,mask in (("UnderwearTop",cloth & (height>1.1)),("UnderwearBottom",cloth & (height<=1.1))):
        ids, mapping = np.unique(faces[mask],return_inverse=True)
        assert len(ids)>8000, (name,len(ids))
        data = bpy.data.meshes.new(name)
        data.from_pydata(xyz[ids].tolist(),[],mapping.reshape(-1,3).tolist())
        data.update()
        # Unassigned vertex colour reads as white in Unity, enabling both
        # face and hair lighting on clothing. Keep only seam coverage.
        color_layer = data.color_attributes.new(name="Mask",type="FLOAT_COLOR",domain="POINT")
        fabric = rgba[ids].copy()
        fabric[:,:3] = 0
        color_layer.data.foreach_set("color",fabric.ravel())
        obj = bpy.data.objects.new(name,data)
        bpy.context.collection.objects.link(obj)
        obj.parent = body.parent
        obj.matrix_parent_inverse = body.matrix_parent_inverse.copy()
        obj.matrix_world = body.matrix_world.copy()
        obj.modifiers.new("Armature","ARMATURE").object = rig
        data.materials.append(mesh.materials[0])
        layer = data.uv_layers.new(name="UVMap")
        layer.uv.foreach_set("vector",uv[mask].ravel())
        data.polygons.foreach_set("use_smooth",np.ones(len(data.polygons),bool))
        data.normals_split_custom_set_from_vertices(normals[ids].tolist())
        groups = [obj.vertex_groups.new(name=g.name) for g in body.vertex_groups]
        for i,old in enumerate(ids):
            for g in mesh.vertices[int(old)].groups:
                groups[g.group].add([i],g.weight,"REPLACE")
        obj.shape_key_add(name="Basis",from_mix=False)
        seated = obj.shape_key_add(name="Seated",from_mix=False)
        posed = np.empty_like(xyz)
        mesh.shape_keys.key_blocks["Seated"].data.foreach_get("co",posed.ravel())
        seated.data.foreach_set("co",posed[ids].ravel())
        print(name,len(ids),len(data.polygons),'boundary',sum(~inner[weld[ids]]))
    # Keep the original atlas and tangent field continuous across the lining.
    # A constant-colour swatch exposed triangle edges wherever the fit is flush.
    for key in mesh.shape_keys.key_blocks:
        points = np.empty_like(xyz)
        key.data.foreach_get("co",points.ravel())
        key.data.foreach_set("co",(points-inset).ravel())
    mesh.vertices.foreach_set("co",(xyz-inset).ravel())
    mesh.update()
