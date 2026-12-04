"""Build the Unity FBX inputs from the three Meshy rig exports using Blender."""

import pathlib
import sys
import math

import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree


# Fitted to the side and front projections of this character's actual hand mesh, in metres.
FINGERS = {
    "Thumb": ((.496, .002, .861), (.490, -.016, .824), (.486, -.026, .780)),
    "Index": ((.520, .005, .820), (.517, -.002, .775), (.510, -.004, .740)),
    "Middle": ((.533, .029, .817), (.531, .025, .771), (.515, .022, .725)),
    "Ring": ((.543, .052, .823), (.537, .053, .777), (.524, .050, .740)),
    "Pinky": ((.548, .076, .832), (.541, .078, .792), (.530, .075, .764)),
}

# Lateral channel center, half-width, source height and proximal correction in metres.
FINGER_WEBS = ((-.010, .0065, .807, .0095), (.0105, .0075, .786, .016),
               (.0393, .0078, .788, .015), (.0648, .0070, .795, .013))

BODY_REGIONS = {
    "Chest_L": ("Spine", (.132, -.162, 1.255), (.157, .142, .125), .20),
    "Chest_R": ("Spine", (-.140, -.162, 1.255), (.157, .142, .125), .20),
    "Belly": ("Spine01", (-.004, -.224, 1.014), (.285, .174, .222), .49),
    "Glute_L": ("LeftUpLeg", (.144, .268, .822), (.145, .125, .142), .19),
    "Glute_R": ("RightUpLeg", (-.152, .268, .822), (.145, .125, .142), .19),
}


def project_segment(point, start, end):
    direction = end - start
    t = max(0., min(1., (point - start).dot(direction) / direction.length_squared))
    return (point - start - t * direction).length_squared


def smoothstep(edge0, edge1, value):
    t = min(1., max(0., (value - edge0) / (edge1 - edge0)))
    return t * t * (3. - 2. * t)


def refine_face_surface(mesh):
    """Soften the cheek and jaw facets without moving the eyes, nose or lip line."""
    def mask(x, y, z):
        if not (-.090 < x < .090 and -.102 < y < -.022 and 1.423 < z < 1.551):
            return 0.
        cheeks = smoothstep(.024, .055, abs(x)) * (1. - smoothstep(1.516, 1.546, z))
        chin = (1. - smoothstep(1.455, 1.478, z)) * smoothstep(1.428, 1.443, z)
        return max(cheeks, chin) * smoothstep(-.022, -.045, y)

    soften_surface(mesh, mask, .0018, 4)


def refine_hand_surface(mesh):
    """Round palm and knuckle facets while keeping the wrist seam and fingertip silhouettes."""
    def mask(x, y, z):
        if not (.445 < abs(x) < .57 and -.045 < y < .115 and .73 < z < .89):
            return 0.
        return smoothstep(.445, .477, abs(x)) * smoothstep(.73, .77, z) * (1 - smoothstep(.857, .89, z))

    soften_surface(mesh, mask, .0013, 5)

    def palm_mask(x, y, z):
        palm = smoothstep(.466, .499, abs(x)) * (1. - smoothstep(.554, .577, abs(x)))
        palm *= smoothstep(-.022, .005, y) * (1. - smoothstep(.073, .098, y))
        return palm * smoothstep(.798, .822, z) * (1. - smoothstep(.855, .874, z))

    soften_surface(mesh, palm_mask, .0035, 12)

    # Shape each distal digit around its own rest axis. The wrist and thumb web keep their volume.
    guides = {digit: (Vector(bend), Vector(tip), shift)
              for (digit, (_, bend, tip)), shift in
              zip(FINGERS.items(), (-.0013, -.0028, -.0008, .0011, .0028))}
    ownership = distal_digit_owners(mesh)
    to_local = mesh.matrix_world.inverted().to_3x3()
    shaped = 0
    for vertex in mesh.data.vertices:
        world = mesh.matrix_world @ vertex.co
        x, y, z = world
        if not (.461 < abs(x) < .568 and -.045 < y < .102 and .716 < z < .832):
            continue
        side = 1. if x > 0. else -1.
        point = Vector(((x + (.007 if side < 0 else 0.)) * side, y, z))
        guide = guides.get(ownership.get(vertex.index))
        if guide is None:
            guide = min(guides.values(), key=lambda path: project_segment(point, path[0], path[1]))
        start, tip, shift = guide
        axis = tip - start
        t = (point - start).dot(axis) / axis.length_squared
        distance = project_segment(point, start, tip)
        strength = smoothstep(.14, .89, t) * (1 - smoothstep(.00020, .00034, distance))
        if strength <= .001:
            continue
        radial = point - start - axis * t
        change = (Vector((0., shift, 0.)) - radial * .14) * strength
        vertex.co += to_local @ Vector((change.x * side, change.y, change.z))
        shaped += 1
    mesh.data.update()
    print(f"[Protagonist rig] Rounded and separated {shaped} fingertip vertices")


def refine_finger_webs(mesh):
    """Retract the source's distal webbing toward the knuckles, keeping the skin closed."""
    # Each channel is fitted in the hand's rest frame. The thumb web sits higher.
    to_local = mesh.matrix_world.inverted().to_3x3()
    adjusted = 0
    for vertex in mesh.data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        if not (.455 < abs(x) < .573 and -.033 < y < .089 and .759 < z < .845):
            continue
        shift = Vector()
        for center, width, valley, lift in FINGER_WEBS:
            distance = y - (center + .12 * (z - valley))
            across = 1. - smoothstep(width * .28, width, abs(distance))
            along = smoothstep(valley - .026, valley - .006, z) * (1. - smoothstep(valley + .008, valley + .043, z))
            shift.z += across * along * lift
            shift.y += along * across * (.0017 * max(-1., min(1., distance / (width * .45))))
        if shift.length_squared > 1e-9:
            vertex.co += to_local @ shift
            adjusted += 1
    mesh.data.update()
    # Round the raised rims after moving the web. Only connected surface
    # neighbors contribute, leaving the gaps between the free digits open.
    def rim_mask(x, y, z):
        if not (.455 < abs(x) < .573 and .779 < z < .853):
            return 0.
        strength = 0.
        for center, width, valley, lift in FINGER_WEBS:
            across = abs(y - center - .12 * (z - valley))
            along = abs(z - valley - lift)
            strength = max(strength, (1. - smoothstep(width * .55, width * 1.65, across)) *
                           (1. - smoothstep(.008, .024, along)))
        return strength

    soften_surface(mesh, rim_mask, .003, 10)
    positions = [mesh.matrix_world @ vertex.co for vertex in mesh.data.vertices]
    surface = BVHTree.FromPolygons(positions, [tuple(face.vertices) for face in mesh.data.polygons])
    section_low, section_step = .826, .002
    heel_sections = {}
    for sign in (-1., 1.):
        sections = []
        for index in range(28):
            height = section_low + index * section_step
            ends = []
            for along in (.018, .078):
                hit, normal, _, _ = surface.ray_cast(Vector((sign * .426, along, height)),
                                                     Vector((sign, 0., 0.)), .13)
                ends.append(abs(hit.x) if hit is not None and -sign * normal.x > .10 else None)
            sections.append(ends)
        heel_sections[sign] = sections
    # Support the palmar pad where the four proximal fingers meet the hand.
    # The transverse rest sections slope inward toward the wrist.
    normal_matrix = mesh.matrix_world.to_3x3().inverted().transposed()
    pad_normals, pad_vertices = {}, []
    for vertex in mesh.data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        if not (.448 < abs(x) < .56 and -.003 < y < .083 and .804 < z < .879):
            continue
        key = tuple(round(value, 5) for value in (x, y, z))
        pad_normals[key] = pad_normals.get(key, Vector()) + normal_matrix @ vertex.normal
        pad_vertices.append((vertex, key))
    for vertex, key in pad_vertices:
        x, y, z = key
        pad = .518 - .87 * (z - .808)
        depth = abs(x) - pad
        lateral = smoothstep(-.003, .009, y) * (1. - smoothstep(.069, .083, y))
        axial = smoothstep(.804, .812, z) * (1. - smoothstep(.822, .832, z))
        facing = pad_normals[key].normalized()
        side = math.copysign(1., x)
        pad_lift = min(.004, depth) * lateral * axial if 0. < depth < .019 else 0.
        # Fit one shallow arc between the two sides of each palm section.
        # Fade at the wrist and link sections by height so no ridge forms at their ends.
        heel_lift = 0.
        if section_low <= z and .018 < y < .078:
            row = (z - section_low) / section_step
            index = int(row)
            across = (y - .018) / .060
            lower, upper = heel_sections[side][index:index + 2]
            if all(value is not None for value in (*lower, *upper)):
                easing = row - index
                near, far = (a + (b - a) * easing for a, b in zip(lower, upper))
                arc = near + (far - near) * across - .003 * 4. * across * (1. - across)
                edge = smoothstep(0., .19, across) * (1. - smoothstep(.81, 1., across))
                length = smoothstep(.827, .842, z) * (1. - smoothstep(.866, .879, z))
                hit, _, _, _ = surface.ray_cast(Vector((side * .426, y, z)), Vector((side, 0., 0.)), .13)
                if hit is not None:
                    surface_layer = smoothstep(.012, .003, abs(x - hit.x))
                    correction = max(-.011, min(.017, abs(x) - arc))
                    heel_lift = correction * edge * length * surface_layer
        amount = pad_lift * smoothstep(.12, .78, -side * facing.x) + heel_lift
        vertex.co += to_local @ Vector((-side * amount, 0., 0.))
    mesh.data.update()
    print(f"[Protagonist rig] Restored four finger gaps on {adjusted} vertices")


def sculpt_hand_details(mesh):
    """Sculpt dorsal knuckles, hinge creases, and low-profile nail beds in the skin mesh."""
    guides = [(Vector(root), Vector(bend), Vector(tip)) for root, bend, tip in FINGERS.values()]
    to_local = mesh.matrix_world.inverted().to_3x3()
    affected = 0
    for vertex in mesh.data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        if not (.48 < abs(x) < .574 and -.041 < y < .094 and .72 < z < .854):
            continue
        side = 1. if x > 0. else -1.
        sample = Vector((abs(x) - (.007 if side < 0 else 0.), y, z))
        root, hinge, tip = min(guides, key=lambda guide:
            min(project_segment(sample, guide[0], guide[1]), project_segment(sample, guide[1], guide[2])))
        axis = (tip - hinge).normalized()
        distance = (sample - hinge).dot(axis)
        axis_point = hinge + axis * distance
        radial = sample - axis_point
        dorsal = smoothstep(.001, .008, radial.x)
        if radial.length > .017:
            continue
        width = 1. - smoothstep(.0035, .0105, abs(radial.y))
        knuckle = .0024 * math.exp(-((distance + .003) / .009) ** 2)
        fold = -.00095 * math.exp(-((distance - .003) / .0032) ** 2)
        palmar = smoothstep(.001, .007, -radial.x)
        crease = .00075 * math.exp(-((distance - .0015) / .0035) ** 2)
        crease += .00040 * math.exp(-((distance - .008) / .0025) ** 2)
        lift = dorsal * width * (knuckle + fold) + palmar * width * crease
        if abs(lift) > .00008:
            vertex.co += to_local @ Vector((side * lift, 0., 0.))
            affected += 1
    mesh.data.update()
    print(f"[Protagonist rig] Sculpted knuckle folds on {affected} vertices")


def sculpt_nails(mesh, armature):
    guides = {}
    for side, sign in (("Left", 1.), ("Right", -1.)):
        for digit in FINGERS:
            name = f"{side}Hand{digit}3"
            bone = armature.data.bones[name]
            base = armature.matrix_world @ bone.head_local
            tip = armature.matrix_world @ bone.tail_local
            reach = (tip - base).normalized()
            across = reach.cross(Vector((sign, 0., 0.))).normalized()
            dorsal = across.cross(reach)
            guides[mesh.vertex_groups[name].index] = (tip, reach, across, dorsal, digit)
    nails = {}
    to_local = mesh.matrix_world.inverted().to_3x3()
    for vertex in mesh.data.vertices:
        x, y, z = point = mesh.matrix_world @ vertex.co
        if not (.452 < abs(x) < .575 and -.05 < y < .106 and .715 < z < .806):
            continue
        assignment = max(vertex.groups, key=lambda group: group.weight, default=None)
        if assignment is None or assignment.group not in guides:
            continue
        tip, reach, across, dorsal, digit = guides[assignment.group]
        offset = point - tip
        half_width = .009 if digit == "Thumb" else .0075 if digit == "Pinky" else .0084
        nail_length = .010 if digit in ("Thumb", "Pinky") else .0125
        ellipse = ((offset.dot(reach) + .008) / nail_length) ** 2 + (offset.dot(across) / half_width) ** 2
        on_back = smoothstep(.0015, .006, offset.dot(dorsal))
        amount = (1. - smoothstep(.68, 1.28, ellipse)) * on_back
        if amount > .02:
            vertex.co += to_local @ (dorsal * (.0017 * amount))
            nails[vertex.index] = amount
    mesh.data.update()
    print(f"[Protagonist rig] Fitted nail plates on {len(nails)} vertices")
    return nails


def cuff_rounding(y):
    t = min(1., abs(y - .041) / .049)
    return .009 * (1. - t * t) ** 2


def wrist_distance(x, y, z):
    return z - (.874 + .11 * (abs(x) - .477) + cuff_rounding(y))


CUFF_LIP_Z = .907
CUFF_LIP_SLOPE = .036
CUFF_LIP_Y_TILT = -.045
CUFF_REPAIR_WIDTH = .012


def cuff_distance(x, y, z):
    return z - (CUFF_LIP_Z + CUFF_LIP_SLOPE * (abs(x) - .477) + CUFF_LIP_Y_TILT * (y - .045))


def cut_cuff_boundary(mesh):
    """Split wrist faces where the fabric meets the skin so atlas faces end at one edge."""
    edit = bmesh.new()
    edit.from_mesh(mesh.data)
    to_local = mesh.matrix_world.inverted()
    # Cut at the thicker cuff's lip, beyond the exposed length of wrist.
    # Skin and fabric share the vertices inserted by the cut.
    for side in (-1., 1.):
        normal = Vector((-CUFF_LIP_SLOPE * side, -CUFF_LIP_Y_TILT, 1.))
        for edge_offset in (0., CUFF_REPAIR_WIDTH):
            center = Vector((side * .477, .045, CUFF_LIP_Z + edge_offset))
            candidates = set()
            for face in edit.faces:
                points = [mesh.matrix_world @ vertex.co for vertex in face.verts]
                if not all(side * p.x > .415 and -.085 < p.y < .148 for p in points):
                    continue
                distances = [(point - center).dot(normal) for point in points]
                if min(distances) < -1e-6 and max(distances) > 1e-6:
                    candidates.update((face, *face.edges, *face.verts))
            if candidates:
                bmesh.ops.bisect_plane(edit, geom=list(candidates), dist=1e-6,
                                       plane_co=to_local @ center,
                                       plane_no=(mesh.matrix_world.to_3x3().transposed() @ normal).normalized())
    edit.to_mesh(mesh.data)
    edit.free()
    mesh.data.update()


def repair_hand_uvs(mesh, albedo):
    """Move dark finger-web and doubled cuff pixels to clean patches of the same atlas."""
    from array import array

    image = bpy.data.images.load(str(albedo), check_existing=True)
    width, height = image.size
    pixels = array("f", [0.]) * (width * height * 4)
    image.pixels.foreach_get(pixels)
    uv_layer = mesh.data.uv_layers.active.data
    sleeve = lower_sleeve_vertices(mesh)
    positions = [mesh.matrix_world @ vertex.co for vertex in mesh.data.vertices]

    def tone(uv):
        offset = 4 * ((int(uv.y * height) % height) * width + int(uv.x * width) % width)
        red, green, blue = pixels[offset:offset + 3]
        return (red + green + blue) / 3.

    samples = {role: [] for role in (-2, -1, 1, 2)}
    repairs = []
    cuff_faces = {-1: [], 1: []}
    for face in mesh.data.polygons:
        point = sum((positions[index] for index in face.vertices), Vector()) / len(face.vertices)
        x, y, z = point
        if not (.385 < abs(x) < .58 and -.081 < y < .146 and .756 < z < .953):
            continue
        skin_edge = cuff_distance(x, y, z)
        lip = .421 < abs(x) < .575 and -.079 < y < .137 and 0. <= skin_edge < CUFF_REPAIR_WIDTH
        if z > .865 and not lip and not all(sleeve.get(index, False) for index in face.vertices):
            continue
        side = 1 if x > 0 else -1
        uvs = [uv_layer[index].uv.copy() for index in face.loop_indices]
        center = sum(uvs, Vector((0., 0.))) / len(uvs)
        light = [tone(uv) for uv in (*uvs, center)]
        if .828 < z < .876 and min(light) > .57:
            samples[side].append((point, center))
        if .889 < z < .953 and skin_edge >= CUFF_REPAIR_WIDTH and max(light) < .30:
            samples[side * 2].append((point, center))
        # Across the wrists the original atlas alternates skin and black trim.
        # Keep a single fabric edge; the trim elsewhere on the cuff stays intact.
        inside_cuff = .865 < z < .946
        if lip:
            cuff_faces[side].append(face)
        elif inside_cuff and skin_edge < 0. and min(light) < .55:
            repairs.append((side, point, face, center, uvs))
        elif inside_cuff and skin_edge >= 0. and max(light) > .34:
            repairs.append((side * 2, point, face, center, uvs))
        elif z < .828 and min(light) < .36:
            repairs.append((side, point, face, center, uvs))

    trees = {}
    for role, group in samples.items():
        if not group:
            raise RuntimeError(f"No matching atlas sample for hand UV role {role}")
        tree = KDTree(len(group))
        for index, (point, _) in enumerate(group):
            tree.insert(point, index)
        tree.balance()
        trees[role] = tree

    for role, point, face, center, old_uvs in repairs:
        _, sample, _ = trees[role].find(point)
        target = samples[role][sample][1]
        for loop_index, uv in zip(face.loop_indices, old_uvs):
            candidate = target + (uv - center) * .22
            accept = tone(candidate) > .54 if abs(role) == 1 else tone(candidate) < .32
            uv_layer[loop_index].uv = candidate if accept else target

    for side, faces in cuff_faces.items():
        fabric = samples[side * 2]
        nearby = [uv for point, uv in fabric if cuff_distance(*point) < .045]
        nearby = nearby or [uv for _, uv in fabric]
        lights = sorted(tone(uv) for uv in nearby)
        target_tone = lights[len(lights) // 2]

        def swatch_score(uv):
            values = [tone(uv + Vector((u / width, v / height)))
                      for u in (-4, 0, 4) for v in (-3, 0, 3)]
            return (max(values) - min(values)) * 2. + abs(sum(values) / len(values) - target_tone)

        anchor = min(nearby, key=swatch_score)
        for face in faces:
            for index in face.loop_indices:
                x, y, z = positions[mesh.data.loops[index].vertex_index]
                uv_layer[index].uv = anchor + Vector(((y - .035) * 27. / width,
                                                       (cuff_distance(x, y, z) - .006) * 130. / height))
    bpy.data.images.remove(image)
    print(f"[Protagonist rig] Repaired {len(repairs)} wrist and finger-web UV faces and "
          f"mapped {sum(map(len, cuff_faces.values()))} cuff faces continuously")


def refine_waist_hem(mesh):
    """Round the shirt-to-trouser transition and the edge of each cuff."""
    def mask(x, y, z):
        cuff = abs(x)
        if .43 < cuff < .575 and -.05 < y < .145 and .876 < z < .971:
            return smoothstep(.43, .47, cuff) * (1 - smoothstep(.54, .575, cuff)) * (
                smoothstep(.876, .903, z) * (1 - smoothstep(.943, .971, z)))
        if abs(x) > .30 or not (.825 < z < 1.015) or y > -.097:
            return 0.
        return (1 - smoothstep(.205, .30, abs(x))) * (1 - smoothstep(-.18, -.097, y)) * (
            smoothstep(.825, .878, z) * (1 - smoothstep(.953, 1.015, z)))

    soften_surface(mesh, mask, .0028, 6)


def refine_hand_seams(mesh):
    """Share weights and smooth surface normals across duplicate hand vertices at UV cuts."""
    data = mesh.data
    tags, clusters = {}, {}
    for vertex in data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        inside_hand = .421 < abs(x) < .61 and -.09 < y < .15 and .711 < z < .960
        jacket_hinge = .291 < abs(x) < .478 and -.172 < y < .181 and .921 < z < 1.128
        if not (inside_hand or jacket_hinge):
            continue
        key = (round(x, 5), round(y, 5), round(z, 5))
        tags[vertex.index] = key
        clusters.setdefault(key, []).append(vertex.index)

    adjacent = {key: set() for key in clusters}
    for edge in data.edges:
        a, b = (tags.get(index) for index in edge.vertices)
        if a is not None and b is not None and a != b:
            adjacent[a].add(b)
            adjacent[b].add(a)

    weights = {}
    for key, vertices in clusters.items():
        combined = {}
        for index in vertices:
            for assignment in data.vertices[index].groups:
                combined[assignment.group] = combined.get(assignment.group, 0.) + assignment.weight
        weights[key] = {group: weight / len(vertices) for group, weight in combined.items()}

    # Smooth over actual connected edges, so opposite sides of a finger gap never
    # borrow from each other. Preserve the distal ownership and taper toward the cuff.
    for _ in range(7):
        filtered = {}
        for key, assignments in weights.items():
            neighbors = adjacent[key]
            amount = .55 * smoothstep(.759, .79, key[2]) * (1. - smoothstep(.904, .960, key[2]))
            x, y, z = key
            jacket = smoothstep(.302, .340, abs(x)) * (1. - smoothstep(.435, .474, abs(x)))
            jacket *= smoothstep(.932, .973, z) * (1. - smoothstep(1.058, 1.124, z))
            amount = max(amount, .59 * jacket)
            if not neighbors or amount <= 0.:
                filtered[key] = assignments
                continue
            blended = {group: weight * (1. - amount) for group, weight in assignments.items()}
            for other in neighbors:
                for group, weight in weights[other].items():
                    blended[group] = blended.get(group, 0.) + weight * amount / len(neighbors)
            filtered[key] = blended
        weights = filtered

    for key, vertices in clusters.items():
        x, y, z = key
        assignments = weights[key]
        wrist = wrist_distance(x, y, z)
        if .456 < abs(x) < .555 and -.025 < y < .108 and -.042 < wrist < 0.:
            side = "Left" if x > 0. else "Right"
            hand = mesh.vertex_groups[side + "Hand"].index
            forearm = mesh.vertex_groups[side + "ForeArm"].index
            pair_weight = assignments.get(hand, 0.) + assignments.get(forearm, 0.)
            if pair_weight > .8:
                # Use the same wrist-aligned blend across the width of the heel.
                amount = smoothstep(-.042, -.030, wrist)
                amount *= 1. - smoothstep(-.010, 0., wrist)
                amount *= smoothstep(-.025, .004, y) * (1. - smoothstep(.086, .108, y))
                hand_share = 1. - .50 * smoothstep(-.037, -.003, wrist)
                hand_weight = assignments.get(hand, 0.)
                hand_weight += (pair_weight * hand_share - hand_weight) * amount
                assignments[hand] = hand_weight
                assignments[forearm] = pair_weight - hand_weight
        strongest = sorted(assignments.items(), key=lambda entry: -entry[1])[:4]
        total = sum(weight for _, weight in strongest)
        if total <= 0.:
            continue
        for index in vertices:
            for group in [assignment.group for assignment in data.vertices[index].groups]:
                mesh.vertex_groups[group].remove([index])
        for group, weight in strongest:
            mesh.vertex_groups[group].add(vertices, weight / total, "REPLACE")

    corners = [tuple(corner.vector) for corner in data.corner_normals]
    normals = {key: Vector() for key in clusters}
    for loop, normal in zip(data.loops, corners):
        key = tags.get(loop.vertex_index)
        if key is not None:
            normals[key] += Vector(normal)
    normals = {key: normal.normalized() for key, normal in normals.items()}
    for _ in range(2):
        filtered = {}
        for key, normal in normals.items():
            neighbors = adjacent[key]
            same_side = [normals[other] for other in neighbors if normal.dot(normals[other]) > .58]
            mean = sum(same_side, Vector()).normalized() if same_side else normal
            filtered[key] = normal.lerp(mean, .25).normalized()
        normals = filtered
    for loop in data.loops:
        key = tags.get(loop.vertex_index)
        if key is not None and normals[key].length_squared > .5:
            strength = .82 * (1 - smoothstep(.855, .886, key[2]))
            corners[loop.index] = tuple(Vector(corners[loop.index]).lerp(normals[key], strength).normalized())
    data.normals_split_custom_set(corners)


def soften_surface(mesh, mask, maximum, steps):
    groups, points, strength, indices = {}, {}, {}, {}
    to_mesh_delta = mesh.matrix_world.inverted().to_3x3()
    for vertex in mesh.data.vertices:
        point = mesh.matrix_world @ vertex.co
        weight = mask(*point)
        if weight <= .001:
            continue
        key = tuple(round(value, 5) for value in point)
        groups.setdefault(key, []).append(vertex.index)
        points[key] = point
        indices[vertex.index] = key
        strength[key] = weight

    neighbors = {point: set() for point in points}
    for edge in mesh.data.edges:
        a, b = (indices.get(vertex) for vertex in edge.vertices)
        if a is not None and b is not None and a != b:
            neighbors[a].add(b)
            neighbors[b].add(a)
    target = dict(points)
    for _ in range(steps):
        step = dict(target)
        for key, adjoining in neighbors.items():
            if len(adjoining) < 3 or strength[key] <= .001:
                continue
            average = sum((target[other] for other in adjoining), Vector()) / len(adjoining)
            step[key] = target[key].lerp(average, .34 * strength[key])
        target = step
    for key, vertex_indices in groups.items():
        change = target[key] - points[key]
        if change.length > maximum:
            change.length = maximum
        change = to_mesh_delta @ change
        for index in vertex_indices:
            mesh.data.vertices[index].co += change
    mesh.data.update()


def sculpt_expressions(mesh):
    """Subtle whole-surface expressions for this head, which has baked eyes and lips."""
    positions = [mesh.matrix_world @ vertex.co for vertex in mesh.data.vertices]
    to_mesh_delta = mesh.matrix_world.inverted().to_3x3()
    mesh.shape_key_add(name="Basis", from_mix=False)
    smile = mesh.shape_key_add(name="Smile", from_mix=False)
    focus = mesh.shape_key_add(name="Focus", from_mix=False)
    squeeze = mesh.shape_key_add(name="Squeeze", from_mix=False)
    blink = mesh.shape_key_add(name="Blink", from_mix=False)
    for shape in (smile, focus, squeeze, blink):
        shape.value = 0

    def area(x, z, cx, cz, rx, rz):
        return max(0., 1. - ((x - cx) / rx) ** 2 - ((z - cz) / rz) ** 2) ** 2

    for index, (x, y, z) in enumerate(positions):
        if .69 < z < 1.40:
            width = x + .004
            height_mask = smoothstep(.69, .79, z) * (1. - smoothstep(1.32, 1.40, z))
            outer_arm = smoothstep(.25, .46, abs(width))
            # Keep nearby UV-split vertices together, even where their skin weights differ.
            cuff = smoothstep(.855, .955, z)
            preserve = (1. - cuff) * smoothstep(.40, .465, abs(width))
            inward = -width * (.25 + .24 * outer_arm) * height_mask * (1. - preserve)
            depth = -(y - .015) * .19 * height_mask * (1 - preserve)
            squeeze.data[index].co += to_mesh_delta @ Vector((inward, depth, 0))
        if abs(x) > .085 or not (1.452 < z < 1.59) or y > -.023:
            continue
        front = 1. - smoothstep(-.064, -.023, y)
        side = 1. if x >= 0 else -1.
        lateral = abs(x - .001)
        corner = area(lateral, z, .031, 1.483, .030, .024)
        cheek = area(lateral, z, .051, 1.504, .032, .036)
        inner_brow = area(lateral, z, .020, 1.565, .024, .022)
        eye = area(lateral, z, .037, 1.546, .027, .022)
        blink_range = smoothstep(.008, .019, lateral) * (1. - smoothstep(.054, .064, lateral))
        blink_range *= smoothstep(1.521, 1.533, z) * (1. - smoothstep(1.558, 1.572, z))
        lid_line = 1.545 + .055 * (lateral - .037)
        blink.data[index].co += to_mesh_delta @ Vector((0, 0, (lid_line - z) * .88 * front * blink_range))
        smile.data[index].co += to_mesh_delta @ Vector((
            front * side * (.0024 * corner + .0008 * cheek),
            front * (-.0026 * cheek),
            front * (.007 * corner + .0035 * cheek),
        ))
        focus.data[index].co += to_mesh_delta @ Vector((
            front * side * (-.0018 * inner_brow),
            0,
            front * (-.0042 * inner_brow - .24 * (z - 1.546) * eye - .0021 * corner),
        ))


def connected_surface_vertices(mesh, inside):
    """Return components of a mesh region, welding coincident UV splits for traversal."""
    keys, adjacent, index_keys = {}, {}, {}
    for vertex in mesh.data.vertices:
        point = mesh.matrix_world @ vertex.co
        if not inside(*point):
            continue
        key = tuple(round(value, 5) for value in point)
        keys.setdefault(key, []).append(vertex.index)
        index_keys[vertex.index] = key
        adjacent.setdefault(key, set())
    for edge in mesh.data.edges:
        a, b = edge.vertices
        if a in index_keys and b in index_keys:
            ka, kb = index_keys[a], index_keys[b]
            adjacent[ka].add(kb)
            adjacent[kb].add(ka)
    while adjacent:
        pending = [next(iter(adjacent))]
        component = {}
        while pending:
            key = pending.pop()
            if key in adjacent:
                pending.extend(adjacent.pop(key))
                component[key] = keys[key]
        yield component


def lower_sleeve_vertices(mesh):
    components = connected_surface_vertices(mesh, lambda x, y, z:
        abs(x) > .30 and -.20 < y < .25 and .71 < z < .962)
    result = {}
    for component in components:
        sleeve = any(abs(x) > .48 and z < .80 for x, y, z in component)
        result.update((index, sleeve) for indices in component.values() for index in indices)
    return result


def finger_gap_counts(mesh):
    """Count independent finger silhouettes below transverse planes, with UV splits welded."""
    counts = []
    for top in (.786, .793, .800):
        sides = []
        for side in (-1., 1.):
            regions = connected_surface_vertices(mesh, lambda x, y, z:
                side * x > .453 and -.055 < y < .113 and .71 < z < top)
            sides.append(sum(len(region) >= 23 for region in regions))
        counts.append((top, tuple(sides)))
    return counts


def distal_digit_owners(mesh, split=.780):
    components = connected_surface_vertices(mesh, lambda x, y, z:
        abs(x) > .46 and -.055 < y < .11 and .71 < z < split)
    result = {}
    for component in components:
        if len(component) < 15:
            continue
        center = sum(point[1] for point in component) / len(component)
        digit = min(FINGERS, key=lambda name: abs(FINGERS[name][2][1] - center))
        result.update((index, digit) for indices in component.values() for index in indices)
    # The thumb has its own connected component well above the other fingertips.
    # Fitting it by straight-line proximity there confuses the underside with the index.
    thumbs = connected_surface_vertices(mesh, lambda x, y, z:
        abs(x) > .454 and -.055 < y < .110 and .756 < z < .809)
    for component in thumbs:
        if len(component) >= 18 and max(point[1] for point in component) < -.007:
            result.update((index, "Thumb") for indices in component.values() for index in indices)
    return result


def refine_rig(armature, mesh):
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    to_local = armature.matrix_world.inverted()
    paths = {}
    distal_digits = distal_digit_owners(mesh, split=.793)
    sections = {}
    for index, digit in distal_digits.items():
        point = mesh.matrix_world @ mesh.data.vertices[index].co
        sections.setdefault((1 if point.x > 0 else -1, digit), []).append(point)
    bpy.ops.object.mode_set(mode="EDIT")
    edit = armature.data.edit_bones

    def add_bone(name, head, tail, parent):
        bone = edit.new(name)
        bone.head, bone.tail = to_local @ Vector(head), to_local @ Vector(tail)
        bone.parent = edit[parent]
        return bone

    for side, sign in (("Left", 1), ("Right", -1)):
        for digit, (root, bend, tip) in FINGERS.items():
            split = Vector(bend).lerp(Vector(tip), .48)
            points = [Vector((sign * x - (.007 if sign < 0 else 0), y, z))
                      for x, y, z in (root, bend, split, tip)]
            surface = sections[sign, digit]
            points[-1].z = min(point.z for point in surface) + .002
            for joint in points[1:]:
                band = [point for point in surface if abs(point.z - joint.z) < .003]
                if len(band) >= 4:
                    for axis in (0, 1):
                        joint[axis] = (min(p[axis] for p in band) + max(p[axis] for p in band)) * .5
            parent = side + "Hand"
            segments = []
            for i in range(3):
                name = f"{side}Hand{digit}{i + 1}"
                add_bone(name, points[i], points[i + 1], parent)
                segments.append((name, points[i], points[i + 1]))
                parent = name
            paths[side, digit] = segments

    for name, (parent, center, _, _) in BODY_REGIONS.items():
        tail_offset = .07 if name.startswith("Glute") else -.07
        add_bone(name, center, (center[0], center[1] + tail_offset, center[2]), parent)
    bpy.ops.object.mode_set(mode="OBJECT")

    by_index = {group.index: group.name for group in mesh.vertex_groups}
    vertex_groups = {group.name: group for group in mesh.vertex_groups}
    for name in [name for segments in paths.values() for name, _, _ in segments] + list(BODY_REGIONS):
        vertex_groups[name] = mesh.vertex_groups.new(name=name)
    body = {name: (Vector(center), axes, peak) for name, (_, center, axes, peak) in BODY_REGIONS.items()}
    changed = {name: 0 for name in vertex_groups}
    lower_sleeve = lower_sleeve_vertices(mesh)

    for vert in mesh.data.vertices:
        x, y, z = point = mesh.matrix_world @ vert.co
        if not (.71 <= z <= 1.42):
            continue
        source = {by_index[g.group]: g.weight for g in vert.groups if g.weight > 0}
        side = "Left" if x > 0 else "Right"
        hand = side + "Hand"
        additions = {}
        arm_groups = (side + "Arm", side + "ForeArm", hand, side + "Shoulder")
        arm_weight = sum(source.get(name, 0.) for name in arm_groups)
        on_sleeve = lower_sleeve.get(vert.index)
        # Clean both disconnected surfaces, then fade the correction near the
        # upper attachment where the source sleeve and jacket meet.
        cleanup = 1. - smoothstep(.954, .962, z)
        cleaned_arm = on_sleeve is not None and cleanup > .001 and .01 < arm_weight < .999
        if cleaned_arm:
            retained = arm_weight if on_sleeve else 1. - arm_weight
            source = {name: weight * (1. - cleanup + (cleanup / retained if (name in arm_groups) == on_sleeve else 0.))
                      for name, weight in source.items()}
        # The sleeve attaches to the jacket above this band. Any residual thigh
        # influence here is transferred to the same sleeve/jacket blend.
        upper_cuff = smoothstep(.314, .355, abs(x)) * smoothstep(.924, .946, z)
        upper_cuff *= 1. - smoothstep(1.04, 1.10, z)
        thigh = side + "UpLeg"
        escaped = source.get(thigh, 0.) * upper_cuff
        if escaped > .001 and arm_weight > .05:
            source[thigh] -= escaped
            arm_share = smoothstep(.23, .63, arm_weight)
            retained_arm = sum(source.get(name, 0.) for name in arm_groups)
            if retained_arm > .001:
                for name in arm_groups:
                    if name in source:
                        source[name] *= 1. + escaped * arm_share / retained_arm
            else:
                arm_share = 0.
            source["Hips"] = source.get("Hips", 0.) + escaped * (1. - arm_share)
            cleaned_arm = True
        # Preserve the jacket side panel as the elbow flexes. The lower side
        # panel follows the torso and blends into the sleeve near the armhole.
        jacket_side = (1. - smoothstep(.326, .379, abs(x))) * smoothstep(.955, .991, z)
        jacket_side *= (1. - smoothstep(1.11, 1.24, z)) * smoothstep(.225, .303, abs(x))
        forearm = side + "ForeArm"
        pulled = jacket_side * (source.get(forearm, 0.) + source.get(hand, 0.))
        if pulled > .001:
            for name in (forearm, hand):
                if name in source:
                    source[name] *= 1. - jacket_side
            torso = "Spine02" if "Spine02" in vertex_groups else "Hips"
            source[torso] = source.get(torso, 0.) + pulled
            cleaned_arm = True
        digit = distal_digits.get(vert.index)
        if (digit is not None or abs(x) > .474 and z < .88) and source.get(hand, 0) > .08:
            if digit is None:
                digit = min(FINGERS, key=lambda name: min(project_segment(point, a, b) for _, a, b in paths[side, name]))
            segments = paths[side, digit]
            nearest = min(project_segment(point, a, b) for _, a, b in segments)
            root = segments[0][1]
            end = segments[-1][2]
            along = (point - root).dot((end - root).normalized())
            # Full ownership below the natural finger web prevents old hand/forearm
            # weights pulling the tip back toward the rest pose on a deep curl.
            web = (smoothstep(.832, .808, z) if digit == "Thumb" else smoothstep(.806, .778, z))
            strength = smoothstep(-.009, .017, along) * (1. - smoothstep(.00024, .00075, nearest))
            hand_weight = source[hand]
            forearm = side + "ForeArm"
            forearm_transfer = source.get(forearm, 0.) * web
            # The retracted web belongs mostly to the palm. Neighboring digit
            # surfaces keep their own rotations through each phalanx.
            palm_support = 0.
            for center, width, valley, lift in FINGER_WEBS:
                distance = y - (center + .12 * (z - valley))
                lateral = 1. - smoothstep(width * .25, width * .79, abs(distance))
                longitudinal = smoothstep(valley + lift - .005, valley + lift + .004, z)
                longitudinal *= 1. - smoothstep(valley + lift + .014, valley + lift + .026, z)
                palm_support = max(palm_support, lateral * longitudinal)
            transfer = hand_weight * max(strength, web) * (1. - .62 * palm_support) + forearm_transfer
            if transfer > .007:
                # Blend each joint around its own hinge on the longitudinal axis.
                # Distance-only blending keeps too much of the proximal bone at a tip.
                hinges = []
                for (_, a, b), (_, _, c) in zip(segments, segments[1:]):
                    axis = ((b - a).normalized() + (c - b).normalized()).normalized()
                    hinges.append(smoothstep(-.009, .009, (point - b).dot(axis)))
                weights = (1. - hinges[0], hinges[0] * (1. - hinges[1]), hinges[0] * hinges[1])
                additions = {name: transfer * weight for (name, _, _), weight in zip(segments, weights)}
                source[hand] -= transfer - forearm_transfer
                if forearm in source:
                    source[forearm] -= forearm_transfer
        elif abs(x) < .35:
            core = sum(source.get(name, 0) for name in ("Hips", "Spine", "Spine01", "Spine02"))
            for name, (center, axes, peak) in body.items():
                d = sum(((point[i] - center[i]) / axes[i]) ** 2 for i in range(3))
                parent_mask = (source.get(BODY_REGIONS[name][0], 0) + 0.5 * source.get("Hips", 0)
                               if name.startswith("Glute") else core)
                weight = parent_mask * peak * max(0., 1. - d) ** 2
                if weight > .004:
                    additions[name] = weight
            if additions:
                factor = 1. - sum(additions.values())
                source = {name: weight * factor for name, weight in source.items()}
        if not additions and not cleaned_arm:
            continue
        selected = sorted((source | additions).items(), key=lambda entry: -entry[1])[:4]
        weight_sum = sum(weight for _, weight in selected)
        for group in list(vert.groups):
            vertex_groups[by_index[group.group]].remove([vert.index])
        for name, weight in selected:
            if weight > 0:
                vertex_groups[name].add([vert.index], weight / weight_sum, "REPLACE")
                changed[name] += 1

    for name in [name for segments in paths.values() for name, _, _ in segments] + list(BODY_REGIONS):
        if changed[name] < 8:
            raise RuntimeError(f"Bone {name} has only {changed[name]} weighted vertices")
        print(f"[Protagonist rig] {name}: {changed[name]} weighted vertices")


def soften_front_torso_weights(mesh):
    """Blend the torso weights across coincident UV splits and neighboring cloth vertices."""
    names = [group.name for group in mesh.vertex_groups]
    core = {"Hips", "Spine", "Spine01", "Spine02", "Belly", "Chest_L", "Chest_R"}
    torso = [names.index(name) for name in ("Hips", "Spine", "Spine01", "Spine02")]
    clusters, tags, weights, masks = {}, {}, {}, {}
    for vertex in mesh.data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        if abs(x) >= .36 or y >= -.055 or not (.825 < z < 1.43):
            continue
        current = {g.group: g.weight for g in vertex.groups if g.weight > 0}
        key = (round(x, 5), round(y, 5), round(z, 5))
        tags[vertex.index] = key
        clusters.setdefault(key, []).append(vertex.index)
        combined = weights.setdefault(key, {})
        for group, value in current.items():
            combined[group] = combined.get(group, 0.) + value
        masks[key] = (1 - smoothstep(.235, .36, abs(x))) * smoothstep(.825, .99, z) * (1 - smoothstep(1.34, 1.43, z))

    neighbors = {key: set() for key in clusters}
    for edge in mesh.data.edges:
        a, b = (tags.get(i) for i in edge.vertices)
        if a is not None and b is not None and a != b:
            neighbors[a].add(b)
            neighbors[b].add(a)
    for key, mixed in weights.items():
        count = len(clusters[key])
        weights[key] = {group: value / count for group, value in mixed.items()}
    for _ in range(4):
        filtered = {}
        for key, original in weights.items():
            nearby = neighbors[key]
            if not nearby:
                filtered[key] = original
                continue
            blend = .42 * masks[key]
            mixed = {group: value * (1. - blend) for group, value in original.items()}
            for other in nearby:
                for group, value in weights[other].items():
                    mixed[group] = mixed.get(group, 0.) + value * blend / len(nearby)
            filtered[key] = mixed
        weights = filtered
    corrected = 0
    for key, vertices in clusters.items():
        x, y, z = key
        mixed = weights[key]
        torso_weight = sum(mixed.get(group, 0.) for group in torso)
        blend = .88 * masks[key] * smoothstep(.40, .78, torso_weight) * (1 - smoothstep(-.16, -.07, y))
        hips = 1 - smoothstep(.93, 1.04, z)
        chest = smoothstep(1.17, 1.32, z)
        shares = (hips, chest, 1. - hips - chest, 0.)
        for group, share in zip(torso, shares):
            mixed[group] = (1. - blend) * mixed.get(group, 0.) + blend * torso_weight * share
        clean = masks[key] * (1 - smoothstep(-.105, -.055, y))
        reclaimed = 0.
        for group, value in mixed.items():
            if names[group] in core:
                continue
            removed = value * clean
            mixed[group] -= removed
            reclaimed += removed
        if reclaimed > .025:
            corrected += len(vertices)
        for group, share in zip(torso, shares):
            mixed[group] += reclaimed * share
        # Anchor the fitted hem to the waistband instead of tugging on it with the belly spring.
        hem = (1 - smoothstep(.19, .29, abs(x))) * (1 - smoothstep(-.16, -.10, y))
        hem *= smoothstep(.825, .865, z) * (1 - smoothstep(.936, .995, z))
        for group in mixed:
            mixed[group] *= 1. - .72 * hem
        mixed[torso[0]] += .72 * hem
        strongest = sorted(((group, value) for group, value in mixed.items() if value > 0),
                           key=lambda it: -it[1])[:4]
        total = sum(value for _, value in strongest)
        for index in vertices:
            for group in [assignment.group for assignment in mesh.data.vertices[index].groups]:
                mesh.vertex_groups[group].remove([index])
        for group, value in strongest:
            mesh.vertex_groups[group].add(vertices, value / total, "REPLACE")
    print(f"[Protagonist rig] Removed stray head and limb influences from {corrected} front torso vertices")


def knee_regions(mesh, armature):
    """Return the trouser vertices surrounding each knee in its rest frame."""
    bones = armature.data.bones
    world = armature.matrix_world
    region = {}
    for side, sign in (("Left", 1), ("Right", -1)):
        thigh = world @ bones[side + "UpLeg"].head_local
        knee = world @ bones[side + "Leg"].head_local
        foot = world @ bones[side + "Foot"].head_local
        axis = ((knee - thigh).normalized() + (foot - knee).normalized()).normalized()
        region[side] = (sign, knee, axis, [])
    for vert in mesh.data.vertices:
        point = mesh.matrix_world @ vert.co
        if abs(point.x) < .046 or not .32 < point.z < .64:
            continue
        side = "Left" if point.x > 0 else "Right"
        _, knee, axis, selected = region[side]
        delta = point - knee
        along = delta.dot(axis)
        radial = delta - along * axis
        if abs(along) < .131 and radial.length < .195:
            selected.append((vert.index, along, radial))
    return region


def refine_knees(mesh, regions):
    """Blend thigh and shin continuously through the actual knee hinge."""
    for side, (_, _, _, vertices) in regions.items():
        thigh = mesh.vertex_groups[side + "UpLeg"]
        shin = mesh.vertex_groups[side + "Leg"]
        changed = 0
        for index, along, radial in vertices:
            vertex = mesh.data.vertices[index]
            weights = {group.group: group.weight for group in vertex.groups}
            lower = weights.get(shin.index, 0.)
            owned = weights.get(thigh.index, 0.) + lower
            if owned < .65:
                continue
            band = 1. - smoothstep(.062, .131, abs(along))
            # A slightly wider weight transition on the back keeps the fabric
            # from creasing along a single edge when the leg folds.
            back = smoothstep(-.016, .075, radial.y)
            width = .075 + .023 * back
            desired = smoothstep(-width, width, along)
            lower = lower + (owned * desired - lower) * (.77 * band)
            thigh.add([index], max(0., owned - lower), "REPLACE")
            shin.add([index], max(0., lower), "REPLACE")
            changed += 1
        print(f"[Protagonist rig] {side} knee reweighted: {changed} vertices")


def sculpt_knee_flex(mesh, regions):
    """Preserve the round front of a bent trouser knee and ease the inner fold."""
    local = mesh.matrix_world.inverted().to_3x3()
    for side, (_, _, axis, vertices) in regions.items():
        thigh = mesh.vertex_groups[side + "UpLeg"].index
        shin = mesh.vertex_groups[side + "Leg"].index
        lateral = Vector((1., 0., 0.))
        hinge = (lateral - axis * lateral.dot(axis)).normalized()
        shape = mesh.shape_key_add(name=side + "KneeVolume", from_mix=False)
        changed = 0
        for index, along, radial in vertices:
            by_group = {group.group: group.weight for group in mesh.data.vertices[index].groups}
            top = by_group.get(thigh, 0.)
            bottom = by_group.get(shin, 0.)
            if min(top, bottom) < .06 or top + bottom < .72:
                continue
            t = bottom / (top + bottom)
            blend = 4. * t * (1. - t)
            zone = 1. - smoothstep(.042, .098, abs(along))
            sagittal = radial - hinge * radial.dot(hinge)
            anterior = smoothstep(.044, -.036, radial.y)
            # Correct the loss on the convex side and give the inner fabric
            # a little clearance. Taper out before the thigh and boot.
            delta = (sagittal * (.19 * anterior - .10 * (1. - anterior)) +
                     hinge * (radial.dot(hinge) * .048)) * (blend * zone)
            if delta.length > .012:
                delta *= .012 / delta.length
            if delta.length_squared > 2.5e-8:
                shape.data[index].co += local @ delta
                changed += 1
        if changed < 100:
            raise RuntimeError(f"{side} knee corrective does not cover the trouser knee")
        print(f"[Protagonist rig] {side} knee flex correction: {changed} vertices")


def refine_boots(mesh):
    """Keep each sole on its foot bone, while allowing the forefoot to roll at toe-off."""
    if any(mesh.vertex_groups.get(side + joint) is None
           for side in ("Left", "Right") for joint in ("Foot", "ToeBase")):
        raise RuntimeError("Boot rig is missing foot or toe bones")
    weights = {}
    for vertex in mesh.data.vertices:
        x, y, z = mesh.matrix_world @ vertex.co
        if not (.06 < abs(x) < .32 and -.19 < y < .18 and -.012 < z < .149):
            continue
        side = "Left" if x > 0 else "Right"
        # The ankle blends into the boot shaft. Heel and tread follow the shoe,
        # since shin influence below the ankle twists the rubber through the floor.
        shoe = 1. - smoothstep(.067, .144, z)
        toe = .86 * smoothstep(-.093, -.147, y) * (1. - smoothstep(.058, .101, z))
        assignments = {g.group: g.weight * (1. - shoe) for g in vertex.groups}
        for name, amount in (("Foot", shoe * (1. - toe)), ("ToeBase", shoe * toe)):
            index = mesh.vertex_groups[side + name].index
            assignments[index] = assignments.get(index, 0.) + amount
        strongest = sorted(assignments.items(), key=lambda item: -item[1])[:4]
        total = sum(weight for _, weight in strongest)
        weights[vertex.index] = [(index, weight / total) for index, weight in strongest if weight > 0.]
    for index, assignments in weights.items():
        for group in [a.group for a in mesh.data.vertices[index].groups]:
            mesh.vertex_groups[group].remove([index])
        for group, weight in assignments:
            mesh.vertex_groups[group].add([index], weight, "REPLACE")
    print(f"[Protagonist rig] Rebound {len(weights)} boot vertices by sole, toe and shaft")


def mark_hand_surface_material(mesh, nails):
    """Use the existing cuff geometry edge to keep the skin response local to the hands."""
    mesh.data.materials.clear()
    mesh.data.materials.append(bpy.data.materials.new("ProtagonistBodyAtlas"))
    mesh.data.materials.append(bpy.data.materials.new("ProtagonistHandSkin"))
    mesh.data.materials.append(bpy.data.materials.new("ProtagonistNail"))
    points = [mesh.matrix_world @ vertex.co for vertex in mesh.data.vertices]
    for face in mesh.data.polygons:
        center = sum((points[index] for index in face.vertices), Vector()) / len(face.vertices)
        x, y, z = center
        wrist = cuff_distance(x, y, z)
        at_hand = .421 < abs(x) < .575 and -.079 < y < .137 and .71 < z
        face.material_index = int(at_hand and wrist < 0.)
        if face.material_index == 1 and sum(nails.get(index, 0.) for index in face.vertices) / len(face.vertices) > .43:
            face.material_index = 2


def sculpt_finger_flex(mesh, armature):
    """Restore knuckle volume lost when Unity blends adjacent rotating phalanges."""
    points = [mesh.matrix_world @ vertex.co for vertex in mesh.data.vertices]
    to_mesh = mesh.matrix_world.inverted().to_3x3()
    groups = {group.index: group.name for group in mesh.vertex_groups}
    bind = armature.data.bones
    owned = {}
    for vertex in mesh.data.vertices:
        x, y, z = points[vertex.index]
        if not (.455 < abs(x) < .579 and -.06 < y < .12 and .71 < z < .875):
            continue
        weights = {groups[item.group]: item.weight for item in vertex.groups if item.weight > .01}
        owned[vertex.index] = weights

    half_sine = math.sin(math.radians(85.) / 2.)
    for side, sign in (("Left", 1.), ("Right", -1.)):
        inward = Vector((-sign, 0., 0.))
        for digit in FINGERS:
            stem = f"{side}Hand{digit}"
            root = armature.matrix_world @ bind[stem + "1"].head_local
            end = armature.matrix_world @ bind[stem + "3"].head_local
            hinge = (end - root).normalized().cross(inward).normalized()
            for joint in (2, 3):
                name = stem + str(joint)
                bone = bind[name]
                pivot = armature.matrix_world @ bone.head_local
                axis = (armature.matrix_world @ bone.tail_local - pivot).normalized()
                shape = mesh.shape_key_add(name=name + "Flex", from_mix=False)
                moved = 0
                for index, weights in owned.items():
                    proximal = weights.get(stem + str(joint - 1), 0.)
                    distal = weights.get(name, 0.)
                    if proximal < .05 or distal < .05 or proximal + distal < .70:
                        continue
                    offset = points[index] - pivot
                    along = offset.dot(axis)
                    if abs(along) > .016 or offset.length > .024:
                        continue
                    t = distal / (proximal + distal)
                    compression = 1. / math.sqrt(1. - 4. * t * (1. - t) * half_sine ** 2) - 1.
                    radial = offset - axis * along
                    normal = radial - hinge * radial.dot(hinge)
                    fade = 1. - smoothstep(.008, .016, abs(along))
                    delta = normal * (compression * fade * .96)
                    if delta.length > .0025:
                        delta *= .0025 / delta.length
                    if delta.length_squared > 1.6e-9:
                        shape.data[index].co += to_mesh @ delta
                        moved += 1
                if moved < 5:
                    raise RuntimeError(f"No corrective coverage at {name}: {moved} vertices")
                print(f"[Protagonist rig] {name} flex correction: {moved} vertices")


def export(source, target, animation):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source), use_image_search=False)
    armature = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    if animation:
        action = armature.animation_data.action
        if action is None:
            raise RuntimeError(f"No motion in {source}")
        scene = bpy.context.scene
        scene.frame_start = math.floor(action.frame_range[0])
        scene.frame_end = math.ceil(action.frame_range[1])
        scene.frame_set(scene.frame_start)
    else:
        armature.animation_data_clear()
        mesh = next(obj for obj in bpy.context.scene.objects if obj.type == "MESH")
        refine_face_surface(mesh)
        before = finger_gap_counts(mesh)
        refine_hand_surface(mesh)
        refine_finger_webs(mesh)
        sculpt_hand_details(mesh)
        after = finger_gap_counts(mesh)
        print(f"[Protagonist rig] Finger groups below rest planes (right, left): {before} -> {after}")
        if after[1][1] != (5, 5):
            raise RuntimeError("Finger gap check did not identify five separate distal regions per hand")
        albedo = pathlib.Path(__file__).resolve().parents[2] / "Assets/Models/Characters/Protagonist/Textures/Albedo.png"
        refine_waist_hem(mesh)
        cut_cuff_boundary(mesh)
        repair_hand_uvs(mesh, albedo)
        refine_rig(armature, mesh)
        nails = sculpt_nails(mesh, armature)
        refine_hand_seams(mesh)
        soften_front_torso_weights(mesh)
        refine_boots(mesh)
        knees = knee_regions(mesh, armature)
        refine_knees(mesh, knees)
        sculpt_expressions(mesh)
        sculpt_finger_flex(mesh, armature)
        sculpt_knee_flex(mesh, knees)
        mark_hand_surface_material(mesh, nails)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        if obj == armature or (not animation and obj.type == "MESH"):
            obj.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=str(target), use_selection=True, add_leaf_bones=False,
        object_types={"ARMATURE"} if animation else {"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        embed_textures=False, path_mode="STRIP", bake_anim=animation,
        bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0,
    )


args = sys.argv[sys.argv.index("--") + 1:]
source, output = map(pathlib.Path, args[:2])
output.mkdir(parents=True, exist_ok=True)
for name, dest, animated in (
    ("rigged_character.fbx", "Protagonist.fbx", False),
    ("walking_fbx.fbx", "Protagonist_Walk.fbx", True),
    ("running_fbx.fbx", "Protagonist_Run.fbx", True),
):
    if animated and "--body-only" in args[2:]:
        continue
    if not animated and "--motion-only" in args[2:]:
        continue
    export(source / name, output / dest, animated)
