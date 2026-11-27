"""
Si Pitung: Legends of Batavia — Rodin 3D GLB Post-Processor & Optimizer
Created by Ariana Mischa Fadhila from Syubadubin Studios.

Normalizes all 24 Hyper3D Rodin 3D .glb assets (Player Hero, 5 Colossal Bosses,
7 Mythological Enemies, 9 Nusantara Pusaka Weapons, Candi Bentar, Jump Pad) for
real-time 120 FPS OpenGL PBR rendering in Raylib-cs:
  - Target scale & exact game pivot (feet at Z=0 for grounded chars, -Y barrel for FPS weapons)
  - Clean polygon decimation (~9k-13k tris) preserving full sculptural fidelity
  - 1024x1024 JPEG-packed Albedo PBR texture (compact ~0.4-0.8 MB GLBs, fast VRAM upload)
  - Smooth 2-bone breathing/combat-stance skeletal animation on all characters & bosses
  - Refreshes the 1920x1080 3D asset showcase render in docs/screenshots/blender_3d_showcase.png
"""
import bpy
import math
import os
from mathutils import Vector, Euler

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
RAW_DIR = os.path.join(REPO_ROOT, "tools", "rodin_raw")
OUT_DIR = os.path.join(REPO_ROOT, "assets", "models")
SHOWCASE_PATH = os.path.join(REPO_ROOT, "docs", "screenshots", "blender_3d_showcase.png")
os.makedirs(OUT_DIR, exist_ok=True)

# (filename, kind, target_size, target_tris, rot_x_deg, z_offset, anim_amp)
SPECS = [
    # Player / Co-op Companion Hero
    ("chr_si_pitung.glb",        "char",   1.92, 12500,  0.0, 0.00, 0.045),

    # 5 Colossal Bosses
    ("boss_raja_genderuwo.glb",  "char",   3.75, 13000,  0.0, 0.00, 0.065),
    ("boss_leak_agung.glb",      "char",   3.95, 13000,  0.0, 0.00, 0.070),
    ("boss_panglima_laut.glb",   "char",   4.15, 13000,  0.0, 0.00, 0.055),
    ("boss_gatotkaca_korup.glb", "char",   3.35, 13000,  0.0, 0.00, 0.050),
    ("boss_sang_kala.glb",       "char",   4.35, 14000,  0.0, 0.00, 0.060),

    # 7 Mythological Enemies
    ("chr_kuntilanak.glb",       "char",   2.15,  9500,  0.0, 0.22, 0.075),
    ("chr_genderuwo.glb",        "char",   2.65, 10000,  0.0, 0.00, 0.065),
    ("chr_wewe_gombel.glb",      "char",   2.35,  9500,  0.0, 0.00, 0.060),
    ("chr_buto_ijo.glb",         "char",   3.05, 10500,  0.0, 0.00, 0.055),
    ("chr_leak_bali.glb",        "char",   2.45, 10000,  0.0, 0.00, 0.075),
    ("chr_palasik.glb",          "char",   1.45,  9000,  0.0, 0.85, 0.090),
    ("chr_pocong_berserk.glb",   "char",   2.25,  9500,  0.0, 0.00, 0.080),

    # 9 Nusantara Pusaka First-Person Weapons (aligned along Blender -Y forward, grip at +Y)
    ("wpn_golok_petir.glb",      "weapon", 0.90,  8500, 78.0, 0.00, 0.0),
    ("wpn_bedil_pitung.glb",     "weapon", 0.98,  9000,  0.0, 0.00, 0.0),
    ("wpn_keris_naga_api.glb",   "weapon", 0.92,  8500, 80.0, 0.00, 0.0),
    ("wpn_meriam_majapahit.glb", "weapon", 0.84,  9000,  0.0, 0.00, 0.0),
    ("wpn_sumpit_dayak.glb",     "weapon", 1.06,  8500,  0.0, 0.00, 0.0),
    ("wpn_cakram_garuda.glb",    "weapon", 0.68,  8500, 72.0, 0.00, 0.0),
    ("wpn_bambu_runcing.glb",    "weapon", 1.04,  8500,  0.0, 0.00, 0.0),
    ("wpn_angklung_sonic.glb",   "weapon", 0.86,  9000,  0.0, 0.00, 0.0),
    ("wpn_keris_naga_sasra.glb", "weapon", 0.98, 10000, 80.0, 0.00, 0.0),

    # Arena Landmarks
    ("env_candi_bentar.glb",     "prop_w", 10.2, 13000,  0.0, 0.00, 0.0),
    ("env_jump_pad.glb",         "prop_w",  2.95, 7500,  0.0, 0.00, 0.0),
]


def strip_unused_pbr_maps_and_resize(tex_max=1024):
    """Keep crisp Albedo/Base Color texture resized to 1024x1024; strip Normal/ORM maps unused by Raylib custom PBR."""
    kept_images = set()
    for mat in bpy.data.materials:
        if not mat.use_nodes or not mat.node_tree:
            continue
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf is None:
            continue

        # Find diffuse image feeding Base Color
        base_img = None
        bc_input = bsdf.inputs.get("Base Color")
        if bc_input and bc_input.is_linked:
            src_node = bc_input.links[0].from_node
            if src_node.type == 'TEX_IMAGE' and src_node.image:
                base_img = src_node.image

        # Disconnect Normal, Metallic, Roughness texture inputs so glTF exporter omits bulky unused PNGs
        for inp_name in ("Normal", "Metallic", "Roughness", "Specular IOR Level", "Coat Normal"):
            inp = bsdf.inputs.get(inp_name)
            if inp and inp.is_linked:
                for lnk in list(inp.links):
                    nt.links.remove(lnk)

        # Clean reasonable base PBR scalar defaults
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = 0.25
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = 0.45

        if base_img:
            kept_images.add(base_img)
            if base_img.size[0] > tex_max or base_img.size[1] > tex_max:
                base_img.scale(tex_max, tex_max)
            base_img.pack()

    # Remove orphaned non-diffuse images so glTF doesn't pack them
    for img in list(bpy.data.images):
        if img not in kept_images:
            bpy.data.images.remove(img, do_unlink=True)


def add_smooth_combat_rig(mesh_obj, mn_z, mx_z, amp):
    """Attach a smooth-blended 2-bone breathing/combat-lunge rig so Raylib skeletal animation runs cleanly with zero tearing."""
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 32
    scene.render.fps = 24

    height = max(mx_z - mn_z, 0.2)
    mid_z = mn_z + height * 0.45

    arm_data = bpy.data.armatures.new(mesh_obj.name + "_Rig")
    arm_obj = bpy.data.objects.new(mesh_obj.name + "_Armature", arm_data)
    scene.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    b_root = arm_data.edit_bones.new("Root")
    b_root.head = Vector((0, 0, mn_z))
    b_root.tail = Vector((0, 0, mid_z))

    b_upper = arm_data.edit_bones.new("UpperBody")
    b_upper.head = Vector((0, 0, mid_z))
    b_upper.tail = Vector((0, 0, mx_z))
    b_upper.parent = b_root
    bpy.ops.object.mode_set(mode='OBJECT')

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", type='ARMATURE')
    mod.object = arm_obj

    vg_root = mesh_obj.vertex_groups.new(name="Root")
    vg_upper = mesh_obj.vertex_groups.new(name="UpperBody")

    # Smooth S-curve weight blend from 30% to 70% height — guaranteed continuous, zero seam artifacts!
    for v in mesh_obj.data.vertices:
        t = (v.co.z - mn_z) / height
        u = max(0.0, min(1.0, (t - 0.30) / 0.40))
        w_upper = u * u * (3.0 - 2.0 * u)
        w_root = 1.0 - w_upper
        if w_root > 0.001:
            vg_root.add([v.index], w_root, 'REPLACE')
        if w_upper > 0.001:
            vg_upper.add([v.index], w_upper, 'REPLACE')

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    pb_root = arm_obj.pose.bones["Root"]
    pb_upper = arm_obj.pose.bones["UpperBody"]
    pb_root.rotation_mode = 'XYZ'
    pb_upper.rotation_mode = 'XYZ'

    for f in range(1, 33, 4):
        scene.frame_set(f)
        ang = ((f - 1) / 31.0) * math.tau
        pb_root.location = (0.0, 0.0, math.sin(ang * 2.0) * amp * height * 0.12)
        pb_root.rotation_euler = (0.0, math.sin(ang) * amp * 0.45, math.sin(ang) * amp * 0.35)
        pb_upper.location = (0.0, 0.0, 0.0)
        pb_upper.rotation_euler = (
            math.sin(ang * 2.0) * amp * 1.15 + amp * 0.35,
            math.cos(ang) * amp * 0.55,
            math.sin(ang) * amp * 1.10,
        )
        pb_root.keyframe_insert("location", frame=f)
        pb_root.keyframe_insert("rotation_euler", frame=f)
        pb_upper.keyframe_insert("location", frame=f)
        pb_upper.keyframe_insert("rotation_euler", frame=f)

    bpy.ops.object.mode_set(mode='OBJECT')
    scene.frame_set(1)
    return arm_obj


def process_one(fname, kind, target_size, target_tris, rot_x_deg, z_offset, anim_amp):
    raw_path = os.path.join(RAW_DIR, fname)
    out_path = os.path.join(OUT_DIR, fname)
    if not os.path.exists(raw_path):
        print(f"[SKIP] Missing raw Rodin file: {raw_path}")
        return

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=raw_path)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        print(f"[ERR] No mesh found in {fname}")
        return

    # Unparent all meshes keeping world transform and join into single clean mesh
    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = os.path.splitext(fname)[0]

    # Remove any leftover empty hierarchy nodes
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    # Apply existing world transform first
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Apply corrective weapon rotation:
    # - Vertical swords/keris/chakram rotate +rot_x_deg around X so tip points -Y
    # - ALL weapons rotate 180 deg around Z so barrel/blade tip points +Y (= glTF -Z = FPS Forward!)
    if kind == "weapon":
        obj.rotation_mode = 'XYZ'
        obj.rotation_euler = Euler((math.radians(rot_x_deg), 0.0, math.radians(180.0)), 'XYZ')
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    elif abs(rot_x_deg) > 0.01:
        obj.rotation_mode = 'XYZ'
        obj.rotation_euler = Euler((math.radians(rot_x_deg), 0.0, 0.0), 'XYZ')
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Compute exact vertex bounds
    coords = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
    mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
    sz = mx - mn
    ctr = (mn + mx) * 0.5

    if kind == "char":
        scale = target_size / max(sz.z, 0.001)
        obj.scale = (scale, scale, scale)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        # Recompute bounds & place feet cleanly at z_offset, centered X/Y
        coords = [v.co for v in obj.data.vertices]
        mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
        mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
        obj.location = (-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, z_offset - mn.z)
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    elif kind == "weapon":
        # Normalize longest axis to target_size, grip/stock near Y = -0.22, barrel/blade extending toward +Y (glTF -Z forward)!
        scale = target_size / max(sz.y, sz.x, sz.z, 0.001)
        obj.scale = (scale, scale, scale)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        coords = [v.co for v in obj.data.vertices]
        mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
        mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
        obj.location = (-(mn.x + mx.x) * 0.5, -0.24 - mn.y, -(mn.z + mx.z) * 0.5)
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    elif kind == "prop_w":
        scale = target_size / max(sz.x, 0.001)
        obj.scale = (scale, scale, scale)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        coords = [v.co for v in obj.data.vertices]
        mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
        mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
        obj.location = (-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, z_offset - mn.z)
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Decimate smoothly to target triangle budget (preserving UVs & silhouette!)
    cur_tris = len(obj.data.polygons)
    if cur_tris > target_tris:
        dec = obj.modifiers.new("Decimate", type='DECIMATE')
        dec.decimate_type = 'COLLAPSE'
        dec.ratio = max(0.18, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Optimize textures (keep crisp 1024px diffuse JPEG, strip unused Normal/ORM maps)
    strip_unused_pbr_maps_and_resize(tex_max=1024)

    # Recompute final bounds for rig & logging
    coords = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
    mx = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
    sz = mx - mn

    export_objs = [obj]
    if kind == "char" and anim_amp > 0.0:
        arm_obj = add_smooth_combat_rig(obj, mn.z, mx.z, anim_amp)
        export_objs = [arm_obj, obj]

    bpy.ops.object.select_all(action='DESELECT')
    for eo in export_objs:
        eo.select_set(True)
    bpy.context.view_layer.objects.active = export_objs[0]

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        use_selection=True,
        export_format='GLB',
        export_yup=True,
        export_animations=(kind == "char"),
        export_skins=(kind == "char"),
        export_materials='EXPORT',
        export_image_format='JPEG',
        export_jpeg_quality=88,
    )
    kb = os.path.getsize(out_path) / 1024.0
    print(f"[RODIN->GAME] {fname:26s} | {len(obj.data.polygons):5d} tris | size=({sz.x:.2f},{sz.y:.2f},{sz.z:.2f}) | {kb:6.1f} KB")


def render_studio_showcase():
    """Render 1920x1080 hero showcase of Si Pitung + all 5 Rodin 3D Colossal Bosses + Candi Bentar."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    world = bpy.data.worlds.new("MythpunkStudio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.04, 0.035, 0.06, 1.0)
        bg.inputs[1].default_value = 0.85

    # Obsidian studio floor
    bpy.ops.mesh.primitive_plane_add(size=40.0, location=(0, 2, 0))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("StudioFloor")
    fmat.use_nodes = True
    fbsdf = next(n for n in fmat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    fbsdf.inputs["Base Color"].default_value = (0.035, 0.035, 0.05, 1.0)
    fbsdf.inputs["Metallic"].default_value = 0.45
    fbsdf.inputs["Roughness"].default_value = 0.35
    floor.data.materials.append(fmat)

    lineup = [
        ("env_candi_bentar.glb",     ( 0.0,  7.2, 0.0), 0.96,  0.0),
        ("boss_raja_genderuwo.glb",  (-5.8,  2.2, 0.0), 0.90, 16.0),
        ("boss_leak_agung.glb",      (-3.1,  2.8, 0.0), 0.90,  8.0),
        ("boss_sang_kala.glb",       ( 0.0,  3.5, 0.0), 1.00,  0.0),
        ("boss_panglima_laut.glb",   ( 3.1,  2.8, 0.0), 0.90, -8.0),
        ("boss_gatotkaca_korup.glb", ( 5.8,  2.2, 0.0), 0.96,-16.0),
        ("chr_si_pitung.glb",        ( 0.0, -2.1, 0.0), 1.15,  0.0),
    ]
    for fname, loc, sc, rot_z in lineup:
        path = os.path.join(OUT_DIR, fname)
        if not os.path.exists(path):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        added = [o for o in bpy.data.objects if o not in before]
        for r in [o for o in added if o.parent is None]:
            r.location = (r.location.x + loc[0], r.location.y + loc[1], r.location.z + loc[2])
            r.scale = (r.scale.x * sc, r.scale.y * sc, r.scale.z * sc)
            r.rotation_mode = 'XYZ'
            r.rotation_euler = (r.rotation_euler.x, r.rotation_euler.y, r.rotation_euler.z + math.radians(rot_z))

    cam_data = bpy.data.cameras.new("ShowcaseCam")
    cam_data.lens = 28
    cam = bpy.data.objects.new("ShowcaseCam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0.0, -12.6, 2.75)
    cam.rotation_euler = (Vector((0.0, 2.0, 2.65)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam

    for name, loc, energy, color in [
        ("KeyGold",  ( 6.0, -7.0, 7.5), 4200, (1.0, 0.88, 0.68)),
        ("FillCyan", (-7.5, -5.5, 4.5), 2400, (0.35, 0.88, 1.0)),
        ("RimFire",  ( 0.0,  9.5, 7.0), 3800, (1.0, 0.45, 0.16)),
        ("HeroSpot", (-1.8, -5.0, 3.2), 1400, (1.0, 0.96, 0.90)),
    ]:
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy; ld.size = 4.5; ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0.0, 1.5, 1.8)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = SHOWCASE_PATH
    bpy.ops.render.render(write_still=True)
    print(f"[SHOWCASE] Rendered Rodin 3D Studio Showcase -> {SHOWCASE_PATH}")


if __name__ == "__main__":
    print("=== NORMALIZING ALL 24 RODIN 3D ASSETS ===")
    for spec in SPECS:
        process_one(*spec)
    render_studio_showcase()
    print("=== ALL RODIN 3D MODELS OPTIMIZED & EXPORTED ===")
