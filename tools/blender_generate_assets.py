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
    "pamor_steel": make_pbr_mat("PamorSteel", (0.12, 0.13, 0.17), metallic=0.92, roughness=0.22),
    "pusaka_gold": make_pbr_mat("PusakaGold", (0.88, 0.66, 0.22), metallic=0.95, roughness=0.18, emit_col=(0.88, 0.55, 0.12), emit_str=0.35),
    "teak_wood": make_pbr_mat("TeakWood", (0.24, 0.11, 0.05), metallic=0.05, roughness=0.55),
    "crimson_cloth": make_pbr_mat("CrimsonCloth", (0.62, 0.07, 0.07), metallic=0.1, roughness=0.65),
    "emit_cyan": make_pbr_mat("EmitCyan", (0.10, 0.94, 0.86), metallic=0.2, roughness=0.1, emit_col=(0.10, 0.95, 0.88), emit_str=4.5),
    "emit_flame": make_pbr_mat("EmitFlame", (1.0, 0.36, 0.06), metallic=0.2, roughness=0.1, emit_col=(1.0, 0.38, 0.05), emit_str=5.0),
    "emit_gold": make_pbr_mat("EmitGold", (1.0, 0.80, 0.22), metallic=0.5, roughness=0.1, emit_col=(1.0, 0.78, 0.18), emit_str=4.8),
    "emit_jade": make_pbr_mat("EmitJade", (0.16, 0.96, 0.48), metallic=0.2, roughness=0.1, emit_col=(0.16, 0.96, 0.48), emit_str=4.2),
    "emit_crimson": make_pbr_mat("EmitCrimson", (1.0, 0.10, 0.12), metallic=0.2, roughness=0.1, emit_col=(1.0, 0.10, 0.12), emit_str=5.5),
    "bronze_ancient": make_pbr_mat("BronzeAncient", (0.45, 0.32, 0.16), metallic=0.88, roughness=0.32),
    "demon_hide": make_pbr_mat("DemonHide", (0.18, 0.11, 0.10), metallic=0.12, roughness=0.72),
    "demon_fur": make_pbr_mat("DemonFur", (0.09, 0.07, 0.08), metallic=0.05, roughness=0.88),
    "ghost_shroud": make_pbr_mat("GhostShroud", (0.82, 0.84, 0.88), metallic=0.05, roughness=0.75, emit_col=(0.45, 0.68, 0.75), emit_str=0.45),
    "jade_flesh": make_pbr_mat("JadeFlesh", (0.14, 0.44, 0.22), metallic=0.18, roughness=0.52),
    "wewe_cloak": make_pbr_mat("WeweCloak", (0.25, 0.12, 0.32), metallic=0.15, roughness=0.68, emit_col=(0.55, 0.15, 0.80), emit_str=0.4),
    "andesite_stone": make_pbr_mat("AndesiteStone", (0.16, 0.16, 0.19), metallic=0.15, roughness=0.78),
    "bone_ivory": make_pbr_mat("BoneIvory", (0.86, 0.80, 0.68), metallic=0.1, roughness=0.42),
}

def add_box(bm, center, size, mat_idx, rot_euler=(0,0,0), bone_tag=0, tag_layer=None):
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

def add_cyl(bm, center, r1, r2, depth, segs, mat_idx, rot_euler=(0,0,0), bone_tag=0, tag_layer=None):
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

def add_sphere(bm, center, radius, segs, mat_idx, scale=(1,1,1), bone_tag=0, tag_layer=None):
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    res = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=max(6, segs//2), radius=radius, matrix=m)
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
                loop[uv_layer].uv = (co.x * 1.2 + 0.5, co.y * 1.2 + 0.5)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y * 1.2 + 0.5, co.z * 1.2 + 0.5)
            else:
                loop[uv_layer].uv = (co.x * 1.2 + 0.5, co.z * 1.2 + 0.5)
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
    """
    bone_defs: list of (bone_name, head_xyz, tail_xyz, parent_name_or_None)
    tag_layer: int layer storing bone index per vertex
    anim_fn: function(pose_bones_by_name, frame, norm_t) setting rotation_euler / location
    """
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                loop[uv_layer].uv = (co.x * 0.85 + 0.5, co.y * 0.85 + 0.5)
            elif ax >= ay:
                loop[uv_layer].uv = (co.y * 0.85 + 0.5, co.z * 0.85 + 0.5)
            else:
                loop[uv_layer].uv = (co.x * 0.85 + 0.5, co.z * 0.85 + 0.5)
    bm.verts.ensure_lookup_table()
    vert_bone_indices = [v[tag_layer] for v in bm.verts]

    mesh = bpy.data.meshes.new(name + "Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for mat in mat_list:
        mesh.materials.append(mat)

    mesh_obj = bpy.data.objects.new(name + "Mesh", mesh)
    scene.collection.objects.link(mesh_obj)

    # Create Armature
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

    # Parent mesh to armature & create explicit 100% normalized vertex groups
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj

    vgroups = []
    for b_name, _, _, _ in bone_defs:
        vgroups.append(mesh_obj.vertex_groups.new(name=b_name))
    for v_idx, b_idx in enumerate(vert_bone_indices):
        safe_idx = max(0, min(len(vgroups) - 1, b_idx))
        vgroups[safe_idx].add([v_idx], 1.0, 'REPLACE')

    # Keyframe skeletal animation cycle across frames 1..32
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
    print(f"[RIGGED+ANIMATED GLB] {filename} -> {len(mesh.polygons)} tris, {len(bone_defs)} bones")
    return arm_obj

# ==============================================================================
# PART A: ALL 9 NUSANTARA WEAPONS
# ==============================================================================
def build_keris(name, filename, luk_count, blade_mat, vein_mat, guard_mat, add_rings=False):
    clear_scene_objects()
    bm = bmesh.new()
    mats = [MATS["teak_wood"], guard_mat, blade_mat, vein_mat]
    add_cyl(bm, (0, 0.16, -0.02), 0.026, 0.032, 0.16, 12, 0, (math.radians(72), 0, 0))
    add_cyl(bm, (0, 0.08, 0.0), 0.038, 0.028, 0.035, 14, 1, (math.radians(90), 0, 0))
    add_box(bm, (0, 0.05, 0.0), (0.16, 0.035, 0.028), 1)
    add_cyl(bm, (0, 0.03, 0.022), 0.028, 0.008, 0.08, 10, 1, (math.radians(-65), 0, 0))
    steps = 34
    length = 0.72
    rings_verts = []
    for i in range(steps + 1):
        t = i / steps
        y = 0.03 - t * length
        wave_x = math.sin(t * math.pi * luk_count) * 0.038 * (1.0 - 0.55 * t)
        w = 0.055 * (1.0 - 0.88 * (t ** 1.15)) + 0.003
        th = 0.016 * (1.0 - 0.80 * t) + 0.002
        v_top = bm.verts.new((wave_x, y, th))
        v_bot = bm.verts.new((wave_x, y, -th))
        v_l = bm.verts.new((wave_x - w, y, 0.0))
        v_r = bm.verts.new((wave_x + w, y, 0.0))
        rings_verts.append((v_top, v_r, v_bot, v_l))
    for i in range(steps):
        a, b = rings_verts[i], rings_verts[i+1]
        for k in range(4):
            kn = (k + 1) % 4
            f = bm.faces.new((a[k], a[kn], b[kn], b[k]))
            f.material_index = 3 if (i % 3 == 1) else 2
            f.smooth = True
    last = rings_verts[-1]
    tip = bm.verts.new((0, 0.03 - length - 0.03, 0))
    for k in range(4):
        f = bm.faces.new((last[k], last[(k+1)%4], tip))
        f.material_index = 3
    if add_rings:
        for r_y, rad in [(-0.12, 0.09), (-0.30, 0.075), (-0.48, 0.055)]:
            for s in range(16):
                a0 = (s / 16) * math.tau
                add_box(bm, (math.cos(a0) * rad, r_y, math.sin(a0) * rad), (0.012, 0.022, 0.012), 3, (0, a0, 0))
    export_static_glb(name, bm, mats, filename)

build_keris("KerisNagaSasra", "wpn_keris_naga_sasra.glb", 9, MATS["pusaka_gold"], MATS["emit_gold"], MATS["pusaka_gold"], add_rings=True)
build_keris("KerisNagaApi", "wpn_keris_naga_api.glb", 7, MATS["pamor_steel"], MATS["emit_flame"], MATS["pusaka_gold"], add_rings=False)

# Golok Petir
clear_scene_objects()
bm = bmesh.new()
mats_golok = [MATS["teak_wood"], MATS["pusaka_gold"], MATS["pamor_steel"], MATS["emit_cyan"]]
add_cyl(bm, (0, 0.18, -0.015), 0.028, 0.033, 0.18, 12, 0, (math.radians(80), 0, 0))
add_box(bm, (0, 0.27, -0.035), (0.045, 0.05, 0.055), 1, (math.radians(20), 0, 0))
add_box(bm, (0, 0.08, 0.0), (0.045, 0.03, 0.11), 1)
g_rings = []
for i in range(23):
    t = i / 22.0
    y = 0.07 - t * 0.62
    belly_z = -0.035 - math.sin(t * math.pi * 0.85) * 0.042
    spine_z = 0.032 + (t ** 2) * 0.018
    th = 0.014 * (1.0 - 0.5 * t)
    g_rings.append((bm.verts.new((-th, y, spine_z)), bm.verts.new((th, y, spine_z)), bm.verts.new((0.0, y, belly_z))))
for i in range(22):
    a, b = g_rings[i], g_rings[i+1]
    for f_verts, mi in [((a[0], a[1], b[1], b[0]), 3 if i % 2 == 0 else 1), ((a[1], a[2], b[2], b[1]), 2), ((a[2], a[0], b[0], b[2]), 2)]:
        f = bm.faces.new(f_verts)
        f.material_index = mi
        f.smooth = True
for cy in [-0.05, -0.20, -0.35]:
    add_cyl(bm, (0, cy, 0.042), 0.022, 0.022, 0.045, 10, 3, (math.radians(90), 0, 0))
export_static_glb("GolokPetir", bm, mats_golok, "wpn_golok_petir.glb")

# Bedil Pitung
clear_scene_objects()
bm = bmesh.new()
mats_bedil = [MATS["teak_wood"], MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_flame"]]
add_box(bm, (0, 0.22, -0.055), (0.062, 0.26, 0.095), 0, (math.radians(16), 0, 0))
add_box(bm, (0, 0.02, 0.0), (0.082, 0.22, 0.075), 2)
add_cyl(bm, (-0.028, -0.30, 0.022), 0.024, 0.024, 0.56, 14, 1, (math.radians(90), 0, 0))
add_cyl(bm, (0.028, -0.30, 0.022), 0.024, 0.024, 0.56, 14, 1, (math.radians(90), 0, 0))
add_cyl(bm, (-0.028, -0.58, 0.022), 0.027, 0.025, 0.03, 14, 3, (math.radians(90), 0, 0))
add_cyl(bm, (0.028, -0.58, 0.022), 0.027, 0.025, 0.03, 14, 3, (math.radians(90), 0, 0))
add_box(bm, (0, -0.22, -0.025), (0.072, 0.28, 0.048), 0)
add_cyl(bm, (0, -0.45, -0.035), 0.018, 0.012, 0.18, 10, 2, (math.radians(90), 0, 0))
add_box(bm, (-0.032, -0.55, -0.035), (0.012, 0.07, 0.022), 2, (0, 0, math.radians(-25)))
add_box(bm, (0.032, -0.55, -0.035), (0.012, 0.07, 0.022), 2, (0, 0, math.radians(25)))
export_static_glb("BedilPitung", bm, mats_bedil, "wpn_bedil_pitung.glb")

# Meriam Majapahit
clear_scene_objects()
bm = bmesh.new()
mats_cetbang = [MATS["bronze_ancient"], MATS["pusaka_gold"], MATS["pamor_steel"], MATS["emit_flame"]]
add_cyl(bm, (0, -0.18, 0.0), 0.085, 0.072, 0.68, 18, 0, (math.radians(90), 0, 0))
for ry in [0.10, -0.08, -0.26, -0.44]:
    add_cyl(bm, (0, ry, 0.0), 0.096, 0.096, 0.035, 18, 1, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.53, 0.0), 0.105, 0.082, 0.09, 16, 1, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.56, 0.0), 0.062, 0.062, 0.04, 14, 3, (math.radians(90), 0, 0))
add_box(bm, (0, 0.05, -0.09), (0.09, 0.28, 0.08), 2)
export_static_glb("MeriamMajapahit", bm, mats_cetbang, "wpn_meriam_majapahit.glb")

# Sumpit Dayak
clear_scene_objects()
bm = bmesh.new()
mats_sumpit = [MATS["teak_wood"], MATS["pusaka_gold"], MATS["pamor_steel"], MATS["emit_jade"]]
add_cyl(bm, (0, -0.28, 0.0), 0.022, 0.019, 0.92, 14, 0, (math.radians(90), 0, 0))
for ry in [0.05, -0.15, -0.35, -0.55]:
    add_cyl(bm, (0, ry, 0.0), 0.027, 0.027, 0.03, 14, 1, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.08, 0.048), 0.018, 0.018, 0.22, 12, 2, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.19, 0.048), 0.015, 0.015, 0.015, 12, 3, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.78, -0.018), 0.014, 0.002, 0.18, 8, 3, (math.radians(-90), 0, 0))
export_static_glb("SumpitDayak", bm, mats_sumpit, "wpn_sumpit_dayak.glb")

# Cakram Garuda
clear_scene_objects()
bm = bmesh.new()
mats_cakram = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_gold"]]
add_box(bm, (0, 0.08, -0.02), (0.11, 0.30, 0.07), 0)
add_box(bm, (-0.11, -0.16, 0.0), (0.025, 0.32, 0.04), 1)
add_box(bm, (0.11, -0.16, 0.0), (0.025, 0.32, 0.04), 1)
add_cyl(bm, (0, -0.26, 0.01), 0.13, 0.13, 0.016, 20, 1)
add_cyl(bm, (0, -0.26, 0.01), 0.065, 0.065, 0.024, 16, 2)
for b_i in range(8):
    ang = (b_i / 8.0) * math.tau
    add_box(bm, (math.cos(ang) * 0.155, -0.26 + math.sin(ang) * 0.155, 0.01), (0.032, 0.075, 0.010), 2, (0, 0, ang + 0.4))
export_static_glb("CakramGaruda", bm, mats_cakram, "wpn_cakram_garuda.glb")

# Bambu Runcing MK-II
clear_scene_objects()
bm = bmesh.new()
mats_bambu = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["crimson_cloth"], MATS["emit_cyan"]]
add_box(bm, (0, 0.02, -0.02), (0.085, 0.44, 0.085), 0)
add_box(bm, (-0.048, -0.26, 0.01), (0.018, 0.56, 0.032), 1)
add_box(bm, (0.048, -0.26, 0.01), (0.018, 0.56, 0.032), 1)
add_cyl(bm, (0, -0.32, 0.01), 0.022, 0.022, 0.55, 12, 1, (math.radians(90), 0, 0))
add_cyl(bm, (0, -0.66, 0.01), 0.024, 0.002, 0.20, 10, 3, (math.radians(-90), 0, 0))
add_cyl(bm, (0, -0.52, 0.01), 0.028, 0.028, 0.05, 12, 2, (math.radians(90), 0, 0))
export_static_glb("BambuRuncingMk2", bm, mats_bambu, "wpn_bambu_runcing.glb")

# Angklung Sonic Cannon
clear_scene_objects()
bm = bmesh.new()
mats_angklung = [MATS["teak_wood"], MATS["pusaka_gold"], MATS["pamor_steel"], MATS["emit_cyan"]]
add_box(bm, (0, 0.04, -0.03), (0.12, 0.36, 0.08), 2)
for tx, th in zip([-0.07, -0.035, 0.0, 0.035, 0.07], [0.22, 0.18, 0.14, 0.10, 0.16]):
    add_cyl(bm, (tx, -0.18, th * 0.45), 0.015, 0.015, th, 10, 1)
    add_cyl(bm, (tx, -0.18, th * 0.92), 0.017, 0.017, 0.02, 10, 3)
add_box(bm, (0, -0.18, 0.0), (0.18, 0.03, 0.025), 0)
add_cyl(bm, (0, -0.34, 0.02), 0.055, 0.075, 0.14, 16, 3, (math.radians(-90), 0, 0))
export_static_glb("AngklungSonic", bm, mats_angklung, "wpn_angklung_sonic.glb")

# ==============================================================================
# PART B: RIGGED & ANIMATED MYTHOLOGICAL ENEMIES & BOSSES
# ==============================================================================

# 10. GENDERUWO (Cyber-Harnesses Hulking Ape Demon)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
# Bones: 0=Root, 1=Spine, 2=Head, 3=ArmL, 4=ArmR, 5=LegL, 6=LegR
mats_gend = [MATS["demon_fur"], MATS["demon_hide"], MATS["pusaka_gold"], MATS["emit_crimson"], MATS["bone_ivory"]]
# Pelvis & Chest (bone 1)
add_sphere(bm, (0, 0, 1.05), 0.42, 14, 1, (1.1, 0.85, 0.9), 1, tl)
add_sphere(bm, (0, -0.05, 1.65), 0.58, 16, 0, (1.32, 0.95, 1.05), 1, tl) # Massive furred upper torso
add_cyl(bm, (0, -0.48, 1.68), 0.18, 0.18, 0.12, 14, 2, (math.radians(90), 0, 0), 1, tl) # Nusantara Corp Brass Reactor
add_sphere(bm, (0, -0.53, 1.68), 0.11, 12, 3, (1, 0.5, 1), 1, tl) # Glowing crimson core
# Head & Horns (bone 2)
add_sphere(bm, (0, -0.18, 2.32), 0.30, 14, 1, (1.05, 1.1, 0.95), 2, tl)
add_sphere(bm, (-0.11, -0.44, 2.36), 0.05, 8, 3, (1,1,1), 2, tl) # Eye L
add_sphere(bm, (0.11, -0.44, 2.36), 0.05, 8, 3, (1,1,1), 2, tl)  # Eye R
add_cyl(bm, (-0.26, -0.12, 2.58), 0.08, 0.015, 0.42, 10, 4, (math.radians(-20), math.radians(-35), 0), 2, tl) # Horn L
add_cyl(bm, (0.26, -0.12, 2.58), 0.08, 0.015, 0.42, 10, 4, (math.radians(-20), math.radians(35), 0), 2, tl)  # Horn R
# Gorilla Arms (bones 3 & 4)
for side, bx in [(-1, 3), (1, 4)]:
    add_sphere(bm, (side * 0.78, -0.04, 1.82), 0.28, 12, 0, (1.0, 1.0, 1.1), bx, tl) # Shoulder
    add_cyl(bm, (side * 0.88, -0.10, 1.25), 0.21, 0.17, 0.85, 12, 0, (math.radians(12), 0, 0), bx, tl) # Forearm
    add_sphere(bm, (side * 0.92, -0.22, 0.78), 0.24, 12, 1, (1.1, 1.2, 0.9), bx, tl) # Knuckle fist
    add_cyl(bm, (side * 0.88, -0.10, 1.25), 0.23, 0.23, 0.12, 12, 2, (math.radians(12), 0, 0), bx, tl) # Shackle
# Legs (bones 5 & 6)
for side, bx in [(-1, 5), (1, 6)]:
    add_cyl(bm, (side * 0.36, 0.0, 0.52), 0.22, 0.16, 0.95, 12, 0, (0,0,0), bx, tl)
    add_box(bm, (side * 0.36, -0.10, 0.08), (0.28, 0.42, 0.16), 1, (0,0,0), bx, tl)

bones_gend = [
    ("Root", (0,0,0), (0,0,0.4), None),
    ("Spine", (0,0,0.9), (0,0,2.0), "Root"),
    ("Head", (0,-0.1,2.05), (0,-0.15,2.55), "Spine"),
    ("ArmL", (-0.75,0,1.85), (-0.90,-0.2,0.8), "Spine"),
    ("ArmR", (0.75,0,1.85), (0.90,-0.2,0.8), "Spine"),
    ("LegL", (-0.36,0,0.95), (-0.36,0,0.05), "Root"),
    ("LegR", (0.36,0,0.95), (0.36,0,0.05), "Root"),
]
def anim_gend(pb, f, t):
    ang = t * math.tau
    pb["Spine"].rotation_euler = (math.sin(ang*2)*0.12 + 0.1, 0, math.sin(ang)*0.08)
    pb["Head"].rotation_euler = (math.cos(ang*2)*0.15, 0, math.sin(ang)*0.12)
    pb["ArmL"].rotation_euler = (math.sin(ang)*0.65, 0, -0.12)
    pb["ArmR"].rotation_euler = (-math.sin(ang)*0.65, 0, 0.12)
    pb["LegL"].rotation_euler = (-math.sin(ang)*0.48, 0, 0)
    pb["LegR"].rotation_euler = (math.sin(ang)*0.48, 0, 0)
export_rigged_glb("Genderuwo", bm, tl, mats_gend, bones_gend, anim_gend, "chr_genderuwo.glb")

# 11. KUNTILANAK (Spectral Floating Banshee)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_kunti = [MATS["ghost_shroud"], MATS["demon_fur"], MATS["emit_cyan"], MATS["emit_crimson"]]
# Bones: 0=Root, 1=Torso, 2=Head, 3=ArmL, 4=ArmR, 5=ShroudTail
add_cyl(bm, (0, 0, 0.72), 0.36, 0.16, 1.15, 14, 0, (0,0,0), 5, tl) # Tattered lower dress
add_cyl(bm, (0, 0, 1.48), 0.17, 0.23, 0.58, 14, 0, (0,0,0), 1, tl) # Upper shroud
add_sphere(bm, (0, -0.18, 1.52), 0.08, 10, 3, (1, 0.5, 1.2), 1, tl) # Bloody spirit rift
add_sphere(bm, (0, -0.04, 1.96), 0.18, 14, 0, (0.9, 1.0, 1.1), 2, tl) # Pale face
add_sphere(bm, (-0.06, -0.20, 1.98), 0.032, 8, 2, (1,1,1), 2, tl) # Cyan eye L
add_sphere(bm, (0.06, -0.20, 1.98), 0.032, 8, 2, (1,1,1), 2, tl)  # Cyan eye R
# Long flowing black hair tendrils
for hx in [-0.16, -0.08, 0.0, 0.08, 0.16]:
    add_cyl(bm, (hx, 0.10, 1.55), 0.04, 0.08, 0.95, 8, 1, (math.radians(-12), 0, hx*0.5), 2, tl)
for side, bx in [(-1, 3), (1, 4)]:
    add_cyl(bm, (side*0.38, -0.18, 1.52), 0.05, 0.07, 0.65, 10, 0, (math.radians(55), 0, side*math.radians(28)), bx, tl)
    add_cyl(bm, (side*0.52, -0.45, 1.38), 0.04, 0.008, 0.18, 8, 2, (math.radians(75), 0, 0), bx, tl) # Spectral claws
bones_kunti = [
    ("Root", (0,0,0.2), (0,0,0.6), None),
    ("Torso", (0,0,1.2), (0,0,1.8), "Root"),
    ("Head", (0,0,1.8), (0,0,2.15), "Torso"),
    ("ArmL", (-0.22,0,1.65), (-0.55,-0.45,1.35), "Torso"),
    ("ArmR", (0.22,0,1.65), (0.55,-0.45,1.35), "Torso"),
    ("ShroudTail", (0,0,1.2), (0,0,0.2), "Root"),
]
def anim_kunti(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (0, 0, math.sin(ang)*0.16)
    pb["Torso"].rotation_euler = (0.15 + math.sin(ang)*0.1, 0, math.cos(ang)*0.12)
    pb["Head"].rotation_euler = (-0.1 + math.sin(ang*2)*0.14, 0, math.sin(ang)*0.18)
    pb["ArmL"].rotation_euler = (math.sin(ang)*0.35, 0, -0.25)
    pb["ArmR"].rotation_euler = (math.cos(ang)*0.35, 0, 0.25)
    pb["ShroudTail"].rotation_euler = (math.cos(ang)*0.22, 0, math.sin(ang)*0.18)
export_rigged_glb("Kuntilanak", bm, tl, mats_kunti, bones_kunti, anim_kunti, "chr_kuntilanak.glb")

# 12. POCONG BERSERK (Bound Cyber-Shroud Shocktrooper)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_pocong = [MATS["ghost_shroud"], MATS["demon_fur"], MATS["pusaka_gold"], MATS["emit_flame"]]
add_cyl(bm, (0, 0, 0.65), 0.16, 0.28, 1.15, 14, 0, (0,0,0), 1, tl) # Bound lower shroud
add_cyl(bm, (0, 0, 1.45), 0.28, 0.22, 0.65, 14, 0, (0,0,0), 2, tl) # Bound upper shroud
for z_rope in [0.25, 0.85, 1.35, 1.78]:
    add_cyl(bm, (0, 0, z_rope), 0.27, 0.27, 0.05, 14, 2, (0,0,0), 2 if z_rope > 1.0 else 1, tl) # Brass chains
add_sphere(bm, (0, -0.03, 1.98), 0.21, 14, 1, (0.95, 1.0, 1.08), 3, tl) # Charred skull face inside hood
add_cyl(bm, (0, 0, 2.28), 0.03, 0.14, 0.24, 10, 0, (0,0,0), 3, tl) # Iconic Pocong top knot!
add_sphere(bm, (-0.07, -0.21, 2.0), 0.04, 8, 3, (1,1,1), 3, tl)
add_sphere(bm, (0.07, -0.21, 2.0), 0.04, 8, 3, (1,1,1), 3, tl)
add_box(bm, (0, -0.26, 1.48), (0.14, 0.03, 0.32), 3, (0,0,0), 2, tl) # Glowing paper talisman
bones_pocong = [
    ("Root", (0,0,0), (0,0,0.3), None),
    ("Lower", (0,0,0.1), (0,0,1.15), "Root"),
    ("Upper", (0,0,1.15), (0,0,1.8), "Lower"),
    ("Head", (0,0,1.8), (0,0,2.35), "Upper"),
]
def anim_pocong(pb, f, t):
    ang = t * math.tau
    hop = abs(math.sin(ang)) * 0.42
    pb["Root"].location = (0, 0, hop)
    pb["Lower"].rotation_euler = (math.sin(ang*2)*0.22, 0, 0)
    pb["Upper"].rotation_euler = (0.18 + math.cos(ang*2)*0.2, 0, math.sin(ang)*0.15)
    pb["Head"].rotation_euler = (math.sin(ang*2)*0.25, 0, -math.sin(ang)*0.2)
export_rigged_glb("PocongBerserk", bm, tl, mats_pocong, bones_pocong, anim_pocong, "chr_pocong_berserk.glb")

# 13. BUTO IJO (Colossal Jade Ogre Titan with Spiked Gada Mace)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_buto = [MATS["jade_flesh"], MATS["pusaka_gold"], MATS["crimson_cloth"], MATS["emit_jade"], MATS["bone_ivory"]]
add_sphere(bm, (0, 0, 1.25), 0.62, 16, 2, (1.15, 0.95, 0.85), 1, tl) # Crimson kain waistcloth
add_cyl(bm, (0, 0, 1.38), 0.66, 0.66, 0.14, 16, 1, (0,0,0), 1, tl) # Golden Sabuk belt
add_sphere(bm, (0, -0.05, 1.98), 0.72, 16, 0, (1.35, 1.05, 1.1), 1, tl) # Massive jade belly & chest
add_sphere(bm, (0, -0.18, 2.75), 0.38, 14, 0, (1.1, 1.1, 1.0), 2, tl) # Ogre head
add_cyl(bm, (0, -0.15, 3.05), 0.34, 0.26, 0.24, 14, 1, (0,0,0), 2, tl) # Javanese golden crown
add_cyl(bm, (-0.16, -0.52, 2.62), 0.045, 0.008, 0.22, 8, 4, (math.radians(-45), 0, 0), 2, tl) # Tusk L
add_cyl(bm, (0.16, -0.52, 2.62), 0.045, 0.008, 0.22, 8, 4, (math.radians(-45), 0, 0), 2, tl)  # Tusk R
add_sphere(bm, (-0.13, -0.50, 2.80), 0.055, 8, 3, (1,1,1), 2, tl)
add_sphere(bm, (0.13, -0.50, 2.80), 0.055, 8, 3, (1,1,1), 2, tl)
for side, bx in [(-1, 3), (1, 4)]:
    add_sphere(bm, (side*0.95, 0, 2.15), 0.34, 12, 1, (1,1,1), bx, tl) # Golden pauldron
    add_cyl(bm, (side*1.05, -0.15, 1.52), 0.25, 0.20, 0.95, 12, 0, (math.radians(18), 0, 0), bx, tl)
# Giant Gada Mace in Right Arm (bone 4)
add_cyl(bm, (1.08, -0.65, 1.25), 0.06, 0.06, 1.25, 10, 1, (math.radians(75), 0, 0), 4, tl)
add_sphere(bm, (1.08, -1.25, 1.42), 0.34, 12, 1, (1,1,1), 4, tl)
add_sphere(bm, (1.08, -1.25, 1.42), 0.36, 8, 3, (0.4, 1.3, 0.4), 4, tl)
for side, bx in [(-1, 5), (1, 6)]:
    add_cyl(bm, (side*0.45, 0, 0.58), 0.28, 0.22, 1.1, 12, 0, (0,0,0), bx, tl)
bones_buto = [
    ("Root", (0,0,0), (0,0,0.5), None),
    ("Spine", (0,0,1.0), (0,0,2.4), "Root"),
    ("Head", (0,-0.1,2.45), (0,-0.15,3.1), "Spine"),
    ("ArmL", (-0.95,0,2.15), (-1.1,-0.2,1.1), "Spine"),
    ("ArmR", (0.95,0,2.15), (1.1,-0.4,1.2), "Spine"),
    ("LegL", (-0.45,0,1.1), (-0.45,0,0.05), "Root"),
    ("LegR", (0.45,0,1.1), (0.45,0,0.05), "Root"),
]
export_rigged_glb("ButoIjo", bm, tl, mats_buto, bones_buto, anim_gend, "chr_buto_ijo.glb")

# 14. LEAK BALI (Floating Rangda Arcane Fire-Mask)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_leak = [MATS["crimson_cloth"], MATS["pusaka_gold"], MATS["bone_ivory"], MATS["emit_flame"], MATS["demon_fur"]]
add_sphere(bm, (0, 0, 1.55), 0.48, 16, 0, (1.05, 0.85, 1.15), 1, tl) # Fierce Rangda mask face
add_cyl(bm, (0, 0.05, 2.22), 0.42, 0.15, 0.65, 14, 1, (0,0,0), 1, tl) # Towering Balinese golden flame crown
add_sphere(bm, (0, 0.05, 2.55), 0.16, 10, 3, (0.8, 0.4, 1.5), 1, tl) # Crown fire jewel
add_sphere(bm, (-0.18, -0.38, 1.65), 0.09, 10, 3, (1,1,1), 1, tl) # Bulging flame eye L
add_sphere(bm, (0.18, -0.38, 1.65), 0.09, 10, 3, (1,1,1), 1, tl)  # Bulging flame eye R
for fx in [-0.22, -0.10, 0.10, 0.22]:
    add_cyl(bm, (fx, -0.40, 1.32), 0.04, 0.005, 0.22, 8, 2, (math.radians(160), 0, 0), 1, tl) # Fangs
# Iconic long flaming Leak tongue (bone 2)
add_box(bm, (0, -0.46, 0.98), (0.14, 0.05, 0.65), 3, (math.radians(-18), 0, 0), 2, tl)
# Wild mane & orbiting arcane fire orbs (bone 3)
for a_i in range(6):
    ang = (a_i / 6.0) * math.tau
    add_sphere(bm, (math.cos(ang)*0.85, math.sin(ang)*0.35, 1.55 + math.sin(ang)*0.45), 0.12, 10, 3, (1,1,1), 3, tl)
bones_leak = [
    ("Root", (0,0,0.5), (0,0,1.0), None),
    ("Mask", (0,0,1.2), (0,0,2.2), "Root"),
    ("Tongue", (0,-0.35,1.25), (0,-0.55,0.65), "Mask"),
    ("Orbs", (0,0,1.55), (0,0,2.0), "Root"),
]
def anim_leak(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (0, 0, math.sin(ang)*0.22)
    pb["Mask"].rotation_euler = (math.sin(ang)*0.15, math.cos(ang)*0.15, math.sin(ang*2)*0.1)
    pb["Tongue"].rotation_euler = (math.sin(ang*2)*0.3, 0, math.cos(ang)*0.2)
    pb["Orbs"].rotation_euler = (0, ang, ang)
export_rigged_glb("LeakBali", bm, tl, mats_leak, bones_leak, anim_leak, "chr_leak_bali.glb")

# 15. WEWE GOMBEL & 16. PALASIK
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_wewe = [MATS["wewe_cloak"], MATS["demon_hide"], MATS["pusaka_gold"], MATS["emit_cyan"]]
add_cyl(bm, (0, 0, 0.85), 0.52, 0.22, 1.65, 14, 0, (0,0,0), 1, tl)
add_sphere(bm, (0, -0.10, 1.92), 0.24, 12, 1, (0.9, 1.1, 1.1), 2, tl)
add_cyl(bm, (0, -0.12, 2.22), 0.26, 0.05, 0.35, 12, 2, (0,0,0), 2, tl)
add_sphere(bm, (-0.08, -0.30, 1.94), 0.04, 8, 3, (1,1,1), 2, tl)
add_sphere(bm, (0.08, -0.30, 1.94), 0.04, 8, 3, (1,1,1), 2, tl)
for side, bx in [(-1, 3), (1, 4)]:
    add_cyl(bm, (side*0.48, -0.22, 1.45), 0.08, 0.14, 0.82, 10, 0, (math.radians(45), 0, side*0.3), bx, tl)
    add_sphere(bm, (side*0.65, -0.52, 1.25), 0.11, 10, 3, (1,1,1), bx, tl) # Illusion lantern orb
bones_wewe = [
    ("Root", (0,0,0), (0,0,0.5), None),
    ("Torso", (0,0,0.5), (0,0,1.75), "Root"),
    ("Head", (0,0,1.75), (0,0,2.25), "Torso"),
    ("ArmL", (-0.3,0,1.6), (-0.65,-0.5,1.25), "Torso"),
    ("ArmR", (0.3,0,1.6), (0.65,-0.5,1.25), "Torso"),
    ("ShroudTail", (0,0,0.8), (0,0,0.1), "Root"),
]
export_rigged_glb("WeweGombel", bm, tl, mats_wewe, bones_wewe, anim_kunti, "chr_wewe_gombel.glb")

# Palasik (Flying Detached Predator Head + Glowing Spinal Tendrils)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_palasik = [MATS["demon_hide"], MATS["demon_fur"], MATS["emit_crimson"], MATS["bone_ivory"]]
add_sphere(bm, (0, 0, 1.35), 0.28, 14, 0, (1.0, 1.1, 1.05), 1, tl)
add_sphere(bm, (0, 0.08, 1.42), 0.30, 12, 1, (1.05, 1.1, 1.0), 1, tl)
add_sphere(bm, (-0.10, -0.26, 1.38), 0.05, 8, 2, (1,1,1), 1, tl)
add_sphere(bm, (0.10, -0.26, 1.38), 0.05, 8, 2, (1,1,1), 1, tl)
# Hanging glowing visceral spine & tendrils (bone 2)
add_cyl(bm, (0, 0.02, 0.85), 0.07, 0.14, 0.72, 10, 2, (math.radians(-12), 0, 0), 2, tl)
for tx in [-0.12, 0.0, 0.12]:
    add_cyl(bm, (tx, 0.06, 0.48), 0.02, 0.05, 0.55, 8, 2, (math.radians(-22), 0, tx), 2, tl)
bones_palasik = [
    ("Root", (0,0,0.8), (0,0,1.1), None),
    ("Head", (0,0,1.15), (0,0,1.65), "Root"),
    ("Tendrils", (0,0,1.15), (0,0.1,0.3), "Head"),
]
def anim_palasik(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (math.sin(ang)*0.12, 0, math.cos(ang*2)*0.15)
    pb["Head"].rotation_euler = (math.sin(ang)*0.2, 0, math.cos(ang)*0.22)
    pb["Tendrils"].rotation_euler = (0.3 + math.cos(ang*2)*0.35, 0, math.sin(ang)*0.25)
export_rigged_glb("Palasik", bm, tl, mats_palasik, bones_palasik, anim_palasik, "chr_palasik.glb")

# 17. MONUMENTAL BOSS: SANG KALA NUSANTARA (6-Armed Cosmic Time God)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_kala = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_gold"], MATS["emit_crimson"], MATS["crimson_cloth"]]
# Bones: 0=Root, 1=Torso, 2=Head, 3=Halo, 4=ArmUL, 5=ArmUR, 6=ArmML, 7=ArmMR, 8=ArmLL, 9=ArmLR
add_cyl(bm, (0, 0, 1.15), 0.95, 0.55, 1.85, 18, 4, (0,0,0), 1, tl) # Royal crimson/obsidian lower robe pedestal
add_sphere(bm, (0, -0.05, 2.45), 0.88, 18, 0, (1.35, 0.95, 1.15), 1, tl) # Armored cosmic chest
add_cyl(bm, (0, -0.05, 2.45), 0.92, 0.72, 0.35, 18, 1, (0,0,0), 1, tl) # Golden Kala breastplate
add_sphere(bm, (0, -0.88, 2.48), 0.22, 14, 3, (1, 0.4, 1), 1, tl) # Dimensional Singularity Heart
# Kala Makara Horned Mask & Crown (bone 2)
add_sphere(bm, (0, -0.15, 3.55), 0.52, 16, 1, (1.15, 1.0, 1.1), 2, tl)
add_cyl(bm, (0, -0.12, 4.25), 0.52, 0.18, 0.88, 16, 1, (0,0,0), 2, tl) # Candi stupa crown
add_sphere(bm, (0, -0.64, 3.72), 0.11, 10, 3, (0.7, 1, 1.4), 2, tl) # Glowing Crimson Third Eye!
add_sphere(bm, (-0.22, -0.62, 3.52), 0.08, 10, 2, (1,1,1), 2, tl)
add_sphere(bm, (0.22, -0.62, 3.52), 0.08, 10, 2, (1,1,1), 2, tl)
# Giant Rotating Borobudur Eclipse Halo behind back (bone 3)
for h_i in range(16):
    ang = (h_i / 16.0) * math.tau
    hx, hz = math.cos(ang)*1.85, 2.95 + math.sin(ang)*1.85
    add_box(bm, (hx, 0.55, hz), (0.18, 0.08, 0.42), 2 if h_i % 2 == 0 else 1, (0, ang, 0), 3, tl)
# 6 Biomechanical Arms wielding Chakrams & Astral Blades!
arm_specs = [
    (-1, 2.95, 0.55, 4), (1, 2.95, 0.55, 5),
    (-1, 2.45, 0.05, 6), (1, 2.45, 0.05, 7),
    (-1, 1.95, -0.35, 8), (1, 1.95, -0.35, 9),
]
for side, az, tilt, bx in arm_specs:
    add_sphere(bm, (side*0.98, 0, az), 0.28, 12, 1, (1,1,1), bx, tl)
    add_cyl(bm, (side*1.48, -0.25, az + tilt*0.4), 0.16, 0.13, 0.98, 12, 0, (0, side*math.radians(65), math.radians(-20*side)), bx, tl)
    # Weapon in hand
    add_cyl(bm, (side*1.95, -0.45, az + tilt*0.6), 0.32, 0.32, 0.04, 14, 2 if bx < 6 else 3, (math.radians(90), 0, 0), bx, tl)

bones_kala = [
    ("Root", (0,0,0), (0,0,0.8), None),
    ("Torso", (0,0,1.0), (0,0,3.1), "Root"),
    ("Head", (0,-0.1,3.15), (0,-0.15,4.5), "Torso"),
    ("Halo", (0,0.55,2.95), (0,0.95,2.95), "Torso"),
    ("ArmUL", (-0.95,0,2.95), (-1.95,-0.45,3.25), "Torso"),
    ("ArmUR", (0.95,0,2.95), (1.95,-0.45,3.25), "Torso"),
    ("ArmML", (-0.95,0,2.45), (-1.95,-0.45,2.50), "Torso"),
    ("ArmMR", (0.95,0,2.45), (1.95,-0.45,2.50), "Torso"),
    ("ArmLL", (-0.95,0,1.95), (-1.95,-0.45,1.75), "Torso"),
    ("ArmLR", (0.95,0,1.95), (1.95,-0.45,1.75), "Torso"),
]
def anim_kala(pb, f, t):
    ang = t * math.tau
    pb["Root"].location = (0, 0, math.sin(ang)*0.18)
    pb["Halo"].rotation_euler = (0, ang, 0)
    pb["Head"].rotation_euler = (math.sin(ang)*0.12, 0, math.cos(ang)*0.12)
    pb["ArmUL"].rotation_euler = (math.sin(ang)*0.45, 0, -0.2)
    pb["ArmUR"].rotation_euler = (-math.sin(ang)*0.45, 0, 0.2)
    pb["ArmML"].rotation_euler = (math.cos(ang)*0.45, 0, 0)
    pb["ArmMR"].rotation_euler = (-math.cos(ang)*0.45, 0, 0)
    pb["ArmLL"].rotation_euler = (-math.sin(ang)*0.35, 0, 0.15)
    pb["ArmLR"].rotation_euler = (math.sin(ang)*0.35, 0, -0.15)
export_rigged_glb("SangKalaNusantara", bm, tl, mats_kala, bones_kala, anim_kala, "boss_sang_kala.glb")

# 18. GATOTKACA KORUP (Cyber-Wire Mech Knight Boss)
clear_scene_objects()
bm = bmesh.new()
tl = bm.verts.layers.int.new("bone_id")
mats_gatot = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_cyan"], MATS["emit_crimson"]]
add_box(bm, (0, 0, 1.45), (0.95, 0.65, 1.05), 0, (0,0,0), 1, tl)
add_box(bm, (0, -0.35, 1.55), (0.65, 0.12, 0.65), 1, (0,0,math.radians(45)), 1, tl) # Kotang Antakusuma star chestplate!
add_sphere(bm, (0, -0.42, 1.55), 0.14, 12, 3, (1,0.5,1), 1, tl)
# Wayang Gelung Supit Urang Helmet (bone 2)
add_sphere(bm, (0, -0.05, 2.28), 0.28, 14, 0, (1,1,1), 2, tl)
add_cyl(bm, (0, 0.18, 2.58), 0.32, 0.08, 0.58, 12, 1, (math.radians(-35), 0, 0), 2, tl) # Iconic curved Wayang helm crest!
add_box(bm, (0, -0.32, 2.28), (0.34, 0.08, 0.09), 3, (0,0,0), 2, tl) # Corrupt crimson visor
# Pringgodani Cyber Wings on back
add_box(bm, (-0.78, 0.38, 1.85), (1.15, 0.08, 0.42), 1, (0, math.radians(-28), math.radians(15)), 1, tl)
add_box(bm, (0.78, 0.38, 1.85), (1.15, 0.08, 0.42), 1, (0, math.radians(28), math.radians(-15)), 1, tl)
add_box(bm, (-0.85, 0.40, 1.72), (0.95, 0.04, 0.12), 2, (0, math.radians(-28), math.radians(15)), 1, tl)
add_box(bm, (0.85, 0.40, 1.72), (0.95, 0.04, 0.12), 2, (0, math.radians(28), math.radians(-15)), 1, tl)
for side, bx in [(-1, 3), (1, 4)]:
    add_box(bm, (side*0.72, 0, 1.78), (0.38, 0.38, 0.38), 1, (0,0,0), bx, tl)
    add_cyl(bm, (side*0.78, -0.12, 1.18), 0.18, 0.22, 0.85, 12, 0, (math.radians(15),0,0), bx, tl) # Brajamusti Steel Gauntlet!
for side, bx in [(-1, 5), (1, 6)]:
    add_box(bm, (side*0.32, 0, 0.52), (0.32, 0.36, 1.0), 0, (0,0,0), bx, tl)
export_rigged_glb("GatotkacaKorup", bm, tl, mats_gatot, bones_gend, anim_gend, "boss_gatotkaca_korup.glb")

# ==============================================================================
# PART C: MYTHPUNK ARCHITECTURE PROPS
# ==============================================================================

# 19. CANDI BENTAR (Split Mythpunk Temple Gate)
clear_scene_objects()
bm = bmesh.new()
mats_candi = [MATS["andesite_stone"], MATS["pusaka_gold"], MATS["emit_cyan"], MATS["emit_flame"]]
for side in [-1, 1]:
    # Stepped Javanese/Balinese split gate towers (inner face flat, outer face terraced!)
    levels = 9
    for lv in range(levels):
        h_z = 0.45 + lv * 0.85
        w_out = 2.6 - lv * 0.22
        cx = side * (2.4 + w_out * 0.5)
        add_box(bm, (cx, 0, h_z), (w_out, 2.2 - lv*0.12, 0.82), 0)
        if lv % 2 == 1:
            add_box(bm, (cx, 0, h_z + 0.40), (w_out + 0.16, 2.32 - lv*0.12, 0.12), 1) # Gold cornice
    # Glowing Batik Circuit Strip on inner doorway pillar
    add_box(bm, (side * 2.36, 0, 3.8), (0.08, 0.35, 6.8), 2)
    add_sphere(bm, (side * 2.55, 0, 8.1), 0.35, 12, 3) # Flame stupa finial
export_static_glb("CandiBentar", bm, mats_candi, "env_candi_bentar.glb")

# 20. TOTEM NUSANTARA CORP (Paku Bumi Dimensional Seal Pylon)
clear_scene_objects()
bm = bmesh.new()
mats_totem = [MATS["pamor_steel"], MATS["pusaka_gold"], MATS["emit_crimson"], MATS["emit_cyan"]]
add_cyl(bm, (0, 0, 0.35), 1.35, 1.05, 0.7, 8, 0)
add_cyl(bm, (0, 0, 2.1), 0.48, 0.32, 3.2, 8, 0)
add_sphere(bm, (0, 0, 3.95), 0.52, 14, 2) # Corrupt dimensional core
for r_z, rad in [(1.6, 0.85), (2.6, 0.75), (3.95, 0.95)]:
    for s in range(8):
        a = (s / 8.0) * math.tau
        add_box(bm, (math.cos(a)*rad, math.sin(a)*rad, r_z), (0.16, 0.16, 0.32), 1 if r_z < 3 else 3, (0, 0, a))
export_static_glb("TotemNusantara", bm, mats_totem, "env_totem_nusantara.glb")

# ==============================================================================
# PART D: RENDER A DRAMATIC 1920x1080 BLENDER 3D SHOWCASE DIORAMA FOR DOCS!
# ==============================================================================
clear_scene_objects()
# Import our exported flagship models into one epic studio showcase!
showcase_files = [
    ("env_candi_bentar.glb", (0, 5.5, 0), (0, 0, 0), 0.85),
    ("boss_sang_kala.glb", (0, 2.2, 0), (0, 0, 0), 0.95),
    ("chr_genderuwo.glb", (-3.0, 0.6, 0), (0, 0, math.radians(-22)), 0.95),
    ("chr_buto_ijo.glb", (3.2, 0.6, 0), (0, 0, math.radians(22)), 0.88),
    ("chr_kuntilanak.glb", (-1.8, -0.5, 0.5), (0, 0, math.radians(-12)), 0.92),
    ("chr_leak_bali.glb", (1.8, -0.4, 0.6), (0, 0, math.radians(14)), 0.92),
    ("wpn_keris_naga_sasra.glb", (-0.65, -2.2, 1.35), (math.radians(65), math.radians(-18), math.radians(32)), 1.65),
    ("wpn_golok_petir.glb", (0.65, -2.2, 1.35), (math.radians(65), math.radians(18), math.radians(-32)), 1.65),
]
for fname, loc, rot, scl in showcase_files:
    bpy.ops.import_scene.gltf(filepath=os.path.join(OUT_DIR, fname))
    roots = [o for o in bpy.context.selected_objects if o.parent is None]
    for r in roots:
        r.location = loc
        r.rotation_euler = rot
        r.scale = (scl, scl, scl)

# Obsidian reflective floor
bm_floor = bmesh.new()
bmesh.ops.create_grid(bm_floor, x_segments=4, y_segments=4, size=18.0)
m_floor = bpy.data.meshes.new("ShowcaseFloor")
bm_floor.to_mesh(m_floor)
bm_floor.free()
m_floor.materials.append(make_pbr_mat("ObsidianFloor", (0.03, 0.035, 0.05), metallic=0.85, roughness=0.18))
o_floor = bpy.data.objects.new("ShowcaseFloor", m_floor)
scene.collection.objects.link(o_floor)

# World background dark Mythpunk twilight
if scene.world is None:
    scene.world = bpy.data.worlds.new("MythpunkWorld")
scene.world.use_nodes = True
bg_node = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
bg_node.inputs[0].default_value = (0.025, 0.02, 0.04, 1.0)
bg_node.inputs[1].default_value = 1.2

# Dramatic 3-point Mythpunk Studio Lighting (Gold Key, Cyan Rim, Crimson Fill)
for lname, lcol, lpow, lloc in [
    ("KeyGold", (1.0, 0.78, 0.42), 2400.0, (4.5, -5.5, 6.5)),
    ("FillCrimson", (1.0, 0.22, 0.18), 1600.0, (-5.5, -4.0, 4.2)),
    ("RimCyan", (0.15, 0.95, 0.88), 2800.0, (0.0, 4.5, 6.0)),
    ("WeaponSpot", (1.0, 0.88, 0.55), 450.0, (0.0, -3.5, 2.5)),
]:
    ld = bpy.data.lights.new(name=lname, type='POINT')
    ld.color = lcol
    ld.energy = lpow
    ld.shadow_soft_size = 1.2
    lo = bpy.data.objects.new(lname, ld)
    lo.location = lloc
    scene.collection.objects.link(lo)

# Camera framing (wide monumental low-angle hero shot!)
cam_data = bpy.data.cameras.new("ShowcaseCam")
cam_data.lens = 26
cam_obj = bpy.data.objects.new("ShowcaseCam", cam_data)
cam_obj.location = (0.0, -9.2, 2.35)
cam_obj.rotation_euler = (math.radians(84), 0, 0)
scene.collection.objects.link(cam_obj)
scene.camera = cam_obj

scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
scene.render.filepath = os.path.join(SCREENSHOT_DIR, "blender_3d_showcase.png")
bpy.ops.render.render(write_still=True)
print("RENDERED SHOWCASE:", scene.render.filepath)
