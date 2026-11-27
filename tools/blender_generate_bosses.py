import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix, Euler

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT_DIR = os.path.join(REPO_ROOT, "assets", "models")
SCREENSHOT_DIR = os.path.join(REPO_ROOT, "docs", "screenshots")
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SCREENSHOT_DIR, exist_ok=True)

scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 32
scene.render.fps = 24


def clear_scene_objects():
    if bpy.context.active_object and bpy.context.active_object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for a in list(bpy.data.armatures):
        if a.users == 0:
            bpy.data.armatures.remove(a)
    for act in list(bpy.data.actions):
        if act.users == 0:
            bpy.data.actions.remove(act)


def make_pbr_mat(name, base_col, metallic=0.8, roughness=0.25, emit_col=None, emit_str=0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*base_col, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emit_col is not None and emit_str > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emit_col, 1.0)
        elif "Emission" in bsdf.inputs:
            bsdf.inputs["Emission"].default_value = (*emit_col, 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emit_str
    return mat


MATS = {
    "pamor_steel": make_pbr_mat("PamorSteelBoss", (0.11, 0.12, 0.16), metallic=0.92, roughness=0.22),
    "pusaka_gold": make_pbr_mat("PusakaGoldBoss", (0.90, 0.68, 0.22), metallic=0.95, roughness=0.18, emit_col=(0.88, 0.55, 0.12), emit_str=0.35),
    "bronze_ancient": make_pbr_mat("BronzeBoss", (0.48, 0.34, 0.16), metallic=0.88, roughness=0.30),
    "demon_hide": make_pbr_mat("DemonHideBoss", (0.16, 0.09, 0.09), metallic=0.18, roughness=0.62),
    "crimson_cloth": make_pbr_mat("CrimsonClothBoss", (0.65, 0.07, 0.08), metallic=0.12, roughness=0.58),
    "jade_armor": make_pbr_mat("JadeArmorBoss", (0.08, 0.42, 0.34), metallic=0.72, roughness=0.24, emit_col=(0.06, 0.55, 0.46), emit_str=0.45),
    "emit_crimson": make_pbr_mat("EmitCrimsonBoss", (1.0, 0.12, 0.10), metallic=0.2, roughness=0.1, emit_col=(1.0, 0.14, 0.10), emit_str=5.2),
    "emit_gold": make_pbr_mat("EmitGoldBoss", (1.0, 0.80, 0.24), metallic=0.45, roughness=0.12, emit_col=(1.0, 0.78, 0.20), emit_str=4.5),
    "emit_cyan": make_pbr_mat("EmitCyanBoss", (0.10, 0.96, 0.86), metallic=0.2, roughness=0.1, emit_col=(0.10, 0.96, 0.86), emit_str=4.8),
    "emit_jade": make_pbr_mat("EmitJadeBoss", (0.16, 0.96, 0.48), metallic=0.2, roughness=0.1, emit_col=(0.16, 0.96, 0.48), emit_str=4.6),
    "bone_ivory": make_pbr_mat("BoneIvoryBoss", (0.90, 0.84, 0.72), metallic=0.1, roughness=0.38),
}


def add_box(bm, center, size, mat_idx, rot_euler=(0, 0, 0), bone_tag=0, tag_layer=None):
    m = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    m.translation = Vector(center)
    s = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=m @ s)
    for v in res["verts"]:
        if tag_layer is not None:
            v[tag_layer] = bone_tag
        for f in v.link_faces:
            f.material_index = mat_idx
            f.smooth = False
    return res["verts"]


def add_cyl(bm, center, r1, r2, depth, segs, mat_idx, rot_euler=(0, 0, 0), bone_tag=0, tag_layer=None):
    m = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    m.translation = Vector(center)
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=True, segments=segs, radius1=r1, radius2=r2, depth=depth, matrix=m)
    for v in res["verts"]:
        if tag_layer is not None:
            v[tag_layer] = bone_tag
        for f in v.link_faces:
            f.material_index = mat_idx
            f.smooth = True
    return res["verts"]


def add_sphere(bm, center, radius, segs, mat_idx, scale=(1, 1, 1), bone_tag=0, tag_layer=None):
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    res = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=max(6, segs // 2), radius=radius, matrix=m)
    for v in res["verts"]:
        if tag_layer is not None:
            v[tag_layer] = bone_tag
        for f in v.link_faces:
            f.material_index = mat_idx
            f.smooth = True
    return res["verts"]


def export_static_glb(name, bm, mat_list, filename):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x * 1.1 + 0.5, co.y * 1.1 + 0.5)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y * 1.1 + 0.5, co.z * 1.1 + 0.5)
            else:
                loop[uv_layer].uv = (co.x * 1.1 + 0.5, co.z * 1.1 + 0.5)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for mat in mat_list:
        mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    filepath = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        use_selection=True,
        export_format='GLB',
        export_yup=True,
        export_apply=True,
        export_materials='EXPORT'
    )
    print(f"[STATIC GLB] {filename} -> {len(mesh.polygons)} tris")
    return obj


def export_rigged_glb(name, bm, tag_layer, mat_list, bone_defs, anim_fn, filename):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x * 0.8 + 0.5, co.y * 0.8 + 0.5)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y * 0.8 + 0.5, co.z * 0.8 + 0.5)
            else:
                loop[uv_layer].uv = (co.x * 0.8 + 0.5, co.z * 0.8 + 0.5)
    bm.verts.ensure_lookup_table()
    vert_bone_indices = [v[tag_layer] for v in bm.verts]

    mesh = bpy.data.meshes.new(name + "Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for mat in mat_list:
        mesh.materials.append(mat)

    mesh_obj = bpy.data.objects.new(name + "Mesh", mesh)
    scene.collection.objects.link(mesh_obj)

    arm_data = bpy.data.armatures.new(name + "Rig")
    arm_obj = bpy.data.objects.new(name, arm_data)
    scene.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    edit_bones = {}
    for b_name, head, tail, parent_name in bone_defs:
        eb = arm_data.edit_bones.new(b_name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        if parent_name and parent_name in edit_bones:
            eb.parent = edit_bones[parent_name]
        edit_bones[b_name] = eb
    bpy.ops.object.mode_set(mode='OBJECT')

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj

    vgroups = [mesh_obj.vertex_groups.new(name=b_name) for b_name, _, _, _ in bone_defs]
    for v_idx, b_idx in enumerate(vert_bone_indices):
        safe_idx = max(0, min(len(vgroups) - 1, b_idx))
        vgroups[safe_idx].add([v_idx], 1.0, 'REPLACE')

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    for pb in pb_map.values():
        pb.rotation_mode = 'XYZ'

    for f in range(1, 33, 4):
        scene.frame_set(f)
        t = (f - 1) / 31.0
        for pb in pb_map.values():
            pb.location = (0, 0, 0)
            pb.rotation_euler = (0, 0, 0)
        anim_fn(pb_map, f, t)
        for pb in pb_map.values():
            pb.keyframe_insert(data_path="location", frame=f)
            pb.keyframe_insert(data_path="rotation_euler", frame=f)

    bpy.ops.object.mode_set(mode='OBJECT')
    scene.frame_set(1)

    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    filepath = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        use_selection=True,
        export_format='GLB',
        export_yup=True,
        export_animations=True,
        export_skins=True,
        export_materials='EXPORT'
    )
    print(f"[RIGGED+ANIMATED BOSS GLB] {filename} -> {len(mesh.polygons)} tris, {len(bone_defs)} bones")
    return arm_obj


# ==============================================================================
# BOSS 1: RAJA GENDERUWO JAKARTA (Cyber-Chained Ape-Demon Overlord)
# ==============================================================================
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_raja = [MATS["demon_hide"], MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_crimson"], MATS["bone_ivory"]]

# Pelvis & Waist Belt (bone 0)
add_box(bm, (0, 0, 1.05), (1.15, 0.72, 0.45), 1, (0, 0, 0), 0, tl)
add_box(bm, (0, -0.38, 1.05), (0.55, 0.14, 0.35), 2, (0, 0, 0), 0, tl)

# Hulking Torso + Cyber Brass Reactor Chestplate (bone 1)
add_sphere(bm, (0, 0.05, 1.85), 0.88, 16, 0, (1.15, 0.88, 1.08), 1, tl)
add_box(bm, (0, -0.68, 1.92), (0.85, 0.25, 0.72), 1, (math.radians(-10), 0, 0), 1, tl)
add_cyl(bm, (0, -0.78, 1.92), 0.32, 0.26, 0.16, 12, 2, (math.radians(90), 0, 0), 1, tl)
add_sphere(bm, (0, -0.84, 1.92), 0.20, 12, 3, (1, 0.6, 1), 1, tl) # Reactor core!
# Back Exhaust Spikes
for sx in [-0.45, 0.45]:
    add_cyl(bm, (sx, 0.62, 2.35), 0.16, 0.04, 0.85, 8, 1, (math.radians(32), sx * 0.35, 0), 1, tl)
    add_cyl(bm, (sx, 0.68, 2.68), 0.12, 0.08, 0.22, 8, 3, (math.radians(32), sx * 0.35, 0), 1, tl)

# Crowned Horned Demon Head (bone 2)
add_sphere(bm, (0, -0.22, 2.82), 0.44, 14, 0, (1.05, 1.0, 1.08), 2, tl)
add_box(bm, (0, -0.58, 2.66), (0.46, 0.26, 0.22), 0, (0, 0, 0), 2, tl) # Jaw
for side in [-1, 1]:
    add_sphere(bm, (side * 0.16, -0.60, 2.88), 0.08, 10, 3, (1.2, 0.6, 0.7), 2, tl) # Eyes
    add_cyl(bm, (side * 0.15, -0.66, 2.68), 0.045, 0.01, 0.24, 6, 4, (math.radians(-18), 0, 0), 2, tl) # Tusks
    # Sweeping cyber-gold bull horns
    add_cyl(bm, (side * 0.45, -0.15, 3.22), 0.13, 0.05, 0.78, 10, 4, (math.radians(-15), side * math.radians(48), 0), 2, tl)
    add_cyl(bm, (side * 0.66, -0.25, 3.58), 0.05, 0.01, 0.46, 8, 2, (math.radians(-28), side * math.radians(15), 0), 2, tl)
# Jagged Bronze Crown
add_cyl(bm, (0, -0.20, 3.25), 0.36, 0.22, 0.32, 8, 2, (0, 0, 0), 2, tl)

# Massive Cyber-Armored Arms & Brass Chains (bones 3, 4)
for side, b_idx in [(-1, 3), (1, 4)]:
    add_box(bm, (side * 1.15, 0.0, 2.38), (0.68, 0.68, 0.56), 2, (0, side * math.radians(18), 0), b_idx, tl) # Spiked Pauldron
    add_cyl(bm, (side * 1.25, 0.0, 2.75), 0.10, 0.02, 0.42, 6, 1, (0, side * math.radians(24), 0), b_idx, tl)
    add_cyl(bm, (side * 1.28, -0.12, 1.65), 0.28, 0.34, 0.95, 10, 0, (math.radians(16), 0, 0), b_idx, tl)
    add_box(bm, (side * 1.32, -0.32, 0.92), (0.56, 0.62, 0.62), 1, (math.radians(12), 0, 0), b_idx, tl) # Knuckle Smasher
    add_cyl(bm, (side * 1.32, -0.32, 1.22), 0.38, 0.38, 0.16, 10, 2, (math.radians(12), 0, 0), b_idx, tl) # Brass Shackle
    add_sphere(bm, (side * 1.32, -0.62, 0.92), 0.16, 10, 3, (1.4, 0.5, 0.9), b_idx, tl)

# Pillars Legs (bones 5, 6)
for side, b_idx in [(-1, 5), (1, 6)]:
    add_cyl(bm, (side * 0.46, 0.0, 0.55), 0.34, 0.28, 1.05, 10, 0, (0, 0, 0), b_idx, tl)
    add_box(bm, (side * 0.46, -0.16, 0.22), (0.46, 0.58, 0.36), 1, (0, 0, 0), b_idx, tl)

bones_raja = [
    ("Root", (0, 0, 0.9), (0, 0, 1.3), None),
    ("Spine", (0, 0, 1.3), (0, 0, 2.4), "Root"),
    ("Head", (0, -0.15, 2.45), (0, -0.15, 3.2), "Spine"),
    ("ArmL", (-1.1, 0, 2.2), (-1.3, -0.3, 0.9), "Spine"),
    ("ArmR", (1.1, 0, 2.2), (1.3, -0.3, 0.9), "Spine"),
    ("LegL", (-0.46, 0, 1.0), (-0.46, 0, 0.05), "Root"),
    ("LegR", (0.46, 0, 1.0), (0.46, 0, 0.05), "Root"),
]


def anim_raja(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (0, 0, abs(math.sin(ang)) * 0.14)
    pb["Spine"].rotation_euler = (math.sin(ang) * 0.14, 0, math.cos(ang) * 0.08)
    pb["ArmL"].rotation_euler = (math.sin(ang) * 0.65, 0, 0.12)
    pb["ArmR"].rotation_euler = (-math.sin(ang) * 0.65, 0, -0.12)
    pb["LegL"].rotation_euler = (-math.sin(ang) * 0.38, 0, 0)
    pb["LegR"].rotation_euler = (math.sin(ang) * 0.38, 0, 0)


export_rigged_glb("RajaGenderuwo", bm, tl, mats_raja, bones_raja, anim_raja, "boss_raja_genderuwo.glb")


# ==============================================================================
# BOSS 2: LEAK AGUNG BALI (Balinese Rangda-Barong Arcane Sovereign)
# ==============================================================================
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_leak = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["crimson_cloth"], MATS["emit_jade"], MATS["emit_crimson"], MATS["bone_ivory"]]

# Flowing Spectral Batik Robe Skirt (bone 0)
add_cyl(bm, (0, 0, 0.85), 1.05, 0.45, 1.55, 14, 2, (0, 0, 0), 0, tl)
for s in range(6):
    a = (s / 6.0) * math.tau
    add_box(bm, (math.cos(a) * 0.72, math.sin(a) * 0.72, 0.55), (0.18, 0.08, 0.95), 1, (0, 0, a), 0, tl)

# Torso + Golden Ornate Collar (bone 1)
add_cyl(bm, (0, 0, 1.95), 0.46, 0.62, 0.95, 12, 0, (0, 0, 0), 1, tl)
add_cyl(bm, (0, 0, 2.32), 0.72, 0.58, 0.24, 12, 1, (0, 0, 0), 1, tl)
add_sphere(bm, (0, -0.52, 2.02), 0.22, 12, 3, (1.1, 0.5, 1.1), 1, tl) # Emerald Spell Heart

# Ornate Balinese Barong-Rangda Mask + Multi-Tiered Golden Gelung Crown (bone 2)
add_sphere(bm, (0, -0.10, 2.86), 0.52, 14, 4, (1.15, 0.95, 1.05), 2, tl)
add_box(bm, (0, -0.54, 2.66), (0.62, 0.24, 0.24), 1, (0, 0, 0), 2, tl) # Carved Jaw
for side in [-1, 1]:
    add_sphere(bm, (side * 0.22, -0.56, 2.95), 0.13, 10, 3, (1, 0.6, 1), 2, tl) # Bulging Emerald Eyes
    add_cyl(bm, (side * 0.24, -0.62, 2.62), 0.06, 0.01, 0.36, 6, 5, (math.radians(-22), side * math.radians(18), 0), 2, tl) # Curving Fangs
    # Ornate golden ear wings (Sumping)
    add_box(bm, (side * 0.78, -0.05, 2.92), (0.48, 0.08, 0.68), 1, (0, side * math.radians(-22), 0), 2, tl)
# Flaming Tongue
add_box(bm, (0, -0.62, 2.28), (0.18, 0.07, 0.62), 4, (math.radians(10), 0, 0), 2, tl)
# 3-Tier Balinese Temple Crown
add_cyl(bm, (0, -0.05, 3.45), 0.56, 0.36, 0.42, 10, 1, (0, 0, 0), 2, tl)
add_cyl(bm, (0, -0.05, 3.85), 0.34, 0.16, 0.42, 10, 1, (0, 0, 0), 2, tl)
add_cyl(bm, (0, -0.05, 4.22), 0.14, 0.02, 0.36, 8, 3, (0, 0, 0), 2, tl)

# Floating Spell Halo Ring behind Back (bone 1)
for s in range(12):
    a = (s / 12.0) * math.tau
    add_box(bm, (math.cos(a) * 1.48, 0.52, 2.55 + math.sin(a) * 1.48), (0.14, 0.06, 0.32), 1 if s % 2 == 0 else 3, (0, -a, 0), 1, tl)

# Clawed Spell-Weaving Arms (bones 3, 4)
for side, b_idx in [(-1, 3), (1, 4)]:
    add_box(bm, (side * 0.92, 0.0, 2.38), (0.48, 0.42, 0.38), 1, (0, side * math.radians(22), 0), b_idx, tl)
    add_cyl(bm, (side * 1.25, -0.32, 1.98), 0.15, 0.18, 0.92, 10, 0, (math.radians(48), side * math.radians(-20), 0), b_idx, tl)
    add_sphere(bm, (side * 1.48, -0.78, 1.95), 0.28, 12, 3 if side < 0 else 4, (1, 1, 1), b_idx, tl) # Emerald & Crimson Orbs!

bones_leak = [
    ("Root", (0, 0, 0.6), (0, 0, 1.5), None),
    ("Spine", (0, 0, 1.5), (0, 0, 2.5), "Root"),
    ("Head", (0, -0.05, 2.5), (0, -0.05, 3.8), "Spine"),
    ("ArmL", (-0.85, 0, 2.3), (-1.45, -0.75, 1.95), "Spine"),
    ("ArmR", (0.85, 0, 2.3), (1.45, -0.75, 1.95), "Spine"),
]


def anim_leak(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (0, 0, math.sin(ang) * 0.22)
    pb["Head"].rotation_euler = (math.sin(ang) * 0.10, 0, math.cos(ang) * 0.14)
    pb["ArmL"].rotation_euler = (math.sin(ang) * 0.42, 0, math.cos(ang) * 0.25)
    pb["ArmR"].rotation_euler = (-math.sin(ang) * 0.42, 0, -math.cos(ang) * 0.25)


export_rigged_glb("LeakAgungBali", bm, tl, mats_leak, bones_leak, anim_leak, "boss_leak_agung.glb")


# ==============================================================================
# BOSS 3: PANGLIMA LAUT SELATAN (Abyssal Jade-Gold Ocean Warlord + Trident)
# ==============================================================================
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_laut = [MATS["jade_armor"], MATS["pusaka_gold"], MATS["pamor_steel"], MATS["emit_cyan"], MATS["emit_jade"]]

# Swirling Sea-Dragon Tail / Lower Mantle (bone 0)
add_cyl(bm, (0, 0, 0.72), 1.12, 0.48, 1.44, 14, 0, (0, 0, 0), 0, tl)
for s in range(10):
    a = (s / 10.0) * math.tau
    add_box(bm, (math.cos(a) * 1.18, math.sin(a) * 1.18, 0.45 + (s % 3) * 0.24), (0.34, 0.12, 0.36), 3 if s % 2 == 0 else 1, (0, 0, a), 0, tl)

# Armored Torso & Golden Kalung Breastplate (bone 1)
add_box(bm, (0, 0, 1.95), (0.98, 0.62, 1.12), 0, (0, 0, 0), 1, tl)
add_box(bm, (0, -0.34, 2.02), (0.72, 0.14, 0.76), 1, (0, 0, math.radians(45)), 1, tl)
add_sphere(bm, (0, -0.42, 2.02), 0.18, 12, 3, (1, 0.6, 1), 1, tl)

# Sovereign Crowned Head (Mahkota Laut Selatan) (bone 2)
add_sphere(bm, (0, -0.05, 2.86), 0.36, 14, 2, (1, 1, 1.1), 2, tl)
add_box(bm, (0, -0.38, 2.90), (0.38, 0.08, 0.10), 3, (0, 0, 0), 2, tl) # Glowing Jade Visor
add_cyl(bm, (0, -0.02, 3.45), 0.44, 0.12, 0.88, 10, 1, (0, 0, 0), 2, tl) # Tall Golden Mahkota
for side in [-1, 1]:
    add_box(bm, (side * 0.56, 0.05, 3.18), (0.42, 0.08, 0.58), 1, (0, side * math.radians(-26), 0), 2, tl)

# Left Shield Arm (bone 3) + Right Abyssal Trident Arm (bone 4)
add_box(bm, (-0.82, 0, 2.38), (0.52, 0.52, 0.42), 1, (0, math.radians(-18), 0), 3, tl)
add_cyl(bm, (-0.98, -0.22, 1.75), 0.18, 0.22, 0.92, 10, 0, (math.radians(24), 0, 0), 3, tl)
add_cyl(bm, (-1.18, -0.52, 1.65), 0.62, 0.62, 0.12, 8, 3, (math.radians(85), 0, math.radians(35)), 3, tl) # Jade Shield

add_box(bm, (0.82, 0, 2.38), (0.52, 0.52, 0.42), 1, (0, math.radians(18), 0), 4, tl)
add_cyl(bm, (0.98, -0.22, 1.75), 0.18, 0.22, 0.92, 10, 0, (math.radians(24), 0, 0), 4, tl)
# Colossal Abyssal Trisula (Trident!) in Right Hand (bone 4)
add_cyl(bm, (1.16, -0.45, 2.25), 0.06, 0.06, 3.65, 10, 1, (math.radians(12), 0, 0), 4, tl)
add_cyl(bm, (1.16, -0.68, 4.18), 0.09, 0.01, 0.85, 8, 3, (math.radians(12), 0, 0), 4, tl)
for prong in [-0.28, 0.28]:
    add_cyl(bm, (1.16 + prong, -0.64, 4.02), 0.06, 0.01, 0.68, 6, 4, (math.radians(12), prong * 0.6, 0), 4, tl)
add_box(bm, (1.16, -0.62, 3.66), (0.68, 0.12, 0.14), 1, (math.radians(12), 0, 0), 4, tl)

export_rigged_glb("PanglimaLautSelatan", bm, tl, mats_laut, bones_leak, anim_leak, "boss_panglima_laut.glb")


# ==============================================================================
# PROP: BATU LONCAT KANURAGAN (Mythpunk Arena Jump Pad)
# ==============================================================================
clear_scene_objects()
bm = bmesh.new()
mats_pad = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_cyan"]]
add_cyl(bm, (0, 0, 0.12), 1.45, 1.25, 0.24, 8, 0)
add_cyl(bm, (0, 0, 0.25), 1.15, 1.05, 0.08, 8, 1)
add_cyl(bm, (0, 0, 0.30), 0.78, 0.78, 0.06, 12, 2)
for s in range(8):
    a = (s / 8.0) * math.tau
    add_box(bm, (math.cos(a) * 1.18, math.sin(a) * 1.18, 0.32), (0.24, 0.10, 0.18), 1, (0, 0, a))
export_static_glb("BatuLoncatPad", bm, mats_pad, "env_jump_pad.glb")


# ==============================================================================
# UPGRADED 1920x1080 BLENDER 3D SHOWCASE FEATURING ALL 5 COLOSSAL BOSSES!
# ==============================================================================
clear_scene_objects()
showcase_files = [
    ("env_candi_bentar.glb", (0, 6.2, 0), (0, 0, 0), 1.05),
    ("boss_sang_kala.glb", (0, 2.5, 0.15), (0, 0, 0), 1.0),
    ("boss_raja_genderuwo.glb", (-3.5, 1.2, 0), (0, 0, math.radians(-18)), 0.90),
    ("boss_gatotkaca_korup.glb", (3.5, 1.2, 0), (0, 0, math.radians(18)), 1.08),
    ("boss_leak_agung.glb", (-1.85, -0.3, 0.2), (0, 0, math.radians(-10)), 0.72),
    ("boss_panglima_laut.glb", (1.85, -0.3, 0.2), (0, 0, math.radians(10)), 0.74),
    ("env_jump_pad.glb", (0, -2.5, 0), (0, 0, 0), 0.85),
    ("wpn_keris_naga_sasra.glb", (-0.85, -2.5, 1.35), (math.radians(65), math.radians(-18), math.radians(32)), 1.75),
    ("wpn_golok_petir.glb", (0.85, -2.5, 1.35), (math.radians(65), math.radians(18), math.radians(-32)), 1.75),
]
for fname, loc, rot, scl in showcase_files:
    path = os.path.join(OUT_DIR, fname)
    if not os.path.exists(path):
        continue
    bpy.ops.import_scene.gltf(filepath=path)
    roots = [o for o in bpy.context.selected_objects if o.parent is None]
    for r in roots:
        r.location = loc
        r.rotation_euler = rot
        r.scale = (scl, scl, scl)

bm_floor = bmesh.new()
bmesh.ops.create_grid(bm_floor, x_segments=4, y_segments=4, size=24.0)
m_floor = bpy.data.meshes.new("ShowcaseFloor")
bm_floor.to_mesh(m_floor)
bm_floor.free()
m_floor.materials.append(make_pbr_mat("ObsidianFloorBoss", (0.025, 0.03, 0.045), metallic=0.88, roughness=0.16))
o_floor = bpy.data.objects.new("ShowcaseFloor", m_floor)
scene.collection.objects.link(o_floor)

if scene.world is None:
    scene.world = bpy.data.worlds.new("MythpunkWorld")
scene.world.use_nodes = True
bg_node = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
bg_node.inputs[0].default_value = (0.02, 0.015, 0.035, 1.0)
bg_node.inputs[1].default_value = 1.2

for lname, lcol, lpow, lloc in [
    ("KeyGold", (1.0, 0.78, 0.42), 3200.0, (5.2, -6.5, 7.2)),
    ("FillCrimson", (1.0, 0.22, 0.18), 2200.0, (-6.2, -4.5, 4.8)),
    ("RimCyan", (0.15, 0.95, 0.88), 3600.0, (0.0, 5.2, 6.8)),
    ("WeaponSpot", (1.0, 0.88, 0.55), 550.0, (0.0, -4.0, 2.8)),
]:
    ld = bpy.data.lights.new(name=lname, type='POINT')
    ld.color = lcol
    ld.energy = lpow
    ld.shadow_soft_size = 1.4
    lo = bpy.data.objects.new(lname, ld)
    lo.location = lloc
    scene.collection.objects.link(lo)

cam_data = bpy.data.cameras.new("ShowcaseCam")
cam_data.lens = 25
cam_obj = bpy.data.objects.new("ShowcaseCam", cam_data)
cam_obj.location = (0.0, -10.4, 2.55)
cam_obj.rotation_euler = (math.radians(83), 0, 0)
scene.collection.objects.link(cam_obj)
scene.camera = cam_obj

scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
scene.render.filepath = os.path.join(SCREENSHOT_DIR, "blender_3d_showcase.png")
bpy.ops.render.render(write_still=True)
print("RENDERED 5-BOSS SHOWCASE:", scene.render.filepath)
