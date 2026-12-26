"""Armoured carrier: a six-wheeled, eight-seat troop carrier with a rear ramp, a roof gun ring and a
walkable roof, laid out so it can grow into a mobile base (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_carrier.py -- <out dir>
Writes <out>/meshes/mv_carrier_{body,roof,ramp,hatch,turret,steer,wheel}.mesh, the summary JSON and the
preview PNG. Space: VF vehicle space (units of 10 cm, +x left, y up, z forward, origin at the physics box's
middle). The physics box's top is the main deck (VF: "the deck is the top of this box").

Mobile-base allowance (see docs/vf-vehicle-requirements.md, PR #2 "decks of several levels"):
- main deck (level 0) = the troop floor at y 3.5, x -11..11, z -39..9, entered by the rear ramp;
- the roof's walking surface is at y 24.5 = 3.5 + 21 (DeckDefinition.LevelGap: 19 headroom + 2 floor),
  so the roof can become level 1 without changing the hull;
- the roof is its own mesh (tag it VehiclePart.Level = 1 for the cutaway), and so is the turret;
- a 45-degree stair 10 wide fits inside along +x (foot at z -30, head at z -9, 8-unit landings both
  ends); the roof hatch sits over its head. Using it means taking out the +x bench and folding the
  -x one, so the way past the stairwell stays at least 8 wide.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_carrier"
SIZE = (28, 7, 80)                         # physics box: 2.8 x 0.7 x 8.0 m, y -3.5..3.5
R, W = 4.5, 3.4
HX, HY = 12.0, -2.0
AXLES = (26.0, 4.0, -22.0)
GROUND = HY - R                            # -6.5
DECK = 3.5                                 # main deck = top of the physics box
ROOF = DECK + 21.0                         # 24.5: level-1 floor height (LevelGap 21)
WALL_IN, WALL_OUT = 11.0, 12.6
CAB_Z0, CAB_Z1, CAB_TOP = 10.0, 30.0, 18.0
RAMP_HINGE, RAMP_W, RAMP_L = (0.0, DECK, -40.0), 16.0, 20.0
HATCH_HINGE = (6.0, ROOF, -17.0)
TURRET_PIVOT = (0.0, ROOF, 2.0)
STEER_PIVOT, STEER_AXIS = (-5.5, 10.6, 21.4), (0, 0.6, -0.8)
SEATS = [
    {"name": "Driver", "feet": (-5.5, DECK, 16.0), "driver": True, "side": -1},
    {"name": "Commander", "feet": (5.5, DECK, 16.0), "side": 1},
] + [
    {"name": f"Troop {side} {i + 1}", "feet": (sx * 9.2, DECK, z), "yaw": -sx * math.pi / 2, "side": sx,
     "exit": (0.0, DECK, -48.0)}
    for sx, side in ((1, "left"), (-1, "right")) for i, z in enumerate((-4.0, -14.0, -24.0))
]

v.start()
B, H, rod = v.box, v.hull, v.rod
body = []
# Lower hull between the wheels (the physics box), the deck slab over it, sponson floors over the wheels.
body.append(H("belly", [(x * s, y, z) for s in (1, -1) for (x, y, z) in
                        ((9.4, -3.5, -37.0), (9.4, -3.5, 33.0), (10.0, 2.5, -40.0), (10.0, 2.5, 40.0))], "dark"))
body.append(B("deck_slab", (-WALL_OUT, 2.5, -40.0), (WALL_OUT, DECK, CAB_Z1), "metal"))
# Engine bay and glacis in front of the cab.
body.append(H("glacis", [(x * s, y, z) for s in (1, -1) for (x, y, z) in
                         ((10.0, -3.0, 37.0), (WALL_OUT, 2.5, CAB_Z1), (WALL_OUT, 12.0, CAB_Z1),
                          (11.0, 9.0, 36.0), (10.0, 3.0, 43.0))], "paint"))
body.append(B("grille", (-6.0, 3.6, 42.0), (6.0, 6.6, 43.4), "dark"))
for s in (1, -1):
    body.append(v.cylinder(f"lamp{s}", (s * 8.2, 7.6, 39.0), 1.1, 1.0, axis=(0, 0.2, 1), seg=8, role="glass"))
    body.append(B(f"lampcage{s}", (s * 8.2 - 1.6, 6.2, 39.6), (s * 8.2 + 1.6, 9.0, 40.4), "rust"))
    body.append(rod(f"stack{s}", (s * 11.6, 8.0, 31.0), (s * 11.6, 21.0, 30.0), 0.7, 6, "dark"))
body.append(B("bumper", (-12.8, -2.0, 42.0), (12.8, 1.0, 45.0), "rust"))
# Cab: walls, sloped vision plate with slits, roof.
for s in (1, -1):
    body.append(B(f"cab_wall{s}", (s * WALL_IN, DECK, CAB_Z0), (s * WALL_OUT, CAB_TOP, CAB_Z1), "paint"))
    body.append(B(f"cab_slit{s}", (s * WALL_OUT, 12.5, 14.0), (s * (WALL_OUT + 0.2), 13.5, 24.0), "dark"))
body.append(H("vision_plate", [(x, y, z) for x in (-WALL_OUT, WALL_OUT) for (y, z) in
                               ((12.0, CAB_Z1), (CAB_TOP, CAB_Z1 - 4.0), (12.0, CAB_Z1 - 1.2), (CAB_TOP, CAB_Z1 - 5.2))], "paint"))
body.append(B("front_slit", (-9.0, 14.4, CAB_Z1 - 2.4), (9.0, 15.4, CAB_Z1 - 1.6), "dark"))
body.append(B("cab_roof", (-WALL_OUT, CAB_TOP, CAB_Z0), (WALL_OUT, CAB_TOP + 1.2, CAB_Z1 - 4.0), "paint"))
body.append(B("dash", (-10.0, 8.0, 24.0), (10.0, 11.0, 26.0), "dark"))
# Troop compartment: side walls (headroom 19 over the deck), front bulkhead above the cab roof, rear
# wall either side of the ramp opening (16 wide, full height).
for s in (1, -1):
    body.append(B(f"wall{s}", (s * WALL_IN, DECK, -40.0), (s * WALL_OUT, ROOF - 2.0, CAB_Z0), "paint"))
    body.append(B(f"rear{s}", (s * 8.0, DECK, -40.6), (s * WALL_OUT, ROOF - 2.0, -39.4), "paint"))
    for i, z in enumerate((-6.0, -18.0, -30.0)):
        body.append(B(f"port{s}_{i}", (s * WALL_OUT, 14.0, z - 1.5), (s * (WALL_OUT + 0.2), 15.2, z + 1.5), "dark"))
    for i, (z0, z1, y0, y1) in enumerate(((-36.0, -27.0, 6.0, 12.0), (-20.0, -9.0, 5.0, 10.5), (-2.0, 6.0, 7.0, 13.0))):
        body.append(B(f"plate{s}_{i}", (s * WALL_OUT, y0, z0), (s * (WALL_OUT + 0.5), y1, z1), "rust"))
body.append(B("bulkhead", (-WALL_OUT, CAB_TOP, CAB_Z0 - 0.6), (WALL_OUT, ROOF - 2.0, CAB_Z0 + 0.6), "paint"))
# Sponsons/mudguards over the wheels, with stowage on them.
for s in (1, -1):
    body.append(B(f"guard{s}", (s * WALL_OUT, 3.0, -31.0), (s * 14.6, 3.8, 33.0), "dark"))
    for i, z in enumerate((-29.0, -12.0, 14.0)):
        body.append(B(f"stow{s}_{i}", (s * 12.8, 3.8, z), (s * 14.4, 6.6, z + 6.0), "wood" if i == 1 else "rust"))
# Benches along the walls (cushion tops 4.5 over the feet) and the crew seats.
for s in (1, -1):
    body.append(B(f"bench{s}", (s * 10.6, DECK + 3.4, -28.0), (s * 5.4, DECK + 4.5, 0.0), "hide"))
    body.append(B(f"bench_base{s}", (s * 10.6, DECK, -28.0), (s * 7.0, DECK + 3.4, 0.0), "dark"))
    body.append(B(f"bench_back{s}", (s * WALL_IN, DECK + 4.5, -28.0), (s * 10.2, DECK + 11.0, 0.0), "hide"))
    x = s * 5.5
    body.append(B(f"crew_cushion{s}", (x - 2.2, DECK + 3.4, 15.0), (x + 2.2, DECK + 4.5, 20.0), "hide"))
    body.append(B(f"crew_base{s}", (x - 1.8, DECK, 15.4), (x + 1.8, DECK + 3.4, 19.4), "dark"))
    body.append(H(f"crew_back{s}", [(x + dx, y, z) for dx in (-2.2, 2.2) for (y, z) in
                                    ((DECK + 4.5, 15.0), (DECK + 4.5, 14.2), (DECK + 11.0, 14.2), (DECK + 11.0, 13.4))], "hide"))
body.append(B("tow_hitch", (-1.5, -2.0, -42.0), (1.5, 0.0, -40.0), "dark"))

# Roof: its own mesh, the future level-1 floor (top at ROOF), with a low parapet and the hatch opening.
roof = []
hx0, hx1, hz0, hz1 = 1.0, 11.0, -17.0, -9.0          # hatch opening over the future stairs' head
roof.append(B("roof_fore", (-WALL_OUT, ROOF - 2.0, hz1), (WALL_OUT, ROOF, CAB_Z0 + 0.6), "paint"))
roof.append(B("roof_aft", (-WALL_OUT, ROOF - 2.0, -40.6), (WALL_OUT, ROOF, hz0), "paint"))
roof.append(B("roof_mid_r", (-WALL_OUT, ROOF - 2.0, hz0), (hx0, ROOF, hz1), "paint"))
roof.append(B("roof_mid_l", (hx1, ROOF - 2.0, hz0), (WALL_OUT, ROOF, hz1), "paint"))
for s in (1, -1):
    roof.append(B(f"parapet{s}", (s * (WALL_OUT - 0.6), ROOF, -40.6), (s * WALL_OUT, ROOF + 1.6, CAB_Z0 + 0.6), "rust"))
roof.append(B("parapet_aft", (-WALL_OUT, ROOF, -40.6), (WALL_OUT, ROOF + 1.6, -40.0), "rust"))
roof.append(B("roof_crate", (-10.0, ROOF, -38.0), (-4.0, ROOF + 4.0, -32.0), "wood"))
roof.append(v.cylinder("roof_drum", (-8.0, ROOF + 2.4, -28.0), 2.0, 4.8, axis=(0, 1, 0), seg=10, role="rust"))

# Ramp: origin on the hinge line's middle, top surface at y 0 there, lying along -z when flat.
rx, ry, rz = RAMP_HINGE
ramp = [B("plate", (rx - RAMP_W / 2, ry - 1.0, rz - RAMP_L), (rx + RAMP_W / 2, ry, rz), "metal")]
for s in (1, -1):
    ramp.append(B(f"edge{s}", (rx + s * (RAMP_W / 2 - 0.8), ry, rz - RAMP_L), (rx + s * RAMP_W / 2, ry + 0.8, rz), "dark"))
for i in range(6):
    z = rz - 2.0 - i * 3.2
    ramp.append(B(f"cleat{i}", (rx - RAMP_W / 2 + 0.8, ry, z - 0.4), (rx + RAMP_W / 2 - 0.8, ry + 0.4, z + 0.4), "rust"))

# Roof hatch lid: origin on its hinge, lid lying along +z (closed).
hx, hy, hz = HATCH_HINGE
hatch = [B("lid", (hx0 + 0.2, hy - 0.2, hz0 + 0.2), (hx1 - 0.2, hy + 0.6, hz1 - 0.2), "rust"),
         B("handle", (hx - 1.5, hy + 0.6, hz1 - 2.0), (hx + 1.5, hy + 1.2, hz1 - 1.4), "dark")]

# Turret: ring, boxy scrap shield, pintle and a gun stub; origin at the ring's pivot.
px, py, pz = TURRET_PIVOT
turret = [v.ring("ring", (px, py + 0.6, pz), 4.2, 0.6, axis=(0, 1, 0), seg=16, tube_seg=4, role="dark"),
          rod("pintle", (px, py + 0.6, pz), (px, py + 5.2, pz + 1.0), 0.5, 6, "metal"),
          B("gun_body", (px - 0.9, py + 4.4, pz - 2.0), (px + 0.9, py + 6.0, pz + 1.6), "dark"),
          rod("gun_stub", (px, py + 5.2, pz), (px, py + 5.4, pz + 9.0), 0.45, 6, "dark")]
for i, (x0, x1, z0, z1) in enumerate(((-4.2, 4.2, 4.0, 4.6), (3.8, 4.4, -1.0, 4.4), (-4.4, -3.8, -1.0, 4.4))):
    turret.append(H(f"shield{i}", [(px + x, py + y, pz + z) for x in (x0, x1) for z in (z0, z1) for y in (1.2, 8.0)], "rust"))

steer = [v.ring("steer_ring", STEER_PIVOT, 2.0, 0.28, axis=STEER_AXIS, seg=12, tube_seg=4, role="dark"),
         rod("steer_column", (-5.5, 8.6, 24.0), STEER_PIVOT, 0.28, 4, "dark")]
wheel = v.wheel("wheel", R, W, seg=16)

wheels = [{"hub": (s * HX, HY, z), "mirrored": s < 0, "steers": z == AXLES[0], "driven": True} for z in AXLES for s in (1, -1)]
parts = [
    v.Part(f"{NAME}_body.mesh", body, note="VehiclePart, Offset 0 (hull, cab, walls, benches)"),
    v.Part(f"{NAME}_roof.mesh", roof, note="VehiclePart, Offset 0; tag Level = 1 once the roof is a deck level (PR #2)"),
    v.Part(f"{NAME}_ramp.mesh", ramp, origin=RAMP_HINGE, preview_turn=math.radians(30),
           note=f"RampDefinition.Mesh: Hinge {RAMP_HINGE}, Width {RAMP_W}, Length {RAMP_L}; origin on the hinge, flat along -z"),
    v.Part(f"{NAME}_hatch.mesh", hatch, origin=HATCH_HINGE,
           note=f"VehiclePart, Offset {HATCH_HINGE}; optional PartMotion(Ramp) about x to open with the ramp"),
    v.Part(f"{NAME}_turret.mesh", turret, origin=TURRET_PIVOT,
           note=f"roof ring + shield, origin at the pivot {TURRET_PIVOT}: VehicleMount / carriage Turning part"),
    v.Part(f"{NAME}_steer.mesh", steer,
           note=f"VehiclePart with PartMotion(Steer), Pivot {STEER_PIVOT}, Axis {STEER_AXIS}, modelled in place"),
    v.Part(f"{NAME}_wheel.mesh", wheel, instances=[(w["hub"], w["mirrored"]) for w in wheels],
           note=f"WheelDefinition.Mesh; MeshSize = ({R}, {W}); Mirrored on the -x wheels"),
]
layout = {
    "size": SIZE, "ground_y": GROUND, "wheel_radius": R, "wheel_width": W, "wheels": wheels,
    "wheel_mount_note": "mount = hub + 1.8 in y with the default Travel/Rest",
    "seats": SEATS, "steer": {"pivot": STEER_PIVOT, "axis": STEER_AXIS}, "turret_pivot": TURRET_PIVOT,
    "deck": {"min_xz": (-WALL_IN, -39.0), "max_xz": (WALL_IN, 9.0), "height": DECK},
    "ramp": {"hinge": RAMP_HINGE, "width": RAMP_W, "length": RAMP_L, "side": "Back",
             "drop_to_ground": DECK - GROUND, "slope_deg": round(math.degrees(math.asin((DECK - GROUND) / RAMP_L)), 1)},
    "suggested_boxes": [
        {"centre": (11.8, 13.5, -15.0), "size": (1.6, 21, 50), "what": "left wall (thin, so the deck between stays open)"},
        {"centre": (-11.8, 13.5, -15.0), "size": (1.6, 21, 50), "what": "right wall"},
        {"centre": (0, 23.5, -15.0), "size": (25.2, 2, 50), "what": "roof slab"},
        {"centre": (0, 10.75, 20.0), "size": (25.2, 14.5, 20), "what": "cab"},
    ],
    "future_levels": {
        "roof_level": {"number": 1, "height": ROOF, "areas": [[(-WALL_IN, -40.0), (WALL_IN, 10.0)]]},
        "stairs": {"lower": 0, "bottom": (6.0, -30.0), "upper": 1, "top": (6.0, -9.0), "width": 10,
                   "note": "45 deg, 8-unit landings at z -38..-30 and -9..-1; needs the +x bench out and the -x bench folded"},
        "roof_mesh_level_tag": f"{NAME}_roof.mesh and {NAME}_turret.mesh -> VehiclePart.Level = 1",
    },
    "medium": "ground",
    "cutaway_hide": [f"{NAME}_roof.mesh", f"{NAME}_hatch.mesh", f"{NAME}_turret.mesh"],
}
v.run(NAME, parts, layout)
