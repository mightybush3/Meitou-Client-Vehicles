"""Light utility truck: a wide, low four-seat cab truck with a roof gun ring and a short bed (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_utiltruck.py -- <out dir>
Writes <out>/meshes/mv_utiltruck_{body,wheel,steer,turret}.mesh, the summary JSON and the preview PNG.
Space: VF vehicle space (units of 10 cm, +x left, y up, z forward, origin at the physics box's middle).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_utiltruck"
SIZE = (21, 8, 46)                         # physics box: 2.1 x 0.8 x 4.6 m
R, W = 4.3, 3.0
HX, HY, HF, HR = 8.3, -4.4, 14.5, -14.0
GROUND = HY - R                            # -8.7
FLOOR = -4.0
ROOF = 12.0
TURRET_PIVOT = (0.0, ROOF, -5.5)
STEER_PIVOT, STEER_AXIS = (-4.6, 4.6, 3.8), (0, 0.75, -0.66)
SEATS = [
    {"name": "Driver", "feet": (-4.6, FLOOR, -1.5), "driver": True, "side": -1},
    {"name": "Passenger", "feet": (4.6, FLOOR, -1.5), "side": 1},
    {"name": "Rear right", "feet": (-4.6, FLOOR, -10.5), "side": -1},
    {"name": "Rear left", "feet": (4.6, FLOOR, -10.5), "side": 1},
    {"name": "Gunner", "feet": (0.0, -1.0, -6.0), "secured": False, "pose": "stand",
     "note": "stands on a step in the roof ring, shoulders out; works the turret at TURRET_PIVOT"},
]

v.start()
B, H = v.box, v.hull
body = []
# Underbody and rails.
body.append(B("underbody", (-7.0, -4.8, -22.0), (7.0, -3.2, 22.0), "dark"))
body.append(B("floor", (-9.4, -4.4, -13.0), (9.4, FLOOR, 6.0), "metal"))
# Wide flat bonnet that covers the front wheels, with a grille fascia and a heavy bumper.
body.append(H("bonnet", [(x * sx, y, z) for sx in (1, -1) for (x, y, z) in
                         ((10.3, 0.2, 6.5), (10.3, 5.2, 6.5), (10.0, 0.2, 22.5), (10.0, 3.8, 22.5))], "paint"))
body.append(B("fascia", (-6.4, -4.2, 20.5), (6.4, 3.4, 22.8), "dark"))
for i, x in enumerate((-4.5, -1.5, 1.5, 4.5)):
    body.append(B(f"slat{i}", (x - 0.5, -3.6, 22.8), (x + 0.5, 2.8, 23.2), "metal"))
body.append(B("bumper_f", (-10.6, -4.6, 23.0), (10.6, -1.6, 25.0), "rust"))
body.append(B("winch", (-2.6, -1.6, 23.2), (2.6, 0.6, 24.8), "dark"))
for s in (1, -1):
    body.append(v.cylinder(f"lamp{s}", (s * 8.0, 2.6, 22.7), 1.0, 0.8, axis=(0, 0, 1), seg=8, role="glass"))
    # Rockers between the wheel arches, and flares over the arches.
    body.append(B(f"rocker{s}", (s * 8.6, -4.6, -9.5), (s * 10.0, -1.0, 9.5), "dark"))
    body.append(B(f"flare_f{s}", (s * 9.6, -0.6, HF - 5.0), (s * 10.8, 0.6, HF + 5.0), "rust"))
    body.append(B(f"flare_r{s}", (s * 9.6, -0.6, HR - 5.0), (s * 10.8, 0.6, HR + 5.0), "rust"))
# Cab: slab sides with window gaps, sloped windscreen, roof with a hatch opening for the ring.
for s in (1, -1):
    body.append(B(f"cab_side{s}", (s * 9.4, -1.0, -13.0), (s * 10.0, 5.4, 6.5), "paint"))
    body.append(B(f"door_patch{s}", (s * 10.0, 0.0, -4.0), (s * 10.2, 4.4, 2.5), "rust"))
    body.append(B(f"door_patch_r{s}", (s * 10.0, -0.4, -11.5), (s * 10.2, 3.6, -6.0), "metal"))
    for i, z in enumerate((-12.6, -4.6)):
        body.append(B(f"pillar{s}_{i}", (s * 9.4, 5.4, z - 0.4), (s * 10.0, ROOF, z + 0.4), "dark"))
    body.append(H(f"a_pillar{s}", [(s * 9.4, 5.4, 6.5), (s * 10.0, 5.4, 6.5), (s * 9.4, ROOF, 3.0), (s * 10.0, ROOF, 3.0),
                                   (s * 9.4, 5.4, 5.6), (s * 10.0, 5.4, 5.6), (s * 9.4, ROOF, 2.2), (s * 10.0, ROOF, 2.2)], "dark"))
body.append(H("windscreen", [(x, y, z) for x in (-9.4, 9.4) for (y, z) in ((5.2, 6.6), (ROOF, 3.1), (5.2, 6.2), (ROOF, 2.7))], "glass"))
# Scrap grille bars welded over the windscreen (Kenshi look: nobody has new glass).
for i, x in enumerate((-6.6, -3.2, 3.2, 6.6)):
    body.append(v.rod(f"ws_bar{i}", (x, 5.4, 7.0), (x, ROOF - 0.2, 3.5), 0.3, 4, "rust"))
body.append(v.rod("ws_bar_cross", (-9.2, 8.6, 5.3), (9.2, 8.6, 5.3), 0.3, 4, "rust"))
body.append(B("cab_back", (-10.0, -1.0, -13.4), (10.0, ROOF, -12.8), "paint"))
roof_lo, roof_hi = ROOF, ROOF + 1.0
body.append(B("roof_front", (-10.0, roof_lo, -2.0), (10.0, roof_hi, 3.0), "paint"))
body.append(B("roof_rear", (-10.0, roof_lo, -13.4), (10.0, roof_hi, -9.0), "paint"))
for s in (1, -1):
    body.append(B(f"roof_side{s}", (s * 3.6, roof_lo, -9.0), (s * 10.0, roof_hi, -2.0), "paint"))
body.append(B("dash", (-9.4, 2.0, 5.0), (9.4, 5.2, 6.6), "dark"))
body.append(B("tunnel", (-1.8, FLOOR, -4.0), (1.8, -2.6, 5.0), "dark"))
body.append(B("gunner_step", (-2.4, FLOOR, -8.0), (2.4, -1.0, -4.0), "metal"))
# Seats.
for s in (1, -1):
    for z in (-1.5, -10.5):
        x = s * 4.6
        body.append(B(f"cushion{s}_{z}", (x - 2.1, FLOOR + 3.4, z - 1.0), (x + 2.1, FLOOR + 4.5, z + 4.0), "hide"))
        body.append(B(f"base{s}_{z}", (x - 1.7, FLOOR, z - 0.6), (x + 1.7, FLOOR + 3.4, z + 3.4), "dark"))
        body.append(H(f"back{s}_{z}", [(x + dx, y, zz) for dx in (-2.1, 2.1) for (y, zz) in
                                       ((FLOOR + 4.5, z - 1.0), (FLOOR + 4.5, z - 1.8), (FLOOR + 10.5, z - 1.8), (FLOOR + 10.5, z - 2.6))], "hide"))
# Short bed behind the cab: raised floor over the rear axle, low sides, tailgate, spare and cans.
body.append(B("bed_floor", (-9.6, -1.2, -23.0), (9.6, 1.0, -13.4), "metal"))
for s in (1, -1):
    body.append(B(f"bed_side{s}", (s * 9.4, 1.0, -23.0), (s * 10.0, 4.6, -13.4), "paint"))
body.append(B("tailgate", (-10.0, -1.2, -23.6), (10.0, 4.6, -23.0), "rust"))
body.append(B("bumper_r", (-10.2, -4.2, -24.4), (10.2, -1.6, -23.0), "dark"))
body.append(v.cylinder("spare", (0.0, 5.4, -17.0), 4.2, 2.6, axis=(0, 0, 1), seg=12, role="rubber"))
for i, x in enumerate((-7.2, -5.0, 5.0, 7.2)):
    body.append(B(f"can{i}", (x - 1.0, 1.0, -22.6), (x + 1.0, 4.4, -19.6), "rust"))
body.append(B("crate", (3.0, 1.0, -18.0), (8.6, 4.6, -14.0), "wood"))
body.append(v.rod("exhaust", (-9.8, -3.0, 4.0), (-10.4, 10.0, 0.0), 0.5, 6, "dark"))

wheel = v.wheel("wheel", R, W, seg=14)
steer = [v.ring("steer_ring", STEER_PIVOT, 1.9, 0.26, axis=STEER_AXIS, seg=12, tube_seg=4, role="dark"),
         v.rod("steer_column", (-4.6, 2.6, 5.8), STEER_PIVOT, 0.26, 4, "dark")]
px, py, pz = TURRET_PIVOT
turret = [v.ring("ring", (px, py + 1.4, pz), 3.3, 0.5, axis=(0, 1, 0), seg=14, tube_seg=4, role="dark"),
          v.rod("pintle", (px, py + 1.4, pz), (px, py + 4.6, pz + 1.0), 0.45, 6, "metal"),
          v.rod("gun_stub", (px, py + 4.6, pz - 1.2), (px, py + 4.8, pz + 6.5), 0.4, 6, "dark"),
          v.box("gun_body", (px - 0.8, py + 4.0, pz - 1.6), (px + 0.8, py + 5.4, pz + 1.6), "dark")]
for i, (x0, x1, z0, z1) in enumerate(((-3.0, 3.0, 2.8, 3.2), (2.6, 3.4, 0.4, 3.0), (-3.4, -2.6, 0.4, 3.0))):
    turret.append(v.hull(f"shield{i}", [(px + x, py + y, pz + z) for x in (x0, x1) for z in (z0, z1) for y in (2.0, 6.8)], "rust"))

wheels = [{"hub": (s * HX, HY, z), "mirrored": s < 0, "steers": z > 0, "driven": True} for z in (HF, HR) for s in (1, -1)]
parts = [
    v.Part(f"{NAME}_body.mesh", body, note="VehiclePart, Offset 0"),
    v.Part(f"{NAME}_wheel.mesh", wheel, instances=[(w["hub"], w["mirrored"]) for w in wheels],
           note=f"WheelDefinition.Mesh; MeshSize = ({R}, {W}); Mirrored on the -x wheels"),
    v.Part(f"{NAME}_steer.mesh", steer,
           note=f"VehiclePart with PartMotion(Steer), Pivot {STEER_PIVOT}, Axis {STEER_AXIS}, modelled in place"),
    v.Part(f"{NAME}_turret.mesh", turret, origin=TURRET_PIVOT,
           note=f"roof ring + shield, origin at the ring's pivot {TURRET_PIVOT}: a VehicleMount / carriage Turning part; "
                "the gun itself comes from the weapon component"),
]
layout = {
    "size": SIZE, "ground_y": GROUND, "wheel_radius": R, "wheel_width": W, "wheels": wheels,
    "wheel_mount_note": "mount = hub + 1.8 in y with the default Travel/Rest",
    "seats": SEATS, "steer": {"pivot": STEER_PIVOT, "axis": STEER_AXIS}, "turret_pivot": TURRET_PIVOT,
    "suggested_boxes": [{"centre": (0, 8.5, -5.0), "size": (20, 9, 17), "what": "cab over the physics box"}],
    "medium": "ground",
}
v.run(NAME, parts, layout)
