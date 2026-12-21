"""
AIM_LOCK — Precision Tactical Training Bot Generator v2 (Blender 5.3.1)
Faithfully matched to the user's two reference images:
  - Faceted armored head with flat front plate, ear ports, glowing cyan triangular visor eye
  - Flat-front hexagonal/pentagon shield chestplate (NO radial pyramid vertex!) + cyan collar slit
  - Solid dark mechanical waist & abdomen core (ZERO floating gap!) + bronze hydraulic pistons
  - Beveled trapezoidal shoulder pauldrons, articulated forearms & curled robotic hands
  - Mechanical thigh armor, dual-drum knee joints, angular shins, grounded wide armored feet
Exact standardized dimensions:
  - Standing: crown strictly 1.800 m, feet flat at Z = 0.000 m, facing -Y (-> Unity +Z)
  - Crouching: exact inverse-kinematic knee/hip drop -> crown ~1.400 m (77.6%), feet flat at Z = 0.000 m
  - Rigid articulated hierarchy (Hips -> Spine -> Chest -> Neck -> Head, L/R Arms, L/R Legs)
Outputs:
  - BlenderSource/AimLock_TrainingBot.blend
  - Assets/_Project/Models/Bots/AimLock_TrainingBot.glb
  - Multi-angle + crouch verification renders
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler

REPO_ROOT = r"c:\Users\suchi\Downloads\AIM_LOCK"
BLEND_OUT = os.path.join(REPO_ROOT, "BlenderSource", "AimLock_TrainingBot.blend")
GLB_OUT = os.path.join(REPO_ROOT, "Assets", "_Project", "Models", "Bots", "AimLock_TrainingBot.glb")
RENDER_DIR = r"C:\Users\suchi\.gemini\antigravity\brain\e9bc0a9c-38f6-422f-ac45-dd70bcd06cf5\scratch\bot_renders"

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(os.path.dirname(GLB_OUT), exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)

L_THIGH = 0.405
L_SHIN = 0.385
HIP_Z_STAND = 0.905  # Foot pivot at 0.115 + 0.385 + 0.405 = 0.905


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, base_color, metallic=0.35, roughness=0.45, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_empty(name, loc=(0, 0, 0), parent=None):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = 'PLAIN_AXES'
    emp.empty_display_size = 0.05
    bpy.context.scene.collection.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    emp.location = Vector(loc)
    return emp


def finalize_mesh(name, bm, mat, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), smooth=False, bevel_width=0.0):
    if bevel_width > 0.0 and len(bm.edges) > 0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=bevel_width,
            segments=1,
            affect='EDGES',
            clamp_overlap=True,
        )
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = smooth

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat is not None:
        obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    obj.location = Vector(loc)
    obj.rotation_euler = Euler(rot, 'XYZ')
    return obj


def add_box(name, size, mat, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.005, taper_top=1.0, taper_bot=1.0, taper_y_top=1.0, taper_y_bot=1.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        fx = taper_top if v.co.z > 0 else taper_bot
        fy = taper_y_top if v.co.z > 0 else taper_y_bot
        v.co.x *= sx * fx
        v.co.y *= sy * fy
        v.co.z *= sz
    return finalize_mesh(name, bm, mat, parent, loc, rot, smooth=False, bevel_width=bevel)


def add_cyl(name, radius, depth, segments, mat, parent=None, loc=(0, 0, 0), rot=(0, 0, 0), smooth=True, bevel=0.002):
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius,
        radius2=radius,
        depth=depth,
    )
    return finalize_mesh(name, bm, mat, parent, loc, rot, smooth=smooth, bevel_width=bevel)


def build_head_mesh(name, mat, parent, loc=(0, 0, 0)):
    """Cylindrical faceted helmet with domed crown at local +0.235 (world Z = 1.800m exact!)."""
    bm = bmesh.new()
    rings_spec = [
        (-0.015, 0.064, 0.068, -0.004),
        (0.008,  0.082, 0.088, -0.002),
        (0.045,  0.092, 0.098,  0.000),
        (0.155,  0.092, 0.098,  0.000),
        (0.195,  0.088, 0.094,  0.002),
        (0.220,  0.070, 0.076,  0.004),
        (0.235,  0.042, 0.045,  0.004),
    ]
    segs = 14
    ring_verts = []
    for z, rx, ry, yshift in rings_spec:
        rv = []
        for i in range(segs):
            a = (2.0 * math.pi * i) / segs + (math.pi / segs)
            x = math.cos(a) * rx
            y = math.sin(a) * ry + yshift
            if y < -0.076:
                y = -0.076 + (y + 0.076) * 0.20
            rv.append(bm.verts.new((x, y, z)))
        ring_verts.append(rv)

    for r in range(len(ring_verts) - 1):
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((ring_verts[r][i], ring_verts[r][ni], ring_verts[r + 1][ni], ring_verts[r + 1][i]))

    bm.faces.new(list(reversed(ring_verts[0])))
    bm.faces.new(ring_verts[-1])
    return finalize_mesh(name, bm, mat, parent, loc, smooth=False, bevel_width=0.002)


def build_chestplate(name, mat, parent, loc=(0, 0, 0)):
    """
    Signature crisp shield-shaped chestplate matching reference images 1 & 2:
    clean FLAT front angular face (no radial pyramid cone!) with sharp beveled outer armor flanks.
    """
    bm = bmesh.new()
    # Flat-faced hexagon shield front (facing -Y at y = -0.156)
    front_face = [
        (-0.082, -0.146,  0.142),  # 0: top-left
        ( 0.082, -0.146,  0.142),  # 1: top-right
        ( 0.130, -0.146,  0.015),  # 2: mid-right widest
        ( 0.088, -0.146, -0.118),  # 3: low-right
        ( 0.000, -0.146, -0.142),  # 4: bottom point
        (-0.088, -0.146, -0.118),  # 5: low-left
        (-0.130, -0.146,  0.015),  # 6: mid-left widest
    ]
    # Outer flared armor bevel ring (sweeps wider & slightly back)
    outer_ring = [
        (-0.118, -0.095,  0.170),
        ( 0.118, -0.095,  0.170),
        ( 0.180, -0.072,  0.012),
        ( 0.125, -0.085, -0.135),
        ( 0.000, -0.096, -0.160),
        (-0.125, -0.085, -0.135),
        (-0.180, -0.072,  0.012),
    ]
    # Rear collar anchoring into chest core
    back_ring = [
        (-0.125,  0.025,  0.175),
        ( 0.125,  0.025,  0.175),
        ( 0.170,  0.030,  0.012),
        ( 0.115,  0.022, -0.125),
        ( 0.000,  0.020, -0.145),
        (-0.115,  0.022, -0.125),
        (-0.170,  0.030,  0.012),
    ]

    vf = [bm.verts.new(p) for p in front_face]
    vo = [bm.verts.new(p) for p in outer_ring]
    vb = [bm.verts.new(p) for p in back_ring]

    # Single crisp FLAT front shield face!
    bm.faces.new(list(reversed(vf)))
    n = len(vf)
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((vf[i], vf[ni], vo[ni], vo[i]))
        bm.faces.new((vo[i], vo[ni], vb[ni], vb[i]))
    bm.faces.new(vb)

    return finalize_mesh(name, bm, mat, parent, loc, smooth=False, bevel_width=0.003)


def build_triangular_eye(name, mat, parent, loc, scale_xy=1.0):
    """Downward-pointing triangular visor eye matching reference image 1."""
    bm = bmesh.new()
    s = scale_xy
    outer = [
        bm.verts.new((-0.044 * s, 0.000,  0.032 * s)),
        bm.verts.new(( 0.044 * s, 0.000,  0.032 * s)),
        bm.verts.new(( 0.000,     0.000, -0.044 * s)),
    ]
    inner = [
        bm.verts.new((-0.040 * s, -0.009,  0.029 * s)),
        bm.verts.new(( 0.040 * s, -0.009,  0.029 * s)),
        bm.verts.new(( 0.000,     -0.009, -0.039 * s)),
    ]
    bm.faces.new(inner)
    for i in range(3):
        ni = (i + 1) % 3
        bm.faces.new((outer[i], outer[ni], inner[ni], inner[i]))
    return finalize_mesh(name, bm, mat, parent, loc, smooth=False, bevel_width=0.0)


def build_hand(tag, side, mat_armor, mat_dark, mat_joint, parent, wrist_loc):
    """Compact mechanical palm + 4 curled fingers + opposing thumb."""
    hand_root = create_empty(f"Hand_{tag}", wrist_loc, parent)
    add_cyl(f"WristDrum_{tag}", 0.027, 0.042, 10, mat_joint, hand_root, (0, 0, -0.008), rot=(0, math.pi / 2, 0))
    add_box(f"Palm_{tag}", (0.036, 0.082, 0.080), mat_armor, hand_root, (side * 0.004, -0.004, -0.056), bevel=0.005, taper_bot=0.86)

    for i, fy in enumerate((-0.028, -0.009, 0.009, 0.028)):
        seg = 0.042 - abs(i - 1.5) * 0.004
        add_box(
            f"FingerA_{tag}_{i}", (0.014, 0.014, seg), mat_dark, hand_root,
            (side * 0.002, fy, -0.106), rot=(0, -side * 0.24, 0), bevel=0.002
        )
        add_box(
            f"FingerB_{tag}_{i}", (0.012, 0.012, seg * 0.85), mat_armor, hand_root,
            (-side * 0.016, fy, -0.138), rot=(0, -side * 0.78, 0), bevel=0.002
        )

    add_box(f"ThumbA_{tag}", (0.016, 0.018, 0.040), mat_dark, hand_root, (-side * 0.014, -0.042, -0.072), rot=(0.35, -side * 0.45, 0), bevel=0.002)
    add_box(f"ThumbB_{tag}", (0.013, 0.014, 0.032), mat_armor, hand_root, (-side * 0.030, -0.052, -0.098), rot=(0.55, -side * 0.78, 0), bevel=0.002)
    return hand_root


def build_bot():
    # Richer tactical slate-blue palette faithful to reference image 1
    m_head_light   = make_material("Bot_HeadArmor",   (0.46, 0.51, 0.58), metallic=0.28, roughness=0.40)
    m_chest_front  = make_material("Bot_ChestPlate",  (0.32, 0.39, 0.47), metallic=0.34, roughness=0.42)
    m_armor_main   = make_material("Bot_ArmorSlate",  (0.18, 0.23, 0.29), metallic=0.38, roughness=0.46)
    m_frame_dark   = make_material("Bot_FrameDark",   (0.06, 0.07, 0.09), metallic=0.52, roughness=0.50)
    m_joint_bronze = make_material("Bot_JointBronze", (0.20, 0.12, 0.08), metallic=0.68, roughness=0.40)
    m_visor_dark   = make_material("Bot_VisorHousing",(0.02, 0.03, 0.05), metallic=0.45, roughness=0.20)
    m_eye_cyan     = make_material("Bot_EyeCyan",     (0.02, 0.78, 1.00), metallic=0.0, roughness=0.10,
                                   emission=(0.04, 0.85, 1.00), emission_strength=6.5)

    root = create_empty("AimLock_TrainingBot", (0, 0, 0))
    hips = create_empty("Hips", (0, 0, 0.930), root)

    # Solid Pelvis + central waist joint socket (NO gap between pelvis & abdomen!)
    add_box("Pelvis_TopPlate", (0.270, 0.150, 0.062), m_armor_main, hips, (0, 0.000, 0.042), bevel=0.006, taper_bot=0.90)
    add_box("Pelvis_Center",   (0.105, 0.145, 0.140), m_armor_main, hips, (0, -0.012, -0.022), bevel=0.008, taper_bot=0.62)
    add_cyl("Pelvis_Axle",     0.036, 0.340, 12, m_frame_dark, hips, (0, 0, -0.010), rot=(0, math.pi / 2, 0))
    add_cyl("Waist_JointCore", 0.070, 0.120, 12, m_frame_dark, hips, (0, 0.008, 0.088))

    # Spine & Abdomen (solid mechanical connection from hips Z=0.96 -> chest Z=1.24!)
    spine = create_empty("Spine", (0, 0, 0.095), hips)  # World Z = 1.025
    add_cyl("Ab_CoreColumn", 0.076, 0.280, 12, m_frame_dark, spine, (0, 0.008, 0.100))
    add_box("Ab_PlateBase",  (0.165, 0.140, 0.055), m_frame_dark, spine, (0, -0.004, 0.018), bevel=0.005, taper_bot=0.84)
    add_box("Ab_PlateLower", (0.188, 0.150, 0.056), m_armor_main, spine, (0, -0.010, 0.072), bevel=0.006, taper_bot=0.88)
    add_box("Ab_PlateMid",   (0.214, 0.162, 0.058), m_frame_dark, spine, (0, -0.014, 0.128), bevel=0.006, taper_bot=0.90)
    add_box("Ab_PlateUpper", (0.242, 0.175, 0.058), m_armor_main, spine, (0, -0.018, 0.184), bevel=0.006, taper_bot=0.92)
    for s in (-1, 1):
        add_cyl(f"WaistPiston_{s}", 0.017, 0.215, 8, m_joint_bronze, spine, (s * 0.098, 0.008, 0.095), rot=(0, s * 0.15, 0))

    # Chest (world Z = 1.240)
    chest = create_empty("Chest", (0, 0, 0.215), spine)
    add_box("Chest_Core",     (0.265, 0.195, 0.295), m_frame_dark, chest, (0, 0.012, 0.095), bevel=0.010, taper_bot=0.80)
    add_box("Chest_BackPack", (0.220, 0.088, 0.225), m_armor_main, chest, (0, 0.115, 0.112), bevel=0.012, taper_bot=0.82)
    add_box("Chest_Collar",   (0.215, 0.158, 0.044), m_armor_main, chest, (0, -0.004, 0.246), bevel=0.006, taper_top=0.80)

    # Signature flat-front hexagonal shield chestplate + crisp cyan horizontal collar slit
    build_chestplate("Chest_FrontArmor", m_chest_front, chest, loc=(0, 0.004, 0.088))
    add_box("Chest_CyanSlit", (0.094, 0.014, 0.013), m_eye_cyan, chest, (0, -0.145, 0.205), bevel=0.001)
    for s in (-1, 1):
        add_box(f"Chest_RibFin_{s}", (0.036, 0.140, 0.125), m_armor_main, chest, (s * 0.152, 0.012, 0.085), rot=(0, s * -0.18, 0), bevel=0.005)

    # Neck (world Z = 1.490)
    neck = create_empty("Neck", (0, 0, 0.250), chest)
    add_cyl("Neck_Column", 0.036, 0.115, 12, m_joint_bronze, neck, (0, 0.004, 0.045))
    for i in range(3):
        add_cyl(f"Neck_Ring_{i}", 0.048, 0.012, 12, m_frame_dark, neck, (0, 0.004, 0.018 + i * 0.025))

    # Head (world Z = 1.565 -> crown at 1.565 + 0.235 = 1.800m EXACT!)
    head = create_empty("Head", (0, 0, 0.075), neck)
    build_head_mesh("Head_Shell", m_head_light, head, loc=(0, 0, 0))
    for s in (-1, 1):
        add_cyl(f"Head_EarCap_{s}", 0.028, 0.024, 12, m_frame_dark, head, (s * 0.092, 0.002, 0.112), rot=(0, math.pi / 2, 0))
        add_cyl(f"Head_EarPin_{s}", 0.013, 0.034, 8, m_joint_bronze, head, (s * 0.094, 0.002, 0.112), rot=(0, math.pi / 2, 0))

    # Signature dark triangle visor recess + glowing cyan triangle eye + tiny center pupil
    build_triangular_eye("Head_VisorFrame", m_visor_dark, head, loc=(0, -0.078, 0.130), scale_xy=1.08)
    build_triangular_eye("Head_EyeGlow",    m_eye_cyan,   head, loc=(0, -0.083, 0.131), scale_xy=0.68)
    add_cyl("Head_EyePupil", 0.010, 0.015, 8, m_visor_dark, head, (0, -0.089, 0.135), rot=(math.pi / 2, 0, 0))

    # ---- ARMS (Left = -X, Right = +X) ----
    for s, tag in ((-1, "L"), (1, "R")):
        sh = create_empty(f"Shoulder_{tag}", (s * 0.212, 0.005, 0.185), chest)  # World Z = 1.425
        add_cyl(f"ShoulderDrum_{tag}", 0.056, 0.092, 12, m_joint_bronze, sh, (-s * 0.020, 0, 0), rot=(0, math.pi / 2, 0))
        add_box(f"ShoulderArmor_{tag}", (0.108, 0.165, 0.158), m_armor_main, sh, (s * 0.044, 0, 0.016), rot=(0, s * -0.14, 0), bevel=0.010, taper_top=0.80, taper_y_top=0.85)

        arm_group = create_empty(f"UpperArmPivot_{tag}", (s * 0.055, 0, -0.032), sh)
        arm_group.rotation_euler = Euler((0.0, s * -0.19, 0.0), 'XYZ')
        add_box(f"UpperArm_{tag}",      (0.068, 0.074, 0.245), m_frame_dark, arm_group, (0, 0, -0.125), bevel=0.006, taper_bot=0.86)
        add_box(f"UpperArmPlate_{tag}", (0.078, 0.064, 0.155), m_armor_main, arm_group, (s * 0.006, -0.008, -0.105), bevel=0.005, taper_bot=0.84)

        elbow = create_empty(f"Elbow_{tag}", (0, 0, -0.258), arm_group)
        add_cyl(f"ElbowDrum_{tag}", 0.040, 0.076, 12, m_joint_bronze, elbow, (0, 0, 0), rot=(0, math.pi / 2, 0))
        add_box(f"ElbowCap_{tag}",  (0.058, 0.072, 0.054), m_armor_main, elbow, (s * 0.004, 0.012, 0.0), bevel=0.005)

        add_box(f"ForearmCore_{tag}",  (0.060, 0.066, 0.252), m_frame_dark, elbow, (0, 0, -0.128), bevel=0.005, taper_bot=0.82)
        add_box(f"ForearmPlate_{tag}", (0.076, 0.076, 0.180), m_armor_main, elbow, (s * 0.004, -0.006, -0.114), bevel=0.007, taper_bot=0.78)

        build_hand(tag, s, m_armor_main, m_frame_dark, m_joint_bronze, elbow, (0, 0, -0.264))

    # ---- LEGS (Left = -X, Right = +X) ----
    for s, tag in ((-1, "L"), (1, "R")):
        hip_j = create_empty(f"Thigh_{tag}", (s * 0.125, 0.0, -0.025), hips)  # World Z = 0.905
        add_cyl(f"HipDrum_{tag}", 0.058, 0.074, 12, m_joint_bronze, hip_j, (-s * 0.018, 0, 0), rot=(0, math.pi / 2, 0))
        add_box(f"HipCap_{tag}",  (0.094, 0.140, 0.116), m_armor_main, hip_j, (s * 0.012, 0, -0.018), bevel=0.008, taper_bot=0.90)

        add_box(f"ThighFrame_{tag}",      (0.088, 0.104, 0.390), m_frame_dark,  hip_j, (0, 0.006, -0.200), bevel=0.006, taper_bot=0.78)
        add_box(f"ThighArmorFront_{tag}", (0.104, 0.090, 0.315), m_armor_main,  hip_j, (s * 0.006, -0.022, -0.195), bevel=0.009, taper_bot=0.80)
        add_box(f"ThighSideRail_{tag}",   (0.026, 0.108, 0.285), m_chest_front, hip_j, (s * 0.052, 0.0, -0.195), bevel=0.004, taper_bot=0.82)

        knee = create_empty(f"Knee_{tag}", (0, 0, -L_THIGH), hip_j)  # World Z = 0.500
        add_cyl(f"KneeDrum_{tag}",  0.048, 0.098, 12, m_joint_bronze, knee, (0, 0, 0), rot=(0, math.pi / 2, 0))
        add_box(f"KneeGuard_{tag}", (0.086, 0.068, 0.086), m_armor_main, knee, (0, -0.038, 0.010), bevel=0.008, taper_bot=0.78)

        add_box(f"ShinFrame_{tag}", (0.068, 0.088, 0.390), m_frame_dark, knee, (0, 0.008, -0.192), bevel=0.005, taper_bot=0.76)
        add_box(f"ShinPlate_{tag}", (0.086, 0.072, 0.320), m_armor_main, knee, (0, -0.022, -0.188), bevel=0.008, taper_bot=0.74)

        foot = create_empty(f"Foot_{tag}", (0, 0, -L_SHIN), knee)  # World Z = 0.115
        add_cyl(f"AnkleDrum_{tag}",  0.036, 0.084, 10, m_joint_bronze, foot, (0, 0, 0), rot=(0, math.pi / 2, 0))
        add_box(f"FootCore_{tag}",   (0.094, 0.240, 0.082), m_frame_dark,  foot, (0, -0.044, -0.074), bevel=0.008, taper_top=0.88)
        add_box(f"FootSole_{tag}",   (0.106, 0.268, 0.030), m_armor_main,  foot, (0, -0.050, -0.100), bevel=0.004)
        add_box(f"FootToeCap_{tag}", (0.098, 0.088, 0.054), m_chest_front, foot, (0, -0.130, -0.076), bevel=0.006, taper_top=0.82)

    return root, {
        "hips": hips, "spine": spine, "chest": chest, "head": head,
        "shL": bpy.data.objects["Shoulder_L"], "shR": bpy.data.objects["Shoulder_R"],
        "elL": bpy.data.objects["Elbow_L"],    "elR": bpy.data.objects["Elbow_R"],
        "thL": bpy.data.objects["Thigh_L"],    "thR": bpy.data.objects["Thigh_R"],
        "knL": bpy.data.objects["Knee_L"],     "knR": bpy.data.objects["Knee_R"],
        "ftL": bpy.data.objects["Foot_L"],     "ftR": bpy.data.objects["Foot_R"],
    }


def apply_crouch_pose(joints, c):
    """
    Exact inverse-kinematic crouch keeping foot soles strictly flat at Z = 0.000
    and dropping crown strictly from 1.800 m -> ~1.400 m (77.6% height).
    """
    th_deg = 70.0 * c
    kn_deg = -114.0 * c
    ft_deg = -(th_deg + kn_deg)  # Counter-rotate ankle so foot stays flat on Z=0!

    th_rad = math.radians(th_deg)
    kn_rad = math.radians(th_deg + kn_deg)
    hip_z = 0.115 + L_THIGH * math.cos(th_rad) + L_SHIN * math.cos(kn_rad)
    # Wait hips origin is +0.025 above Thigh pivot:
    joints["hips"].location.z = hip_z + 0.025

    joints["thL"].rotation_euler = Euler((th_rad, 0, 0), 'XYZ')
    joints["thR"].rotation_euler = Euler((th_rad, 0, 0), 'XYZ')
    joints["knL"].rotation_euler = Euler((math.radians(kn_deg), 0, 0), 'XYZ')
    joints["knR"].rotation_euler = Euler((math.radians(kn_deg), 0, 0), 'XYZ')
    joints["ftL"].rotation_euler = Euler((math.radians(ft_deg), 0, 0), 'XYZ')
    joints["ftR"].rotation_euler = Euler((math.radians(ft_deg), 0, 0), 'XYZ')

    # Slight tactical forward torso lean + level head (like ref image 2 left bot!)
    joints["spine"].rotation_euler = Euler((math.radians(-16 * c), 0, 0), 'XYZ')
    joints["chest"].rotation_euler = Euler((math.radians(-6 * c), 0, 0), 'XYZ')
    joints["head"].rotation_euler  = Euler((math.radians(22 * c), 0, 0), 'XYZ')

    # Arms raised in tactical ready stance (hands angled forward-inward)
    joints["shL"].rotation_euler = Euler((math.radians(46 * c), 0, math.radians(-12 * c)), 'XYZ')
    joints["shR"].rotation_euler = Euler((math.radians(46 * c), 0, math.radians(12 * c)), 'XYZ')
    joints["elL"].rotation_euler = Euler((math.radians(74 * c), 0, 0), 'XYZ')
    joints["elR"].rotation_euler = Euler((math.radians(74 * c), 0, 0), 'XYZ')


def measure_world_bounds():
    bpy.context.view_layer.update()
    xs, ys, zs = [], [], []
    for obj in bpy.data.objects:
        if obj.type != 'MESH' or obj.name == "PreviewGround":
            continue
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            xs.append(wc.x); ys.append(wc.y); zs.append(wc.z)
    return (min(xs), max(xs)), (min(ys), max(ys)), (min(zs), max(zs))


def setup_studio_render():
    scene = bpy.context.scene
    available = [e.identifier for e in scene.render.bl_rna.properties["engine"].enum_items]
    if "BLENDER_EEVEE" in available:
        scene.render.engine = "BLENDER_EEVEE"
    elif "BLENDER_EEVEE_NEXT" in available:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    else:
        scene.render.engine = "CYCLES"
        scene.cycles.samples = 24

    scene.render.resolution_x = 640
    scene.render.resolution_y = 780
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.06, 0.07, 0.09, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    for name, loc, energy, color in [
        ("KeyLight",  (2.4, -3.2, 3.0), 150.0, (1.0, 0.98, 0.95)),
        ("FillLight", (-2.6, -2.2, 1.8), 75.0, (0.76, 0.88, 1.0)),
        ("RimLight",  (0.0, 2.8, 2.4),  135.0, (0.55, 0.88, 1.0)),
    ]:
        ldata = bpy.data.lights.new(name=name, type='AREA')
        ldata.energy = energy
        ldata.color = color
        ldata.size = 1.8
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        lobj.rotation_euler = (Vector((0, 0, 0.95)) - lobj.location).to_track_quat('-Z', 'Y').to_euler()

    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=4, y_segments=4, size=2.0)
    gmat = make_material("GroundRef", (0.11, 0.12, 0.15), metallic=0.0, roughness=0.88)
    finalize_mesh("PreviewGround", bm, gmat, loc=(0, 0, 0))


def render_from(cam_loc, target_loc, out_path, lens=55.0):
    scene = bpy.context.scene
    cam = scene.camera
    if cam is None:
        cdata = bpy.data.cameras.new("PreviewCam")
        cam = bpy.data.objects.new("PreviewCam", cdata)
        scene.collection.objects.link(cam)
        scene.camera = cam
    cam.data.lens = lens
    cam.location = Vector(cam_loc)
    cam.rotation_euler = (Vector(target_loc) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    root, joints = build_bot()

    bx, by, bz = measure_world_bounds()
    print(f"[BOT STAND] width={bx[1]-bx[0]:.3f}m  Z=({bz[0]:.3f}, {bz[1]:.3f})  height={bz[1]-bz[0]:.3f}m")

    # Export clean standing bot to .glb (no ground/lights!)
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for child in root.children_recursive:
        child.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=GLB_OUT,
        export_format='GLB',
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_materials='EXPORT',
    )
    print(f"[EXPORT] Saved GLB -> {GLB_OUT}")

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[SAVE] Saved BLEND -> {BLEND_OUT}")

    setup_studio_render()
    render_from((0.0, -3.55, 0.92), (0.0, 0.0, 0.92), os.path.join(RENDER_DIR, "bot_v2_front.png"))
    render_from((2.05, -2.95, 1.15), (0.0, 0.0, 0.92), os.path.join(RENDER_DIR, "bot_v2_3q.png"))

    apply_crouch_pose(joints, 1.0)
    cx, cy, cz = measure_world_bounds()
    print(f"[BOT CROUCH] Z=({cz[0]:.3f}, {cz[1]:.3f})  height={cz[1]-cz[0]:.3f}m  (target ~1.400m)")
    render_from((1.95, -2.95, 0.95), (0.0, 0.0, 0.72), os.path.join(RENDER_DIR, "bot_v2_crouch.png"))


if __name__ == "__main__":
    main()
