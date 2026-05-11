import math
import os
import sys

import bpy


PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_INPUT = os.path.join(PROJECT_ROOT, "Assets", "Model", "Character", "Yacha", "yacha_Walk.fbx")
DEFAULT_OUTPUT = os.path.join(PROJECT_ROOT, "Assets", "Model", "Character", "Yacha", "yacha_Dying.fbx")


def parse_args():
    args = sys.argv
    if "--" in args:
        args = args[args.index("--") + 1 :]
    else:
        args = []

    input_path = DEFAULT_INPUT
    output_path = DEFAULT_OUTPUT
    for index, value in enumerate(args):
        if value == "--input" and index + 1 < len(args):
            input_path = args[index + 1]
        elif value == "--output" and index + 1 < len(args):
            output_path = args[index + 1]

    return os.path.abspath(input_path), os.path.abspath(output_path)


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    for datablocks in (
        bpy.data.meshes,
        bpy.data.armatures,
        bpy.data.actions,
        bpy.data.materials,
        bpy.data.images,
        bpy.data.cameras,
        bpy.data.lights,
    ):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)


def find_armature():
    for obj in bpy.context.scene.objects:
        if obj.type == "ARMATURE":
            return obj
    return None


def ensure_pose_mode(armature):
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode="POSE")


def key_all_pose_bones(armature):
    for bone in armature.pose.bones:
        bone.keyframe_insert(data_path="rotation_euler")


def apply_pose(armature, frame, base_pose, adjustments):
    bpy.context.scene.frame_set(frame)

    for bone in armature.pose.bones:
        base_location, base_rotation, base_scale = base_pose[bone.name]
        bone.location = base_location.copy()
        bone.rotation_mode = "XYZ"
        bone.rotation_euler = base_rotation.copy()
        bone.scale = base_scale.copy()

    for bone_name, spec in adjustments.items():
        bone = armature.pose.bones.get(bone_name)
        if bone is None:
            continue

        rotation = spec.get("rot", (0.0, 0.0, 0.0))
        bone.rotation_euler.rotate_axis("X", math.radians(rotation[0]))
        bone.rotation_euler.rotate_axis("Y", math.radians(rotation[1]))
        bone.rotation_euler.rotate_axis("Z", math.radians(rotation[2]))

    key_all_pose_bones(armature)


def set_interpolation_to_bezier(action):
    if action is None:
        return
    curves = getattr(action, "fcurves", None)
    if curves is None:
        return

    for curve in curves:
        for keyframe in curve.keyframe_points:
            keyframe.interpolation = "BEZIER"


def build_death_action(armature):
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = 72

    ensure_pose_mode(armature)
    scene.frame_set(1)

    for bone in armature.pose.bones:
        bone.rotation_mode = "XYZ"

    base_pose = {
        bone.name: (
            bone.location.copy(),
            bone.rotation_euler.copy(),
            bone.scale.copy(),
        )
        for bone in armature.pose.bones
    }

    if armature.animation_data is not None:
        armature.animation_data.action = None

    action = bpy.data.actions.new("yacha_move_dead")
    armature.animation_data_create()
    armature.animation_data.action = action

    b = lambda name: f"mixamorig:{name}"

    keyframes = {
        1: {},
        7: {
            b("Hips"): {"rot": (5, 0, -4), "loc": (0.0, 0.0, -0.015)},
            b("Spine"): {"rot": (6, 0, -5)},
            b("Spine1"): {"rot": (8, 0, -4)},
            b("Spine2"): {"rot": (7, 0, -3)},
            b("Neck"): {"rot": (-6, 0, 6)},
            b("Head"): {"rot": (-8, 0, 8)},
            b("LeftArm"): {"rot": (-18, 3, -16)},
            b("RightArm"): {"rot": (-18, -3, 16)},
            b("LeftForeArm"): {"rot": (-12, 10, -8)},
            b("RightForeArm"): {"rot": (-12, -10, 8)},
        },
        14: {
            b("Hips"): {"rot": (18, 0, -9), "loc": (0.0, -0.025, -0.075)},
            b("Spine"): {"rot": (18, 1, -9)},
            b("Spine1"): {"rot": (22, 0, -8)},
            b("Spine2"): {"rot": (18, 0, -7)},
            b("Neck"): {"rot": (-16, 0, 10)},
            b("Head"): {"rot": (-18, 0, 12)},
            b("LeftUpLeg"): {"rot": (-18, 0, 10)},
            b("RightUpLeg"): {"rot": (-28, 0, -8)},
            b("LeftLeg"): {"rot": (32, 0, -6)},
            b("RightLeg"): {"rot": (44, 0, 6)},
            b("LeftArm"): {"rot": (-45, 10, -28)},
            b("RightArm"): {"rot": (-38, -12, 30)},
            b("LeftForeArm"): {"rot": (-34, 18, -18)},
            b("RightForeArm"): {"rot": (-30, -20, 18)},
        },
        24: {
            b("Hips"): {"rot": (46, 2, -15), "loc": (0.0, -0.075, -0.24)},
            b("Spine"): {"rot": (36, 1, -14)},
            b("Spine1"): {"rot": (38, 0, -13)},
            b("Spine2"): {"rot": (30, 0, -11)},
            b("Neck"): {"rot": (-24, 0, 14)},
            b("Head"): {"rot": (-24, 0, 16)},
            b("LeftUpLeg"): {"rot": (-34, 2, 14)},
            b("RightUpLeg"): {"rot": (-46, 0, -12)},
            b("LeftLeg"): {"rot": (56, 0, -8)},
            b("RightLeg"): {"rot": (66, 0, 8)},
            b("LeftFoot"): {"rot": (18, 0, -8)},
            b("RightFoot"): {"rot": (22, 0, 8)},
            b("LeftArm"): {"rot": (-76, 18, -38)},
            b("RightArm"): {"rot": (-70, -20, 40)},
            b("LeftForeArm"): {"rot": (-52, 26, -24)},
            b("RightForeArm"): {"rot": (-48, -28, 24)},
        },
        36: {
            b("Hips"): {"rot": (82, 7, -22), "loc": (0.0, -0.19, -0.55)},
            b("Spine"): {"rot": (54, 2, -21)},
            b("Spine1"): {"rot": (54, 0, -20)},
            b("Spine2"): {"rot": (44, 0, -17)},
            b("Neck"): {"rot": (-36, 0, 19)},
            b("Head"): {"rot": (-34, 0, 22)},
            b("LeftUpLeg"): {"rot": (-58, 5, 24)},
            b("RightUpLeg"): {"rot": (-74, -4, -18)},
            b("LeftLeg"): {"rot": (76, 0, -12)},
            b("RightLeg"): {"rot": (82, 0, 12)},
            b("LeftFoot"): {"rot": (32, 0, -12)},
            b("RightFoot"): {"rot": (36, 0, 14)},
            b("LeftArm"): {"rot": (-104, 24, -54)},
            b("RightArm"): {"rot": (-98, -26, 54)},
            b("LeftForeArm"): {"rot": (-78, 34, -30)},
            b("RightForeArm"): {"rot": (-74, -36, 30)},
            b("LeftHand"): {"rot": (18, -6, -12)},
            b("RightHand"): {"rot": (18, 6, 12)},
        },
        45: {
            b("Hips"): {"rot": (96, 9, -26), "loc": (0.0, -0.24, -0.72)},
            b("Spine"): {"rot": (58, 2, -25)},
            b("Spine1"): {"rot": (57, 0, -24)},
            b("Spine2"): {"rot": (45, 0, -20)},
            b("Neck"): {"rot": (-40, 0, 24)},
            b("Head"): {"rot": (-42, 0, 26)},
            b("LeftUpLeg"): {"rot": (-68, 8, 30)},
            b("RightUpLeg"): {"rot": (-84, -6, -22)},
            b("LeftLeg"): {"rot": (82, 0, -15)},
            b("RightLeg"): {"rot": (88, 0, 15)},
            b("LeftArm"): {"rot": (-116, 32, -64)},
            b("RightArm"): {"rot": (-110, -34, 62)},
            b("LeftForeArm"): {"rot": (-86, 40, -34)},
            b("RightForeArm"): {"rot": (-82, -42, 34)},
        },
        58: {
            b("Hips"): {"rot": (91, 8, -25), "loc": (0.0, -0.235, -0.71)},
            b("Spine"): {"rot": (55, 2, -24)},
            b("Spine1"): {"rot": (55, 0, -23)},
            b("Spine2"): {"rot": (44, 0, -19)},
            b("Neck"): {"rot": (-39, 0, 23)},
            b("Head"): {"rot": (-40, 0, 25)},
            b("LeftUpLeg"): {"rot": (-64, 8, 28)},
            b("RightUpLeg"): {"rot": (-81, -5, -21)},
            b("LeftLeg"): {"rot": (78, 0, -14)},
            b("RightLeg"): {"rot": (84, 0, 14)},
            b("LeftArm"): {"rot": (-112, 30, -62)},
            b("RightArm"): {"rot": (-106, -32, 60)},
            b("LeftForeArm"): {"rot": (-84, 38, -32)},
            b("RightForeArm"): {"rot": (-80, -40, 32)},
        },
        72: {
            b("Hips"): {"rot": (91, 8, -25), "loc": (0.0, -0.235, -0.71)},
            b("Spine"): {"rot": (55, 2, -24)},
            b("Spine1"): {"rot": (55, 0, -23)},
            b("Spine2"): {"rot": (44, 0, -19)},
            b("Neck"): {"rot": (-39, 0, 23)},
            b("Head"): {"rot": (-40, 0, 25)},
            b("LeftUpLeg"): {"rot": (-64, 8, 28)},
            b("RightUpLeg"): {"rot": (-81, -5, -21)},
            b("LeftLeg"): {"rot": (78, 0, -14)},
            b("RightLeg"): {"rot": (84, 0, 14)},
            b("LeftArm"): {"rot": (-112, 30, -62)},
            b("RightArm"): {"rot": (-106, -32, 60)},
            b("LeftForeArm"): {"rot": (-84, 38, -32)},
            b("RightForeArm"): {"rot": (-80, -40, 32)},
        },
    }

    for frame in sorted(keyframes.keys()):
        apply_pose(armature, frame, base_pose, keyframes[frame])

    set_interpolation_to_bezier(action)
    bpy.ops.object.mode_set(mode="OBJECT")
    return action


def export_fbx(output_path, armature):
    os.makedirs(os.path.dirname(output_path), exist_ok=True)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        if obj.type in {"ARMATURE", "MESH"}:
            obj.select_set(True)
    bpy.context.view_layer.objects.active = armature

    bpy.ops.export_scene.fbx(
        filepath=output_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="AUTO",
    )


def main():
    input_path, output_path = parse_args()
    if not os.path.exists(input_path):
        raise FileNotFoundError(input_path)

    clear_scene()
    bpy.ops.import_scene.fbx(filepath=input_path)

    armature = find_armature()
    if armature is None:
        raise RuntimeError(f"No armature found in {input_path}")

    action = build_death_action(armature)
    export_fbx(output_path, armature)
    print(f"[YachaDeathFall] Exported {output_path} action={action.name} frames=1-72 fps=30")


if __name__ == "__main__":
    main()
