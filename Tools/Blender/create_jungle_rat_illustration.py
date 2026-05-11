import math
import os
import sys

import bpy
from mathutils import Vector


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    for datablock in (
        bpy.data.meshes,
        bpy.data.armatures,
        bpy.data.materials,
        bpy.data.images,
        bpy.data.cameras,
        bpy.data.lights,
        bpy.data.worlds,
    ):
        for block in list(datablock):
            if block.users == 0:
                datablock.remove(block)


def make_material(name, color, roughness=0.68):
    material = bpy.data.materials.new(name=name)
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    nodes.clear()

    output = nodes.new(type="ShaderNodeOutputMaterial")
    output.location = (220, 0)
    shader = nodes.new(type="ShaderNodeBsdfPrincipled")
    shader.location = (0, 0)
    shader.inputs["Base Color"].default_value = color
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Specular IOR Level"].default_value = 0.28
    links.new(shader.outputs["BSDF"], output.inputs["Surface"])
    return material


def activate_only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def apply_transform(obj):
    activate_only(obj)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


def smooth(obj):
    activate_only(obj)
    bpy.ops.object.shade_smooth()
    if hasattr(obj.data, "use_auto_smooth"):
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(35.0)


def assign_material(obj, material):
    if obj.data.materials:
        obj.data.materials[0] = material
    else:
        obj.data.materials.append(material)


def create_uv_sphere(name, location, scale, material, segments=18, rings=10):
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=segments,
        ring_count=rings,
        location=location,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = f"{name}Mesh"
    obj.scale = scale
    apply_transform(obj)
    assign_material(obj, material)
    smooth(obj)
    return obj


def create_cone(name, location, rotation, scale, material, radius=1.0, depth=1.0, vertices=12):
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices,
        radius1=radius,
        depth=depth,
        location=location,
        rotation=rotation,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = f"{name}Mesh"
    obj.scale = scale
    apply_transform(obj)
    assign_material(obj, material)
    smooth(obj)
    return obj


def create_cylinder_between(name, start, end, radius, material, vertices=12):
    start = Vector(start)
    end = Vector(end)
    axis = end - start
    midpoint = start + axis * 0.5

    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices,
        radius=radius,
        depth=axis.length,
        location=midpoint,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = f"{name}Mesh"
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0.0, 0.0, 1.0)).rotation_difference(axis.normalized())
    apply_transform(obj)
    assign_material(obj, material)
    smooth(obj)
    return obj


def bind_to_bone(obj, armature, bone_name):
    obj.parent = armature
    modifier = obj.modifiers.new(name="Armature", type="ARMATURE")
    modifier.object = armature
    vertex_group = obj.vertex_groups.new(name=bone_name)
    vertex_group.add([vertex.index for vertex in obj.data.vertices], 1.0, "REPLACE")


def create_armature():
    armature_data = bpy.data.armatures.new("JungleRatIllustrationRig")
    armature = bpy.data.objects.new("JungleRatIllustrationRig", armature_data)
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode="EDIT")

    bones = {}

    def add_bone(name, head, tail, parent=None, deform=True):
        bone = armature_data.edit_bones.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        bone.use_deform = deform
        if parent:
            bone.parent = bones[parent]
            bone.use_connect = False
        bones[name] = bone

    add_bone("root", (-0.02, 0.0, 0.05), (-0.02, 0.0, 0.18), deform=False)
    add_bone("spine_01", (-0.28, 0.0, 0.23), (0.04, 0.0, 0.26), parent="root")
    add_bone("chest", (0.04, 0.0, 0.26), (0.22, 0.0, 0.29), parent="spine_01")
    add_bone("neck", (0.22, 0.0, 0.29), (0.34, 0.0, 0.35), parent="chest")
    add_bone("head", (0.34, 0.0, 0.35), (0.52, 0.0, 0.34), parent="neck")

    add_bone("tail_01", (-0.30, 0.0, 0.22), (-0.47, 0.0, 0.19), parent="spine_01")
    add_bone("tail_02", (-0.47, 0.0, 0.19), (-0.72, 0.0, 0.14), parent="tail_01")
    add_bone("tail_03", (-0.72, 0.0, 0.14), (-0.97, 0.0, 0.10), parent="tail_02")
    add_bone("tail_04", (-0.97, 0.0, 0.10), (-1.22, 0.0, 0.07), parent="tail_03")

    add_bone("front_leg_l_upper", (0.15, 0.10, 0.22), (0.15, 0.10, 0.12), parent="chest")
    add_bone("front_leg_l_lower", (0.15, 0.10, 0.12), (0.15, 0.10, 0.02), parent="front_leg_l_upper")
    add_bone("front_leg_r_upper", (0.15, -0.10, 0.22), (0.15, -0.10, 0.12), parent="chest")
    add_bone("front_leg_r_lower", (0.15, -0.10, 0.12), (0.15, -0.10, 0.02), parent="front_leg_r_upper")

    add_bone("hind_leg_l_upper", (-0.12, 0.10, 0.21), (-0.12, 0.10, 0.13), parent="spine_01")
    add_bone("hind_leg_l_lower", (-0.12, 0.10, 0.13), (-0.12, 0.10, 0.02), parent="hind_leg_l_upper")
    add_bone("hind_leg_r_upper", (-0.12, -0.10, 0.21), (-0.12, -0.10, 0.13), parent="spine_01")
    add_bone("hind_leg_r_lower", (-0.12, -0.10, 0.13), (-0.12, -0.10, 0.02), parent="hind_leg_r_upper")

    bpy.ops.object.mode_set(mode="OBJECT")
    armature_data.display_type = "STICK"
    armature.show_in_front = True
    return armature


def build_model(armature):
    fur = make_material("RatFur", (0.50, 0.38, 0.25, 1.0), roughness=0.86)
    dark_fur = make_material("RatFurDark", (0.24, 0.18, 0.12, 1.0), roughness=0.88)
    cream = make_material("RatCream", (0.80, 0.74, 0.66, 1.0), roughness=0.9)
    pink = make_material("RatPink", (0.82, 0.62, 0.58, 1.0), roughness=0.78)
    paw_dark = make_material("RatPawDark", (0.22, 0.18, 0.17, 1.0), roughness=0.8)
    eye = make_material("RatEye", (0.18, 0.12, 0.07, 1.0), roughness=0.42)

    parts = []

    def add(obj, bone):
        parts.append((obj, bone))
        return obj

    add(create_uv_sphere("BodyMain", (-0.04, 0.0, 0.24), (0.34, 0.115, 0.125), fur), "spine_01")
    add(create_uv_sphere("BodyStripe", (-0.02, 0.0, 0.295), (0.28, 0.07, 0.05), dark_fur), "spine_01")
    add(create_uv_sphere("Chest", (0.18, 0.0, 0.255), (0.15, 0.09, 0.13), fur), "chest")
    add(create_uv_sphere("ChestCream", (0.18, 0.0, 0.19), (0.11, 0.07, 0.09), cream), "chest")
    add(create_uv_sphere("Haunch", (-0.24, 0.0, 0.215), (0.14, 0.10, 0.12), fur), "spine_01")
    add(create_uv_sphere("BellyMain", (0.02, 0.0, 0.165), (0.28, 0.075, 0.075), cream), "spine_01")
    add(create_cylinder_between("Neck", (0.22, 0.0, 0.28), (0.34, 0.0, 0.34), 0.038, fur), "neck")
    add(create_uv_sphere("NeckRuff", (0.25, 0.0, 0.31), (0.075, 0.06, 0.04), dark_fur), "neck")

    add(create_uv_sphere("Head", (0.36, 0.0, 0.35), (0.11, 0.08, 0.085), fur), "head")
    add(create_uv_sphere("Muzzle", (0.47, 0.0, 0.305), (0.085, 0.042, 0.05), cream), "head")
    add(create_uv_sphere("MuzzleBridge", (0.40, 0.0, 0.315), (0.05, 0.038, 0.032), cream), "head")
    add(create_uv_sphere("Nose", (0.525, 0.0, 0.305), (0.020, 0.015, 0.013), pink), "head")
    add(create_uv_sphere("Eye_L", (0.41, 0.045, 0.34), (0.018, 0.014, 0.014), eye), "head")
    add(create_uv_sphere("Eye_R", (0.41, -0.045, 0.34), (0.018, 0.014, 0.014), eye), "head")

    add(
        create_cone(
            "Ear_L",
            (0.325, 0.095, 0.49),
            (math.radians(84), math.radians(-8), math.radians(12)),
            (0.11, 0.018, 0.16),
            fur,
            radius=0.7,
            depth=1.0,
        ),
        "head",
    )
    add(
        create_cone(
            "Ear_R",
            (0.325, -0.095, 0.49),
            (math.radians(96), math.radians(-8), math.radians(-12)),
            (0.11, 0.018, 0.16),
            fur,
            radius=0.7,
            depth=1.0,
        ),
        "head",
    )
    add(
        create_cone(
            "InnerEar_L",
            (0.335, 0.088, 0.475),
            (math.radians(84), math.radians(-8), math.radians(12)),
            (0.075, 0.010, 0.11),
            pink,
            radius=0.7,
            depth=1.0,
        ),
        "head",
    )
    add(
        create_cone(
            "InnerEar_R",
            (0.335, -0.088, 0.475),
            (math.radians(96), math.radians(-8), math.radians(-12)),
            (0.075, 0.010, 0.11),
            pink,
            radius=0.7,
            depth=1.0,
        ),
        "head",
    )

    tail_segments = [
        ("Tail01", (-0.30, 0.0, 0.22), (-0.50, 0.0, 0.18), 0.018, pink, "tail_01"),
        ("Tail02", (-0.50, 0.0, 0.18), (-0.77, 0.0, 0.13), 0.014, pink, "tail_02"),
        ("Tail03", (-0.77, 0.0, 0.13), (-1.03, 0.0, 0.09), 0.010, pink, "tail_03"),
        ("Tail04", (-1.03, 0.0, 0.09), (-1.28, 0.0, 0.06), 0.007, pink, "tail_04"),
    ]
    for name, start, end, radius, material, bone in tail_segments:
        add(create_cylinder_between(name, start, end, radius, material), bone)

    limbs = [
        ("FrontUpper_L", (0.15, 0.09, 0.22), (0.15, 0.09, 0.12), 0.018, cream, "front_leg_l_upper"),
        ("FrontLower_L", (0.15, 0.09, 0.12), (0.15, 0.09, 0.03), 0.015, cream, "front_leg_l_lower"),
        ("FrontUpper_R", (0.15, -0.09, 0.22), (0.15, -0.09, 0.12), 0.018, cream, "front_leg_r_upper"),
        ("FrontLower_R", (0.15, -0.09, 0.12), (0.15, -0.09, 0.03), 0.015, cream, "front_leg_r_lower"),
        ("HindUpper_L", (-0.12, 0.09, 0.21), (-0.12, 0.09, 0.13), 0.021, cream, "hind_leg_l_upper"),
        ("HindLower_L", (-0.12, 0.09, 0.13), (-0.12, 0.09, 0.03), 0.016, cream, "hind_leg_l_lower"),
        ("HindUpper_R", (-0.12, -0.09, 0.21), (-0.12, -0.09, 0.13), 0.021, cream, "hind_leg_r_upper"),
        ("HindLower_R", (-0.12, -0.09, 0.13), (-0.12, -0.09, 0.03), 0.016, cream, "hind_leg_r_lower"),
    ]
    for name, start, end, radius, material, bone in limbs:
        add(create_cylinder_between(name, start, end, radius, material), bone)

    paws = [
        ("Paw_FL", (0.17, 0.09, 0.01), (0.032, 0.020, 0.012), paw_dark, "front_leg_l_lower"),
        ("Paw_FR", (0.17, -0.09, 0.01), (0.032, 0.020, 0.012), paw_dark, "front_leg_r_lower"),
        ("Paw_HL", (-0.10, 0.09, 0.01), (0.034, 0.022, 0.012), paw_dark, "hind_leg_l_lower"),
        ("Paw_HR", (-0.10, -0.09, 0.01), (0.034, 0.022, 0.012), paw_dark, "hind_leg_r_lower"),
    ]
    for name, location, scale, material, bone in paws:
        add(create_uv_sphere(name, location, scale, material), bone)

    for obj, bone in parts:
        bind_to_bone(obj, armature, bone)


def export_glb(output_path):
    bpy.ops.export_scene.gltf(
        filepath=output_path,
        export_format="GLB",
        use_selection=False,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_cameras=False,
        export_lights=False,
        export_animations=False,
        export_skins=True,
        export_materials="EXPORT",
    )


def main():
    output_path = None
    if "--" in sys.argv:
        trailing = sys.argv[sys.argv.index("--") + 1 :]
        if trailing:
            output_path = trailing[0]

    if not output_path:
        output_path = os.path.join(os.getcwd(), "jungle_rat_illustration.glb")

    os.makedirs(os.path.dirname(output_path), exist_ok=True)

    clear_scene()
    armature = create_armature()
    build_model(armature)
    export_glb(output_path)
    print(f"Exported illustration-based jungle rat to: {output_path}")


if __name__ == "__main__":
    main()
