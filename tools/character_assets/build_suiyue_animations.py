"""
Expand Suiyue_Anim_Mixamo.fbx from 2 clips (Walk, Run) to 9 60fps Humanoid clips:
  - Suiyue_Walk (preserved)
  - Suiyue_Run (preserved)
  - Suiyue_Idle (4.0s loop)
  - Suiyue_Idle_LookAround (5.0s loop)
  - Suiyue_Wave (2.4s loop)
  - Suiyue_Talk (3.2s loop)
  - Suiyue_Sit_Idle (3.6s loop)
  - Suiyue_Jump (1.2s one-shot)
  - Suiyue_Inspect (3.0s loop)

Run via:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python tools/character_assets/build_suiyue_animations.py
"""

import math
import os
import bpy
import mathutils

ROOT = os.path.abspath(os.getcwd())
BASE_BLEND = os.path.join(ROOT, "tools", "character_assets", "blend", "Suiyue_Base.blend")
ANIM_LIB_FBX = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Suiyue_Anim_Library.fbx")


def world_rot_to_bone_quat(arm_obj, pbone, world_axis, deg):
    """Convert a world-space axis-angle rotation into pose_bone local rotation_quaternion (scale-invariant)."""
    q_world = mathutils.Quaternion(mathutils.Vector(world_axis).normalized(), math.radians(deg))
    q_rest = arm_obj.matrix_world.to_quaternion() @ pbone.bone.matrix_local.to_quaternion()
    return q_rest.inverted() @ q_world @ q_rest


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = mathutils.Quaternion((1, 0, 0, 0))
        pb.location = mathutils.Vector((0, 0, 0))


def key_all(arm_obj, frame, bone_names=None):
    bones = arm_obj.pose.bones if bone_names is None else [arm_obj.pose.bones[n] for n in bone_names]
    for pb in bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "mixamorig:Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def apply_rots(arm_obj, rots):
    for bname, entries in rots.items():
        pb = arm_obj.pose.bones.get(bname)
        if pb is None:
            continue
        q = mathutils.Quaternion((1, 0, 0, 0))
        for axis, deg in entries:
            q = world_rot_to_bone_quat(arm_obj, pb, axis, deg) @ q
        pb.rotation_quaternion = q


def add_finger_curl(rots, amount_L, amount_R):
    """Add natural relaxed/expressive finger curl (0.0=open, 1.0=closed) to a pose rotation dict."""
    for side_tag, amt, axis_y in (("LeftHand", amount_L, 1.0), ("RightHand", amount_R, -1.0)):
        if amt <= 1e-4:
            continue
        # Progressive curl across 1 -> 2 -> 3 phalanges with slight anatomical stagger (pinky curls slightly more)
        stagger = {"Index": 0.85, "Middle": 0.95, "Ring": 1.05, "Pinky": 1.15}
        for fname, mul in stagger.items():
            a = amt * mul
            rots[f"mixamorig:{side_tag}{fname}1"] = [((0.0, axis_y, 0.0), 28.0 * a)]
            rots[f"mixamorig:{side_tag}{fname}2"] = [((0.0, axis_y, 0.0), 42.0 * a)]
            rots[f"mixamorig:{side_tag}{fname}3"] = [((0.0, axis_y, 0.0), 26.0 * a)]
        # Gentle thumb opposition
        rots[f"mixamorig:{side_tag}Thumb1"] = [((-0.35, axis_y * 0.9, 0.0), 18.0 * amt)]
        rots[f"mixamorig:{side_tag}Thumb2"] = [((0.0, axis_y, 0.0), 24.0 * amt)]
        rots[f"mixamorig:{side_tag}Thumb3"] = [((0.0, axis_y, 0.0), 16.0 * amt)]
    return rots


def new_action(arm_obj, name):
    old = bpy.data.actions.get(name)
    if old is not None:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name=name)
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    return act


def build_idle(arm_obj):
    new_action(arm_obj, "Suiyue_Idle")
    frames = [1, 61, 121, 181, 241]
    for idx, f in enumerate(frames):
        reset_pose(arm_obj)
        phase = math.sin(idx * math.pi * 0.5)
        hips = arm_obj.pose.bones["mixamorig:Hips"]
        hips.location = mathutils.Vector((0.0, 0.0, 0.004 * phase))
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine": [((-1, 0, 0), 1.5 + 1.2 * phase)],
            "mixamorig:Spine1": [((-1, 0, 0), 1.0 + 1.5 * phase)],
            "mixamorig:Head": [((1, 0, 0), 1.0 - 1.2 * phase), ((0, 0, 1), 2.0 * math.cos(idx * math.pi * 0.5))],
            # Relax arms slightly outward from A-pose (avoid clipping into thighs)
            "mixamorig:LeftArm": [((0, -1, 0), 4.0 + 1.0 * phase), ((-1, 0, 0), 4.0)],
            "mixamorig:RightArm": [((0, 1, 0), 4.0 + 1.0 * phase), ((-1, 0, 0), 4.0)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 10.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 10.0)],
        }, 0.28, 0.28))
        key_all(arm_obj, f)


def build_idle_look_around(arm_obj):
    new_action(arm_obj, "Suiyue_Idle_LookAround")
    # 1..301 @ 60fps (5s loop)
    keyframes = [
        (1,   0.0,  0.0),
        (60,  26.0, 4.0),
        (120, 22.0, 5.0),
        (180, -24.0, 3.0),
        (240, -20.0, 4.0),
        (301, 0.0,  0.0),
    ]
    for f, yaw, pitch in keyframes:
        reset_pose(arm_obj)
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine": [((-1, 0, 0), 1.5)],
            "mixamorig:Spine1": [((0, 0, 1), yaw * 0.25)],
            "mixamorig:Neck": [((0, 0, 1), yaw * 0.30)],
            "mixamorig:Head": [((0, 0, 1), yaw * 0.45), ((1, 0, 0), pitch)],
            "mixamorig:LeftArm": [((0, -1, 0), 4.0), ((-1, 0, 0), 5.0)],
            "mixamorig:RightArm": [((0, 1, 0), 4.0), ((-1, 0, 0), 5.0)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 12.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 12.0)],
        }, 0.26, 0.26))
        key_all(arm_obj, f)


def build_wave(arm_obj):
    new_action(arm_obj, "Suiyue_Wave")
    # 1..145 @ 60fps (2.4s loop)
    keyframes = [
        (1,   -18.0, 0.0),
        (25,  20.0,  6.0),
        (48,  -22.0, 8.0),
        (72,  22.0,  8.0),
        (96,  -22.0, 8.0),
        (120, 20.0,  6.0),
        (145, -18.0, 0.0),
    ]
    for f, wave_ang, head_tilt in keyframes:
        reset_pose(arm_obj)
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine1": [((0, 1, 0), -4.0), ((-1, 0, 0), 2.0)],
            "mixamorig:Head": [((0, 1, 0), head_tilt), ((0, 0, 1), -6.0)],
            "mixamorig:LeftArm": [((0, 1, 0), 14.0), ((-1, 0, 0), 6.0)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 14.0)],
            # Raise RightArm naturally outward/upward with soft elbow bend (avoid harsh hyper-raise)
            "mixamorig:RightShoulder": [((0, 1, 0), 10.0)],
            "mixamorig:RightArm": [((0, 1, 0), 62.0), ((-1, 0, 0), 22.0)],
            "mixamorig:RightForeArm": [((0, 1, 0), 48.0 + wave_ang * 0.65), ((-1, 0, 0), 24.0)],
            "mixamorig:RightHand": [((0, 1, 0), wave_ang * 0.45)],
        }, 0.28, 0.08))
        key_all(arm_obj, f)


def build_talk(arm_obj):
    new_action(arm_obj, "Suiyue_Talk")
    # 1..193 @ 60fps (3.2s loop)
    keyframes = [
        (1,   0.0,  0.0),
        (40,  1.0,  4.0),
        (85,  -0.6, -3.0),
        (135, 0.8,  5.0),
        (193, 0.0,  0.0),
    ]
    for f, gesture, nod in keyframes:
        reset_pose(arm_obj)
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine1": [((-1, 0, 0), 2.0), ((0, 0, 1), 4.0 * gesture)],
            "mixamorig:Head": [((-1, 0, 0), nod), ((0, 0, 1), 6.0 * gesture)],
            "mixamorig:LeftArm": [((0, 1, 0), 10.0), ((-1, 0, 0), 18.0 + 10.0 * max(0.0, gesture))],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 42.0 + 18.0 * max(0.0, gesture))],
            "mixamorig:RightArm": [((0, -1, 0), 10.0), ((-1, 0, 0), 22.0 + 12.0 * max(0.0, -gesture))],
            "mixamorig:RightForeArm": [((-1, 0, 0), 46.0 + 18.0 * max(0.0, -gesture))],
        }, 0.22 + 0.12 * max(0.0, gesture), 0.22 + 0.12 * max(0.0, -gesture)))
        key_all(arm_obj, f)


def build_sit_idle(arm_obj):
    new_action(arm_obj, "Suiyue_Sit_Idle")
    # 1..217 @ 60fps (3.6s loop)
    frames = [1, 55, 109, 163, 217]
    for idx, f in enumerate(frames):
        reset_pose(arm_obj)
        breath = math.sin(idx * math.pi * 0.5)
        hips = arm_obj.pose.bones["mixamorig:Hips"]
        # Lower hips into seated height (world -Z, which is Hips local -Y/+Z depending on bone; use world offset!)
        amw_inv = arm_obj.matrix_world.inverted().to_3x3()
        hips_rest_inv = hips.bone.matrix_local.to_3x3().inverted()
        hips.location = hips_rest_inv @ (amw_inv @ mathutils.Vector((0.0, 0.08, -0.37)))

        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine": [((-1, 0, 0), 3.0 + 1.0 * breath)],
            "mixamorig:Spine1": [((-1, 0, 0), 2.0 + 1.5 * breath)],
            "mixamorig:Head": [((1, 0, 0), 2.0 - 1.0 * breath)],
            # Thighs forward ~82 deg around -X
            "mixamorig:LeftUpLeg": [((-1, 0, 0), 82.0), ((0, 0, 1), 4.0)],
            "mixamorig:RightUpLeg": [((-1, 0, 0), 82.0), ((0, 0, -1), 4.0)],
            # Knees bent ~80 deg around +X
            "mixamorig:LeftLeg": [((1, 0, 0), 80.0)],
            "mixamorig:RightLeg": [((1, 0, 0), 80.0)],
            # Arms resting forward on lap
            "mixamorig:LeftArm": [((0, 1, 0), 14.0), ((-1, 0, 0), 24.0)],
            "mixamorig:RightArm": [((0, -1, 0), 14.0), ((-1, 0, 0), 24.0)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 48.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 48.0)],
        }, 0.36, 0.36))
        key_all(arm_obj, f)


def build_jump(arm_obj):
    new_action(arm_obj, "Suiyue_Jump")
    # 1..73 @ 60fps (1.2s one-shot)
    amw_inv = arm_obj.matrix_world.inverted().to_3x3()
    hips = arm_obj.pose.bones["mixamorig:Hips"]
    hips_rest_inv = hips.bone.matrix_local.to_3x3().inverted()

    # (frame, dz, hip_pitch, knee_bend, arm_raise)
    poses = [
        (1,  0.00,  0.0,  0.0,  10.0),
        (15, -0.11, 28.0, 52.0, -18.0),
        (36, 0.32,  18.0, 42.0, 58.0),
        (56, -0.09, 24.0, 46.0, -10.0),
        (73, 0.00,  0.0,  0.0,  10.0),
    ]
    for f, dz, thigh, knee, arm in poses:
        reset_pose(arm_obj)
        hips.location = hips_rest_inv @ (amw_inv @ mathutils.Vector((0.0, 0.0, dz)))
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine": [((-1, 0, 0), thigh * 0.35)],
            "mixamorig:LeftUpLeg": [((-1, 0, 0), thigh)],
            "mixamorig:RightUpLeg": [((-1, 0, 0), thigh)],
            "mixamorig:LeftLeg": [((1, 0, 0), knee)],
            "mixamorig:RightLeg": [((1, 0, 0), knee)],
            "mixamorig:LeftArm": [((0, 1, 0), 10.0 + max(0.0, arm)), ((-1, 0, 0), arm)],
            "mixamorig:RightArm": [((0, -1, 0), 10.0 + max(0.0, arm)), ((-1, 0, 0), arm)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 28.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 28.0)],
        }, 0.32, 0.32))
        key_all(arm_obj, f)


def build_inspect(arm_obj):
    new_action(arm_obj, "Suiyue_Inspect")
    # 1..181 @ 60fps (3.0s loop) - leaning slightly forward & checking gauges/tablet
    keyframes = [
        (1,   0.0),
        (60,  10.0),
        (120, -10.0),
        (181, 0.0),
    ]
    for f, look_yaw in keyframes:
        reset_pose(arm_obj)
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Spine": [((-1, 0, 0), 7.0)],
            "mixamorig:Spine1": [((-1, 0, 0), 6.0)],
            "mixamorig:Head": [((-1, 0, 0), 10.0), ((0, 0, 1), look_yaw)],
            "mixamorig:LeftArm": [((0, 1, 0), 10.0), ((-1, 0, 0), 32.0)],
            "mixamorig:RightArm": [((0, -1, 0), 10.0), ((-1, 0, 0), 32.0)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 58.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 58.0)],
        }, 0.30, 0.30))
        key_all(arm_obj, f)


def build_walk(arm_obj):
    new_action(arm_obj, "Suiyue_Walk")
    # 1..61 @ 60fps (1.0s loop) on upright standing armature (zero foot inversion)
    amw_inv = arm_obj.matrix_world.inverted().to_3x3()
    hips = arm_obj.pose.bones["mixamorig:Hips"]
    hips_rest_inv = hips.bone.matrix_local.to_3x3().inverted()

    def set_frame(f, dz, r_hip, r_knee, r_foot, r_toe, l_hip, l_knee, l_foot, l_toe, yaw):
        reset_pose(arm_obj)
        hips.location = hips_rest_inv @ (amw_inv @ mathutils.Vector((0.0, 0.0, dz)))
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Hips": [((0, 0, 1), -yaw * 0.6)],
            "mixamorig:Spine": [((-1, 0, 0), 2.5), ((0, 0, 1), yaw * 0.4)],
            "mixamorig:Spine1": [((-1, 0, 0), 1.5), ((0, 0, 1), yaw * 0.6)],
            "mixamorig:Head": [((1, 0, 0), 2.0), ((0, 0, 1), -yaw * 0.4)],
            "mixamorig:RightUpLeg": [((-1, 0, 0), r_hip)],
            "mixamorig:RightLeg": [((1, 0, 0), r_knee)],
            "mixamorig:RightFoot": [((-1, 0, 0), r_foot)],
            "mixamorig:RightToeBase": [((-1, 0, 0), r_toe)],
            "mixamorig:LeftUpLeg": [((-1, 0, 0), l_hip)],
            "mixamorig:LeftLeg": [((1, 0, 0), l_knee)],
            "mixamorig:LeftFoot": [((-1, 0, 0), l_foot)],
            "mixamorig:LeftToeBase": [((-1, 0, 0), l_toe)],
            "mixamorig:LeftArm": [((0, -1, 0), 4.0), ((-1, 0, 0), r_hip * 0.75)],
            "mixamorig:RightArm": [((0, 1, 0), 4.0), ((-1, 0, 0), l_hip * 0.75)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 14.0 + max(0.0, r_hip * 0.4))],
            "mixamorig:RightForeArm": [((-1, 0, 0), 14.0 + max(0.0, l_hip * 0.4))],
        }, 0.22, 0.22))
        key_all(arm_obj, f)

    set_frame(1,  -0.016, 24.0, 6.0,  10.0, 0.0,  -16.0, 18.0, -14.0, 22.0,  5.0)
    set_frame(16,  0.012,  2.0, 6.0,   0.0, 0.0,   12.0, 42.0,   6.0,  0.0,  0.0)
    set_frame(31, -0.016,-16.0,18.0, -14.0, 22.0,  24.0,  6.0,  10.0,  0.0, -5.0)
    set_frame(46,  0.012, 12.0,42.0,   6.0,  0.0,   2.0,  6.0,   0.0,  0.0,  0.0)
    set_frame(61, -0.016, 24.0, 6.0,  10.0, 0.0,  -16.0, 18.0, -14.0, 22.0,  5.0)


def build_run(arm_obj):
    new_action(arm_obj, "Suiyue_Run")
    # 1..41 @ 60fps (0.667s loop) on upright standing armature (zero foot inversion)
    amw_inv = arm_obj.matrix_world.inverted().to_3x3()
    hips = arm_obj.pose.bones["mixamorig:Hips"]
    hips_rest_inv = hips.bone.matrix_local.to_3x3().inverted()

    def set_frame(f, dz, r_hip, r_knee, r_foot, r_toe, l_hip, l_knee, l_foot, l_toe, yaw):
        reset_pose(arm_obj)
        hips.location = hips_rest_inv @ (amw_inv @ mathutils.Vector((0.0, 0.0, dz)))
        apply_rots(arm_obj, add_finger_curl({
            "mixamorig:Hips": [((0, 0, 1), -yaw * 0.7)],
            "mixamorig:Spine": [((-1, 0, 0), 8.0), ((0, 0, 1), yaw * 0.5)],
            "mixamorig:Spine1": [((-1, 0, 0), 5.0), ((0, 0, 1), yaw * 0.7)],
            "mixamorig:Head": [((1, 0, 0), 8.0), ((0, 0, 1), -yaw * 0.4)],
            "mixamorig:RightUpLeg": [((-1, 0, 0), r_hip)],
            "mixamorig:RightLeg": [((1, 0, 0), r_knee)],
            "mixamorig:RightFoot": [((-1, 0, 0), r_foot)],
            "mixamorig:RightToeBase": [((-1, 0, 0), r_toe)],
            "mixamorig:LeftUpLeg": [((-1, 0, 0), l_hip)],
            "mixamorig:LeftLeg": [((1, 0, 0), l_knee)],
            "mixamorig:LeftFoot": [((-1, 0, 0), l_foot)],
            "mixamorig:LeftToeBase": [((-1, 0, 0), l_toe)],
            "mixamorig:LeftArm": [((0, -1, 0), 6.0), ((-1, 0, 0), r_hip * 0.90)],
            "mixamorig:RightArm": [((0, 1, 0), 6.0), ((-1, 0, 0), l_hip * 0.90)],
            "mixamorig:LeftForeArm": [((-1, 0, 0), 72.0)],
            "mixamorig:RightForeArm": [((-1, 0, 0), 72.0)],
        }, 0.48, 0.48))
        key_all(arm_obj, f)

    set_frame(1,  -0.025, 46.0, 42.0,  10.0, 0.0, -24.0, 30.0, -20.0, 22.0,  8.0)
    set_frame(11,  0.032, 14.0, 22.0,  -4.0, 0.0,  -6.0, 82.0, -14.0,  0.0,  2.0)
    set_frame(21, -0.025,-24.0, 30.0, -20.0,22.0,  46.0, 42.0,  10.0,  0.0, -8.0)
    set_frame(31,  0.032, -6.0, 82.0, -14.0, 0.0,  14.0, 22.0,  -4.0,  0.0, -2.0)
    set_frame(41, -0.025, 46.0, 42.0,  10.0, 0.0, -24.0, 30.0, -20.0, 22.0,  8.0)


def main():
    bpy.ops.wm.open_mainfile(filepath=BASE_BLEND)
    for o in list(bpy.data.objects):
        if o.type != "ARMATURE":
            bpy.data.objects.remove(o, do_unlink=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    # Remove secondary spring bones so Anim_Library stays clean 24-bone Humanoid rig
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    for b in list(arm_obj.data.edit_bones):
        if not b.name.startswith("mixamorig:") and b.name != "headfront":
            arm_obj.data.edit_bones.remove(b)
    bpy.ops.object.mode_set(mode="OBJECT")

    build_walk(arm_obj)
    build_run(arm_obj)
    build_idle(arm_obj)
    build_idle_look_around(arm_obj)
    build_wave(arm_obj)
    build_talk(arm_obj)
    build_sit_idle(arm_obj)
    build_jump(arm_obj)
    build_inspect(arm_obj)

    print(f"[AnimLib] Total actions ready to export: {len(bpy.data.actions)}")
    for aname in ["Suiyue_Idle", "Suiyue_Wave", "Suiyue_Sit_Idle"]:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        bpy.context.scene.frame_set(45)
        bpy.context.view_layer.update()
        lf = arm_obj.matrix_world @ arm_obj.pose.bones["mixamorig:LeftFoot"].head
        rf = arm_obj.matrix_world @ arm_obj.pose.bones["mixamorig:RightFoot"].head
        rh = arm_obj.matrix_world @ arm_obj.pose.bones["mixamorig:RightHand"].head
        hp = arm_obj.matrix_world @ arm_obj.pose.bones["mixamorig:Hips"].head
        print(f"  [Check {aname} f45] HipsZ={hp.z:.3f} LFootZ={lf.z:.3f} RFootZ={rf.z:.3f} RHand=({rh.x:+.3f},{rh.y:+.3f},{rh.z:+.3f})")

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=ANIM_LIB_FBX,
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.2,
    )
    print(f"[Export] Suiyue_Anim_Library.fbx ({os.path.getsize(ANIM_LIB_FBX)/(1024*1024):.2f} MB)")


if __name__ == "__main__":
    main()
