"""
Si Pitung: Legends of Batavia — Pro Multi-Bone Auto-Rigger & 6-Clip Animator (Blender 5.2)
Created by Ariana Mischa Fadhila from Syubadubin Studios.

Upgrades all 13 Rodin 3D character models (Hero Si Pitung, 5 Colossal Bosses, 7 Mythological Enemies)
from a simple 2-bone breathing rig to full anatomical multi-bone skeletons with 6 distinct glTF NLA
animation clips ready for real-time state-driven animation in Raylib-cs:
  0: Idle    (32 frames, loop)
  1: Walk    (24 frames, loop)
  2: Run     (18 frames, loop)
  3: Jump    (20 frames, leap/airborne)
  4: Attack  (20 frames, melee strike / ranged cast / weapon thrust)
  5: Stagger (24 frames, hit recoil / Glory-Kill dazed sway)
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Euler

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
MODELS_DIR = os.path.join(REPO_ROOT, "assets", "models")
QA_SHEET_PATH = os.path.join(REPO_ROOT, "tools", "_qa_rig_poses.png")

# (filename, archetype, hip_frac, chest_frac, neck_frac, has_right_weapon, target_tris)
CHARACTER_SPECS = [
    ("chr_si_pitung.glb",        "biped",            0.47, 0.72, 0.83, False, 8500),
    ("boss_sang_kala.glb",       "biped",            0.46, 0.71, 0.81, False, 9500),
    ("boss_raja_genderuwo.glb",  "biped",            0.42, 0.69, 0.80, False, 9500),
    ("boss_leak_agung.glb",      "biped",            0.46, 0.71, 0.82, False, 9500),
    ("boss_panglima_laut.glb",   "biped",            0.47, 0.72, 0.83, True,  9500),
    ("boss_gatotkaca_korup.glb", "winged_biped",     0.46, 0.70, 0.82, False, 9500),
    ("chr_genderuwo.glb",        "biped",            0.42, 0.69, 0.80, False, 6800),
    ("chr_wewe_gombel.glb",      "biped",            0.47, 0.73, 0.84, False, 6800),
    ("chr_buto_ijo.glb",         "biped",            0.44, 0.70, 0.82, True,  7000),
    ("chr_leak_bali.glb",        "biped",            0.41, 0.68, 0.80, False, 6800),
    ("chr_kuntilanak.glb",       "floating_banshee", 0.46, 0.72, 0.84, False, 6800),
    ("chr_pocong_berserk.glb",   "hopper",           0.46, 0.70, 0.82, False, 6800),
    ("chr_palasik.glb",          "floating_skull",   0.48, 0.72, 0.85, False, 6500),
]


def point_seg_dist(p: Vector, a: Vector, b: Vector) -> float:
    ab = b - a
    l2 = ab.length_squared
    if l2 < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / l2))
    proj = a + ab * t
    return (p - proj).length


def clean_import_character_mesh(glb_path: str, target_tris: int):
    """Import GLB, discard old armature & bone-display Icospheres, return single clean character mesh."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)

    # Only keep real scene-linked character meshes (skip Blender glTF bone display Icospheres!)
    scene_objs = set(bpy.context.scene.objects)
    meshes = [
        o for o in scene_objs
        if o.type == 'MESH' and not o.name.startswith("Icosphere") and len(o.data.polygons) > 32
    ]
    if not meshes:
        raise RuntimeError(f"No character mesh found in {glb_path}")

    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        # Remove old armature modifiers before unparenting so rest pose is preserved cleanly
        for mod in list(m.modifiers):
            if mod.type == 'ARMATURE':
                m.modifiers.remove(mod)
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = os.path.splitext(os.path.basename(glb_path))[0]

    # Remove old armatures, empties, and orphan meshes/actions
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    for arm in list(bpy.data.armatures):
        bpy.data.armatures.remove(arm, do_unlink=True)

    obj.vertex_groups.clear()
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    obj.rotation_mode = 'XYZ'
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Gentle decimation to keep multi-bone real-time skinning blazing fast (120+ FPS) while preserving silhouette
    cur_tris = len(obj.data.polygons)
    if cur_tris > target_tris:
        dec = obj.modifiers.new("DecimateRig", type='DECIMATE')
        dec.decimate_type = 'COLLAPSE'
        dec.ratio = max(0.30, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Clean duplicate vertices & normals so Blender Bone Heat solves across bracer/armor seams cleanly!
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0045)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # Keep Albedo texture packed cleanly
    for img in bpy.data.images:
        if not img.packed_file:
            try:
                img.pack()
            except Exception:
                pass
    return obj


def measure_character(obj, hip_frac, chest_frac, neck_frac, archetype, has_right_weapon):
    """Measure real anatomical landmarks directly from vertex cloud."""
    pts = [v.co.copy() for v in obj.data.vertices]
    mn_x = min(p.x for p in pts); mx_x = max(p.x for p in pts)
    mn_y = min(p.y for p in pts); mx_y = max(p.y for p in pts)
    mn_z = min(p.z for p in pts); mx_z = max(p.z for p in pts)
    h = max(mx_z - mn_z, 0.2)
    cy = (mn_y + mx_y) * 0.5

    def slice_pts(f0, f1):
        za = mn_z + h * f0
        zb = mn_z + h * f1
        return [p for p in pts if za <= p.z <= zb]

    # Measure leg X centerline (from lower-mid leg band, left/right positive X)
    leg_band = slice_pts(0.14, 0.32)
    pos_legs = [p.x for p in leg_band if p.x > 0.02 * h]
    neg_legs = [-p.x for p in leg_band if p.x < -0.02 * h]
    leg_x_raw = (sum(pos_legs) / len(pos_legs)) if pos_legs else ((sum(neg_legs) / len(neg_legs)) if neg_legs else 0.14 * h)
    leg_x = max(0.085 * h, min(0.24 * h, leg_x_raw))

    # Measure arm reach using clean left side (+X) when right hand holds trident/club!
    # For Gatotkaca (winged), sample arms below the wings (0.42..0.64 H)
    arm_f0, arm_f1 = (0.42, 0.64) if archetype == "winged_biped" else (0.44, 0.75)
    arm_band = slice_pts(arm_f0, arm_f1)
    arm_xs = [p.x for p in arm_band if p.x > 0.0]
    if not has_right_weapon:
        arm_xs += [-p.x for p in arm_band if p.x < 0.0]
    arm_max_x = max(arm_xs) if arm_xs else 0.34 * h
    arm_max_x = max(0.22 * h, min(0.46 * h, arm_max_x))

    # Find hand Z height near outer edge of arm (+X side)
    outer_arm_pts = [p for p in arm_band if p.x >= arm_max_x * 0.72]
    hand_z = (sum(p.z for p in outer_arm_pts) / len(outer_arm_pts)) if outer_arm_pts else (mn_z + h * 0.50)
    hand_z = max(mn_z + h * 0.38, min(mn_z + h * 0.68, hand_z))

    # Shoulder socket X (inner torso edge near chest)
    sh_in_x = max(0.10 * h, min(0.20 * h, arm_max_x * 0.44))
    el_x = (sh_in_x + arm_max_x * 0.94) * 0.52
    sh_z = mn_z + h * chest_frac
    el_z = (sh_z + hand_z) * 0.52

    return {
        "mn_x": mn_x, "mx_x": mx_x, "mn_y": mn_y, "mx_y": mx_y,
        "mn_z": mn_z, "mx_z": mx_z, "h": h, "cy": cy,
        "hip_z": mn_z + h * hip_frac,
        "knee_z": mn_z + h * (hip_frac * 0.50),
        "ankle_z": mn_z + h * 0.05,
        "spine_z": mn_z + h * ((hip_frac + chest_frac) * 0.50),
        "chest_z": sh_z,
        "neck_z": mn_z + h * neck_frac,
        "head_z": mn_z + h * 0.97,
        "leg_x": leg_x,
        "sh_in_x": sh_in_x,
        "el_x": el_x,
        "el_z": el_z,
        "hand_x": arm_max_x * 0.96,
        "hand_z": hand_z,
    }


def build_skeleton(obj, name, archetype, m):
    """Create anatomically tailored armature with consistent roll alignment."""
    scene = bpy.context.scene
    arm_data = bpy.data.armatures.new(name + "_Rig")
    arm_obj = bpy.data.objects.new(name + "_Armature", arm_data)
    scene.collection.objects.link(arm_obj)

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')

    h = m["h"]
    cy = m["cy"] * 0.25
    bones_def = []
    # (bone_name, head, tail, parent_name, align_vec, deform)
    front = Vector((0.0, -1.0, 0.0))
    up = Vector((0.0, 0.0, 1.0))

    if archetype in ("biped", "winged_biped"):
        bones_def = [
            ("Root",        (0, cy, m["mn_z"]),              (0, cy, m["mn_z"] + 0.14*h),   None,        front, False),
            ("Hips",        (0, cy, m["hip_z"] - 0.04*h),    (0, cy, m["spine_z"]),         "Root",      front, True),
            ("Spine",       (0, cy, m["spine_z"]),           (0, cy, m["chest_z"]),         "Hips",      front, True),
            ("Chest",       (0, cy, m["chest_z"]),           (0, cy, m["neck_z"]),          "Spine",     front, True),
            ("Neck",        (0, cy, m["neck_z"]),            (0, cy, m["neck_z"] + 0.05*h), "Chest",     front, True),
            ("Head",        (0, cy, m["neck_z"] + 0.05*h),   (0, cy, m["head_z"]),          "Neck",      front, True),
            # Left Arm (+X) & Right Arm (-X)
            ("UpperArm.L",  ( m["sh_in_x"], cy, m["chest_z"]), ( m["el_x"],   cy, m["el_z"]),   "Chest",      front, True),
            ("Forearm.L",   ( m["el_x"],    cy, m["el_z"]),    ( m["hand_x"], cy, m["hand_z"]), "UpperArm.L", front, True),
            ("UpperArm.R",  (-m["sh_in_x"], cy, m["chest_z"]), (-m["el_x"],   cy, m["el_z"]),   "Chest",      front, True),
            ("Forearm.R",   (-m["el_x"],    cy, m["el_z"]),    (-m["hand_x"], cy, m["hand_z"]), "UpperArm.R", front, True),
            # Left Leg (+X) & Right Leg (-X) — head at hip pointing DOWN so rot_x > 0 bends knee BACKWARD!
            ("Thigh.L",     ( m["leg_x"], cy, m["hip_z"]),   ( m["leg_x"], cy, m["knee_z"]),  "Hips",    front, True),
            ("Shin.L",      ( m["leg_x"], cy, m["knee_z"]),  ( m["leg_x"], cy, m["ankle_z"]), "Thigh.L", front, True),
            ("Thigh.R",     (-m["leg_x"], cy, m["hip_z"]),   (-m["leg_x"], cy, m["knee_z"]),  "Hips",    front, True),
            ("Shin.R",      (-m["leg_x"], cy, m["knee_z"]),  (-m["leg_x"], cy, m["ankle_z"]), "Thigh.R", front, True),
        ]
        if archetype == "winged_biped":
            wy = cy + 0.07 * h
            bones_def += [
                ("Wing.L", ( 0.14*h, wy, m["mn_z"] + 0.72*h), ( 0.50*h, wy + 0.05*h, m["mn_z"] + 0.94*h), "Chest", front, True),
                ("Wing.R", (-0.14*h, wy, m["mn_z"] + 0.72*h), (-0.50*h, wy + 0.05*h, m["mn_z"] + 0.94*h), "Chest", front, True),
            ]
    elif archetype == "floating_banshee":
        bones_def = [
            ("Root",       (0, cy, m["mn_z"]),              (0, cy, m["mn_z"] + 0.14*h), None,        front, False),
            ("Hips",       (0, cy, m["hip_z"]),             (0, cy, m["spine_z"]),       "Root",      front, True),
            ("Spine",      (0, cy, m["spine_z"]),           (0, cy, m["chest_z"]),       "Hips",      front, True),
            ("Chest",      (0, cy, m["chest_z"]),           (0, cy, m["neck_z"]),        "Spine",     front, True),
            ("Head",       (0, cy, m["neck_z"]),            (0, cy, m["head_z"]),        "Chest",     front, True),
            ("UpperArm.L", ( m["sh_in_x"], cy, m["chest_z"]), ( m["el_x"], cy, m["el_z"]),   "Chest",      front, True),
            ("Forearm.L",  ( m["el_x"],    cy, m["el_z"]),    ( m["hand_x"], cy, m["hand_z"]), "UpperArm.L", front, True),
            ("UpperArm.R", (-m["sh_in_x"], cy, m["chest_z"]), (-m["el_x"], cy, m["el_z"]),   "Chest",      front, True),
            ("Forearm.R",  (-m["el_x"],    cy, m["el_z"]),    (-m["hand_x"], cy, m["hand_z"]), "UpperArm.R", front, True),
            ("DressUpper", (0, cy, m["hip_z"]),             (0, cy, m["mn_z"] + 0.24*h), "Hips",      front, True),
            ("DressLower", (0, cy, m["mn_z"] + 0.24*h),     (0, cy, m["mn_z"] + 0.02*h), "DressUpper", front, True),
        ]
    elif archetype == "hopper":
        bones_def = [
            ("Root",        (0, cy, m["mn_z"]),            (0, cy, m["mn_z"] + 0.12*h), None,         front, False),
            ("LowerShroud", (0, cy, m["mn_z"] + 0.02*h),   (0, cy, m["knee_z"]),        "Root",       front, True),
            ("KneeBend",    (0, cy, m["knee_z"]),          (0, cy, m["hip_z"]),         "LowerShroud", front, True),
            ("Hips",        (0, cy, m["hip_z"]),           (0, cy, m["chest_z"]),       "KneeBend",   front, True),
            ("Chest",       (0, cy, m["chest_z"]),         (0, cy, m["neck_z"]),        "Hips",       front, True),
            ("Head",        (0, cy, m["neck_z"]),          (0, cy, m["head_z"]),        "Chest",      front, True),
            ("UpperArm.L",  ( m["sh_in_x"], cy, m["chest_z"]), ( m["hand_x"], cy, m["hand_z"]), "Chest", front, True),
            ("UpperArm.R",  (-m["sh_in_x"], cy, m["chest_z"]), (-m["hand_x"], cy, m["hand_z"]), "Chest", front, True),
        ]
    elif archetype == "floating_skull":
        mid_z = m["mn_z"] + 0.56 * h
        bones_def = [
            ("Root",       (0, cy, mid_z - 0.08*h), (0, cy, mid_z + 0.06*h),        None,         front, False),
            ("Head",       (0, cy, mid_z),          (0, cy, m["head_z"]),           "Root",       front, True),
            ("SpineTail1", (0, cy, mid_z),          (0, cy, m["mn_z"] + 0.28*h),    "Root",       front, True),
            ("SpineTail2", (0, cy, m["mn_z"]+0.28*h), (0, cy, m["mn_z"] + 0.03*h),  "SpineTail1", front, True),
            ("Tendril.L",  ( 0.14*h, cy, mid_z),    ( 0.38*h, cy, mid_z + 0.12*h),  "Head",       up,    True),
            ("Tendril.R",  (-0.14*h, cy, mid_z),    (-0.38*h, cy, mid_z + 0.12*h),  "Head",       up,    True),
        ]

    eb_map = {}
    bone_segs = {}
    connected_children = {"Spine", "Chest", "Neck", "Head", "Forearm.L", "Forearm.R", "Shin.L", "Shin.R", "DressLower", "KneeBend", "SpineTail2"}
    for bname, head, tail, parent, align_v, deform in bones_def:
        eb = arm_data.edit_bones.new(bname)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        if (eb.tail - eb.head).length < 0.02:
            eb.tail = eb.head + Vector((0, 0, 0.05))
        eb.use_deform = deform
        eb.align_roll(align_v)
        if parent and parent in eb_map:
            eb.parent = eb_map[parent]
            if bname in connected_children:
                eb.use_connect = True
        eb_map[bname] = eb
        if deform:
            bone_segs[bname] = (eb.head.copy(), eb.tail.copy())

    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj, bone_segs


def bind_and_refine_weights(obj, arm_obj, bone_segs, archetype, m):
    """Bind with Blender Bone Heat, patch any missed verts with anatomical capsule fallback, smooth & limit to 4 bones."""
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    heat_ok = False
    try:
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
        heat_ok = True
    except Exception:
        bpy.ops.object.parent_set(type='ARMATURE_NAME')
        heat_ok = False

    # Ensure vertex groups exist for every deform bone
    for bname in bone_segs:
        if bname not in obj.vertex_groups:
            obj.vertex_groups.new(name=bname)

    # Check how many vertices got valid Bone Heat weights
    weighted_count = 0
    unweighted_indices = []
    for v in obj.data.vertices:
        tot = sum(g.weight for g in v.groups)
        if tot > 0.05:
            weighted_count += 1
        else:
            unweighted_indices.append(v.index)

    used_fallback = False
    if (not heat_ok) or (weighted_count < len(obj.data.vertices) * 0.5):
        # Full anatomical capsule fallback when Bone Heat could not solve non-manifold mesh
        unweighted_indices = [v.index for v in obj.data.vertices]
        for vg in obj.vertex_groups:
            vg.remove(unweighted_indices)
        used_fallback = True

    if unweighted_indices:
        hip_z = m["hip_z"]
        h = m["h"]
        sigma = max(0.08 * h, 0.12)
        vg_map = {vg.name: vg for vg in obj.vertex_groups}

        for vi in unweighted_indices:
            p = obj.data.vertices[vi].co
            scores = []
            for bname, (a, b) in bone_segs.items():
                # Enforce strict left/right anatomical separation on legs & arms so opposite limbs never pull each other!
                if bname.endswith(".L") and p.x < -0.015 * h:
                    continue
                if bname.endswith(".R") and p.x > 0.015 * h:
                    continue
                if archetype in ("biped", "winged_biped"):
                    if bname.startswith(("Thigh", "Shin")) and p.z > hip_z + 0.08 * h:
                        continue
                    if bname.startswith(("UpperArm", "Forearm")) and abs(p.x) < m["sh_in_x"] * 0.60:
                        continue
                d = point_seg_dist(p, a, b)
                w = math.exp(-((d / sigma) ** 2.2))
                scores.append((w, bname))

            scores.sort(key=lambda x: x[0], reverse=True)
            top = scores[:3]
            tot = sum(w for w, _ in top)
            if tot < 1e-8 and scores:
                vg_map[scores[0][1]].add([vi], 1.0, 'REPLACE')
            else:
                for w, bname in top:
                    if w / tot > 0.02:
                        vg_map[bname].add([vi], w / tot, 'REPLACE')

    # Clean glTF 2.0 weight polish: silky smooth joint transitions (zero armor/wrist tearing!), max 4 influences, normalized
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    try:
        bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.58, repeat=4)
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    finally:
        bpy.ops.object.mode_set(mode='OBJECT')

    mode_str = "FALLBACK-CAPSULE" if used_fallback else f"BONE-HEAT(patched={len(unweighted_indices)})"
    return mode_str


def set_pose(pb, name, rx=0.0, ry=0.0, rz=0.0, loc=None):
    b = pb.get(name)
    if b is None:
        return
    b.rotation_mode = 'XYZ'
    b.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))
    if loc is not None:
        b.location = loc


def pose_arm(pb, side: str, fwd_deg: float, lift_deg: float = 0.0, elbow_fwd_deg: float = 15.0):
    """Mirror-exact arm helper: fwd_deg > 0 ALWAYS swings forward (-Y), lift_deg > 0 raises outward, elbow_fwd_deg > 0 bends elbow naturally forward!"""
    # For Left arm (+X bone, +Z = -Y front): local +X points DOWN -> rx > 0 swings FORWARD, rz > 0 lifts UP
    # For Right arm (-X bone, +Z = -Y front): local +X points UP   -> rx < 0 swings FORWARD, rz < 0 lifts UP
    sgn = 1.0 if side == "L" else -1.0
    set_pose(pb, f"UpperArm.{side}", rx=sgn * fwd_deg, rz=sgn * lift_deg)
    set_pose(pb, f"Forearm.{side}",  rx=sgn * max(0.0, elbow_fwd_deg))


def pose_wings(pb, flap_deg: float, sweep_deg: float = 0.0):
    """Symmetric wing helper for Gatotkaca Korup."""
    set_pose(pb, "Wing.L", rx=-sweep_deg, rz=flap_deg)
    set_pose(pb, "Wing.R", rx=sweep_deg,  rz=-flap_deg)


def pose_clip(pb, archetype, clip_name, t, h):
    """Evaluate natural articulated pose at normalized phase t in [0, 1]."""
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    s2 = math.sin(ang * 2.0)
    c2 = math.cos(ang * 2.0)

    # Reset all bones
    for b in pb.values():
        b.rotation_mode = 'XYZ'
        b.location = (0.0, 0.0, 0.0)
        b.rotation_euler = (0.0, 0.0, 0.0)

    if archetype in ("biped", "winged_biped"):
        if clip_name == "Idle":
            set_pose(pb, "Hips", loc=(0, 0, s * 0.008 * h), rx=1.5, ry=s * 2.5, rz=s * 1.2)
            set_pose(pb, "Spine", rx=2.0 + s * 2.0)
            set_pose(pb, "Chest", rx=s * 2.5, ry=c * 2.0)
            set_pose(pb, "Head", rx=-2.5 - s * 2.0, ry=s * 6.5)
            pose_arm(pb, "L", fwd_deg=6.0 + s * 4.0,  lift_deg=-3.0 - s * 2.0, elbow_fwd_deg=14.0 + s * 4.0)
            pose_arm(pb, "R", fwd_deg=6.0 - s * 4.0,  lift_deg=-3.0 + s * 2.0, elbow_fwd_deg=14.0 - s * 4.0)
            pose_wings(pb, flap_deg=6.0 + s * 8.0, sweep_deg=4.0)

        elif clip_name == "Walk":
            # Natural alternating stride! (DOWN leg bone: rx < 0 swings FORWARD, rx > 0 bends knee BACKWARD!)
            l_thigh = -s * 26.0
            r_thigh =  s * 26.0
            l_knee  = max(0.0,  c) * 34.0 + 4.0
            r_knee  = max(0.0, -c) * 34.0 + 4.0
            bob = abs(c) * 0.028 * h
            set_pose(pb, "Hips", loc=(0, 0, bob - 0.012 * h), rx=4.5, ry=s * 6.0, rz=s * 3.5)
            set_pose(pb, "Spine", rx=4.0, ry=-s * 7.0)
            set_pose(pb, "Chest", rx=2.5 + s2 * 1.8, ry=-s * 8.0)
            set_pose(pb, "Head",  rx=-6.0, ry=s * 6.0)
            set_pose(pb, "Thigh.L", rx=l_thigh)
            set_pose(pb, "Shin.L",  rx=l_knee)
            set_pose(pb, "Thigh.R", rx=r_thigh)
            set_pose(pb, "Shin.R",  rx=r_knee)
            # Counter-swinging arms (Left arm forward when Right leg forward!)
            pose_arm(pb, "L", fwd_deg=s * 24.0,  lift_deg=-4.0, elbow_fwd_deg=14.0 + max(0.0,  s) * 18.0)
            pose_arm(pb, "R", fwd_deg=-s * 24.0, lift_deg=-4.0, elbow_fwd_deg=14.0 + max(0.0, -s) * 18.0)
            pose_wings(pb, flap_deg=10.0 + s2 * 10.0, sweep_deg=8.0)

        elif clip_name == "Run":
            # Aggressive DOOM-speed forward sprint!
            l_thigh = -s * 40.0 - 5.0
            r_thigh =  s * 40.0 - 5.0
            l_knee  = max(0.0,  c) * 56.0 + 8.0
            r_knee  = max(0.0, -c) * 56.0 + 8.0
            bob = abs(c) * 0.046 * h
            set_pose(pb, "Hips", loc=(0, 0, bob - 0.024 * h), rx=12.0, ry=s * 9.0, rz=s * 5.0)
            set_pose(pb, "Spine", rx=9.0, ry=-s * 10.0)
            set_pose(pb, "Chest", rx=7.0 + s2 * 3.0, ry=-s * 11.0)
            set_pose(pb, "Head",  rx=-17.0, ry=s * 7.0)
            set_pose(pb, "Thigh.L", rx=l_thigh)
            set_pose(pb, "Shin.L",  rx=l_knee)
            set_pose(pb, "Thigh.R", rx=r_thigh)
            set_pose(pb, "Shin.R",  rx=r_knee)
            pose_arm(pb, "L", fwd_deg=s * 38.0 + 8.0,  lift_deg=-4.0, elbow_fwd_deg=26.0 + max(0.0,  s) * 26.0)
            pose_arm(pb, "R", fwd_deg=-s * 38.0 + 8.0, lift_deg=-4.0, elbow_fwd_deg=26.0 + max(0.0, -s) * 26.0)
            pose_wings(pb, flap_deg=16.0 + s2 * 16.0, sweep_deg=16.0)

        elif clip_name == "Jump":
            # Dynamic athletic airborne leap & landing absorption
            air = math.sin(t * math.pi)
            set_pose(pb, "Hips", loc=(0, 0, air * 0.07 * h - 0.02 * h), rx=8.0 * air)
            set_pose(pb, "Spine", rx=7.0 * air)
            set_pose(pb, "Chest", rx=-5.0 + 11.0 * air)
            set_pose(pb, "Head",  rx=-8.0 * air)
            set_pose(pb, "Thigh.L", rx=-36.0 * air)
            set_pose(pb, "Shin.L",  rx=54.0 * air)
            set_pose(pb, "Thigh.R", rx=-14.0 * air + 10.0 * (1.0 - air))
            set_pose(pb, "Shin.R",  rx=34.0 * air)
            pose_arm(pb, "L", fwd_deg=26.0 * air, lift_deg=22.0 * air, elbow_fwd_deg=24.0 * air)
            pose_arm(pb, "R", fwd_deg=32.0 * air, lift_deg=22.0 * air, elbow_fwd_deg=24.0 * air)
            pose_wings(pb, flap_deg=34.0 * air, sweep_deg=18.0 * air)

        elif clip_name == "Attack":
            # Wind-up (0..0.36) -> explosive forward melee/ranged strike (0.36..0.68) -> follow-through (0.68..1.0)
            if t < 0.36:
                u = t / 0.36
                w = math.sin(u * math.pi * 0.5)
                set_pose(pb, "Hips",  ry=-16.0 * w, rx=-4.0 * w)
                set_pose(pb, "Spine", ry=-12.0 * w, rx=-5.0 * w)
                set_pose(pb, "Chest", ry=-14.0 * w, rx=-7.0 * w)
                set_pose(pb, "Head",  ry=24.0 * w)
                pose_arm(pb, "R", fwd_deg=-24.0 * w, lift_deg=36.0 * w, elbow_fwd_deg=32.0 * w)
                pose_arm(pb, "L", fwd_deg=20.0 * w,  lift_deg=10.0 * w, elbow_fwd_deg=24.0 * w)
                set_pose(pb, "Thigh.L", rx=-14.0 * w); set_pose(pb, "Shin.L", rx=20.0 * w)
                set_pose(pb, "Thigh.R", rx=12.0 * w);  set_pose(pb, "Shin.R", rx=10.0 * w)
                pose_wings(pb, flap_deg=28.0 * w, sweep_deg=-8.0 * w)
            elif t < 0.68:
                u = (t - 0.36) / 0.32
                f = math.sin(u * math.pi * 0.5)
                set_pose(pb, "Hips",  ry=-16.0 + 38.0 * f, rx=-4.0 + 18.0 * f)
                set_pose(pb, "Spine", ry=-12.0 + 32.0 * f, rx=-5.0 + 15.0 * f)
                set_pose(pb, "Chest", ry=-14.0 + 36.0 * f, rx=-7.0 + 16.0 * f)
                set_pose(pb, "Head",  ry=24.0 - 38.0 * f,  rx=-12.0 * f)
                pose_arm(pb, "R", fwd_deg=-24.0 + 82.0 * f, lift_deg=36.0 - 26.0 * f, elbow_fwd_deg=32.0 - 18.0 * f)
                pose_arm(pb, "L", fwd_deg=20.0 - 32.0 * f,  lift_deg=10.0 - 14.0 * f, elbow_fwd_deg=24.0)
                set_pose(pb, "Thigh.L", rx=-14.0 - 12.0 * f); set_pose(pb, "Shin.L", rx=20.0 + 14.0 * f)
                set_pose(pb, "Thigh.R", rx=12.0 + 10.0 * f)
                pose_wings(pb, flap_deg=28.0 - 36.0 * f, sweep_deg=22.0 * f)
            else:
                u = (t - 0.68) / 0.32
                r = 1.0 - u
                set_pose(pb, "Hips",  ry=22.0 * r, rx=14.0 * r)
                set_pose(pb, "Spine", ry=20.0 * r, rx=10.0 * r)
                set_pose(pb, "Chest", ry=22.0 * r, rx=9.0 * r)
                set_pose(pb, "Head",  ry=-14.0 * r, rx=-12.0 * r)
                pose_arm(pb, "R", fwd_deg=58.0 * r, lift_deg=10.0 * r, elbow_fwd_deg=14.0 * r)
                pose_arm(pb, "L", fwd_deg=-12.0 * r, lift_deg=-4.0 * r, elbow_fwd_deg=24.0 * r)
                set_pose(pb, "Thigh.L", rx=-26.0 * r); set_pose(pb, "Shin.L", rx=34.0 * r)
                pose_wings(pb, flap_deg=-8.0 * r, sweep_deg=22.0 * r)

        elif clip_name == "Stagger":
            # Dazed hunched recoil — unmistakable Glory Kill / Capture stagger!
            set_pose(pb, "Hips", loc=(0, 0, -0.042 * h), rx=12.0 + s2 * 5.0, rz=s * 8.0)
            set_pose(pb, "Spine", rx=14.0 + s * 6.0, ry=c * 11.0)
            set_pose(pb, "Chest", rx=12.0 + s2 * 5.0, ry=-s * 12.0)
            set_pose(pb, "Head",  rx=22.0 + c * 8.0, ry=s * 16.0, rz=c * 9.0)
            set_pose(pb, "Thigh.L", rx=-15.0); set_pose(pb, "Shin.L", rx=26.0)
            set_pose(pb, "Thigh.R", rx=-12.0); set_pose(pb, "Shin.R", rx=22.0)
            pose_arm(pb, "L", fwd_deg=18.0 + c * 10.0, lift_deg=-10.0, elbow_fwd_deg=12.0)
            pose_arm(pb, "R", fwd_deg=18.0 - c * 10.0, lift_deg=-10.0, elbow_fwd_deg=12.0)
            pose_wings(pb, flap_deg=-12.0 + s * 7.0, sweep_deg=-6.0)

    elif archetype == "floating_banshee":
        if clip_name == "Idle":
            set_pose(pb, "Hips", loc=(0, 0, s * 0.05 * h), rx=4.0, rz=c * 3.0)
            set_pose(pb, "Chest", rx=4.0 + s * 3.0, ry=c * 5.0)
            set_pose(pb, "Head",  rx=-6.0, ry=s * 10.0, rz=c * 6.0)
            pose_arm(pb, "L", fwd_deg=18.0 + s * 8.0, lift_deg=-4.0, elbow_fwd_deg=16.0)
            pose_arm(pb, "R", fwd_deg=18.0 - s * 8.0, lift_deg=-4.0, elbow_fwd_deg=16.0)
            set_pose(pb, "DressUpper", rx=6.0 + s * 6.0, rz=c * 4.0)
            set_pose(pb, "DressLower", rx=8.0 + c * 9.0, rz=s * 6.0)
        elif clip_name in ("Walk", "Run"):
            lean = 20.0 if clip_name == "Run" else 11.0
            set_pose(pb, "Hips", loc=(0, 0, s * 0.06 * h), rx=lean, rz=c * 5.0)
            set_pose(pb, "Chest", rx=lean * 0.5, ry=s * 8.0)
            set_pose(pb, "Head",  rx=-lean * 0.9, ry=c * 6.0)
            pose_arm(pb, "L", fwd_deg=38.0 + s * 12.0, lift_deg=4.0, elbow_fwd_deg=18.0)
            pose_arm(pb, "R", fwd_deg=38.0 - s * 12.0, lift_deg=4.0, elbow_fwd_deg=18.0)
            set_pose(pb, "DressUpper", rx=lean * 0.9 + s * 8.0)
            set_pose(pb, "DressLower", rx=lean * 1.1 + c * 12.0)
        elif clip_name == "Jump":
            air = math.sin(t * math.pi)
            set_pose(pb, "Hips", loc=(0, 0, air * 0.14 * h), rx=-10.0 * air)
            pose_arm(pb, "L", fwd_deg=44.0 * air, lift_deg=22.0 * air, elbow_fwd_deg=18.0)
            pose_arm(pb, "R", fwd_deg=44.0 * air, lift_deg=22.0 * air, elbow_fwd_deg=18.0)
            set_pose(pb, "DressUpper", rx=18.0 * air)
            set_pose(pb, "DressLower", rx=26.0 * air)
        elif clip_name == "Attack":
            surge = math.sin(t * math.pi)
            set_pose(pb, "Hips", rx=16.0 * surge)
            set_pose(pb, "Chest", rx=14.0 * surge)
            set_pose(pb, "Head",  rx=-20.0 * surge)
            pose_arm(pb, "L", fwd_deg=56.0 * surge, lift_deg=12.0 * surge, elbow_fwd_deg=12.0)
            pose_arm(pb, "R", fwd_deg=56.0 * surge, lift_deg=12.0 * surge, elbow_fwd_deg=12.0)
            set_pose(pb, "DressUpper", rx=24.0 * surge)
        elif clip_name == "Stagger":
            set_pose(pb, "Hips", rx=-16.0, rz=s * 12.0)
            set_pose(pb, "Chest", rx=-12.0, ry=c * 14.0)
            set_pose(pb, "Head",  rx=-24.0, rz=s * 18.0)
            pose_arm(pb, "L", fwd_deg=-10.0, lift_deg=-16.0, elbow_fwd_deg=8.0)
            pose_arm(pb, "R", fwd_deg=-10.0, lift_deg=-16.0, elbow_fwd_deg=8.0)

    elif archetype == "hopper":
        # Pocong Berserk — real crouched spring-hop locomotion!
        if clip_name == "Idle":
            set_pose(pb, "LowerShroud", rx=s * 3.0)
            set_pose(pb, "KneeBend",    rx=-s * 6.0)
            set_pose(pb, "Hips",        rx=4.0 + s * 4.0)
            set_pose(pb, "Head",        rx=-4.0, ry=c * 8.0, rz=s * 6.0)
            pose_arm(pb, "L", fwd_deg=8.0 + s * 8.0, lift_deg=-4.0, elbow_fwd_deg=0.0)
            pose_arm(pb, "R", fwd_deg=8.0 - s * 8.0, lift_deg=-4.0, elbow_fwd_deg=0.0)
        elif clip_name in ("Walk", "Run"):
            hop = max(0.0, math.sin(t * math.pi))
            crouch = 1.0 - hop
            amp = 1.45 if clip_name == "Run" else 1.0
            set_pose(pb, "LowerShroud", loc=(0, 0, hop * 0.14 * h * amp), rx=-16.0 * crouch + 14.0 * hop)
            set_pose(pb, "KneeBend",    rx=32.0 * crouch - 10.0 * hop)
            set_pose(pb, "Hips",        rx=-8.0 * crouch + 16.0 * hop)
            set_pose(pb, "Chest",       rx=10.0 * amp)
            set_pose(pb, "Head",        rx=-14.0 * hop, rz=s * 8.0)
            pose_arm(pb, "L", fwd_deg=26.0 * hop - 10.0 * crouch, lift_deg=6.0 * hop, elbow_fwd_deg=0.0)
            pose_arm(pb, "R", fwd_deg=26.0 * hop - 10.0 * crouch, lift_deg=6.0 * hop, elbow_fwd_deg=0.0)
        elif clip_name == "Jump":
            air = math.sin(t * math.pi)
            set_pose(pb, "LowerShroud", loc=(0, 0, air * 0.22 * h), rx=22.0 * air)
            set_pose(pb, "KneeBend",    rx=-28.0 * air)
            set_pose(pb, "Chest",       rx=18.0 * air)
            pose_arm(pb, "L", fwd_deg=42.0 * air, lift_deg=18.0 * air, elbow_fwd_deg=0.0)
            pose_arm(pb, "R", fwd_deg=42.0 * air, lift_deg=18.0 * air, elbow_fwd_deg=0.0)
        elif clip_name == "Attack":
            lunge = math.sin(t * math.pi)
            set_pose(pb, "Hips",       rx=26.0 * lunge)
            set_pose(pb, "Chest",      rx=22.0 * lunge)
            set_pose(pb, "Head",       rx=16.0 * lunge)
            pose_arm(pb, "L", fwd_deg=54.0 * lunge, lift_deg=8.0 * lunge, elbow_fwd_deg=0.0)
            pose_arm(pb, "R", fwd_deg=54.0 * lunge, lift_deg=8.0 * lunge, elbow_fwd_deg=0.0)
        elif clip_name == "Stagger":
            set_pose(pb, "LowerShroud", rx=-10.0, rz=s * 10.0)
            set_pose(pb, "Hips",        rx=-14.0, rz=c * 12.0)
            set_pose(pb, "Head",        rx=-22.0, ry=s * 20.0)

    elif archetype == "floating_skull":
        # Palasik — hunting pitch, snapping lunge, undulating crimson spine & dark tendrils!
        if clip_name == "Idle":
            set_pose(pb, "Head", loc=(0, 0, s * 0.05 * h), rx=s * 8.0, ry=c * 12.0)
            set_pose(pb, "SpineTail1", rx=10.0 + s * 14.0, rz=c * 10.0)
            set_pose(pb, "SpineTail2", rx=14.0 + c * 18.0, rz=s * 14.0)
            set_pose(pb, "Tendril.L",  ry=s * 18.0, rz=c * 14.0)
            set_pose(pb, "Tendril.R",  ry=-s * 18.0, rz=-c * 14.0)
        elif clip_name in ("Walk", "Run"):
            lean = 22.0 if clip_name == "Run" else 12.0
            set_pose(pb, "Head", loc=(0, 0, s * 0.07 * h), rx=lean, ry=c * 8.0)
            set_pose(pb, "SpineTail1", rx=lean + 12.0 + s * 18.0, rz=c * 12.0)
            set_pose(pb, "SpineTail2", rx=lean + 18.0 + c * 24.0, rz=s * 16.0)
            set_pose(pb, "Tendril.L",  ry=22.0 + s * 22.0, rz=-14.0)
            set_pose(pb, "Tendril.R",  ry=-22.0 - s * 22.0, rz=14.0)
        elif clip_name == "Jump":
            air = math.sin(t * math.pi)
            set_pose(pb, "Head", loc=(0, 0, air * 0.14 * h), rx=-18.0 * air)
            set_pose(pb, "SpineTail1", rx=32.0 * air)
            set_pose(pb, "SpineTail2", rx=42.0 * air)
            set_pose(pb, "Tendril.L",  rz=32.0 * air)
            set_pose(pb, "Tendril.R",  rz=-32.0 * air)
        elif clip_name == "Attack":
            snap = math.sin(t * math.pi)
            set_pose(pb, "Head", loc=(0, -snap * 0.15 * h, 0), rx=26.0 * snap)
            set_pose(pb, "SpineTail1", rx=36.0 * snap)
            set_pose(pb, "Tendril.L",  ry=-35.0 * snap, rz=24.0 * snap)
            set_pose(pb, "Tendril.R",  ry=35.0 * snap, rz=-24.0 * snap)
        elif clip_name == "Stagger":
            set_pose(pb, "Head", rx=-28.0 + s * 14.0, ry=c * 24.0, rz=s * 18.0)
            set_pose(pb, "SpineTail1", rx=-16.0 + c * 20.0)
            set_pose(pb, "Tendril.L",  rz=-26.0 + s * 18.0)
            set_pose(pb, "Tendril.R",  rz=26.0 - s * 18.0)


CLIPS = [
    ("Idle",    32),
    ("Walk",    24),
    ("Run",     18),
    ("Jump",    20),
    ("Attack",  20),
    ("Stagger", 24),
]


def bake_six_nla_clips(arm_obj, archetype, h):
    """Create 6 distinct Actions pushed onto separate NLA tracks so glTF exports all 6 clips cleanly."""
    scene = bpy.context.scene
    scene.render.fps = 24
    arm_obj.animation_data_create()

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')
    pb = {b.name: b for b in arm_obj.pose.bones}

    for clip_name, nframes in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act
        # Sample every 2 frames + closing loop frame for smooth curves & compact GLB size
        sample_frames = list(range(1, nframes + 1, 2))
        if sample_frames[-1] != nframes + 1:
            sample_frames.append(nframes + 1)

        for f in sample_frames:
            scene.frame_set(f)
            t = (f - 1) / float(nframes)
            pose_clip(pb, archetype, clip_name, t, h)
            for b in pb.values():
                b.keyframe_insert("location", frame=f)
                b.keyframe_insert("rotation_euler", frame=f)

        # Push action onto its own muted NLA track so Blender glTF exporter exports EVERY clip independently!
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, 1, act)
        strip.action_frame_start = 1
        strip.action_frame_end = nframes + 1
        track.mute = False

    arm_obj.animation_data.action = None
    bpy.ops.object.mode_set(mode='OBJECT')
    scene.frame_set(1)


def rerig_one(fname, archetype, hip_frac, chest_frac, neck_frac, has_right_weapon, target_tris):
    glb_path = os.path.join(MODELS_DIR, fname)
    if not os.path.exists(glb_path):
        print(f"[SKIP] Missing {glb_path}")
        return

    obj = clean_import_character_mesh(glb_path, target_tris)
    m = measure_character(obj, hip_frac, chest_frac, neck_frac, archetype, has_right_weapon)
    arm_obj, bone_segs = build_skeleton(obj, os.path.splitext(fname)[0], archetype, m)
    w_mode = bind_and_refine_weights(obj, arm_obj, bone_segs, archetype, m)
    bake_six_nla_clips(arm_obj, archetype, m["h"])

    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        use_selection=True,
        export_format='GLB',
        export_yup=True,
        export_animations=True,
        export_animation_mode='NLA_TRACKS',
        export_nla_strips=True,
        export_skins=True,
        export_materials='EXPORT',
        export_image_format='JPEG',
        export_jpeg_quality=88,
    )
    kb = os.path.getsize(glb_path) / 1024.0
    print(f"[PRO-RIG] {fname:26s} | {archetype:16s} | bones={len(arm_obj.data.bones):2d} | tris={len(obj.data.polygons):5d} | {w_mode:22s} | {kb:6.1f} KB")


def render_pose_qa_sheet():
    """Render visual QA sheet showing Run, Jump, Attack & Stagger poses across representative rigged models!"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    world = bpy.data.worlds.new("W"); scene.world = world; world.use_nodes = True
    world.node_tree.nodes.get("Background").inputs[0].default_value = (0.06, 0.07, 0.10, 1.0)
    world.node_tree.nodes.get("Background").inputs[1].default_value = 1.2

    # 4 rows (Si Pitung, Sang Kala, Gatotkaca, Genderuwo) x 4 poses (Run, Jump, Attack, Stagger)
    models = [
        ("chr_si_pitung.glb", 1.92),
        ("boss_gatotkaca_korup.glb", 3.35),
        ("chr_genderuwo.glb", 2.65),
        ("chr_pocong_berserk.glb", 2.25),
    ]
    poses = [("Run", 5), ("Jump", 10), ("Attack", 12), ("Stagger", 8)]

    for r_idx, (fname, nominal_h) in enumerate(models):
        path = os.path.join(MODELS_DIR, fname)
        for c_idx, (clip, frame) in enumerate(poses):
            before = set(bpy.data.objects)
            bpy.ops.import_scene.gltf(filepath=path)
            added = [o for o in bpy.data.objects if o not in before]
            arm = next((o for o in added if o.type == 'ARMATURE'), None)
            if arm and arm.animation_data:
                # Find matching action or NLA track
                act = next((t.strips[0].action for t in arm.animation_data.nla_tracks if t.name == clip and t.strips), None)
                if act is None:
                    act = next((a for a in bpy.data.actions if clip in a.name), None)
                if act:
                    for tr in list(arm.animation_data.nla_tracks):
                        tr.mute = True
                    arm.animation_data.action = act
                    scene.frame_set(frame)
                    bpy.context.view_layer.update()
            sc = 1.85 / nominal_h
            gx = (c_idx - 1.5) * 2.55
            gz = (1.5 - r_idx) * 2.15
            for root in [o for o in added if o.parent is None and not o.name.startswith("Icosphere")]:
                root.scale = (sc, sc, sc)
                root.location = (gx, 0.0, gz - 0.90)
                # Slightly turn 28 deg 3/4 so we clearly see knee bend, arm swing & weapon thrust!
                root.rotation_mode = 'XYZ'
                root.rotation_euler = (0.0, 0.0, math.radians(-28.0))

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = 16.5
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (0.0, -10.0, 0.0)
    cam.rotation_euler = (math.radians(90), 0, 0)
    scene.camera = cam

    for name, loc, e, col in [
        ("Key",  ( 6, -8, 6), 3600, (1.0, 0.95, 0.88)),
        ("Fill", (-6, -6, 3), 1800, (0.55, 0.85, 1.0)),
    ]:
        ld = bpy.data.lights.new(name, type='AREA'); ld.energy = e; ld.size = 6.0; ld.color = col
        lo = bpy.data.objects.new(name, ld); scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0,0,0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = QA_SHEET_PATH
    bpy.ops.render.render(write_still=True)
    print(f"[QA-POSES] Saved multi-pose rig inspection -> {QA_SHEET_PATH}")


if __name__ == "__main__":
    print("=== UPGRADING ALL 13 CHARACTER MODELS TO PRO MULTI-BONE 6-CLIP RIGS ===")
    for spec in CHARACTER_SPECS:
        rerig_one(*spec)
    render_pose_qa_sheet()
    print("=== ALL 13 CHARACTERS RE-RIGGED WITH 6 ANIMATION CLIPS ===")
