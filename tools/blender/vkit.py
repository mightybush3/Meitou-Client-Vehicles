"""Shared helpers for the Meitou-Vehicles blockout build scripts (Blender 3.6, headless).

Everything here works in **VF vehicle space**, the space Vehicle Framework definitions use:
units of 10 cm, x across (+x is the vehicle's LEFT), y up, z forward, origin at the middle
of the physics box (``VehicleDefinition.Size``).

The Kenshi_IO_Continued exporter writes Ogre (x, y, z) = Blender (x, z, -y), so a game point
(x, y, z) is Blender (x, -z, y): see ``g()``. Nothing else converts axes.

Each build script makes Parts (one .mesh each), then calls ``run()``, which:
  1. exports every part with kenshi_bridge (origin moved to the part's ``origin``),
  2. renders an orthographic three-quarter preview with a human-sized reference box and
     seated mannequins at every seat (preview only, never exported),
  3. clears the scene, re-imports every exported .mesh and records kb.summary,
  4. writes out/meshes/<vehicle>.summary.json with the summaries and the layout numbers
     (box, wheels, seats, deck, ramp ...) a VF definition will need.

All parts use the vanilla Kenshi material name 'StaticObject', taken from a scratch copy of
vanilla crate1.mesh (never imported from the game folder).
"""
import json
import math
import os
import shutil
import sys
import tempfile

sys.path.insert(0, os.environ.get("KENSHI_BLENDER_SCRIPTS") or os.path.expanduser("~/.claude/skills/kenshi-blender/scripts"))
import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import kenshi_bridge as kb  # noqa: E402

# Vanilla crate1.mesh, only read: <Kenshi folder>/data/buildings/furniture/new_furniture01/crate1.mesh.
VANILLA_CRATE = os.environ.get("KENSHI_CRATE")
MATERIAL = "StaticObject"
HUMAN_HEIGHT = 18.0  # units: a Kenshi human is about 1.8 m

# Preview colours only (object colour in Workbench). The exported meshes all carry MATERIAL.
COLOURS = {
    "metal": (0.46, 0.42, 0.36, 1), "rust": (0.56, 0.33, 0.19, 1), "dark": (0.20, 0.19, 0.18, 1),
    "rubber": (0.07, 0.07, 0.07, 1), "canvas": (0.64, 0.57, 0.42, 1), "wood": (0.47, 0.34, 0.21, 1),
    "glass": (0.30, 0.38, 0.42, 1), "paint": (0.47, 0.45, 0.30, 1), "hide": (0.42, 0.30, 0.22, 1),
    "human": (0.95, 0.55, 0.15, 1), "seat": (0.25, 0.75, 0.85, 1), "ground": (0.78, 0.74, 0.66, 1),
    "water": (0.32, 0.45, 0.50, 1),
}


def g(x, y, z):
    """VF vehicle space -> Blender space."""
    return Vector((x, -z, y))


def b2g(v):
    """Blender space -> VF vehicle space."""
    return (v[0], v[2], -v[1])


# ---------------------------------------------------------------------------------------------
# Scene and material
# ---------------------------------------------------------------------------------------------
_material = None


def start():
    """Empty scene plus the vanilla 'StaticObject' material, read from a scratch copy of crate1."""
    global _material
    kb.clear_scene()
    scratch = tempfile.mkdtemp(prefix="mv_vanilla_")
    crate = os.path.join(scratch, "crate1.mesh")
    if not VANILLA_CRATE:
        sys.exit("set KENSHI_CRATE to vanilla crate1.mesh (Kenshi/data/buildings/furniture/new_furniture01/crate1.mesh)")
    shutil.copyfile(VANILLA_CRATE, crate)
    objs = kb.import_mesh(crate, materials=True)
    names = sorted({m.name for o in objs if o.type == "MESH" for m in o.data.materials if m})
    if names != [MATERIAL]:
        sys.exit(f"crate1 should carry exactly '{MATERIAL}', has {names}")
    _material = bpy.data.materials[MATERIAL]
    _material.use_fake_user = True
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    shutil.rmtree(scratch, ignore_errors=True)
    return _material


def _finish(name, bm, role):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.append(_material)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.color = COLOURS.get(role, COLOURS["metal"])
    ob["role"] = role
    _box_uv(ob)
    return ob


def _box_uv(ob, tile=20.0):
    """Box-projected UVs, one tile per `tile` units: enough for a tiling texture later."""
    me = ob.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [(1, 2), (0, 2), (0, 1)][ax]
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = (co[a] / tile, co[b] / tile)


def mesh(name, verts, faces, role="metal"):
    """A mesh from game-space vertices and faces (index lists, counter-clockwise seen from outside)."""
    bm = bmesh.new()
    vs = [bm.verts.new(g(*v)) for v in verts]
    for f in faces:
        try:
            bm.faces.new([vs[i] for i in f])
        except ValueError:
            pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(name, bm, role)


def box(name, lo, hi, role="metal"):
    """Axis-aligned box from game corners lo..hi."""
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
         (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 4, 7, 3)]
    return mesh(name, v, f, role)


def hull(name, points, role="metal"):
    """Convex hull of game-space points: wedges, sloped plates, tapered hoods."""
    bm = bmesh.new()
    for p in points:
        bm.verts.new(g(*p))
    res = bmesh.ops.convex_hull(bm, input=bm.verts, use_existing_faces=False)
    junk = list({e for e in res["geom_interior"] + res["geom_unused"] if isinstance(e, bmesh.types.BMVert)})
    if junk:
        bmesh.ops.delete(bm, geom=junk, context="VERTS")
    bmesh.ops.dissolve_limit(bm, angle_limit=0.01, verts=bm.verts, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(name, bm, role)


def strip(name, path_yz, half_width, thick=0.4, x=0.0, role="rust"):
    """A bent plate along a polyline of (y, z) points, half_width either side of x: fenders, mudguards.
    Returns one object per segment."""
    out = []
    for i, ((y0, z0), (y1, z1)) in enumerate(zip(path_yz, path_yz[1:])):
        pts = [(x + sx, y + dy, z) for sx in (-half_width, half_width) for (y, z) in ((y0, z0), (y1, z1)) for dy in (0.0, thick)]
        out.append(hull(f"{name}{i}", pts, role))
    return out


def _frame(axis):
    a = Vector(axis).normalized()
    t = Vector((0, 1, 0)) if abs(a.y) < 0.9 else Vector((1, 0, 0))
    u = a.cross(t).normalized()
    v = a.cross(u).normalized()
    return a, u, v


def cylinder(name, centre, radius, length, axis=(1, 0, 0), seg=12, role="metal", radius2=None, phase=0.0):
    """A capped cylinder (or cone frustum with radius2) centred on a game point along a game axis."""
    a, u, v = _frame(axis)
    c = Vector(centre)
    r2 = radius if radius2 is None else radius2
    verts = []
    for end, r in ((-0.5, radius), (0.5, r2)):
        for i in range(seg):
            t = phase + 2 * math.pi * i / seg
            p = c + a * (end * length) + (u * math.cos(t) + v * math.sin(t)) * r
            verts.append(tuple(p))
    faces = [list(range(seg))[::-1], list(range(seg, 2 * seg))]
    for i in range(seg):
        j = (i + 1) % seg
        faces.append((i, j, seg + j, seg + i))
    return mesh(name, verts, faces, role)


def rod(name, p0, p1, radius, seg=6, role="metal"):
    """A cylinder between two game points (frame tubes, bars, poles)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    return cylinder(name, tuple((p0 + p1) / 2), radius, d.length, axis=tuple(d), seg=seg, role=role)


def ring(name, centre, radius, tube, axis=(0, 1, 0), seg=12, tube_seg=4, role="dark"):
    """A torus in game space: steering wheels, turret rings, tyres on a rack."""
    a, u, v = _frame(axis)
    c = Vector(centre)
    verts, faces = [], []
    for i in range(seg):
        t = 2 * math.pi * i / seg
        radial = u * math.cos(t) + v * math.sin(t)
        for k in range(tube_seg):
            s = 2 * math.pi * k / tube_seg
            p = c + radial * (radius + tube * math.cos(s)) + a * (tube * math.sin(s))
            verts.append(tuple(p))
    for i in range(seg):
        for k in range(tube_seg):
            i2, k2 = (i + 1) % seg, (k + 1) % tube_seg
            faces.append((i * tube_seg + k, i2 * tube_seg + k, i2 * tube_seg + k2, i * tube_seg + k2))
    return mesh(name, verts, faces, role)


def wheel(name, radius, width, seg=14, hub_role="rust"):
    """A wheel at the origin, axle along game x, hub detail on its +x face (the left side).
    Use it as is on the +x wheels and Mirrored = true on the -x ones. Returns its objects."""
    w = width / 2
    # Tyre: three rings (shoulder, crown, shoulder) for a rounded silhouette, open in the middle.
    rs = [(-w, radius * 0.86), (-w * 0.55, radius), (w * 0.55, radius), (w, radius * 0.86)]
    verts, faces = [], []
    for x, r in rs:
        for i in range(seg):
            t = 2 * math.pi * i / seg
            verts.append((x, r * math.cos(t), r * math.sin(t)))
    rim = radius * 0.62
    for x in (-w, w):
        for i in range(seg):
            t = 2 * math.pi * i / seg
            verts.append((x, rim * math.cos(t), rim * math.sin(t)))
    rings = len(rs) + 2
    order = [4, 0, 1, 2, 3, 5]  # inner sidewall, shoulders and crown, outer sidewall
    for a_, b_ in zip(order, order[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            faces.append((a_ * seg + i, a_ * seg + j, b_ * seg + j, b_ * seg + i))
    tyre = mesh(name + "_tyre", verts, faces, "rubber")
    disc = cylinder(name + "_disc", (0, 0, 0), rim, width * 0.8, seg=seg, role=hub_role)
    hub = cylinder(name + "_hub", (w * 0.45, 0, 0), radius * 0.26, width * 0.25, seg=8, role="dark")
    return [tyre, disc, hub]


def mannequin(feet, yaw=0.0, pose="sit"):
    """A seated figure for the preview only: the seat's Position is the feet (VF), the chair pose's
    hips 4.5 over them and 1.5 ahead (MadBeep's measured relation). yaw: radians, 0 faces +z."""
    fx, fy, fz = feet
    c, s = math.cos(yaw), math.sin(yaw)

    def rot(p):
        x, y, z = p
        return (fx + x * c + z * s, fy + y, fz - x * s + z * c)

    def part(n, lo, hi):
        pts = [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
        return hull(n, [rot(p) for p in pts], "seat")
    if pose == "stand":
        return [
            part("mq_legs", (-1.8, 0.0, -0.8), (1.8, 8.6, 1.2)),
            part("mq_torso", (-2.0, 8.6, -1.0), (2.0, 15.4, 1.6)),
            part("mq_head", (-1.1, 15.6, -0.8), (1.1, 18.0, 1.4)),
        ]
    if pose == "ride":  # astride: knees out to the sides of a tank, feet on pegs
        return [
            part("mq_thighs", (-2.8, 4.0, 0.0), (2.8, 5.6, 4.0)),
            part("mq_shin_l", (1.8, 0.0, 2.8), (3.0, 4.6, 4.2)),
            part("mq_shin_r", (-3.0, 0.0, 2.8), (-1.8, 4.6, 4.2)),
            part("mq_torso", (-2.0, 5.0, 0.4), (2.0, 11.0, 3.4)),
            part("mq_head", (-1.1, 11.2, 1.2), (1.1, 13.4, 3.4)),
        ]
    return [
        part("mq_thighs", (-1.8, 4.0, 0.2), (1.8, 5.6, 5.8)),
        part("mq_shins", (-1.6, 0.0, 4.6), (1.6, 4.6, 6.0)),
        part("mq_torso", (-2.0, 5.0, -0.2), (2.0, 11.0, 2.6)),
        part("mq_head", (-1.1, 11.2, 0.2), (1.1, 13.4, 2.4)),
    ]


# ---------------------------------------------------------------------------------------------
# Parts, export, preview, verification
# ---------------------------------------------------------------------------------------------
class Part:
    """One exported .mesh.

    objs:      the Blender objects of the part, built in vehicle space where they sit.
    origin:    the game point that becomes the mesh's origin (VF VehiclePart.Offset, a hinge, a
               turret pivot). The objects are shifted by -origin for export only.
    instances: for meshes modelled around the origin (wheels): (game position, mirrored) of each
               copy drawn in the preview.
    """

    def __init__(self, file, objs, origin=(0, 0, 0), instances=None, note="", preview_turn=0.0):
        self.file, self.objs, self.origin, self.instances, self.note = file, list(objs), origin, instances, note
        self.preview_turn = preview_turn  # radians about game x through origin, preview only (a lowered ramp)


def _export(part, mesh_dir):
    path = os.path.join(mesh_dir, part.file)
    shift = g(*part.origin)
    for o in part.objs:
        o.location -= shift
    try:
        kb.export_mesh(path, part.objs)
    finally:
        for o in part.objs:
            o.location += shift
    return path


def _preview(name, parts, layout, png):
    scene = bpy.context.scene
    shown = []
    for p in parts:
        if p.instances:
            for o in p.objs:
                o.hide_render = True
            for k, (pos, mirrored) in enumerate(p.instances):
                for o in p.objs:
                    c = o.copy()
                    c.name = f"{o.name}_inst{k}"
                    scene.collection.objects.link(c)
                    c.hide_render = False
                    if mirrored:
                        c.scale.x = -1
                    c.location = g(*pos)
                    shown.append(c)
        else:
            if p.preview_turn:
                o_ = Matrix.Translation(g(*p.origin))
                turn = o_ @ Matrix.Rotation(-p.preview_turn, 4, "X") @ o_.inverted()
                for o in p.objs:
                    o.matrix_world = turn @ o.matrix_world
            shown += p.objs
    for st in layout.get("seats", []):
        shown += mannequin(st["feet"], st.get("yaw", 0.0), st.get("pose", "sit"))
    # Bounds of the vehicle in game space.
    bpy.context.view_layer.update()  # the copies above have no world matrix until then
    pts = [b2g(o.matrix_world @ Vector(c)) for o in shown for c in o.bound_box]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    ground = layout["ground_y"]
    # Human reference: 4 x 18 x 3 units, standing on the ground off the right (-x) front corner, where
    # the three-quarter camera (from the front-left) shows it beside the vehicle, not in front of it.
    hx = lo[0] - 8
    hz = hi[2] - 3
    box("ref_human", (hx - 4, ground, hz - 1.5), (hx, ground + HUMAN_HEIGHT, hz + 1.5), "human")
    span = max(hi[0] - lo[0] + 12, hi[2] - lo[2], hi[1] - ground)
    box("ref_ground", (lo[0] - 4 * span, ground - 0.5, lo[2] - 4 * span), (hi[0] + 4 * span, ground, hi[2] + 4 * span),
        layout.get("ground_role", "ground"))
    target = g((lo[0] - 12 + hi[0]) / 2, (ground + hi[1]) / 2, (lo[2] + hi[2]) / 2)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x, scene.render.resolution_y = 1400, 1000
    scene.render.image_settings.file_format = "PNG"
    sh = scene.display.shading
    sh.light = "STUDIO"
    sh.color_type = "OBJECT"
    sh.show_shadows = True
    sh.show_cavity = True
    sh.show_object_outline = True
    scene.display.render_aa = "8"
    os.makedirs(os.path.dirname(png), exist_ok=True)
    fit = shown + [bpy.data.objects["ref_human"]]
    _shoot(target, g(1.0, 0.75, 1.0), fit, png)   # from the front-left, above
    # Optional cutaway from the rear-left, with some parts hidden (a roof), to show the inside.
    hide = layout.get("cutaway_hide")
    if hide:
        for p in parts:
            if p.file in hide:
                for o in p.objs:
                    o.hide_render = True
        _shoot(target, g(1.0, 1.1, -1.0), fit, png.replace(".png", "_cutaway.png"))


def _shoot(target, direction, fit, png):
    """Render an orthographic view along -direction, framed to the objects in `fit`."""
    scene = bpy.context.scene
    direction = direction.normalized()
    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam_data.clip_end = 5000
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    cam.location = target + direction * 1000
    cam.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    vs = [inv @ (o.matrix_world @ Vector(c)) for o in fit for c in o.bound_box]
    x0, x1 = min(q.x for q in vs), max(q.x for q in vs)
    y0, y1 = min(q.y for q in vs), max(q.y for q in vs)
    aspect = scene.render.resolution_x / scene.render.resolution_y
    cam.location = cam.matrix_world @ Vector(((x0 + x1) / 2, (y0 + y1) / 2, 0))
    cam_data.ortho_scale = max(x1 - x0, (y1 - y0) * aspect) * 1.12
    scene.render.filepath = png
    bpy.ops.render.render(write_still=True)


def run(name, parts, layout):
    """Export, preview, re-import and summarise. Output dir: argv after '--', else <repo>/out."""
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[0]) if argv else os.path.join(os.path.dirname(__file__), "..", "..", "out")
    mesh_dir = os.path.join(out, "meshes")
    png = os.path.join(out, "previews", f"{name}.png")
    os.makedirs(mesh_dir, exist_ok=True)
    paths = [_export(p, mesh_dir) for p in parts]
    _preview(name, parts, layout, png)
    report = {"vehicle": name, "units": "10 cm; VF space x left, y up, z forward", "material": MATERIAL,
              "preview": os.path.relpath(png, out).replace("\\", "/"), "layout": layout, "meshes": []}
    if layout.get("cutaway_hide"):
        report["preview_cutaway"] = report["preview"].replace(".png", "_cutaway.png")
    drawn = 0
    for p, path in zip(parts, paths):
        kb.clear_scene()
        objs = kb.import_mesh(path, materials=True)
        summ = kb.summary(objs)
        pts = [b2g(o.matrix_world @ v.co) for o in objs if o.type == "MESH" for v in o.data.vertices]
        lo = [round(min(q[i] for q in pts), 2) for i in range(3)]
        hi = [round(max(q[i] for q in pts), 2) for i in range(3)]
        tris = sum(s["tris"] for s in summ)
        copies = len(p.instances) if p.instances else 1
        drawn += tris * copies
        print(f"VERIFY {p.file}: {json.dumps(summ)} game_bounds {lo}..{hi}")
        report["meshes"].append({
            "file": "meshes/" + p.file, "origin_in_vehicle": list(p.origin), "copies_drawn": copies,
            "tris": tris, "materials": sorted({m for s in summ for m in s["materials"]}),
            "kb_summary": summ, "bounds_game_units": [lo, hi],
            "size_m": [round((hi[i] - lo[i]) / 10, 2) for i in range(3)], "note": p.note,
        })
    report["tris_drawn_total"] = drawn
    with open(os.path.join(mesh_dir, f"{name}.summary.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print(f"BUILD OK {name}: {len(parts)} meshes, {drawn} triangles drawn, preview {png}")
