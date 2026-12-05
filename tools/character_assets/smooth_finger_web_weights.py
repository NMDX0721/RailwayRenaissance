"""Soften skin weights across the finger webs of Protagonist.fbx.

Run with Blender in background mode, e.g.

    blender -b -P smooth_finger_web_weights.py -- Protagonist.fbx Protagonist.smoothed.fbx

The source mesh changes the weight of a vertex between a finger root and its neighbour by
up to about 35 percent over roughly one millimetre. When one finger curls and the other stays
straight, that jump is stretched six to eight times and shows as spikes at the webs. This script
averages the skin weights of hand-only vertices with their hand-only neighbours. Rest-pose
positions do not change, because every bone sits at its bind transform there and each vertex's
weights still sum to one. Vertices that touch the forearm or the upper arm are left alone, so the
wrist and the sleeve keep their weights.

Settings were tuned on the shipped Protagonist.fbx. Re-measure after any change to the rig.
"""

import sys

import bpy

ITERATIONS = 6          # passes over the hand; each pass moves a weight about one edge further
BLEND = 0.5             # how far each pass moves a vertex toward its neighbours' average
DROP_BELOW = 1e-4       # weights smaller than this are removed from the group


def hand_side(names):
    """Return 'RightHand' or 'LeftHand' when every influence is a hand bone of one side, else None."""
    if not names:
        return None
    for prefix in ("RightHand", "LeftHand"):
        if all(name.startswith(prefix) for name in names):
            return prefix
    return None


def smooth(obj):
    mesh = obj.data
    groups = {group.index: group.name for group in obj.vertex_groups}
    weights = []
    sides = []
    for vertex in mesh.vertices:
        table = {}
        for element in vertex.groups:
            if element.weight > DROP_BELOW:
                table[groups[element.group]] = element.weight
        total = sum(table.values())
        if total > 0.0:
            table = {name: w / total for name, w in table.items()}
        weights.append(table)
        sides.append(hand_side(list(table)))

    neighbours = [set() for _ in mesh.vertices]
    for edge in mesh.edges:
        a, b = edge.vertices
        neighbours[a].add(b)
        neighbours[b].add(a)

    candidates = {i for i, side in enumerate(sides) if side is not None}
    original = [dict(table) for table in weights]

    for _ in range(ITERATIONS):
        updated = {}
        for i in candidates:
            near = [j for j in neighbours[i] if j in candidates and sides[j] == sides[i]]
            if not near:
                continue
            merged = {}
            for j in near:
                for name, w in weights[j].items():
                    merged[name] = merged.get(name, 0.0) + w / len(near)
            names = set(weights[i]) | set(merged)
            blended = {name: (1 - BLEND) * weights[i].get(name, 0.0) + BLEND * merged.get(name, 0.0)
                       for name in names}
            total = sum(blended.values())
            updated[i] = {name: w / total for name, w in blended.items() if w / total > DROP_BELOW}
        for i, table in updated.items():
            weights[i] = table

    for i in candidates:
        if weights[i] == original[i]:
            continue
        for name in set(original[i]) | set(weights[i]):
            group = obj.vertex_groups.get(name)
            if group is None:
                continue
            if name in weights[i]:
                group.add([i], weights[i][name], "REPLACE")
            else:
                try:
                    group.remove([i])
                except RuntimeError:
                    pass
    return len(candidates)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    source, output = args[0], args[1]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source)
    armature = next(obj for obj in bpy.data.objects if obj.type == "ARMATURE")
    mesh = next(obj for obj in bpy.data.objects if obj.type == "MESH")
    touched = smooth(mesh)
    print(f"[smooth finger webs] hand-only vertices considered: {touched}")

    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.export_scene.fbx(
        filepath=output, use_selection=True, add_leaf_bones=False,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        embed_textures=False, path_mode="STRIP", bake_anim=False,
        bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0,
    )


if __name__ == "__main__":
    main()
