"""Digit centres measured in mm on the 20261205 body, from base to tip."""
import bpy
import numpy as np
from mathutils import Vector

CHAINS = {
    "Right": [
        [(-244,65,853),(-231,52,827),(-226,50,806),(-221,48,786)],
        [(-273,80,818),(-278,84,782),(-265,88,760),(-239,91,749)],
        [(-272,102,818),(-274,104,781),(-256,106,760),(-228,104,756)],
        [(-267,122,816),(-268,123,782),(-248,122,771),(-222,117,772)],
        [(-256,140,816),(-251,143,793),(-234,139,790),(-215,130,795)]],
    "Left": [
        [(244,-71,1380),(222,-62,1401),(207,-59,1421),(187,-57,1433)],
        [(266,-75,1429),(253,-78,1464),(230,-82,1476),(197,-83,1477)],
        [(272,-98,1429),(252,-104,1464),(231,-108,1478),(201,-109,1482)],
        [(277,-118,1422),(251,-122,1442),(232,-122,1424),(226,-123,1404)],
        [(276,-135,1413),(252,-137,1430),(238,-137,1415),(242,-135,1395)]]
}
DIGITS = ("Thumb","Index","Middle","Ring","Pinky")


def pinky_chain(chains):
    guide = np.asarray(chains[4],float)
    target = .79*np.linalg.norm(np.diff(chains[3],axis=0),axis=1).sum()
    segments = np.diff(guide,axis=0)
    lengths = np.linalg.norm(segments,axis=1)
    bias = np.array([.55,1.,1.35])
    scales = 1+bias*(target-lengths.sum())/(lengths@bias)
    return guide[0]+np.vstack((np.zeros(3),np.cumsum(segments*scales[:,None],axis=0)))


def shape_pinky(body,chains,p,weights,ids,index,a,b,degree):
    # Work in the curled source pose. Scale along each phalanx separately
    # so independent flexion never inherits nonuniform transform scale.
    guide = np.asarray(chains[4],float)
    target = pinky_chain(chains)
    shift = target-guide
    delta = np.zeros_like(p)
    for j,axis in enumerate(np.diff(guide,axis=0)):
        offset = p-guide[j]
        t = (offset@axis/(axis@axis))[:,None]
        progress = np.clip((j+t)/3,0,1)
        taper = .065+.09*progress*(2-progress)
        axial = shift[j]+t*(shift[j+1]-shift[j])
        delta += weights[:,13+j,None]*(axial-taper*(offset-t*axis))
    # Blend through the webs on welded topology, preserving the nail chart.
    mask = weights[:,13:].sum(1)[:,None]
    for _ in range(3):
        avg = np.zeros_like(p)
        np.add.at(avg,a,(p+delta)[b])
        delta += .25*mask*(avg/degree[:,None]-p-delta)
    local = delta[index]*.001 @ np.linalg.inv(np.asarray(body.matrix_world)[:3,:3]).T
    mesh = body.data
    coords = np.empty((len(mesh.vertices),3),np.float32)
    for key in mesh.shape_keys.key_blocks:
        key.data.foreach_get("co",coords.ravel())
        coords[ids] += local
        key.data.foreach_set("co",coords.ravel())
        if key == mesh.shape_keys.reference_key:
            mesh.vertices.foreach_set("co",coords.ravel())
    mesh.update()


def bind_digits(body, rig):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    inv = rig.matrix_world.inverted()
    for side, chains in CHAINS.items():
        fore = bones["mixamorig:"+side+"ForeArm"]
        cap = bones.new("XN_Elbow_"+side)
        cap.head = fore.head
        cap.tail = fore.head+(fore.tail-fore.head)*.17
        cap.roll = fore.roll
        cap.parent = fore.parent
        for j in (1,2):
            helper = bones.new(f"XN_Twist_{side}_{j}")
            helper.head = fore.head
            helper.tail = fore.tail
            helper.roll = fore.roll
            helper.parent = fore
        for digit, chain in zip(DIGITS, chains):
            if digit=="Pinky":
                chain = pinky_chain(chains)
            parent = bones["mixamorig:"+side+"Hand"]
            for j, start in enumerate(chain):
                # The last, unweighted marker records the distal axis after FBX conversion.
                bone = bones.new(f"XN_{side}_{digit}_{j}")
                bone.head = inv @ (Vector(start)*.001)
                end = chain[j+1] if j < 3 else Vector(start)*2-Vector(chain[2])
                bone.tail = inv @ (Vector(end)*.001)
                bone.use_deform = j < 3
                bone.parent = parent
                bone.use_connect = j > 0
                parent = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh = body.data
    edges = np.empty(len(mesh.edges)*2, np.int32)
    mesh.edges.foreach_get("vertices", edges)
    for side, chains in CHAINS.items():
        hand = body.vertex_groups["mixamorig:"+side+"Hand"]
        forearm = body.vertex_groups["mixamorig:"+side+"ForeArm"]
        ids = []
        for v in mesh.vertices:
            if sum(g.weight for g in v.groups if g.group in (hand.index,forearm.index))<.65:
                continue
            z = (body.matrix_world @ v.co).z*1000
            depth = z-1366 if side=="Left" else 887-z
            if depth < -23 or (side=="Right" and (body.matrix_world @ v.co).x>-.196):
                continue
            blend = min(1,(depth+23)/(32 if side=="Left" else 46))
            blend = blend*blend*(3-2*blend)
            for g in list(v.groups):
                body.vertex_groups[g.group].remove([v.index])
            hand.add([v.index],blend,"REPLACE")
            if blend<1:
                forearm.add([v.index],1-blend,"REPLACE")
            else:
                ids.append(v.index)
        assert len(ids)>5500
        xyz = np.array([body.matrix_world @ mesh.vertices[i].co for i in ids])*1000
        # Weld UV duplicates for diffusion, without joining adjacent fingers across air.
        p, index = np.unique(xyz.round(3), axis=0, return_inverse=True)
        index = index.ravel()
        lookup = np.full(len(mesh.vertices),-1)
        lookup[ids] = index
        pair = lookup[edges.reshape(-1,2)]
        pair = pair[pair.min(axis=1)>=0]
        a,b = np.vstack((pair,pair[:,::-1])).T
        degree = np.maximum(1,np.bincount(a,minlength=len(p)))
        starts = np.array(chains)[:,:3].reshape(-1,3)
        vec = np.diff(chains,axis=1).reshape(-1,3)
        t = ((p[:,None]-starts)*vec).sum(2)/(vec*vec).sum(1)
        delta = p[:,None]-starts-np.clip(t,0,1)[:,:,None]*vec
        distances = np.linalg.norm(delta,axis=2)
        # Follow each connected fingertip back to its web. In a curled hand
        # nearest-axis alone assigns the inside of the nail to the next digit.
        from bind_suiyue_fingers import connected_regions
        x,y,z = p.T
        if side=="Right":
            free = z<810
        else:
            free = (z>1440)|((x<256)&(y<-109)&(z>1384))|((x<223)&(y>-80)&(z>1400))
        owner = np.full(len(p),-1)
        for component in connected_regions(a,b,free):
            if len(component)<70:
                continue
            d = np.bincount(distances[component].argmin(1)//3).argmax()
            owner[component] = d
            print(side, DIGITS[d],len(component))
        assert set(owner)==set(range(-1,5))
        distances[(owner[:,None]>=0)&(owner[:,None]!=np.arange(15)//3)] = 1e6
        # The curled little finger returns to the base of the hand.
        # Keep palm points outside the fingertip component on the palm.
        if side=="Left":
            distances[(owner<0)&(z<1412),14] = 1e6
            distances[(owner<0)&(z<1412),11] = 1e6
        nearest = distances.argmin(1)
        row = np.arange(len(p))
        depth = t[row,nearest]*np.linalg.norm(vec,axis=1)[nearest]
        palm = ((nearest%3==0)&(depth<1)) | ((distances[row,nearest]>16)&(owner<0))
        weights = np.eye(16)[np.where(palm,0,nearest+1)]
        for _ in range(9):
            total = np.zeros_like(weights)
            np.add.at(total,a,weights[b])
            weights = .25*weights+.75*total/degree[:,None]
        shape_pinky(body,chains,p,weights,ids,index,a,b,degree)
        # The scan has tightly folded finger webs. Spread the palm-to-base
        # transition along the surface without blurring across the air gap
        # between curled tips and the palm.
        root = weights[:,[1,10,13]].sum(1)
        web = np.clip(4*root*weights[:,0],0,1)
        for _ in range(5):
            neighbours = np.zeros_like(web)
            np.maximum.at(neighbours,a,web[b])
            web = np.maximum(web,.84*neighbours)
        for _ in range(30):
            total = np.zeros_like(weights)
            np.add.at(total,a,weights[b])
            weights += .65*web[:,None]*(total/degree[:,None]-weights)
        groups = [hand]+[body.vertex_groups.new(name=f"XN_{side}_{d}_{j}") for d in DIGITS for j in range(3)]
        # Reserve a disjoint UV2 patch on the outward distal surface. This
        # follows the skin exactly through curls, without floating nail shells.
        loops = np.empty(len(mesh.loops),np.int32)
        mesh.loops.foreach_get("vertex_index",loops)
        tri = lookup[loops.reshape(-1,3)]
        chart = np.empty((len(loops),2),np.float32)
        mesh.uv_layers[1].uv.foreach_get("vector",chart.ravel())
        across = np.subtract(chains[4][0],chains[1][0]).astype(float)
        across /= np.linalg.norm(across)
        for d,chain in enumerate(chains):
            direction = np.subtract(chain[3],chain[2]).astype(float)
            direction /= np.linalg.norm(direction)
            dorsal = np.cross(direction,across)*(1 if side=="Left" else -1)
            if d==0:
                dorsal = -across+direction*np.dot(across,direction)
            dorsal /= np.linalg.norm(dorsal)
            width = np.cross(direction,dorsal)
            offset = p-chain[2]
            surface = (weights[:,3*d+3]>.48)&(offset@dorsal>1)
            patch = (tri>=0).all(1)&surface[tri].all(1)
            u,v = offset@width,offset@direction
            centre = np.median(u[surface])
            end = np.percentile(v[surface],99)
            radius = (5.5,4.7,4.8,4.3,3.8)[d]
            uv = np.column_stack(((u-centre)/radius,(v-end+radius*1.45)/(radius*1.15)))
            chart.reshape(-1,3,2)[patch] = 32+uv[tri[patch]]
        mesh.uv_layers[1].uv.foreach_set("vector",chart.ravel())
        for i,w in zip(ids,weights[index]):
            if w[0]>.999:
                continue
            for g in list(mesh.vertices[i].groups):
                body.vertex_groups[g.group].remove([i])
            keep = w.argsort()[-4:]
            w = w/w[keep].sum()
            for k in keep:
                if w[k]>1e-6:
                    groups[k].add([i],float(w[k]),'REPLACE')
        print(side,'digit weights',weights.sum(0).astype(int))

        # Share wrist roll along the forearm, keeping the olecranon stationary.
        helpers = [forearm]+[body.vertex_groups.new(name=f"XN_Twist_{side}_{j}") for j in (1,2)]
        base = rig.data.bones[forearm.name]
        origin = rig.matrix_world @ base.head_local
        span = (rig.matrix_world @ rig.data.bones[hand.name].head_local)-origin
        for v in mesh.vertices:
            amount = next((g.weight for g in v.groups if g.group==forearm.index),0)
            if amount < .0001:
                continue
            t = ((body.matrix_world @ v.co)-origin).dot(span)/span.length_squared
            if t<=.16:
                continue
            f = min(2.,(t-.16)*2/.76)
            for j,helper in enumerate(helpers):
                w = amount*max(0,1-abs(f-j))
                if w>.00001:
                    helper.add([v.index],w,"REPLACE")
                elif j==0:
                    helper.remove([v.index])

        # A centre influence retains the round elbow section when the originally
        # folded arm straightens. Use an angle bisector rather than averaging
        # opposite rotations in linear skinning.
        upper = body.vertex_groups["mixamorig:"+side+"Arm"]
        cap = body.vertex_groups.new(name="XN_Elbow_"+side)
        for v in mesh.vertices:
            rel = body.matrix_world @ v.co-origin
            if rel.length>.085:
                continue
            weights = {g.group:g.weight for g in v.groups}
            mass = weights.get(upper.index,0)+weights.get(forearm.index,0)
            if mass<.65:
                continue
            # The left elbow was sculpted fully folded, including its tip.
            t = (max(0,min(1,(1.195-(body.matrix_world @ v.co).z)/.055)) if side=="Left"
                 else max(0,min(1,(.065-abs(rel.dot(span.normalized())))/.055)))
            if not t:
                continue
            share = t*t*(3-2*t)
            for group in (upper,forearm):
                if group.index in weights:
                    group.add([v.index],weights[group.index]*(1-share),"REPLACE")
            cap.add([v.index],mass*share,"REPLACE")
