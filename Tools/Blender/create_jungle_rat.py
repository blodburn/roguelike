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
    ):
        for block in list(datablock):
            if block.users == 0:
                datablock.remove(block)


def make_material(name, color, roughness=0.65):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links

    nodes.clear()
    output = nodes.new(type="ShaderNodeOutputMaterial")
    output.location = (250, 0)
    principled = nodes.new(type="ShaderNodeBsdfPrincipled")
    principled.location = (0, 0)
    links.new(principled.outputs["BSDF"], output.inputs["Surface"])

    principled.inputs["Base Color"].default_value = color
    principled.inputs["Roughness"].default_value = roughness
    principled.inputs["Specular IOR Level"].default_value = 0.35
    return mat


def activate_only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def bake_object_transform(obj):
    activate_only(obj)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)


def smooth_object(obj):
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


def create_uv_sphere(name, location, scale, material, segments=16, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=segments,
        ring_count=rings,
        location=location,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = f"{name}Mesh"
    obj.scale = scale
    bake_object_transform(obj)
    assign_material(obj, material)
    smooth_object(obj)
    return obj


def create_cone(name, location, rotation, radius, depth, material, vertices=10):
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
    bake_object_transform(obj)
    assign_material(obj, material)
    smooth_object(obj)
    return obj


def create_cylinder_between(name, start, end, radius, material, vertices=10):
    start = Vector(start)
    end = Vector(end)
    diff = end - start
    length = diff.length
    midpoint = start + diff * 0.5

    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices,
        radius=radius,
        depth=length,
        location=midpoint,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = f"{name}Mesh"
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0.0, 0.0, 1.0)).rotation_difference(diff.normalized())
    bake_object_transform(obj)
    assign_material(obj, material)
    smooth_object(obj)
    return obj


def bind_rigid_to_bone(obj, armature_obj, bone_name):
    obj.parent = armature_obj

    modifier = obj.modifiers.new(name="Armature", type="ARMATURE")
    modifier.object = armature_obj

    group = obj.vertex_groups.new(name=bone_name)
    group.add([vertex.index for vertex in obj.data.vertices], 1.0, "REPLACE")


def create_armature():
    armature_data = bpy.data.armatures.new("JungleRatRig")
    armature_obj = bpy.data.objects.new("JungleRatRig", armature_data)
    bpy.context.collection.objects.link(armature_obj)
    bpy.context.view_layer.objects.active = armature_obj
    bpy.ops.object.mode_set(mode="EDIT")

    bones = {}

    def add_bone(name, head, tail, parent=None, use_deform=True):
        bone = armature_data.edit_bones.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        bone.use_deform = use_deform
        if parent is not None:
            bone.parent = bones[parent]
            bone.use_connect = False
        bones[name] = bone
        return bone

    add_bone("root", (0.0, 0.0, 0.04), (0.0, 0.0, 0.18), use_deform=False)
    add_bone("spine_01", (-0.18, 0.0, 0.13), (0.02, 0.0, 0.145), parent="root")
    add_bone("chest", (0.02, 0.0, 0.145), (0.16, 0.0, 0.155), parent="spine_01")
    add_bone("neck", (0.16, 0.0, 0.155), (0.255, 0.0, 0.18), parent="chest")
    add_bone("head", (0.255, 0.0, 0.18), (0.36, 0.0, 0.18), parent="neck")

    add_bone("tail_01", (-0.20, 0.0, 0.13), (-0.34, 0.0, 0.135), parent="spine_01")
    add_bone("tail_02", (-0.34, 0.0, 0.135), (-0.48, 0.0, 0.125), parent="tail_01")
    add_bone("tail_03", (-0.48, 0.0, 0.125), (-0.62, 0.0, 0.11), parent="tail_02")
    add_bone("tail_04", (-0.62, 0.0, 0.11), (-0.76, 0.0, 0.095), parent="tail_03")

    add_bone("front_leg_l_upper", (0.13, 0.09, 0.125), (0.13, 0.09, 0.07), parent="chest")
    add_bone("front_leg_l_lower", (0.13, 0.09, 0.07), (0.13, 0.09, 0.018), parent="front_leg_l_upper")
    add_bone("front_leg_r_upper", (0.13, -0.09, 0.125), (0.13, -0.09, 0.07), parent="chest")
    add_bone("front_leg_r_lower", (0.13, -0.09, 0.07), (0.13, -0.09, 0.018), parent="front_leg_r_upper")

    add_bone("hind_leg_l_upper", (-0.11, 0.09, 0.125), (-0.11, 0.09, 0.075), parent="spine_01")
    add_bone("hind_leg_l_lower", (-0.11, 0.09, 0.075), (-0.11, 0.09, 0.018), parent="hind_leg_l_upper")
    add_bone("hind_leg_r_upper", (-0.11, -0.09, 0.125), (-0.11, -0.09, 0.075), parent="spine_01")
    add_bone("hind_leg_r_lower", (-0.11, -0.09, 0.075), (-0.11, -0.09, 0.018), parent="hind_leg_r_upper")

    bpy.ops.object.mode_set(mode="OBJECT")
    armature_data.display_type = "STICK"
    armature_obj.show_in_front = True
    return armature_obj


def build_model(armature_obj):
    fur = make_material("RatFurBrown", (0.34, 0.22, 0.12, 1.0), roughness=0.82)
    belly = make_material("RatBelly", (0.78, 0.70, 0.58, 1.0), roughness=0.88)
    flesh = make_material("RatFlesh", (0.78, 0.56, 0.50, 1.0), roughness=0.7)
    dark = make_material("RatDark", (0.08, 0.06, 0.05, 1.0), roughness=0.55)

    objects = []

    objects.append((create_uv_sphere("BodyMain", (-0.01, 0.0, 0.14), (0.24, 0.11, 0.11), fur), "spine_01"))
    objects.append((create_uv_sphere("Chest", (0.15, 0.0, 0.15), (0.13, 0.095, 0.09), fur), "chest"))
    objects.append((create_uv_sphere("Haunch", (-0.17, 0.0, 0.14), (0.14, 0.10, 0.095), fur), "spine_01"))
    objects.append((create_uv_sphere("BellyMain", (0.0, 0.0, 0.105), (0.18, 0.08, 0.055), belly), "spine_01"))
    objects.append((create_uv_sphere("BellyChest", (0.14, 0.0, 0.11), (0.10, 0.065, 0.05), belly), "chest"))
    objects.append((create_cylinder_between("Neck", (0.16, 0.0, 0.155), (0.255, 0.0, 0.18), 0.045, fur), "neck"))
    objects.append((create_uv_sphere("Head", (0.31, 0.0, 0.185), (0.105, 0.075, 0.075), fur), "head"))
    objects.append((create_uv_sphere("Snout", (0.41, 0.0, 0.165), (0.08, 0.042, 0.04), belly), "head"))
    objects.append((create_uv_sphere("Nose", (0.468, 0.0, 0.165), (0.018, 0.018, 0.014), flesh), "head"))
    objects.append((create_uv_sphere("Ear_L", (0.29, 0.05, 0.26), (0.034, 0.018, 0.045), flesh), "head"))
    objects.append((create_uv_sphere("Ear_R", (0.29, -0.05, 0.26), (0.034, 0.018, 0.045), flesh), "head"))
    objects.append((create_cone("EarTip_L", (0.295, 0.05, 0.275), (math.radians(12.0), math.radians(-8.0), 0.0), 0.028, 0.05, fur), "head"))
    objects.append((create_cone("EarTip_R", (0.295, -0.05, 0.275), (math.radians(-12.0), math.radians(-8.0), 0.0), 0.028, 0.05, fur), "head"))
    objects.append((create_uv_sphere("Eye_L", (0.38, 0.035, 0.195), (0.013, 0.013, 0.013), dark), "head"))
    objects.append((create_uv_sphere("Eye_R", (0.38, -0.035, 0.195), (0.013, 0.013, 0.013), dark), "head"))

    tail_specs = [
        ("Tail01", (-0.20, 0.0, 0.13), (-0.34, 0.0, 0.135), 0.018, "tail_01"),
        ("Tail02", (-0.34, 0.0, 0.135), (-0.48, 0.0, 0.125), 0.016, "tail_02"),
        ("Tail03", (-0.48, 0.0, 0.125), (-0.62, 0.0, 0.11), 0.014, "tail_03"),
        ("Tail04", (-0.62, 0.0, 0.11), (-0.76, 0.0, 0.095), 0.012, "tail_04"),
    ]
    for name, start, end, radius, bone_name in tail_specs:
        objects.append((create_cylinder_between(name, start, end, radius, flesh), bone_name))

    limb_specs = [
        ("FrontUpper_L", (0.13, 0.09, 0.125), (0.13, 0.09, 0.07), 0.024, fur, "front_leg_l_upper"),
        ("FrontLower_L", (0.13, 0.09, 0.07), (0.13, 0.09, 0.018), 0.018, fur, "front_leg_l_lower"),
        ("FrontUpper_R", (0.13, -0.09, 0.125), (0.13, -0.09, 0.07), 0.024, fur, "front_leg_r_upper"),
        ("FrontLower_R", (0.13, -0.09, 0.07), (0.13, -0.09, 0.018), 0.018, fur, "front_leg_r_lower"),
        ("HindUpper_L", (-0.11, 0.09, 0.125), (-0.11, 0.09, 0.075), 0.028, fur, "hind_leg_l_upper"),
        ("HindLower_L", (-0.11, 0.09, 0.075), (-0.11, 0.09, 0.018), 0.02, fur, "hind_leg_l_lower"),
        ("HindUpper_R", (-0.11, -0.09, 0.125), (-0.11, -0.09, 0.075), 0.028, fur, "hind_leg_r_upper"),
        ("HindLower_R", (-0.11, -0.09, 0.075), (-0.11, -0.09, 0.018), 0.02, fur, "hind_leg_r_lower"),
    ]
    for name, start, end, radius, material, bone_name in limb_specs:
        objects.append((create_cylinder_between(name, start, end, radius, material), bone_name))

    paw_specs = [
        ("Paw_FL", (0.145, 0.09, 0.005), (0.032, 0.022, 0.012), dark, "front_leg_l_lower"),
        ("Paw_FR", (0.145, -0.09, 0.005), (0.032, 0.022, 0.012), dark, "front_leg_r_lower"),
        ("Paw_HL", (-0.095, 0.09, 0.005), (0.036, 0.026, 0.013), dark, "hind_leg_l_lower"),
        ("Paw_HR", (-0.095, -0.09, 0.005), (0.036, 0.026, 0.013), dark, "hind_leg_r_lower"),
    ]
    for name, location, scale, material, bone_name in paw_specs:
        objects.append((create_uv_sphere(name, location, scale, material), bone_name))

    for obj, bone_name in objects:
        bind_rigid_to_bone(obj, armature_obj, bone_name)

    return [obj for obj, _ in objects]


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
    args = sys.argv
    output_path = None
    if "--" in args:
        tail = args[args.index("--") + 1 :]
        if tail:
            output_path = tail[0]

    if not output_path:
        output_path = os.path.join(os.getcwd(), "jungle_rat.glb")

    os.makedirs(os.path.dirname(output_path), exist_ok=True)

    clear_scene()
    armature_obj = create_armature()
    build_model(armature_obj)
    export_glb(output_path)
    print(f"Exported jungle rat rigged GLB to: {output_path}")


if __name__ == "__main__":
    main()
