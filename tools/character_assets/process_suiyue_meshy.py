"""
Blender 5.2 pipeline for Suiyue_Base (Meshy AI -> Game-Ready Unity FBX, 100% original 286k mesh preserved).
Run via:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python tools/character_assets/process_suiyue_meshy.py
"""

import os
import shutil
import bpy
import mathutils

ROOT = os.path.abspath(os.getcwd())
WORK_DIR = os.path.join(ROOT, "tools", "character_assets", "work_suiyue")
CHAR_FBX = os.path.join(WORK_DIR, "char.fbx")
ANIM_FBX = os.path.join(WORK_DIR, "anim.fbx")

TEX_DIR = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures")
ALBEDO_TEX = os.path.join(TEX_DIR, "Suiyue_Albedo.png")
NORMAL_TEX = os.path.join(TEX_DIR, "Suiyue_Normal.png")

BLEND_DIR = os.path.join(ROOT, "tools", "character_assets", "blend")
BLEND_OUT = os.path.join(BLEND_DIR, "Suiyue_Base.blend")

MODEL_OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue")
BASE_FBX_OUT = os.path.join(MODEL_OUT_DIR, "Suiyue_Base.fbx")
ANIM_FBX_OUT = os.path.join(MODEL_OUT_DIR, "Suiyue_Anim_Mixamo.fbx")


def setup_material(mesh_obj):
    mat = bpy.data.materials.new(name="Suiyue_Base_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if os.path.exists(ALBEDO_TEX):
        tex_albedo = nt.nodes.new("ShaderNodeTexImage")
        tex_albedo.image = bpy.data.images.load(ALBEDO_TEX)
        nt.links.new(tex_albedo.outputs["Color"], bsdf.inputs["Base Color"])

    if os.path.exists(NORMAL_TEX):
        tex_nrm = nt.nodes.new("ShaderNodeTexImage")
        tex_nrm.image = bpy.data.images.load(NORMAL_TEX)
        tex_nrm.image.colorspace_settings.name = "Non-Color"
        nrm_node = nt.nodes.new("ShaderNodeNormalMap")
        nrm_node.inputs["Strength"].default_value = 0.7
        nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
        nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    bsdf.inputs["Roughness"].default_value = 0.70
    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)


def process_character():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=CHAR_FBX)

    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body_obj = next(o for o in bpy.data.objects if o.type == "MESH")

    # Remove unused rest action from character FBX
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    # Preserve 100% original 286,737-triangle geometry (no decimate, no remove_doubles, no topology changes)
    body_obj.name = "Suiyue_Body"
    body_obj.data.name = "Suiyue_Body"
    setup_material(body_obj)

    tris = sum(len(p.vertices) - 2 for p in body_obj.data.polygons)
    pts = [body_obj.matrix_world @ mathutils.Vector(c) for c in body_obj.bound_box]
    zs = [v.z for v in pts]
    print(f"[Mesh] {body_obj.name}: verts={len(body_obj.data.vertices)} tris={tris} Z=[{min(zs):.3f}, {max(zs):.3f}]")

    os.makedirs(BLEND_DIR, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Save] Master blend -> {BLEND_OUT}")

    os.makedirs(MODEL_OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in (arm_obj, body_obj):
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=BASE_FBX_OUT,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )
    print(f"[Export] Character FBX -> {BASE_FBX_OUT} ({os.path.getsize(BASE_FBX_OUT)/(1024*1024):.2f} MB)")


def process_animations():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ANIM_FBX)

    for o in list(bpy.data.objects):
        if o.type != "ARMATURE":
            bpy.data.objects.remove(o, do_unlink=True)

    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for act in bpy.data.actions:
        if "Walking" in act.name:
            act.name = "Suiyue_Walk"
        elif "Running" in act.name:
            act.name = "Suiyue_Run"
        print(f"[Anim] Action: {act.name} frames=[{act.frame_range[0]:.1f}, {act.frame_range[1]:.1f}]")

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=ANIM_FBX_OUT,
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.2,
    )
    print(f"[Export] Anim FBX -> {ANIM_FBX_OUT} ({os.path.getsize(ANIM_FBX_OUT)/(1024*1024):.2f} MB)")


def main():
    process_character()
    process_animations()
    if os.path.exists(WORK_DIR):
        shutil.rmtree(WORK_DIR, ignore_errors=True)
        print(f"[Cleanup] Removed temp work dir {WORK_DIR}")


if __name__ == "__main__":
    main()
