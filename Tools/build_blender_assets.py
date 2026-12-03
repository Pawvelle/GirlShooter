#!/usr/bin/env python3
"""Headless Blender 5.3 asset builder for GirlShooter AAA anime overhaul."""

import math
import os
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHINO_VRM = os.path.join(ROOT, "Assets", "Characters", "Shino", "Shino.vrm")
VESPER_GLB = os.path.join(ROOT, "Assets", "Characters", "Vesper", "VesperOutfit.glb")
WEAPONS_DIR = os.path.join(ROOT, "Assets", "Env", "Harbor", "Weapons")
MESHES_DIR = os.path.join(ROOT, "Assets", "Env", "Harbor", "Meshes")

os.makedirs(os.path.dirname(VESPER_GLB), exist_ok=True)
os.makedirs(WEAPONS_DIR, exist_ok=True)
os.makedirs(MESHES_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, metallic=0.0, roughness=0.5, emission=None, emission_strength=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_color
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission is not None:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = emission
                bsdf.inputs["Emission Strength"].default_value = emission_strength
            elif "Emission" in bsdf.inputs:
                bsdf.inputs["Emission"].default_value = emission
    return mat


def set_smooth(obj, angle_deg=38.0):
    if obj.type != "MESH":
        return
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.shade_smooth()


def auto_uv(obj):
    if obj.type != "MESH" or len(obj.data.polygons) == 0:
        return
    if not obj.data.uv_layers:
        obj.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")


def add_bevel(obj, width=0.004, segments=2):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(32.0)
    return mod


def apply_all_modifiers(obj):
    bpy.context.view_layer.objects.active = obj
    for mod in list(obj.modifiers):
        if mod.type == "ARMATURE":
            continue
        try:
            bpy.ops.object.modifier_apply(modifier=mod.name)
        except Exception:
            pass


def add_box(name, center, size, mat, rot=(0, 0, 0), bevel=0.003, segments=2):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if mat:
        obj.data.materials.append(mat)
    if bevel > 0:
        add_bevel(obj, bevel, segments)
        apply_all_modifiers(obj)
    set_smooth(obj)
    return obj


def add_cyl(name, center, radius, depth, mat, rot=(0, 0, 0), verts=24, bevel=0.002, end_fill_type="NGON", solidify=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=center, rotation=rot,
                                        end_fill_type=end_fill_type)
    obj = bpy.context.active_object
    obj.name = name
    if mat:
        obj.data.materials.append(mat)
    if solidify > 0:
        sol = obj.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = solidify
        sol.offset = 1.0
        apply_all_modifiers(obj)
    if bevel > 0 and end_fill_type != "NOTHING":
        add_bevel(obj, bevel, 2)
        apply_all_modifiers(obj)
    set_smooth(obj)
    return obj


def cylindrical_uv(obj, z_scale=1.4):
    if obj.type != "MESH" or len(obj.data.polygons) == 0:
        return
    if not obj.data.uv_layers:
        obj.data.uv_layers.new(name="UVMap")
    uv_layer = obj.data.uv_layers.active.data
    verts = obj.data.vertices
    for poly in obj.data.polygons:
        angles = []
        for li in poly.loop_indices:
            co = verts[obj.data.loops[li].vertex_index].co
            ang = math.atan2(co.y, co.x) / (2.0 * math.pi) + 0.5
            angles.append(ang)
        # Prevent seam wrap stretching across 0/1 boundary
        span = max(angles) - min(angles)
        for li, ang in zip(poly.loop_indices, angles):
            co = verts[obj.data.loops[li].vertex_index].co
            u = ang + 1.0 if (span > 0.5 and ang < 0.5) else ang
            uv_layer[li].uv = (u, co.z * z_scale)


def planar_uv(obj, scale_x=2.0, scale_z=1.4):
    if obj.type != "MESH" or len(obj.data.polygons) == 0:
        return
    if not obj.data.uv_layers:
        obj.data.uv_layers.new(name="UVMap")
    uv_layer = obj.data.uv_layers.active.data
    verts = obj.data.vertices
    for poly in obj.data.polygons:
        for li in poly.loop_indices:
            co = verts[obj.data.loops[li].vertex_index].co
            uv_layer[li].uv = (co.x * scale_x + 0.5, co.z * scale_z)


def join_objects(objs, name, skip_uv_mats=None, run_auto_uv=True):
    objs = [o for o in objs if o is not None]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.active_object
    res.name = name
    if skip_uv_mats:
        # Preserve planar 0..1 UVs on display quads; smart-project only non-display faces
        if not res.data.uv_layers:
            res.data.uv_layers.new(name="UVMap")
        skip_idxs = {i for i, m in enumerate(res.data.materials) if m and m.name in skip_uv_mats}
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="DESELECT")
        bpy.ops.object.mode_set(mode="OBJECT")
        for poly in res.data.polygons:
            poly.select = poly.material_index not in skip_idxs
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.01)
        bpy.ops.object.mode_set(mode="OBJECT")
    elif run_auto_uv:
        auto_uv(res)
    set_smooth(res)
    return res


def loft_rings(name, rings, mat, closed_loop=True, cap_ends=False, material_per_ring=None, materials=None):
    """Build a smooth quad mesh from a list of rings; each ring is a list of Vector."""
    mesh = bpy.data.meshes.new(name + "_mesh")
    bm = bmesh.new()
    n_rings = len(rings)
    n_pts = len(rings[0])
    verts = [[bm.verts.new(p) for p in ring] for ring in rings]
    for r in range(n_rings - 1):
        count = n_pts if closed_loop else n_pts - 1
        for i in range(count):
            ni = (i + 1) % n_pts
            f = bm.faces.new((verts[r][i], verts[r][ni], verts[r + 1][ni], verts[r + 1][i]))
            if material_per_ring is not None:
                f.material_index = material_per_ring[r]
    if cap_ends and closed_loop:
        bm.faces.new(list(reversed(verts[0])))
        bm.faces.new(verts[-1])
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if materials:
        for m in materials:
            obj.data.materials.append(m)
    elif mat:
        obj.data.materials.append(mat)
    auto_uv(obj)
    set_smooth(obj)
    return obj


# ==============================================================================
# PART A: VESPER ONEE-SAN TACTICAL TECHWEAR OUTFIT (SKINNED TO SHINO ARMATURE)
# ==============================================================================
def extract_skin_reference(body_obj):
    """Duplicate Body mesh keeping ONLY slot 0 (pure skin polygons)."""
    bpy.ops.object.select_all(action="DESELECT")
    body_obj.select_set(True)
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.object.duplicate()
    skin = bpy.context.active_object
    skin.name = "SkinRef"

    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(skin.data)
    to_del = [f for f in bm.faces if f.material_index != 0]
    bmesh.ops.delete(bm, geom=to_del, context="FACES")
    bmesh.update_edit_mesh(skin.data)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Clean orphan materials & keep clean vertices
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.object.mode_set(mode="OBJECT")
    return skin


def extract_shell_from_skin(skin_obj, name, keep_face_fn, offset, mat, solidify=0.003,
                            subdiv=1, smooth_iters=3, hem_height=None):
    """Duplicate faces from SkinRef matching keep_face_fn(center), inflate outward, solidify, subdivide."""
    bpy.ops.object.select_all(action="DESELECT")
    skin_obj.select_set(True)
    bpy.context.view_layer.objects.active = skin_obj
    bpy.ops.object.duplicate()
    obj = bpy.context.active_object
    obj.name = name

    # Clear modifiers before editing
    obj.modifiers.clear()
    obj.data.materials.clear()
    obj.data.materials.append(mat)

    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(obj.data)
    to_del = [f for f in bm.faces if not keep_face_fn(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=to_del, context="FACES")
    if hem_height is not None:
        bmesh.ops.bisect_plane(
            bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces),
            dist=.0001, plane_co=(0, 0, hem_height), plane_no=(0, 0, 1),
            clear_inner=True, clear_outer=False)
    bmesh.update_edit_mesh(obj.data)
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.object.mode_set(mode="OBJECT")

    if len(obj.data.polygons) == 0:
        raise RuntimeError(f"Empty shell for {name}")

    for f in obj.data.polygons:
        f.material_index = 0

    # Smooth & push outward along normals cleanly
    if smooth_iters > 0:
        smod = obj.modifiers.new("Smooth", "SMOOTH")
        smod.factor = 0.45
        smod.iterations = smooth_iters
    dmod = obj.modifiers.new("Displace", "DISPLACE")
    dmod.strength = offset
    dmod.mid_level = 0.0
    if solidify > 0:
        sol = obj.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = solidify
        sol.offset = 1.0
        sol.use_rim = True
    if subdiv > 0:
        sub = obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = subdiv
        sub.render_levels = subdiv
    apply_all_modifiers(obj)
    auto_uv(obj)
    set_smooth(obj)
    return obj


def transfer_weights_and_bind(obj, skin_obj, armature_obj):
    obj.vertex_groups.clear()
    for vg in skin_obj.vertex_groups:
        obj.vertex_groups.new(name=vg.name)

    dt = obj.modifiers.new("TransferWeights", "DATA_TRANSFER")
    dt.object = skin_obj
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=dt.name)

    # Normalize and cap to 4 bone influences per vertex for Unity SkinnedMeshRenderer
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    obj.parent = armature_obj
    arm_mod = obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = armature_obj


def build_vesper_outfit():
    reset_scene()
    bpy.ops.import_scene.gltf(filepath=SHINO_VRM)

    armature = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = bpy.data.objects["Body"]
    skin = extract_skin_reference(body)

    # Materials mapped cleanly to Unity AnimeHero presets
    mat_bodysuit = make_mat("Mat_Bodysuit", (0.065, 0.082, 0.145, 1.0), metallic=0.06, roughness=0.42)
    mat_coat = make_mat("Mat_CoatOuter", (0.095, 0.125, 0.235, 1.0), metallic=0.10, roughness=0.38)
    mat_trim = make_mat("Mat_CoatTrim", (0.76, 0.80, 0.88, 1.0), metallic=0.72, roughness=0.28)
    mat_leather = make_mat("Mat_Leather", (0.045, 0.048, 0.065, 1.0), metallic=0.14, roughness=0.28)
    mat_crimson = make_mat("Mat_CrimsonAccent", (0.72, 0.10, 0.18, 1.0), metallic=0.18, roughness=0.32)

    # 1) Continuous stretch-fabric bodysuit and shorts
    def keep_bodysuit(c):
        if c.z < 0.69 or c.z > 1.395:
            return False
        if abs(c.x) > 0.155 and c.z < 1.24:
            return False
        if abs(c.x) > 0.165:
            return False
        return True

    bodysuit = extract_shell_from_skin(skin, "Vesper_Bodysuit", keep_bodysuit, 0.0081, mat_bodysuit,
                                       solidify=0.0028, subdiv=1, smooth_iters=2, hem_height=.757)
    collar_base = extract_shell_from_skin(
        skin, "CollarBase",
        lambda c: 1.354 <= c.z <= 1.388 and abs(c.x) <= 0.075,
        0.0046, mat_leather, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    collar_crimson = extract_shell_from_skin(
        skin, "CollarCrimson",
        lambda c: 1.368 <= c.z <= 1.404 and abs(c.x) <= 0.072,
        0.0056, mat_crimson, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    sternum_harness = extract_shell_from_skin(
        skin, "SternumHarness",
        lambda c: (1.235 <= c.z <= 1.345) and (abs(c.x) <= 0.032) and (c.y > 0.032),
        0.0050, mat_trim, solidify=0.0018, subdiv=1, smooth_iters=3
    )
    sternum_core = extract_shell_from_skin(
        skin, "SternumCore",
        lambda c: (1.255 <= c.z <= 1.325) and (abs(c.x) <= 0.016) and (c.y > 0.032),
        0.0064, mat_crimson, solidify=0.0016, subdiv=1, smooth_iters=3
    )
    back_piping = extract_shell_from_skin(
        skin, "BackSpinePiping",
        lambda c: (1.07 <= c.z <= 1.33) and (abs(c.x) <= 0.036) and (c.y < -0.02),
        0.0052, mat_leather, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    back_crimson = extract_shell_from_skin(
        skin, "BackSpineCrimson",
        lambda c: (1.17 <= c.z <= 1.31) and (abs(c.x) <= 0.026) and (c.y < -0.02),
        0.0068, mat_crimson, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    bodysuit_parts = [bodysuit, collar_base, collar_crimson, sternum_harness, sternum_core, back_piping, back_crimson]

    # Keep pelvis and hems on a single skinned shell. A separate tubular cuff opened a
    # skin gap as soon as the hip flexed or the thighs separated during a step.
    hem_slot = len(bodysuit.data.materials)
    bodysuit.data.materials.append(mat_leather)
    for face in bodysuit.data.polygons:
        if face.center.z < .774:
            face.material_index = hem_slot
    skin_verts = [v.co for v in skin.data.vertices]

    bodysuit = join_objects(bodysuit_parts, "Vesper_Bodysuit", run_auto_uv=False)

    # 2) Sleek Cropped Tactical Jacket + Crimson Squad Arm Bands + Clean Lofted Wrist Cuffs
    def keep_coat(c):
        in_torso = (1.035 <= c.z <= 1.360) and (abs(c.x) <= 0.185)
        if in_torso:
            if c.y > 0.012 and abs(c.x) < 0.048 and c.z < 1.31:
                return False
            return True
        in_sleeves = (1.165 <= c.z <= 1.40) and (0.145 <= abs(c.x) <= 0.405)
        return in_sleeves

    coat_core = extract_shell_from_skin(skin, "CoatCore", keep_coat, 0.0115, mat_coat,
                                        solidify=0.0036, subdiv=1, smooth_iters=5)
    arm_band_crimson = extract_shell_from_skin(
        skin, "ArmBandCrimson",
        lambda c: (1.225 <= c.z <= 1.355) and (0.205 <= abs(c.x) <= 0.275),
        0.0140, mat_crimson, solidify=0.0024, subdiv=1, smooth_iters=3
    )
    tail_peplum = extract_shell_from_skin(
        skin, "TailPeplum",
        lambda c: (0.905 <= c.z <= 1.045) and (c.y <= 0.012) and (abs(c.x) <= 0.185),
        0.0085, mat_coat, solidify=0.0030, subdiv=1, smooth_iters=4
    )
    tail_peplum_trim = extract_shell_from_skin(
        skin, "TailPeplumTrim",
        lambda c: (0.902 <= c.z <= 0.916) and (c.y <= 0.012) and (abs(c.x) <= 0.185),
        0.0094, mat_crimson, solidify=0.0022, subdiv=1, smooth_iters=3
    )
    canvas = make_mat("Mat_FieldCanvas", (.71,.66,.53,1), roughness=.81)
    # Pattern the yoke and shoulder flashes on the outer shell itself. This keeps
    # the coloured panels sewn to the sleeve throughout the animation.
    coat_core.data.materials.append(canvas)
    canvas_slot = len(coat_core.data.materials) - 1
    for face in coat_core.data.polygons:
        x, y, z = face.center
        raised_seam = 1.285 - .38 * abs(x) + .23 * y
        sleeve_flash = .31 < abs(x) < .35 and z > 1.288
        if (abs(x) < .173 and z > raised_seam) or sleeve_flash:
            face.material_index = canvas_slot

    coat_parts = [coat_core, arm_band_crimson, tail_peplum, tail_peplum_trim]

    for side in (-1, 1):
        # Separate articulated yoke and inset seam follow the same skin weights as the jacket.
        for name, low, high, offset, material in (
            ("ShoulderYoke", 0.143, 0.221, 0.016, canvas),
            ("YokeEdge", 0.168, 0.186, 0.0185, mat_trim),
        ):
            panel = extract_shell_from_skin(
                skin, f"{name}_{side}",
                lambda c: low < side * c.x < high and 1.289 < c.z < 1.328
                and c.z > 1.289 + abs(c.y) * 0.46,
                offset, material, solidify=0.0028, subdiv=1, smooth_iters=3)
            coat_parts.append(panel)
        forearm_pad = extract_shell_from_skin(
            skin, f"ForearmPad_{side}",
            lambda c: 0.321 < side * c.x < 0.393 and c.y < -0.006
            and 1.24 < c.z < 1.36 and c.z > 1.24 + (0.39 - side * c.x) * 0.31,
            0.0125, mat_leather, solidify=0.003, subdiv=1, smooth_iters=3)
        coat_parts.append(forearm_pad)

        x_levels = [0.390, 0.408, 0.424]
        n_seg = 20
        rings = []
        mats_ring = []
        for r_idx, xl in enumerate(x_levels):
            band = [co for co in skin_verts if abs(side * co.x - xl) < 0.025 and 1.15 <= co.z <= 1.40]
            cy = sum(co.y for co in band) / len(band)
            cz = sum(co.z for co in band) / len(band)
            ry = max(abs(co.y - cy) for co in band) + 0.0048
            rz = max(abs(co.z - cz) for co in band) + 0.0048
            ring = []
            for s in range(n_seg):
                ang = s * (2.0 * math.pi / n_seg)
                ring.append(Vector((side * xl, cy + math.cos(ang) * ry, cz + math.sin(ang) * rz)))
            rings.append(ring)
            if r_idx < len(x_levels) - 1:
                mats_ring.append(1 if r_idx == len(x_levels) - 2 else 0)
        cuff = loft_rings(f"WristCuff_{side}", rings, None, closed_loop=True, cap_ends=False,
                          material_per_ring=mats_ring, materials=[mat_coat, mat_trim])
        sol = cuff.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = 0.0020
        sol.offset = 1.0
        sub = cuff.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = 1
        sub.render_levels = 1
        apply_all_modifiers(cuff)
        planar_uv(cuff)
        set_smooth(cuff)
        coat_parts.append(cuff)

    # Drape a bound webbing loop across the coat. Each section samples the
    # original torso so the strap follows the garment through chest and waist.
    from mathutils.bvhtree import BVHTree
    surface = BVHTree.FromPolygons(skin_verts, [tuple(f.vertices) for f in skin.data.polygons])
    for side in (-1, 1):
        rings = []
        for row in range(25):
            t = row / 24
            z = .987 + .337 * t
            cx = -.088 + .177 * t
            corners = []
            for dx, rise in ((-.015, .002), (-.014, .006), (.014, .006), (.015, .002)):
                point, normal, _, _ = surface.ray_cast(Vector((cx+dx, side*.5, z)), Vector((0,-side,0)))
                if point is None:
                    raise ValueError("Torso surface missing under coat webbing")
                corners.append(point + normal * (.0145 + rise))
            rings.append(corners if side > 0 else corners[::-1])
        strap = loft_rings("Bound field sling", rings, None, cap_ends=True,
                           material_per_ring=[1 if i in (3,4,19) else 0 for i in range(24)],
                           materials=[mat_leather,mat_trim])
        coat_parts.append(strap)

    coat = join_objects(coat_parts, "Vesper_Coat", run_auto_uv=False)

    # 3) Sleek Utility Belt, Holster Rig, Left-Thigh Crimson Tactical Band & Knee-High Boots
    gear_parts = []
    belt = extract_shell_from_skin(
        skin, "WaistBelt",
        lambda c: (0.955 <= c.z <= 0.998) and (abs(c.x) <= 0.175),
        0.0118, mat_leather, solidify=0.0048, subdiv=1, smooth_iters=3
    )
    buckle = add_box("BeltBuckle", (0, 0.116, 0.976), (0.040, 0.012, 0.032), mat_trim, bevel=0.003)
    buckle_core = add_box("BeltBuckleCrimson", (0, 0.121, 0.976), (0.020, 0.006, 0.014), mat_crimson, bevel=0.002)
    gear_parts.extend([belt, buckle, buckle_core])

    for side in (-1, 1):
        pouch = add_box(f"HipPouch_{side}", (side * 0.092, -0.076, 0.955), (0.042, 0.016, 0.058), mat_leather,
                        rot=(math.radians(8), 0, math.radians(-side * 16)), bevel=0.007, segments=4)
        flap = add_cyl(f"PouchLatch_{side}", (side * 0.095, -0.084, 0.966), 0.007, 0.007, mat_crimson,
                       rot=(math.radians(90), 0, 0), verts=14, bevel=0.002)
        gear_parts.extend([pouch, flap])

    thigh_strap_base = extract_shell_from_skin(
        skin, "ThighStrapBase",
        lambda c: (0.625 <= c.z <= 0.692) and (c.x > 0.01),
        0.0065, mat_leather, solidify=0.0032, subdiv=1, smooth_iters=3
    )
    thigh_strap_crimson = extract_shell_from_skin(
        skin, "ThighStrapCrimson",
        lambda c: (0.640 <= c.z <= 0.680) and (c.x > 0.01),
        0.0085, mat_crimson, solidify=0.0026, subdiv=1, smooth_iters=3
    )
    holster = add_box("ThighHolster", (0.132, -0.004, 0.658), (0.022, 0.048, 0.094), mat_leather,
                      rot=(math.radians(4), math.radians(5), 0), bevel=0.008, segments=4)
    holster_clip = add_cyl("HolsterClip", (0.142, 0.002, 0.674), 0.009, 0.010, mat_crimson,
                           rot=(0, math.radians(90), 0), verts=14, bevel=0.002)
    gear_parts.extend([thigh_strap_base, thigh_strap_crimson, holster, holster_clip])

    # Sleek Knee-High Matte-Black Combat Boots + flush ankle strap hardware
    boots_shell = extract_shell_from_skin(
        skin, "BootsShell",
        lambda c: c.z <= 0.448,
        0.0050, mat_leather, solidify=0.0030, subdiv=1, smooth_iters=4
    )
    boot_cuffs = extract_shell_from_skin(
        skin, "BootsCuff",
        lambda c: 0.415 <= c.z <= 0.456,
        0.0076, mat_leather, solidify=0.0024, subdiv=1, smooth_iters=3
    )
    boot_tab = extract_shell_from_skin(
        skin, "BootsRedTab",
        lambda c: (0.418 <= c.z <= 0.456) and (abs(c.x) > 0.052) and (c.y > 0.0),
        0.0096, mat_crimson, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    boot_ankle_strap = extract_shell_from_skin(
        skin, "BootAnkleStrap",
        lambda c: (0.140 <= c.z <= 0.175) and (abs(c.x) > 0.025),
        0.0068, mat_leather, solidify=0.0020, subdiv=1, smooth_iters=3
    )
    gear_parts.extend([boots_shell, boot_cuffs, boot_tab, boot_ankle_strap])
    for side in (-1, 1):
        gear_parts.append(add_box(f"BootAnkleBuckle_{side}", (side * 0.088, -0.015, 0.158), (0.010, 0.022, 0.016),
                                  mat_trim, bevel=0.002, segments=2))

    gear_boots = join_objects(gear_parts, "Vesper_GearBoots")

    # Transfer bone weights cleanly from SkinRef to all 3 garment meshes (no bulky skirt)
    outfit_objs = [bodysuit, coat, gear_boots]
    for o in outfit_objs:
        transfer_weights_and_bind(o, skin, armature)

    # Remove Shino's original meshes & helper objects so VesperOutfit.glb contains ONLY Armature + Outfit
    for o in list(bpy.data.objects):
        if o != armature and o not in outfit_objs:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.export_scene.gltf(
        filepath=VESPER_GLB,
        export_format="GLB",
        export_yup=True,
        export_apply=False,
        export_skins=True,
        export_animations=False,
    )
    print("Exported", VESPER_GLB)


# ==============================================================================
# PART B: AAA TACTICAL ASSAULT RIFLE (HBR-30X NOCTURNE)
# ==============================================================================
def build_rifle():
    reset_scene()
    m_dark = make_mat("Gun_Graphite", (0.09, 0.11, 0.15, 1.0), metallic=0.65, roughness=0.38)
    m_steel = make_mat("Gun_Steel", (0.28, 0.33, 0.40, 1.0), metallic=0.85, roughness=0.28)
    m_ivory = make_mat("Gun_Ivory", (0.76, 0.78, 0.83, 1.0), metallic=0.15, roughness=0.32)
    m_rubber = make_mat("Gun_Rubber", (0.04, 0.043, 0.04, 1.0), roughness=0.88)
    m_gold = make_mat("Gun_GoldTrim", (0.82, 0.64, 0.38, 1.0), metallic=0.88, roughness=0.24)
    m_cyan = make_mat("Gun_NeonCyan", (0.20, 0.92, 1.0, 1.0), metallic=0.1, roughness=0.15,
                      emission=(0.25, 0.95, 1.0, 1.0), emission_strength=3.5)

    # Note: In Blender +Y is forward (maps to Unity +Z), +Z is up (maps to Unity +Y).
    parts = []
    def casing(name, sections, material):
        rings = []
        for y, half_width, base, top, chamfer in sections:
            rings.append([
                Vector((x, y, z)) for x, z in (
                    (-half_width + chamfer, base), (half_width - chamfer, base),
                    (half_width, base + chamfer), (half_width, top - chamfer),
                    (half_width - chamfer, top), (-half_width + chamfer, top),
                    (-half_width, top - chamfer), (-half_width, base + chamfer))
            ])
        mesh = loft_rings(name, rings, material, cap_ends=True)
        bm = bmesh.new()
        bm.from_mesh(mesh.data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh.data)
        bm.free()
        bevel = mesh.modifiers.new("Machined edges", "BEVEL")
        bevel.width = .0019
        bevel.segments = 2
        bevel.limit_method = "ANGLE"
        weighted = mesh.modifiers.new("Face normals", "WEIGHTED_NORMAL")
        weighted.keep_sharp = True
        apply_all_modifiers(mesh)
        parts.append(mesh)

    casing("Faceted receiver and front shroud", [
        (-.088, .018, .004, .032, .004),
        (-.067, .023, -.006, .041, .006),
        (.079, .024, -.007, .041, .007),
        (.130, .027, -.010, .045, .008),
        (.188, .027, -.024, .042, .009),
        (.320, .025, -.025, .033, .008),
        (.380, .019, -.017, .026, .006),
    ], m_ivory)
    casing("Graphite lower action", [
        (-.075, .016, -.022, .008, .004),
        (-.042, .022, -.035, .011, .004),
        (.125, .022, -.037, .01, .005),
        (.174, .018, -.021, .006, .004),
    ], m_dark)
    for side in (-1, 1):
        # Recess-coloured port liners and small fasteners serve the large bevelled silhouette.
        parts.append(add_box("Port liner", (side * .0227, .064, .017),
                             (.004, .084, .014), m_dark, bevel=.0015))
        for index in range(4):
            vy = .210 + index * .031
            parts.append(add_box("Shroud flute", (side * (.0263 - index * .00065), vy, .001),
                                 (.0034, .017, .021), m_dark,
                                 rot=(math.radians(-21), 0, 0), bevel=.0015))
        for vy in (-.051, .146, .326):
            parts.append(add_cyl("Flush pin", (side * .025, vy, .019), .0037, .003,
                                 m_steel, rot=(0, math.pi * .5, 0), verts=12, bevel=.0006))
    for i in range(5):
        vy = 0.21 + i * 0.032
        parts.append(add_box(f"Rail_{i}", (0, vy, 0.038), (0.028, 0.016, 0.008), m_steel, bevel=0.001))
    for i in range(6):
        ry = -0.03 + i * 0.032
        parts.append(add_box(f"TopRail_{i}", (0, ry, 0.047), (0.028, 0.016, 0.007), m_dark, bevel=0.001))
    # Glowing cyan side energy strips + laser module + rear holographic ammo counter
    for side in (-1, 1):
        parts.append(add_box(f"EnergyStrip_{side}", (side * .025, .285, .020), (0.004, 0.13, 0.007), m_cyan, bevel=0.001))
    parts.append(add_box("LaserBox", (0.028, 0.34, 0.010), (0.016, 0.065, 0.020), m_dark, bevel=0.002))
    parts.append(add_box("LaserEmitter", (0.028, 0.375, 0.010), (0.008, 0.006, 0.008), m_cyan, bevel=0.001))
    parts.append(add_box("AmmoHudStrip", (0, -0.055, 0.046), (0.032, 0.005, 0.014), m_cyan, bevel=0.001))
    # Barrel + beveled tactical suppressor/compensator
    parts.append(add_cyl("Barrel", (0, 0.42, 0.010), 0.011, 0.12, m_steel, rot=(math.radians(90), 0, 0), bevel=0.001))
    muzzle_profile = ((.452, .0145), (.459, .018), (.528, .018), (.533, .015),
                      (.533, .0095), (.531, .008), (.494, .008))
    aperture = loft_rings("Recessed muzzle aperture", [
        [Vector((r * math.cos(i * math.tau / 24), y, .010 + r * math.sin(-i * math.tau / 24)))
         for i in range(24)]
        for y, r in muzzle_profile
    ], None, material_per_ring=(0, 0, 0, 1, 1, 2), materials=[m_dark, m_steel, m_rubber])
    parts.append(aperture)
    parts.append(add_cyl("MuzzleCollar", (0, 0.452, 0.010), 0.020, 0.014, m_gold, rot=(math.radians(90), 0, 0), bevel=0.001))

    # Ergonomic pistol grip + trigger guard
    parts.append(add_box("PistolGrip", (0, -0.032, -0.068), (0.030, 0.040, 0.098), m_rubber,
                         rot=(math.radians(-22), 0, 0), bevel=0.006, segments=2))
    parts.append(add_box("TriggerGuard", (0, 0.020, -0.058), (0.018, 0.065, 0.008), m_steel, bevel=0.002))
    # Angled tactical foregrip
    # Oval palm swell with a flared heel and a neck tucked beneath the shroud.
    grip_rings = []
    for z, width, depth in [(-.111,.010,.012),(-.107,.012,.014),
                            (-.093,.011,.013),(-.066,.013,.015),
                            (-.044,.012,.014),(-.027,.010,.012),(-.014,.014,.018)]:
        offset = .245 - (z + .056) * .14
        grip_rings.append([Vector((width * math.cos(i * math.tau / 24),
                                  offset + depth * math.sin(i * math.tau / 24), z))
                           for i in range(24)])
    parts.append(loft_rings("Moulded foregrip", grip_rings, m_rubber, cap_ends=True))

    # Skeletal stock + cheek rest + buttpad
    parts.append(add_box("StockUpper", (0, -0.14, 0.014), (0.026, 0.17, 0.024), m_steel, bevel=0.003))
    parts.append(add_box("StockLower", (0, -0.135, -0.022), (0.020, 0.15, 0.016), m_dark,
                         rot=(math.radians(-12), 0, 0), bevel=0.002))
    parts.append(add_box("CheekRest", (0, -0.145, 0.028), (0.036, 0.085, 0.020), m_ivory, bevel=0.005))
    parts.append(add_box("ButtPad", (0, -0.228, -0.008), (0.034, 0.024, 0.095), m_rubber, bevel=0.005))

    # Sleek low-profile holographic reflex sight
    parts.append(add_box("SightBase", (0, 0.07, 0.048), (0.032, 0.072, 0.012), m_dark, bevel=0.002))
    optic_profile = [(-.017, .056), (.017, .056), (.016, .074), (.011, .081),
                    (-.011, .081), (-.016, .074)]
    optic_inner = [(x * .68, .067 + (z - .067) * .66) for x, z in optic_profile]
    optic = loft_rings("Open reflex optic", [
        [Vector((x, y, z)) for x, z in profile]
        for y, profile in ((.041, optic_inner), (.041, optic_profile),
                           (.092, optic_profile), (.092, optic_inner), (.041, optic_inner))
    ], m_dark)
    parts.append(optic)
    parts.append(add_box("Sight lens", (0, .072, .063), (.022, .004, .009), m_steel, bevel=.001))

    rifle_body = join_objects(parts, "RifleBody")

    # Separate Magazine object for reload animation
    mag_main = add_box("MagMain", (0, 0.105, -0.078), (0.028, 0.052, 0.105), m_dark,
                       rot=(math.radians(12), 0, 0), bevel=0.004)
    mag_pad = add_box("MagPad", (0, 0.117, -0.132), (0.032, 0.058, 0.014), m_gold,
                      rot=(math.radians(12), 0, 0), bevel=0.002)
    magazine = join_objects([mag_main, mag_pad], "Magazine")

    out_path = os.path.join(WEAPONS_DIR, "HBR30X_Nocturne.glb")
    bpy.ops.export_scene.gltf(filepath=out_path, export_format="GLB", export_yup=True)
    print("Exported", out_path)


# ==============================================================================
# PART C: ANIME NIGHT URBAN PROPS (STREET LAMP, VENDING, ARCH GATE, CANISTER, KIOSK, BARRIER)
# ==============================================================================
def export_prop(objs, filename):
    path = os.path.join(MESHES_DIR, filename)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_yup=True)
    print("Exported", path)


def build_urban_props():
    # 1) StreetLamp_Anime.glb (origin at base z=0, curved gooseneck pointing +X)
    reset_scene()
    m_pole = make_mat("Prop_DarkSteel", (0.14, 0.17, 0.24, 1.0), metallic=0.78, roughness=0.34)
    m_trim = make_mat("Prop_SilverTrim", (0.58, 0.64, 0.74, 1.0), metallic=0.85, roughness=0.25)
    m_bulb = make_mat("Prop_LampGlow", (1.0, 0.78, 0.45, 1.0), emission=(1.0, 0.80, 0.48, 1.0), emission_strength=3.6)
    m_banner = make_mat("Prop_HoloBanner", (0.20, 0.85, 1.0, 1.0), emission=(0.20, 0.85, 1.0, 1.0), emission_strength=1.35)

    p = []
    p.append(add_cyl("PoleFoot", (0, 0, 0.08), 0.20, 0.16, m_pole, bevel=0.012))
    p.append(add_cyl("PoleBase", (0, 0, 0.34), 0.135, 0.40, m_pole, bevel=0.015))
    p.append(add_cyl("PoleBaseCollar", (0, 0, 0.56), 0.115, 0.06, m_trim, bevel=0.006))
    p.append(add_cyl("PoleShaft", (0, 0, 2.40), 0.056, 3.70, m_pole, bevel=0.004))
    p.append(add_cyl("PoleAccentRing", (0, 0, 3.18), 0.068, 0.06, m_bulb, bevel=0.003))
    # Smooth curved gooseneck arm (7 lofted tubular segments from x=0,z=4.22 up & over to x=0.88,z=4.78)
    neck_pts = [
        (0.00, 0.0, 4.20), (0.04, 0.0, 4.46), (0.15, 0.0, 4.70),
        (0.32, 0.0, 4.86), (0.54, 0.0, 4.92), (0.74, 0.0, 4.86), (0.88, 0.0, 4.74)
    ]
    for idx in range(len(neck_pts) - 1):
        p0 = Vector(neck_pts[idx])
        p1 = Vector(neck_pts[idx + 1])
        mid = (p0 + p1) * 0.5
        seg = p1 - p0
        ang_y = math.atan2(seg.x, seg.z)
        p.append(add_cyl(f"NeckSeg_{idx}", tuple(mid), 0.042, seg.length + 0.025, m_pole,
                         rot=(0, ang_y, 0), verts=16, bevel=0.002))
    # Luminaire head with cooling fins + recessed lens
    p.append(add_box("LampHead", (0.94, 0, 4.68), (0.52, 0.28, 0.11), m_pole, rot=(0, math.radians(8), 0), bevel=0.014))
    p.append(add_box("LampHood", (0.94, 0, 4.73), (0.42, 0.22, 0.04), m_trim, rot=(0, math.radians(8), 0), bevel=0.006))
    p.append(add_box("LampLens", (0.94, 0, 4.615), (0.38, 0.19, 0.028), m_bulb, rot=(0, math.radians(8), 0), bevel=0.004))
    # Bolted side banner frame + thin metallic spine + double-sided backlit graphic
    p.append(add_box("BannerTopBar", (0.39, 0, 3.64), (0.68, 0.048, 0.045), m_trim, bevel=0.005))
    p.append(add_box("BannerBotBar", (0.39, 0, 2.36), (0.68, 0.048, 0.045), m_trim, bevel=0.005))
    p.append(add_box("BannerCorePlate", (0.39, 0, 3.00), (0.58, 0.014, 1.20), m_pole, bevel=0.003))
    for offset_y, rot_z in ((-0.012, 0.0), (0.012, math.pi)):
        bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.39, offset_y, 3.00), rotation=(math.radians(90), 0, rot_z))
        banner = bpy.context.active_object
        banner.name = f"BannerPanel_{offset_y}"
        banner.scale = (0.54, 1.16, 1.0)
        bpy.ops.object.transform_apply(scale=True)
        banner.data.materials.append(m_banner)
        p.append(banner)
    join_objects(p, "StreetLamp_Anime", skip_uv_mats={"Prop_HoloBanner"})
    export_prop(p, "StreetLamp_Anime.glb")

    # 2) VendingMachine_Anime.glb (True 3D recessed showcase + 3 shelves + 18 3D drink cans + illuminated header)
    reset_scene()
    m_body = make_mat("Vending_Body", (0.14, 0.18, 0.28, 1.0), metallic=0.38, roughness=0.36)
    m_dark = make_mat("Vending_Dark", (0.07, 0.08, 0.12, 1.0), metallic=0.45, roughness=0.45)
    m_frame = make_mat("Vending_Trim", (0.56, 0.62, 0.72, 1.0), metallic=0.82, roughness=0.24)
    m_header = make_mat("Vending_Header", (0.90, 0.94, 0.98, 1.0), emission=(0.85, 0.92, 0.98, 1.0), emission_strength=1.55)
    m_neon = make_mat("Vending_Neon", (0.35, 0.88, 1.0, 1.0), emission=(0.35, 0.88, 1.0, 1.0), emission_strength=2.8)
    m_can_a = make_mat("Vending_CanCyan", (0.20, 0.75, 0.92, 1.0), metallic=0.55, roughness=0.25)
    m_can_b = make_mat("Vending_CanCoral", (0.86, 0.24, 0.34, 1.0), metallic=0.55, roughness=0.25)
    m_can_c = make_mat("Vending_CanGold", (0.92, 0.68, 0.24, 1.0), metallic=0.65, roughness=0.22)

    v = []
    # Main rear body & lower dispense housing leaving true recessed upper alcove (z=0.86..1.66, y>0.04)
    v.append(add_box("CabinetBack", (0, -0.14, 1.04), (1.10, 0.42, 2.04), m_body, bevel=0.042, segments=4))
    v.append(add_box("LowerHousing", (0, 0.16, 0.45), (1.10, 0.36, 0.86), m_body, bevel=0.040, segments=4))
    v.append(add_box("HeaderHousing", (0, 0.16, 1.86), (1.10, 0.36, 0.38), m_body, bevel=0.040, segments=4))
    v.append(add_box("BaseSkid", (0, 0.0, 0.04), (1.14, 0.74, 0.08), m_frame, bevel=0.008))
    v.append(add_box("SideTrimL", (-0.54, 0.01, 1.05), (0.045, 0.72, 2.02), m_frame, bevel=0.008))
    v.append(add_box("SideTrimR", (0.54, 0.01, 1.05), (0.045, 0.72, 2.02), m_frame, bevel=0.008))
    # Display inner backing + overhead Showcase LED tube
    v.append(add_box("ShowcaseBack", (0, 0.075, 1.27), (0.98, 0.03, 0.78), m_dark, bevel=0.004))
    v.append(add_box("ShowcaseLED", (0, 0.24, 1.64), (0.92, 0.04, 0.03), m_neon, bevel=0.004))
    v.append(add_box("DispenseRecess", (0, 0.33, 0.28), (0.72, 0.05, 0.22), m_dark, bevel=0.006))
    v.append(add_box("DispenseFlap", (0, 0.35, 0.31), (0.64, 0.02, 0.14), m_frame, bevel=0.004))
    v.append(add_box("CoinModule", (0.36, 0.352, 0.70), (0.14, 0.03, 0.22), m_frame, bevel=0.005))
    # 3 Physical shelves + 18 3D cans inside alcove
    can_mats = [m_can_a, m_can_b, m_can_c]
    for s_idx, sz in enumerate((0.92, 1.18, 1.44)):
        v.append(add_box(f"Shelf_{s_idx}", (0, 0.19, sz), (0.96, 0.23, 0.022), m_frame, bevel=0.004))
        for c_idx in range(6):
            cx = -0.375 + c_idx * 0.15
            cm = can_mats[(s_idx + c_idx) % 3]
            v.append(add_cyl(f"Can_{s_idx}_{c_idx}", (cx, 0.21, sz + 0.075), 0.034, 0.125, cm, verts=16, bevel=0.004))
            v.append(add_cyl(f"CanTop_{s_idx}_{c_idx}", (cx, 0.21, sz + 0.138), 0.031, 0.008, m_frame, verts=16, bevel=0.001))
    # Aluminum perimeter bezel framing the recessed display window (without blocking cans)
    v.append(add_box("BezelBot", (0, 0.335, 0.87), (1.00, 0.04, 0.04), m_frame, bevel=0.005))
    v.append(add_box("BezelTop", (0, 0.335, 1.66), (1.00, 0.04, 0.04), m_frame, bevel=0.005))
    # Illuminated upper header marquee panel facing +Y
    v.append(add_box("HeaderBezel", (0, 0.34, 1.86), (1.00, 0.03, 0.30), m_frame, bevel=0.005))
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0, 0.358, 1.86), rotation=(math.radians(-90), 0, math.radians(180)))
    hdr = bpy.context.active_object
    hdr.name = "HeaderPanel"
    hdr.scale = (0.94, 0.25, 1.0)
    bpy.ops.object.transform_apply(scale=True)
    hdr.data.materials.append(m_header)
    v.append(hdr)
    join_objects(v, "VendingMachine_Anime", skip_uv_mats={"Vending_Header"})
    export_prop(v, "VendingMachine_Anime.glb")

    # 3) NeonArchGate.glb (Detailed harbor gantry with Warren lattice trusses, cross-braces & 4 overhead floodlights)
    reset_scene()
    m_steel = make_mat("Gate_Steel", (0.12, 0.14, 0.19, 1.0), metallic=0.74, roughness=0.40)
    m_alloy = make_mat("Gate_Alloy", (0.44, 0.49, 0.56, 1.0), metallic=0.82, roughness=0.32)
    m_cyan = make_mat("Gate_CyanNeon", (0.65, 0.86, 0.98, 1.0), emission=(0.65, 0.86, 0.98, 1.0), emission_strength=1.5)
    m_pink = make_mat("Gate_MagentaNeon", (0.94, 0.62, 0.34, 1.0), emission=(0.94, 0.62, 0.34, 1.0), emission_strength=1.5)
    m_board = make_mat("Gate_SignBoard", (0.9, 0.92, 0.95, 1.0), emission=(0.9, 0.92, 0.95, 1.0), emission_strength=1.0)

    g = []
    for side in (-1, 1):
        lx = side * 5.85
        g.append(add_box(f"Footing_{side}", (lx, 0, 0.45), (1.02, 1.10, 0.90), m_steel, bevel=0.03))
        for fy in (-0.28, 0.28):
            g.append(add_box(f"PillarCol_{side}_{fy}", (lx, fy, 3.85), (0.38, 0.18, 6.80), m_steel, bevel=0.015))
        for h_idx in range(1, 6):
            hz = 1.2 + h_idx * 1.05
            g.append(add_box(f"PillarTie_{side}_{h_idx}", (lx, 0, hz), (0.42, 0.62, 0.10), m_alloy, bevel=0.008))
            g.append(add_box(f"PillarX_{side}_{h_idx}", (lx, 0, hz - 0.50), (0.14, 0.68, 0.08), m_alloy,
                             rot=(math.radians(52 if h_idx % 2 == 0 else -52), 0, 0), bevel=0.006))
        g.append(add_box(f"PillarFlange_{side}", (lx - side * 0.24, 0, 3.85), (0.10, 0.72, 6.60), m_alloy, bevel=0.012))
        g.append(add_box(f"PillarNeonCyan_{side}", (lx - side * 0.28, 0.37, 3.85), (0.055, 0.055, 5.80), m_cyan, bevel=0.006))
        g.append(add_box(f"PillarNeonCyanB_{side}", (lx - side * 0.28, -0.37, 3.85), (0.055, 0.055, 5.80), m_cyan, bevel=0.006))
        g.append(add_box(f"Brace_{side}", (side * 4.75, 0, 6.05), (2.40, 0.32, 0.30), m_alloy,
                         rot=(0, math.radians(-side * 38), 0), bevel=0.015))
    g.append(add_box("TopBeamLower", (0, 0, 6.85), (12.6, 0.75, 0.38), m_steel, bevel=0.02))
    g.append(add_box("TopBeamUpper", (0, 0, 7.68), (12.9, 0.85, 0.34), m_steel, bevel=0.02))
    for i in range(-5, 6):
        g.append(add_box(f"TrussRib_{i}", (i * 1.05, 0, 7.26), (0.12, 0.56, 0.65), m_alloy, bevel=0.008))
        if i < 5:
            ang = 44 if i % 2 == 0 else -44
            g.append(add_box(f"TrussDiag_{i}", (i * 1.05 + 0.525, 0, 7.26), (0.09, 0.42, 0.92), m_alloy,
                             rot=(0, math.radians(ang), 0), bevel=0.006))
    for fx in (-4.0, -1.8, 1.8, 4.0):
        g.append(add_cyl(f"FloodCan_{fx}", (fx, -0.45, 6.55), 0.14, 0.32, m_steel,
                         rot=(math.radians(38), 0, 0), verts=16, bevel=0.01))
        g.append(add_cyl(f"FloodLens_{fx}", (fx, -0.54, 6.42), 0.11, 0.03, m_pink,
                         rot=(math.radians(38), 0, 0), verts=16, bevel=0.003))
    g.append(add_box("TopNeonMagenta", (0, -0.44, 7.68), (11.6, 0.06, 0.07), m_pink, bevel=0.006))
    g.append(add_box("TopNeonMagentaF", (0, 0.44, 7.68), (11.6, 0.06, 0.07), m_pink, bevel=0.006))
    g.append(add_box("LowerNeonCyan", (0, -0.39, 6.64), (11.2, 0.06, 0.06), m_cyan, bevel=0.006))
    g.append(add_box("SignHousing", (0, 0, 6.18), (5.45, 0.34, 2.38), m_steel, bevel=0.02))
    g.append(add_box("SignFrameRim", (0, 0, 6.18), (5.26, 0.36, 2.22), m_alloy, bevel=0.012))
    for side_y, rot_z in ((-0.19, 0.0), (0.19, math.pi)):
        bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0, side_y, 6.18), rotation=(math.radians(90), 0, rot_z))
        face = bpy.context.active_object
        face.name = f"SignFace_{side_y}"
        face.scale = (5.05, 2.08, 1.0)
        bpy.ops.object.transform_apply(scale=True)
        face.data.materials.append(m_board)
        g.append(face)
    join_objects(g, "NeonArchGate", skip_uv_mats={"Gate_SignBoard"})
    export_prop(g, "NeonArchGate.glb")

    # 4) ExplosiveCanister.glb (height 1.18m, radius 0.33m, top roll cage + gauge + hazard bands)
    reset_scene()
    m_red = make_mat("Canister_Red", (0.78, 0.11, 0.16, 1.0), metallic=0.45, roughness=0.32)
    m_dark = make_mat("Canister_Dark", (0.14, 0.16, 0.22, 1.0), metallic=0.75, roughness=0.35)
    m_core = make_mat("Canister_GlowCore", (1.0, 0.38, 0.12, 1.0), emission=(1.0, 0.42, 0.12, 1.0), emission_strength=3.8)
    m_brass = make_mat("Canister_Brass", (0.85, 0.65, 0.30, 1.0), metallic=0.80, roughness=0.25)

    c = []
    c.append(add_cyl("DrumBody", (0, 0, 0.54), 0.31, 1.02, m_red, verts=28, bevel=0.015))
    c.append(add_cyl("BottomRim", (0, 0, 0.05), 0.335, 0.10, m_dark, verts=28, bevel=0.008))
    c.append(add_cyl("LowRib", (0, 0, 0.34), 0.335, 0.06, m_dark, verts=28, bevel=0.006))
    c.append(add_cyl("MidRib", (0, 0, 0.56), 0.338, 0.08, m_dark, verts=28, bevel=0.008))
    c.append(add_cyl("GlowBand", (0, 0, 0.78), 0.328, 0.085, m_core, verts=28, bevel=0.004))
    c.append(add_cyl("TopRim", (0, 0, 1.04), 0.335, 0.09, m_dark, verts=28, bevel=0.008))
    c.append(add_cyl("ValveNeck", (0.0, 0.0, 1.11), 0.08, 0.08, m_brass, verts=16, bevel=0.004))
    c.append(add_cyl("GaugeDial", (0.13, 0.0, 1.15), 0.048, 0.03, m_brass, rot=(math.radians(90), 0, 0), verts=16))
    for i in range(4):
        ang = i * (math.pi * 0.5)
        c.append(add_cyl(f"CageStrut_{i}", (math.cos(ang) * 0.24, math.sin(ang) * 0.24, 1.14), 0.018, 0.16, m_dark, verts=10))
    c.append(add_cyl("GuardRing", (0, 0, 1.21), 0.25, 0.032, m_dark, verts=24, end_fill_type="NOTHING", solidify=0.025))
    join_objects(c, "ExplosiveCanister")
    export_prop(c, "ExplosiveCanister.glb")

    # 5) HoloKiosk.glb (Sculpted rounded anime harbor terminal — cylindrical stanchions + curved arch canopy)
    reset_scene()
    m_body = make_mat("Kiosk_Metal", (0.13, 0.16, 0.25, 1.0), metallic=0.72, roughness=0.32)
    m_alloy = make_mat("Kiosk_Alloy", (0.45, 0.50, 0.58, 1.0), metallic=0.80, roughness=0.28)
    m_holo = make_mat("Kiosk_Holo", (0.28, 0.92, 1.0, 1.0), emission=(0.28, 0.92, 1.0, 1.0), emission_strength=2.2)
    m_trim = make_mat("Kiosk_Amber", (1.0, 0.62, 0.22, 1.0), emission=(1.0, 0.62, 0.22, 1.0), emission_strength=2.8)

    k = []
    ped = add_cyl("Pedestal", (0, 0, 0.11), 0.46, 0.22, m_body, verts=28, bevel=0.03)
    ped.scale = (1.0, 0.58, 1.0)
    bpy.ops.object.transform_apply(scale=True)
    k.append(ped)
    k.append(add_box("ConsoleDeck", (0, 0.15, 0.92), (0.72, 0.26, 0.10), m_alloy,
                     rot=(math.radians(24), 0, 0), bevel=0.032, segments=4))
    for side in (-1, 1):
        k.append(add_cyl(f"Col_{side}", (side * 0.36, 0, 1.24), 0.068, 2.08, m_body, verts=20, bevel=0.015))
        k.append(add_cyl(f"ColRing_{side}", (side * 0.36, 0, 0.95), 0.082, 0.06, m_alloy, verts=20, bevel=0.008))
    k.append(add_box("CanopyArch", (0, 0.05, 2.33), (0.94, 0.46, 0.14), m_body,
                     rot=(math.radians(8), 0, 0), bevel=0.055, segments=4))
    k.append(add_cyl("AmberAccent", (-0.43, 0, 1.35), 0.018, 1.56, m_trim, verts=12, bevel=0.004))
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0, 0.02, 1.48), rotation=(math.radians(90), 0, 0))
    holo_plane = bpy.context.active_object
    holo_plane.name = "HoloScreen"
    holo_plane.scale = (0.56, 1.32, 1.0)
    bpy.ops.object.transform_apply(scale=True)
    holo_plane.data.materials.append(m_holo)
    k.append(holo_plane)
    join_objects(k, "HoloKiosk", skip_uv_mats={"Kiosk_Holo"})
    export_prop(k, "HoloKiosk.glb")

    # 6) TacticalBarrier_Beveled.glb (Smoothed Jersey barrier + plump subsurf organic sandbags)
    reset_scene()
    m_conc = make_mat("Barrier_Armor", (0.28, 0.31, 0.36, 1.0), metallic=0.10, roughness=0.68)
    m_steel = make_mat("Barrier_Steel", (0.14, 0.16, 0.21, 1.0), metallic=0.72, roughness=0.36)
    m_bag = make_mat("Barrier_Sandbag", (0.32, 0.30, 0.25, 1.0), metallic=0.04, roughness=0.82)
    m_glow = make_mat("Barrier_Light", (1.0, 0.68, 0.24, 1.0), emission=(1.0, 0.68, 0.24, 1.0), emission_strength=2.6)

    b = []
    jersey_profile = [
        (-0.34, 0.00), (0.34, 0.00), (0.34, 0.14), (0.24, 0.34),
        (0.13, 0.96), (-0.13, 0.96), (-0.24, 0.34), (-0.34, 0.14)
    ]
    rings = []
    for rx in (-0.98, -0.78, 0.78, 0.98):
        rings.append([Vector((rx, py, pz)) for (py, pz) in jersey_profile])
    jersey = loft_rings("JerseyBody", rings, m_conc, closed_loop=True, cap_ends=True)
    add_bevel(jersey, 0.028, 3)
    apply_all_modifiers(jersey)
    set_smooth(jersey)
    b.append(jersey)
    for side in (-1, 1):
        b.append(add_box(f"EndCap_{side}", (side * 0.92, 0, 0.50), (0.16, 0.42, 0.88), m_steel, bevel=0.035, segments=4))
        b.append(add_box(f"Marker_{side}", (0, side * 0.175, 0.78), (1.36, 0.025, 0.055), m_glow, bevel=0.008, segments=2))
    for sx, sy, sz, rz in ((-0.52, -0.34, 0.09, 6), (0.05, -0.35, 0.09, -4), (0.58, -0.34, 0.09, 8), (-0.22, -0.31, 0.24, -5)):
        sb = add_box(f"Sandbag_{sx}_{sz}", (sx, sy, sz), (0.56, 0.32, 0.17), m_bag,
                     rot=(0, 0, math.radians(rz)), bevel=0.045, segments=2)
        sub_sb = sb.modifiers.new("Subsurf", "SUBSURF")
        sub_sb.levels = 2
        sub_sb.render_levels = 2
        apply_all_modifiers(sb)
        set_smooth(sb)
        b.append(sb)
    join_objects(b, "TacticalBarrier_Beveled")
    export_prop(b, "TacticalBarrier_Beveled.glb")

    # 7) PatrolTruck_3D.glb (Sculpted curved anime tactical SUV/van body, cylindrical bullbar, arched fenders & 5-spoke wheels)
    reset_scene()
    m_truck = make_mat("Truck_Body", (0.11, 0.15, 0.23, 1.0), metallic=0.25, roughness=0.48)
    m_cabin = make_mat("Truck_Trim", (0.08, 0.09, 0.13, 1.0), metallic=0.55, roughness=0.42)
    m_glass = make_mat("Truck_Glass", (0.05, 0.08, 0.14, 1.0), metallic=0.88, roughness=0.12)
    m_tire = make_mat("Truck_Tire", (0.04, 0.04, 0.05, 1.0), metallic=0.08, roughness=0.80)
    m_rim = make_mat("Truck_Rim", (0.62, 0.66, 0.74, 1.0), metallic=0.85, roughness=0.25)
    m_head = make_mat("Truck_Headlight", (1.0, 0.90, 0.72, 1.0), emission=(1.0, 0.90, 0.72, 1.0), emission_strength=3.4)
    m_tail = make_mat("Truck_Taillight", (1.0, 0.22, 0.18, 1.0), emission=(1.0, 0.22, 0.18, 1.0), emission_strength=2.8)
    m_bar_c = make_mat("Truck_LightbarCyan", (0.28, 0.90, 1.0, 1.0), emission=(0.28, 0.90, 1.0, 1.0), emission_strength=3.2)
    m_bar_a = make_mat("Truck_LightbarAmber", (1.0, 0.65, 0.24, 1.0), emission=(1.0, 0.65, 0.24, 1.0), emission_strength=3.2)

    t = []
    # 1) Lower Body + Sloped Hood (crisp automotive Bevel silhouette without Subsurf puffing)
    lower_stations = [
        (2.20, 0.82, 0.90, 0.84, 0.44, 0.84, 1.08),
        (1.35, 0.92, 0.98, 0.92, 0.42, 0.88, 1.18),
        (-1.30, 0.92, 0.98, 0.92, 0.42, 0.88, 1.20),
        (-2.22, 0.86, 0.93, 0.88, 0.44, 0.86, 1.18),
    ]
    lower_rings = []
    for y_s, wb, wm, wt, zb, zm, zt in lower_stations:
        lower_rings.append([
            Vector((-wb, y_s, zb)),
            Vector((-wm, y_s, zm)),
            Vector((-wt, y_s, zt)),
            Vector((wt, y_s, zt)),
            Vector((wm, y_s, zm)),
            Vector((wb, y_s, zb)),
        ])
    lower = loft_rings("TruckLowerBody", lower_rings, m_truck, closed_loop=True, cap_ends=True)
    add_bevel(lower, 0.06, 3)
    apply_all_modifiers(lower)
    set_smooth(lower)
    t.append(lower)

    # 2) Tapered Sculpted Greenhouse (clean sloped A-pillar & rear tailgate)
    cabin_stations = [
        (1.26, 0.90, 0.84, 1.14, 1.20),
        (0.76, 0.90, 0.77, 1.14, 1.94),
        (-1.74, 0.90, 0.77, 1.14, 1.96),
        (-2.12, 0.87, 0.82, 1.14, 1.26),
    ]
    cabin_rings = []
    for y_s, wb, wt, zb, zt in cabin_stations:
        cabin_rings.append([
            Vector((-wb, y_s, zb)),
            Vector((-wt, y_s, zt)),
            Vector((wt, y_s, zt)),
            Vector((wb, y_s, zb)),
        ])
    cabin = loft_rings("TruckCabin", cabin_rings, m_truck, closed_loop=True, cap_ends=True)
    add_bevel(cabin, 0.055, 3)
    apply_all_modifiers(cabin)
    set_smooth(cabin)
    t.append(cabin)

    # Rounded bumpers + cylindrical steel bullbar pipes
    t.append(add_box("FrontBumper", (0, 2.24, 0.44), (1.88, 0.24, 0.24), m_cabin, bevel=0.065, segments=4))
    t.append(add_box("RearBumper", (0, -2.28, 0.44), (1.88, 0.22, 0.22), m_cabin, bevel=0.065, segments=4))
    t.append(add_cyl("BullBarTopPipe", (0, 2.38, 0.84), 0.028, 1.48, m_cabin, rot=(0, math.radians(90), 0), verts=16))
    t.append(add_cyl("BullBarMidPipe", (0, 2.38, 0.64), 0.024, 1.48, m_cabin, rot=(0, math.radians(90), 0), verts=16))
    for bx in (-0.42, 0.42):
        t.append(add_cyl(f"BullBarPost_{bx}", (bx, 2.35, 0.66), 0.026, 0.46, m_cabin, verts=16))
    # Flush tapered windshield, side glass & rear tailgate glass
    t.append(add_box("Grille", (0, 2.22, 0.88), (1.28, 0.08, 0.30), m_cabin, bevel=0.025, segments=3))
    t.append(add_box("Windshield", (0, 1.01, 1.56), (1.44, 0.04, 0.74), m_glass, rot=(math.radians(34), 0, 0), bevel=0.012, segments=2))
    t.append(add_box("RearGlass", (0, -1.93, 1.60), (1.36, 0.04, 0.62), m_glass, rot=(math.radians(-28.5), 0, 0), bevel=0.012, segments=2))
    for sx in (-1, 1):
        t.append(add_box(f"SideGlassF_{sx}", (sx * 0.835, 0.20, 1.54), (0.04, 0.92, 0.48), m_glass,
                         rot=(0, -sx * math.radians(9.2), 0), bevel=0.012, segments=2))
        t.append(add_box(f"SideGlassR_{sx}", (sx * 0.835, -0.95, 1.54), (0.04, 1.12, 0.48), m_glass,
                         rot=(0, -sx * math.radians(9.2), 0), bevel=0.012, segments=2))
    for px in (-0.82, 0.82):
        t.append(add_box(f"DoorHandle_{px}", (px * 1.18, 0.52, 1.06), (0.04, 0.16, 0.045), m_cabin, bevel=0.015, segments=3))
    # Sleek curved roof rails + teardrop beveled dual-color tactical lightbar
    for rx in (-0.64, 0.64):
        t.append(add_cyl(f"RoofRail_{rx}", (rx, -0.75, 2.02), 0.025, 2.20, m_cabin, rot=(math.radians(90), 0, 0), verts=14))
    t.append(add_box("LightbarBase", (0, 0.58, 1.99), (1.16, 0.22, 0.045), m_cabin, bevel=0.018, segments=3))
    t.append(add_box("LightbarGlowL", (-0.28, 0.58, 2.035), (0.50, 0.15, 0.052), m_bar_c, bevel=0.020, segments=4))
    t.append(add_box("LightbarGlowR", (0.28, 0.58, 2.035), (0.50, 0.15, 0.052), m_bar_a, bevel=0.020, segments=4))
    # Aerodynamic side mirrors, curved headlights, taillights
    for sx in (-1, 1):
        t.append(add_box(f"Mirror_{sx}", (sx * 1.02, 0.98, 1.38), (0.12, 0.16, 0.18), m_cabin, bevel=0.035, segments=3))
        t.append(add_box(f"Headlight_{sx}", (sx * 0.68, 2.20, 0.94), (0.34, 0.08, 0.12), m_head, bevel=0.03, segments=3))
        t.append(add_box(f"Taillight_{sx}", (sx * 0.78, -2.24, 0.96), (0.26, 0.08, 0.18), m_tail, bevel=0.03, segments=3))
    # 4 recessed wheels + rims + non-occluding upper fender arch lips
    for wx in (-0.90, 0.90):
        for wy in (1.42, -1.28):
            t.append(add_cyl(f"Tire_{wx}_{wy}", (wx, wy, 0.39), 0.39, 0.28, m_tire,
                             rot=(0, math.radians(90), 0), verts=28, bevel=0.04))
            t.append(add_cyl(f"Rim_{wx}_{wy}", (wx + (0.05 if wx > 0 else -0.05), wy, 0.39), 0.23, 0.24, m_rim,
                             rot=(0, math.radians(90), 0), verts=18, bevel=0.015))
            t.append(add_box(f"FenderLip_{wx}_{wy}", (wx * 1.03, wy, 0.85), (0.14, 0.82, 0.09), m_cabin,
                             bevel=0.03, segments=3))
    join_objects(t, "PatrolTruck_3D")
    export_prop(t, "PatrolTruck_3D.glb")

    # 8) CargoContainer_3D.glb (Corrugated 3D ISO Container: 2.56m X, 6.00m Y, 2.56m Z)
    reset_scene()
    m_wall = make_mat("Container_Body", (0.18, 0.24, 0.35, 1.0), metallic=0.45, roughness=0.48)
    m_rail = make_mat("Container_Rail", (0.11, 0.14, 0.20, 1.0), metallic=0.68, roughness=0.38)
    m_latch = make_mat("Container_Latch", (0.64, 0.68, 0.74, 1.0), metallic=0.82, roughness=0.28)
    m_plate = make_mat("Container_Plate", (0.86, 0.88, 0.92, 1.0), metallic=0.20, roughness=0.35)

    c3 = []
    c3.append(add_box("CoreBox", (0, 0, 1.28), (2.44, 5.88, 2.40), m_wall, bevel=0.015))
    # Corner posts & top/bottom longitudinal heavy ISO frame rails
    for sx in (-1.21, 1.21):
        for sy in (-2.93, 2.93):
            c3.append(add_box(f"CornerPost_{sx}_{sy}", (sx, sy, 1.28), (0.18, 0.18, 2.56), m_rail, bevel=0.015))
        c3.append(add_box(f"TopRailX_{sx}", (sx, 0, 2.49), (0.16, 6.00, 0.16), m_rail, bevel=0.012))
        c3.append(add_box(f"BotRailX_{sx}", (sx, 0, 0.08), (0.16, 6.00, 0.16), m_rail, bevel=0.012))
    for sy in (-2.93, 2.93):
        c3.append(add_box(f"TopRailY_{sy}", (0, sy, 2.49), (2.56, 0.16, 0.16), m_rail, bevel=0.012))
        c3.append(add_box(f"BotRailY_{sy}", (0, sy, 0.08), (2.56, 0.16, 0.16), m_rail, bevel=0.012))
    # 16 vertical corrugated ribs along side walls and roof ribs
    for i in range(16):
        ry = -2.62 + i * 0.35
        c3.append(add_box(f"SideRib_{i}", (0, ry, 1.28), (2.56, 0.15, 2.24), m_wall, bevel=0.008))
        c3.append(add_box(f"RoofRib_{i}", (0, ry, 2.50), (2.28, 0.16, 0.08), m_wall, bevel=0.006))
    # Twin rear cargo door locking bars (cam rods)
    for lx in (-0.64, -0.22, 0.22, 0.64):
        c3.append(add_cyl(f"CamRod_{lx}", (lx, 2.98, 1.28), 0.024, 2.34, m_latch, verts=12))
        c3.append(add_box(f"CamLatch_{lx}", (lx, 3.00, 0.65), (0.08, 0.04, 0.18), m_rail, bevel=0.006))
    # Framed placard/stencil plates on both outer walls
    for side_x, rot_z in ((-1.295, -math.pi * 0.5), (1.295, math.pi * 0.5)):
        bpy.ops.mesh.primitive_plane_add(size=1.0, location=(side_x, 0.0, 1.48), rotation=(math.radians(90), 0, rot_z))
        plate = bpy.context.active_object
        plate.name = f"ContainerPlate_{side_x}"
        plate.scale = (2.60, 0.92, 1.0)
        bpy.ops.object.transform_apply(scale=True)
        plate.data.materials.append(m_plate)
        c3.append(plate)
    join_objects(c3, "CargoContainer_3D", skip_uv_mats={"Container_Plate"})
    export_prop(c3, "CargoContainer_3D.glb")


def main():
    build_vesper_outfit()
    build_rifle()
    build_urban_props()
    print("All Blender assets built cleanly.")


if __name__ == "__main__":
    main()
