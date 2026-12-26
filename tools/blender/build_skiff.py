"""River skiff: an open, four-seat scrap boat with a tiller outboard and a canvas awning (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_skiff.py -- <out dir>
Writes <out>/meshes/mv_skiff_{body,motor,screw}.mesh, the summary JSON and the preview PNG.
Space: VF vehicle space (units of 10 cm, +x left, y up, z forward, origin at the physics box's middle).
The hull is built from closed convex pieces (lower hull up to the floor, side bulwarks, a solid
bow with a foredeck), so every face points the right way with no open shells. VF floats the
physics box (WaterHull, Draft) and can also take a closed hull mesh of the mod's own (HullForm);
this visual mesh is not that.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_skiff"
SIZE = (16, 6, 50)                         # physics box: 1.6 x 0.6 x 5.0 m, y -3..3
DRAFT = 1.5                                # the box's bottom floats 0.15 m deep: waterline y -1.5
WATERLINE = -SIZE[1] / 2 + DRAFT
FLOOR = 0.0                                # floor boards' top, where feet go (stays over the water)
MOTOR_PIVOT = (0.0, 3.0, -25.8)            # the outboard swings about y here (PartMotion Rudder)
SCREW_HUB = (0.0, -4.4, -28.2)
SEATS = [
    {"name": "Helm", "feet": (-3.4, FLOOR, -20.0), "driver": True, "side": -1, "secured": False},
    {"name": "Aft passenger", "feet": (3.4, FLOOR, -20.0), "side": 1, "secured": False},
    {"name": "Mid right", "feet": (-3.4, FLOOR, -6.5), "side": -1, "secured": False},
    {"name": "Mid left", "feet": (3.4, FLOOR, -6.5), "side": 1, "secured": False},
]
# Cockpit sections: z, half-width at the sheer, sheer y, half-width at the floor, chine half-width, chine y, keel y.
COCKPIT = [(-25.0, 7.4, 3.0, 7.2, 6.6, -2.0, -3.0), (-12.0, 8.0, 3.0, 7.8, 7.2, -2.2, -3.2),
           (5.0, 7.8, 3.2, 7.6, 6.8, -2.1, -3.2), (14.0, 6.6, 3.6, 6.3, 5.0, -1.6, -3.0)]
# Solid bow sections: z, half-width at the sheer, sheer y, chine half-width, chine y, keel y.
BOW = [(14.0, 6.6, 3.6, 5.0, -1.6, -3.0), (20.0, 4.6, 4.2, 2.8, -0.6, -2.2),
       (25.0, 1.8, 4.8, 0.8, 1.2, 0.4), (27.5, 0.3, 5.2, 0.2, 3.0, 2.6)]

v.start()
B, H, rod = v.box, v.hull, v.rod
body = []
under = FLOOR - 0.3
for i, (a, b) in enumerate(zip(COCKPIT, COCKPIT[1:])):
    pts = []
    for (z, _hw, _sy, hwf, chw, chy, ky) in (a, b):
        pts += [(hwf, under, z), (-hwf, under, z), (chw, chy, z), (-chw, chy, z), (0.0, ky, z)]
    body.append(H(f"hull{i}", pts, "rust" if i == 1 else "paint"))
    for s in (1, -1):  # side bulwark: floor edge up to the sheer, 0.5 thick
        q = []
        for (z, hw, sy, hwf, *_rest) in (a, b):
            q += [(s * hwf, under, z), (s * hw, sy, z), (s * (hwf - 0.5), under, z), (s * (hw - 0.5), sy, z)]
        body.append(H(f"bulwark{s}_{i}", q, "paint"))
        za, zb = a[0], b[0]
        hw = min(a[1], b[1])
        body.append(B(f"rubrail{s}_{i}", (s * hw, a[2] - 0.6, za), (s * (hw + 0.4), a[2] - 0.1, zb), "dark"))
for i, (a, b) in enumerate(zip(BOW, BOW[1:])):
    pts = []
    for (z, hw, sy, chw, chy, ky) in (a, b):
        pts += [(hw, sy, z), (-hw, sy, z), (chw, chy, z), (-chw, chy, z), (0.0, ky, z)]
    body.append(H(f"bow{i}", pts, "paint"))
body.append(B("transom", (-7.3, under, -25.6), (7.3, 3.0, -25.0), "dark"))
body.append(B("floor", (-6.9, under, -25.0), (6.9, FLOOR, 14.0), "wood"))
# Benches (cushion tops 4.5 over the feet) on supports.
for i, z in enumerate((-20.0, -6.5)):
    body.append(B(f"bench{i}", (-7.4, FLOOR + 3.6, z - 1.0), (7.4, FLOOR + 4.5, z + 4.0), "wood"))
    for s in (1, -1):
        body.append(B(f"bench_leg{i}{s}", (s * 5.0 - 0.6, FLOOR, z + 0.6), (s * 5.0 + 0.6, FLOOR + 3.6, z + 2.4), "dark"))
# Awning over the middle: four poles and a canvas sheet.
for s in (1, -1):
    for z in (-13.0, 3.0):
        body.append(rod(f"pole{s}_{z}", (s * 7.0, FLOOR, z), (s * 6.6, 15.0, z), 0.35, 4, "wood"))
body.append(H("awning", [(x, y, z) for z in (-14.0, 4.0) for (x, y) in ((-7.4, 15.0), (7.4, 15.0), (0.0, 16.4), (0.0, 15.4))], "canvas"))
# Scrap kit: tyre fenders on the sides, crates in the bow well, a lantern post, patches.
for s in (1, -1):
    for z in (-16.0, 0.0):
        body.append(v.ring(f"fender{s}_{z}", (s * 8.4, 0.8, z), 1.5, 0.6, axis=(1, 0, 0), seg=10, tube_seg=4, role="rubber"))
    body.append(B(f"patch{s}", (s * 7.95, -1.6, -9.0), (s * 8.15, 1.6, -3.0), "metal"))
body.append(B("crate", (-5.6, FLOOR, 7.0), (-0.8, FLOOR + 4.0, 12.0), "wood"))
body.append(v.cylinder("barrel", (3.4, FLOOR + 2.6, 9.6), 2.0, 5.2, axis=(0, 1, 0), seg=10, role="rust"))
body.append(rod("lantern_post", (0.0, 4.6, 22.0), (0.0, 10.0, 22.6), 0.3, 4, "wood"))
body.append(B("lantern", (-0.7, 9.4, 21.9), (0.7, 11.0, 23.3), "glass"))
body.append(B("cleat_bow", (-1.2, 5.0, 24.6), (1.2, 5.6, 25.4), "dark"))

# Outboard motor: clamp on the transom, head, leg and skeg, tiller forward to the helm.
mx, my, mz = MOTOR_PIVOT
motor = [B("clamp", (mx - 1.0, my - 1.6, mz - 0.6), (mx + 1.0, my + 0.6, mz + 0.4), "dark"),
         B("head", (mx - 1.7, my + 0.4, mz - 3.6), (mx + 1.7, my + 4.0, mz - 0.4), "rust"),
         B("cowl", (mx - 1.4, my + 4.0, mz - 3.2), (mx + 1.4, my + 4.8, mz - 0.8), "dark"),
         B("leg", (mx - 0.6, SCREW_HUB[1] - 0.6, mz - 2.8), (mx + 0.6, my + 0.4, mz - 1.4), "dark"),
         B("skeg", (mx - 0.3, SCREW_HUB[1] - 1.6, mz - 3.4), (mx + 0.3, SCREW_HUB[1] + 0.6, mz - 0.8), "dark"),
         rod("tiller", (mx - 0.4, my + 2.4, mz - 0.6), (-2.8, FLOOR + 6.0, -21.4), 0.35, 6, "metal")]
sx_, sy_, sz_ = SCREW_HUB
screw = [v.cylinder("boss", SCREW_HUB, 0.45, 1.0, axis=(0, 0, 1), seg=6, role="dark")]
for k in range(3):
    t = 2 * math.pi * k / 3
    tip = (sx_ + 1.6 * math.cos(t), sy_ + 1.6 * math.sin(t), sz_)
    screw.append(H(f"blade{k}", [(sx_ + 0.3 * math.cos(t + d), sy_ + 0.3 * math.sin(t + d), sz_ + dz) for d in (-0.6, 0.6) for dz in (-0.15, 0.15)]
                   + [(tip[0] + 0.5 * math.cos(t + 1.57), tip[1] + 0.5 * math.sin(t + 1.57), sz_ + 0.1), (tip[0], tip[1], sz_ - 0.1)], "metal"))

parts = [
    v.Part(f"{NAME}_body.mesh", body, note="VehiclePart, Offset 0 (hull, benches, awning)"),
    v.Part(f"{NAME}_motor.mesh", motor, origin=MOTOR_PIVOT,
           note=f"VehiclePart, Offset {MOTOR_PIVOT}, PartMotion(Rudder) about y (swings whole with the helm)"),
    v.Part(f"{NAME}_screw.mesh", screw, origin=SCREW_HUB,
           note=f"VehiclePart, Offset {SCREW_HUB}, PartMotion(Screw) about z, Blades 3, Then the motor's swing"),
]
layout = {
    "size": SIZE, "ground_y": WATERLINE, "ground_role": "water", "medium": "water",
    "hull": {"draft": DRAFT, "waterline_y": WATERLINE, "floor_y": FLOOR,
             "form_hint": {"Deadrise": 0.15, "Entrance": 0.3, "BowRise": 0.5, "Transom": 0.95},
             "screw_hub": SCREW_HUB, "screw_diameter": 3.2,
             "buoyancy_check": "16 x 50 x 1.5 units = 1.2 m3 under water x 0.4-0.8 => Mass + DesignLoad about 480-960 kg"},
    "motor_pivot": MOTOR_PIVOT, "seats": SEATS,
}
v.run(NAME, parts, layout)
