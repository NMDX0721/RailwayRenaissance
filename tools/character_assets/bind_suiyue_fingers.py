"""Fit and skin three phalanges per digit on the December Meshy Suiyue body."""

import bpy
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree


# Digit cross-section centers in the 1.70 m body's Blender rest frame.
DIGITS = {
    "Thumb": ((.299, -.010, .925), (.312, -.018, .903), (.321, -.020, .885), (.326, -.019, .869)),
    "Index": ((.316, .000, .872), (.325, -.002, .845), (.326, -.005, .825), (.324, -.007, .808)),
    "Middle": ((.318, .016, .869), (.322, .016, .834), (.317, .014, .808), (.313, .012, .789)),
    "Ring": ((.311, .031, .866), (.313, .033, .832), (.309, .033, .808), (.303, .034, .792)),
    "Pinky": ((.296, .044, .866), (.294, .049, .843), (.293, .051, .824), (.291, .052, .809)),
}
WEBS = ((.007, .853), (.024, .841), (.041, .849))


def smooth(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def connected_regions(edge_a, edge_b, mask):
    neighbors = [[] for _ in mask]
    both = mask[edge_a] & mask[edge_b]
    for a, b in zip(edge_a[both], edge_b[both]):
        neighbors[a].append(b)
        neighbors[b].append(a)
    seen = set()
    for start in np.flatnonzero(mask):
        if start in seen:
            continue
        component, pending = [], [start]
        seen.add(start)
        while pending:
            point = pending.pop()
            component.append(point)
            for neighbor in neighbors[point]:
                if neighbor not in seen:
                    pending.append(neighbor)
                    seen.add(neighbor)
        yield np.asarray(component)


def subdivide_finger_surface(body):
    """Add enough surface samples to round the tips without subdividing the body."""
    mesh = bmesh.new()
    try:
        mesh.from_mesh(body.data)
        world = body.matrix_world
        for vertex in mesh.verts:
            x, y, z = world @ vertex.co
            vertex.tag = abs(x) > .247 and .780 < z and (z < .872 or y < -.009 and z < .903)
        edges = [edge for edge in mesh.edges if all(vertex.tag for vertex in edge.verts)]
        bmesh.ops.subdivide_edges(mesh, edges=edges, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(mesh, faces=[face for face in mesh.faces if len(face.verts) > 3])
        mesh.to_mesh(body.data)
    finally:
        mesh.free()


def round_finger_webs(body):
    """Bring the deep scanned finger webs back towards the palm in the bind pose."""
    mesh = body.data
    world = body.matrix_world
    to_local = world.inverted().to_3x3()
    for vertex in mesh.vertices:
        x, y, z = world @ vertex.co
        if abs(x) < .262 or not .834 < z < .890:
            continue
        lift = 0.
        for center, base in WEBS:
            across = 1 - smooth(.001, .008, abs(y - center))
            along = smooth(base - .007, base + .002, z) * (1 - smooth(base + .006, base + .028, z))
            lift = max(lift, float(.009 * across * along))
        if lift > 0:
            vertex.co += to_local @ Vector((0, 0, lift))
    mesh.update()


def fit_finger_profiles(body):
    """Fit a smooth, tapered section to each of the four free finger shafts."""
    mesh = body.data
    world = body.matrix_world
    inverse = world.inverted().to_3x3()
    points = np.array([world @ vertex.co for vertex in mesh.vertices])
    edges = np.empty(len(mesh.edges) * 2, dtype=np.int32)
    mesh.edges.foreach_get("vertices", edges)
    edges = edges.reshape(-1, 2)
    for sign in (1, -1):
        ids = np.flatnonzero((points[:, 0] * sign > .25) & (points[:, 2] > .780) & (points[:, 2] < .856))
        _, first, weld = np.unique(np.round(points[ids] / .00014).astype(int), axis=0,
                                   return_index=True, return_inverse=True)
        coordinates = points[ids][first]
        lookup = np.full(len(points), -1, dtype=int)
        lookup[ids] = weld
        pairs = lookup[edges]
        a, b = np.unique(np.sort(pairs[(pairs >= 0).all(axis=1)], axis=1), axis=0).T
        movement = np.zeros_like(coordinates)
        profile_distance = np.full(len(coordinates), np.inf)
        for component in connected_regions(a, b, coordinates[:, 2] < .838):
            shaft = coordinates[component]
            if len(shaft) < 100:
                continue
            floor = shaft[:, 2].min()
            anchors, centers, radii = [], [], []
            for height in np.arange(floor + .010, .838, .003):
                ring = shaft[np.abs(shaft[:, 2] - height) < .0026, :2]
                if len(ring) < 12:
                    continue
                low, high = np.percentile(ring, [2, 98], axis=0)
                anchors.append(height)
                centers.append((low + high) * .5)
                radii.append((high - low) * .5)
            if len(anchors) < 3:
                continue
            normal_size = np.median(radii, axis=0)
            tip_center = np.median(shaft[shaft[:, 2] < floor + .010, 1])
            digit = int(np.argmin(np.abs(np.array([-.007, .013, .033, .051]) - tip_center)))
            # Blend into the open knuckle above the free shaft. The wider transition
            # avoids a step in cross-section where the original scanned profile resumes.
            end = (.854, .846, .846, .851)[digit]
            support = np.union1d(component, np.flatnonzero((coordinates[:, 2] >= .838) & (coordinates[:, 2] < end)))
            z = coordinates[support, 2]
            centers = np.column_stack([np.polyval(np.polyfit(anchors, axis, 1), z) for axis in np.asarray(centers).T])
            offset = coordinates[support, :2] - centers
            polar = offset / np.maximum(normal_size, .002)
            length = np.maximum(np.linalg.norm(polar, axis=1), .001)
            cap = np.clip((z - floor) / .010, 0, 1)
            taper = np.sqrt(cap * (2 - cap)) * (.92 + .08 * smooth(floor + .010, .834, z))
            goal = offset * (taper / length)[:, None]
            ownership = np.isin(support, component)
            use = ownership | ((z >= .838) & (length <= 1.35) & (length < profile_distance[support]))
            blend = (.98 * (1 - smooth(.833, end, z)))[:, None]
            movement[support[use], :2] = (np.clip(goal - offset, -.0045, .0045) * blend)[use]
            profile_distance[support[use]] = length[use]
        for index, node in zip(ids, weld):
            mesh.vertices[int(index)].co += inverse @ Vector(movement[node])
    mesh.update()


def fair_hand_surface(body, iterations):
    """Fair the scanned finger outline across existing seams and keep the arm fixed."""
    mesh = body.data
    points = np.array([body.matrix_world @ vertex.co for vertex in mesh.vertices])
    amount = smooth(.236, .264, np.abs(points[:, 0])) * (1 - smooth(.928, .960, points[:, 2]))
    amount *= smooth(.773, .787, points[:, 2])
    selected = amount > 0
    keys, first, weld = np.unique(np.round(points[selected] / .0001).astype(int), axis=0,
                                  return_index=True, return_inverse=True)
    original = points[selected][first]
    gain = amount[selected][first, None]
    lookup = np.full(len(points), -1, dtype=int)
    lookup[selected] = weld
    ends = np.empty(len(mesh.edges) * 2, dtype=np.int32)
    mesh.edges.foreach_get("vertices", ends)
    pairs = lookup[ends.reshape(-1, 2)]
    a, b = np.unique(np.sort(pairs[(pairs >= 0).all(axis=1)], axis=1), axis=0).T
    degree = np.maximum(1, np.bincount(np.r_[a, b], minlength=len(keys)))[:, None]
    current = original.copy()
    for _ in range(iterations):
        for coefficient in (.5, -.41):
            total = np.zeros_like(current)
            np.add.at(total, a, current[b] - current[a])
            np.add.at(total, b, current[a] - current[b])
            current += coefficient * gain * total / degree
    # Hold the UV seams together without flattening the small bevel on the tips.
    change = current - original
    change *= np.minimum(1, .0032 / np.maximum(np.linalg.norm(change, axis=1), 1e-8))[:, None]
    inverse = body.matrix_world.inverted().to_3x3()
    for index, node in zip(np.flatnonzero(selected), weld):
        mesh.vertices[int(index)].co += inverse @ Vector(change[node])
    mesh.update()
    print(f"Faired {len(keys):,} palm and finger surface points")
    return amount


def make_fingernails(body, rig):
    """Fit nail plates to the dorsal surface and transfer skin weights from each hit triangle."""
    world = body.matrix_world
    points = [world @ v.co for v in body.data.vertices]
    triangles = []
    for poly in body.data.polygons:
        center = world @ poly.center
        if abs(center.x) > .242 and .780 < center.z < .918:
            triangles.append(tuple(poly.vertices))
    surface = BVHTree.FromPolygons(points, triangles, all_triangles=True)
    inverse = rig.matrix_world.inverted()
    vertices, faces, weights = [], [], []
    columns, rows = 11, 13
    for (digit, joints), width, length in zip(DIGITS.items(), (.0057, .0048, .0049, .0046, .0039),
                                              (.015, .013, .014, .0135, .0105)):
        distal, tip = np.asarray(joints[-2:])
        for sign in (1, -1):
            start = len(vertices)
            for j in range(rows):
                along = j / (rows - 1)
                for i in range(columns):
                    across = 2 * i / (columns - 1) - 1
                    z = tip[2] + .0044 + length * along + .0015 * across ** 2 * (1 - 2 * along)
                    y = np.interp(z, (tip[2], distal[2]), (tip[1], distal[1]))
                    offset = width * across * (.80 + .20 * np.sin(np.pi * along))
                    for _ in range(6):
                        hit, normal, index, _ = surface.ray_cast(Vector((.36 * sign, y + offset, z)), Vector((-sign, 0, 0)), .13)
                        if hit is not None and normal.x * sign > .40:
                            break
                        offset *= .8
                    else:
                        raise ValueError(f"Missing dorsal surface for {digit}, side {sign}, sample {i}/{j}")
                    tri = triangles[index]
                    ratios = np.array([1 / max((hit - points[k]).length, .00001) for k in tri])
                    ratios /= ratios.sum()
                    influence = {}
                    for k, ratio in zip(tri, ratios):
                        for group in body.data.vertices[k].groups:
                            influence[group.group] = influence.get(group.group, 0.) + group.weight * float(ratio)
                    keep = sorted(influence.items(), key=lambda item: -item[1])[:4]
                    total = sum(w for _, w in keep)
                    weights.append([(group, w / total) for group, w in keep])
                    dome = (1 - across * across) * np.sin(np.pi * along)
                    vertices.append(inverse @ (hit + Vector((sign * (.00016 + .00022 * dome), 0, 0))))
            for j in range(rows - 1):
                for i in range(columns - 1):
                    a = start + j * columns + i
                    face = (a, a + 1, a + columns + 1, a + columns)
                    faces.append(face if sign > 0 else face[::-1])
    mesh = bpy.data.meshes.new("Suiyue_Nails")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    nails = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(nails)
    nails.parent = rig
    nails.modifiers.new("Armature", "ARMATURE").object = rig
    groups = {index: nails.vertex_groups.new(name=body.vertex_groups[index].name)
              for index in sorted({group for entry in weights for group, _ in entry})}
    for i, entry in enumerate(weights):
        for group, weight in entry:
            groups[group].add([i], weight, "REPLACE")
    for name in ("Suiyue_Nail_Plate", "Suiyue_Nail_Free_Edge"):
        mesh.materials.append(bpy.data.materials.new(name))
    for face in mesh.polygons:
        face.use_smooth = True
        face.material_index = int(face.index % ((rows - 1) * (columns - 1)) < columns - 1)
    return nails


def add_middle_web_correctives(body):
    world = body.matrix_world
    points = np.array([world @ vertex.co for vertex in body.data.vertices])
    x, y, z = points.T
    inverse = world.inverted().to_3x3()
    for name, sign in (("Left", 1), ("Right", -1)):
        # Bring the web between the extended and folded digits closer to the palm only in the gesture.
        web = np.zeros(len(points))
        for center, root in WEBS[:2]:
            across = 1 - smooth(.001, .008, abs(y - center))
            height = smooth(root - .008, root + .003, z) * (1 - smooth(root + .007, root + .022, z))
            web = np.maximum(web, across * height)
        mask = smooth(.257, .283, x * sign)
        web *= mask
        # Give the middle proximal segment a smooth transition into the thinner shaft.
        pad = mask * (1 - smooth(.003, .009, abs(y - .016)))
        pad *= smooth(.830, .841, z) * (1 - smooth(.846, .860, z))
        pad *= smooth(.320, .327, x * sign)
        key = body.shape_key_add(name=f"Middle_Web_{name}", from_mix=False)
        for index in np.flatnonzero((web > .005) | (pad > .005)):
            key.data[int(index)].co += inverse @ Vector((sign * (.0023 * pad[index] - .0045 * web[index]),
                                                          0, .008 * web[index]))


def bind_fingers(body, rig):
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    inverse = rig.matrix_world.inverted()
    for side, sign in (("Left", 1), ("Right", -1)):
        wrist = rig.data.edit_bones[f"mixamorig:{side}Hand"]
        for digit, joints in DIGITS.items():
            parent = wrist
            for i, (start, end) in enumerate(zip(joints, joints[1:]), 1):
                bone = rig.data.edit_bones.new(f"{wrist.name}{digit}{i}")
                bone.head = inverse @ Vector((sign * start[0], *start[1:]))
                bone.tail = inverse @ Vector((sign * end[0], *end[1:]))
                bone.parent = parent
                bone.use_connect = i > 1
                bone.align_roll(inverse.to_3x3() @ Vector((-sign, 0, 0)))
                parent = bone
    bpy.ops.object.mode_set(mode="OBJECT")

    points = np.array([body.matrix_world @ vertex.co for vertex in body.data.vertices])
    for side, sign in (("Left", 1), ("Right", -1)):
        prefix = f"mixamorig:{side}Hand"
        wrist = body.vertex_groups[prefix]
        indices = np.flatnonzero((sign * points[:, 0] > .242) & (points[:, 2] < .946) & (points[:, 2] > .780))
        local = points[indices] * (sign, 1, 1)
        _, first, weld = np.unique(np.round(local / .00014).astype(int), axis=0,
                                   return_index=True, return_inverse=True)
        local = local[first]
        distances = []
        for joints in DIGITS.values():
            start, end = np.array(joints[:-1]), np.array(joints[1:])
            spans = end - start
            offsets = local[:, None, :] - start[None, :, :]
            t = np.clip(np.sum(offsets * spans, axis=2) / np.sum(spans ** 2, axis=1), 0, 1)
            distances.append(np.min(np.sum((offsets - t[:, :, None] * spans) ** 2, axis=2), axis=1))
        distances = np.asarray(distances)
        nearest = np.argmin(distances, axis=0)
        lookup = np.full(len(points), -1, dtype=int)
        lookup[indices] = weld
        ends = np.empty(len(body.data.edges) * 2, dtype=np.int32)
        body.data.edges.foreach_get("vertices", ends)
        pairs = lookup[ends.reshape(-1, 2)]
        a, b = np.unique(np.sort(pairs[(pairs >= 0).all(axis=1)], axis=1), axis=0).T
        distal = local[:, 2] < .838
        # The four free tips form separate connected pieces below their webs. Keep
        # all vertices of each piece with its actual digit, including seam copies.
        owned = np.full(len(local), -1, dtype=int)
        for component in connected_regions(a, b, distal):
            if len(component) >= 100:
                owned[component] = np.bincount(nearest[component], minlength=len(DIGITS)).argmax()
        for height in (.845, .851):
            for component in connected_regions(a, b, local[:, 2] < height):
                labels = np.unique(owned[component][owned[component] >= 0])
                if len(labels) == 1:
                    owned[component] = labels[0]
        known = np.flatnonzero(owned >= 0)
        other = np.flatnonzero(distal & (owned < 0))
        tree = KDTree(len(known))
        for point in known:
            tree.insert(local[point], int(point))
        tree.balance()
        for point in other:
            _, anchor, _ = tree.find(local[point])
            owned[point] = owned[anchor]
        nearest[owned >= 0] = owned[owned >= 0]

        groups = [body.vertex_groups.new(name=f"{prefix}{digit}{joint}") for digit in DIGITS for joint in range(1, 4)]
        distribution = np.zeros((len(local), len(groups)), dtype=np.float32)
        for digit_index, joints in enumerate(DIGITS.values()):
            ids = np.flatnonzero(nearest == digit_index)
            z = local[ids, 2]
            base, first, second, _ = (p[2] for p in joints)
            area = 1 - smooth(.016, .025, np.sqrt(distances[digit_index, ids]))
            amount = (1 - smooth(base - .011, base + .008, z)) * np.where(distal[ids], 1., area)
            first_mix = 1 - smooth(first - .007, first + .006, z)
            second_mix = 1 - smooth(second - .006, second + .005, z)
            shares = np.column_stack((1 - first_mix, first_mix * (1 - second_mix), second_mix))
            distribution[ids, digit_index * 3:digit_index * 3 + 3] = shares * amount[:, None]

        # Average along actual surface edges around the web. The free tips stay
        # isolated, while the joined skin shares the neighboring bones gradually.
        degree = np.maximum(1, np.bincount(np.r_[a, b], minlength=len(local)))[:, None]
        gain = .76 * smooth(.819, .851, local[:, 2])[:, None]
        isolated = distribution.copy()
        for _ in range(36):
            delta = np.zeros_like(distribution)
            np.add.at(delta, a, distribution[b] - distribution[a])
            np.add.at(delta, b, distribution[a] - distribution[b])
            distribution += gain * delta / degree
        same_digit = ((owned >= 0) * (1 - smooth(.829, .847, local[:, 2])))[:, None]
        distribution += same_digit * (isolated - distribution)

        # The center of the web remains supported by the palm through asymmetric
        # poses. It can stretch gently without following either fingertip.
        y, z = local[:, 1], local[:, 2]
        web = np.zeros(len(local))
        for center, base in WEBS:
            across = 1 - smooth(.0015, .007, abs(y - center))
            height = smooth(base - .003, base + .005, z) * (1 - smooth(base + .013, base + .027, z))
            web = np.maximum(web, across * height)
        distribution *= (1 - .38 * web)[:, None]

        group_counts = np.zeros(len(groups), dtype=int)
        for index, row in zip(indices, weld):
            factors = distribution[row]
            if factors.sum() < .003:
                continue
            vertex = body.data.vertices[int(index)]
            original = [(g.group, g.weight) for g in vertex.groups]
            wrist_weight = next((w for g, w in original if g == wrist.index), 0.)
            # Keep the input wrist transition on the forearm, then give the palm
            # a clean wrist weight before redistributing it into the digits.
            palm = 1 - smooth(.910, .939, local[row, 2])
            wrist_weight = palm + (1 - palm) * wrist_weight
            effective = factors * wrist_weight
            weights = [(g, w * (1 - palm)) for g, w in original if g != wrist.index]
            weights.append((wrist.index, wrist_weight - float(effective.sum())))
            weights.extend((g.index, float(w)) for g, w in zip(groups, effective))
            retained = sorted((pair for pair in weights if pair[1] >= .002), key=lambda pair: -pair[1])[:4]
            total = sum(w for _, w in retained)
            for g, _ in original:
                body.vertex_groups[g].remove([int(index)])
            for g, w in retained:
                body.vertex_groups[g].add([int(index)], w / total, "REPLACE")
                if groups[0].index <= g <= groups[-1].index:
                    group_counts[g - groups[0].index] += 1
        if (group_counts < 10).any():
            raise ValueError(f"Missing finger skinning on {side}: {group_counts.tolist()}")
        print(f"{side} finger weighted vertices by joint: {group_counts.tolist()}")
