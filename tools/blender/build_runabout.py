"""Open runabout: a small open chassis with a roll bar and an empty rear bay, scrap-built (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_runabout.py -- <out dir>
Writes <out>/meshes/mv_runabout_{body,wheel,steer}.mesh, <out>/meshes/mv_runabout.summary.json and
<out>/previews/mv_runabout.png. Space: VF vehicle space (units of 10 cm, +x left, y up, z forward,
origin at the middle of the physics box).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_runabout"
SIZE = (16, 6, 36)                 # physics box: 1.6 x 0.6 x 3.6 m
R, W = 3.4, 2.4                    # wheel radius and tread width
HX, HY, HF, HR = 6.9, -3.2, 11.5, -11.0   # hub x, hub y at rest, front and rear hub z
GROUND = HY - R                    # -6.6
FLOOR = -2.0                       # where the riders' feet go
SEATS = [
    {"name": "Driver", "feet": (-3.3, FLOOR, -2.0), "driver": True, "side": -1, "secured": False},
    {"name": "Passenger", "feet": (3.3, FLOOR, -2.0), "side": 1, "secured": False},
    {"name": "Rear right", "feet": (-3.3, FLOOR, -11.0), "side": -1, "secured": False},
    {"name": "Rear left", "feet": (3.3, FLOOR, -11.0), "side": 1, "secured": False},
]
STEER_PIVOT, STEER_AXIS = (-3.3, 6.0, 3.6), (0, 0.8, -0.6)

v.start()
body = []
B, H = v.box, v.hull
# Chassis rails and the floor tub.
for s in (1, -1):
    body.append(B(f"rail{s}", (s * 3.0, -3.6, -17.5), (s * 4.6, -2.4, 17.5), "dark"))
body.append(B("floor", (-6.2, -3.0, -14.0), (6.2, FLOOR, 6.0), "metal"))
# Low tub sides with a step-in cut between the seats (lower strip full length, upper pieces apart).
for s in (1, -1):
    body.append(B(f"side_low{s}", (s * 6.2, -3.0, -14.0), (s * 6.8, -0.4, 6.0), "paint"))
    body.append(B(f"side_front{s}", (s * 6.2, -0.4, 0.8), (s * 6.8, 2.0, 6.0), "paint"))
    body.append(B(f"side_rear{s}", (s * 6.2, -0.4, -14.0), (s * 6.8, 2.0, -6.5), "paint"))
    body.append(B(f"patch{s}", (s * 6.8, -2.0, -12.5), (s * 7.0, 1.0, -8.0), "rust"))
body.append(B("tail", (-6.8, -3.0, -14.6), (6.8, 2.0, -14.0), "paint"))
body.append(B("rear_deck", (-6.4, -3.0, -18.0), (6.4, -0.2, -14.6), "dark"))
# Bonnet: a tapered wedge, with a dark grille and a bull bar of tubes.
body.append(H("bonnet", [(x * sx, y, z) for sx in (1, -1) for (x, y, z) in
                         ((6.2, -2.8, 6.0), (6.2, 2.6, 6.0), (5.4, -2.8, 17.0), (5.4, 1.4, 17.0))], "paint"))
body.append(B("grille", (-5.0, -2.6, 17.0), (5.0, 1.2, 17.8), "dark"))
for i, x in enumerate((-3.6, -1.2, 1.2, 3.6)):
    body.append(v.rod(f"grille_bar{i}", (x, -2.4, 17.9), (x, 1.0, 17.9), 0.3, 4, "metal"))
body.append(v.rod("bullbar_top", (-5.8, 0.6, 19.4), (5.8, 0.6, 19.4), 0.45, 6, "rust"))
body.append(v.rod("bullbar_low", (-5.8, -2.6, 19.4), (5.8, -2.6, 19.4), 0.45, 6, "rust"))
for s in (1, -1):
    body.append(v.rod(f"bullbar_post{s}", (s * 4.6, -3.2, 17.6), (s * 4.6, 0.6, 19.4), 0.4, 6, "rust"))
    body.append(v.cylinder(f"lamp{s}", (s * 4.4, 2.0, 17.8), 0.9, 0.8, axis=(0, 0, 1), seg=8, role="glass"))
# Flat fenders over the wheels.
for s in (1, -1):
    body.append(B(f"fender_f{s}", (s * 5.4, 0.6, HF - 4.2), (s * 8.4, 1.1, HF + 4.2), "rust"))
    body.append(B(f"fender_r{s}", (s * 6.8, 0.6, HR - 4.2), (s * 8.4, 1.1, HR + 4.2), "rust"))
# Windscreen frame with a half-height scrap screen.
for s in (1, -1):
    body.append(v.rod(f"ws_post{s}", (s * 5.8, 2.4, 6.4), (s * 5.8, 8.2, 6.0), 0.3, 4, "dark"))
body.append(v.rod("ws_top", (-5.8, 8.2, 6.0), (5.8, 8.2, 6.0), 0.3, 4, "dark"))
body.append(B("ws_glass", (-5.6, 2.6, 6.1), (5.6, 5.8, 6.4), "glass"))
body.append(B("dash", (-6.2, 1.6, 4.6), (6.2, 3.2, 6.0), "dark"))
# Seats: cushion tops 4.5 over the feet, middles 1.5 ahead of them (the chair pose).
for s in (1, -1):
    x = s * 3.3
    body.append(B(f"seat_f{s}", (x - 2.0, FLOOR + 3.4, -3.0), (x + 2.0, FLOOR + 4.5, 2.0), "hide"))
    body.append(B(f"seat_base{s}", (x - 1.6, FLOOR, -2.6), (x + 1.6, FLOOR + 3.4, 1.4), "dark"))
    body.append(H(f"back_f{s}", [(x + dx, y, z) for dx in (-2.0, 2.0) for (y, z) in
                                 ((FLOOR + 4.5, -3.0), (FLOOR + 4.5, -3.8), (FLOOR + 10.0, -3.8), (FLOOR + 10.0, -4.6))], "hide"))
# The rear bay is left empty: the bench and the cargo box are components (build_runabout_parts.py).
# Roll bar behind the front seats, braced back to the tail.
for s in (1, -1):
    body.append(v.rod(f"roll_post{s}", (s * 6.0, 2.0, -5.0), (s * 5.6, 10.5, -5.0), 0.5, 6, "dark"))
    body.append(v.rod(f"roll_brace{s}", (s * 5.6, 10.5, -5.0), (s * 6.0, 2.0, -14.2), 0.45, 6, "dark"))
body.append(v.rod("roll_top", (-5.6, 10.5, -5.0), (5.6, 10.5, -5.0), 0.5, 6, "dark"))
# Scrap kit on the back: spare tyre, cans, exhaust.
body.append(v.ring("spare", (0, 0.4, -19.2), 2.6, 0.8, axis=(0, 0, 1), seg=12, tube_seg=4, role="rubber"))
for i, x in enumerate((-4.6, 4.6)):
    body.append(B(f"can{i}", (x - 1.0, -0.2, -17.6), (x + 1.0, 3.0, -15.2), "rust"))
body.append(v.rod("exhaust", (-5.0, -3.4, -6.0), (-5.6, -3.0, -18.8), 0.45, 6, "dark"))

wheel = v.wheel("wheel", R, W, seg=14)
steer = [v.ring("steer_ring", STEER_PIVOT, 1.8, 0.25, axis=STEER_AXIS, seg=12, tube_seg=4, role="dark"),
         v.rod("steer_column", (-3.3, 2.6, 5.6), STEER_PIVOT, 0.25, 4, "dark")]

wheels = [{"hub": (s * HX, HY, z), "mirrored": s < 0, "steers": z > 0, "driven": z < 0} for z in (HF, HR) for s in (1, -1)]
parts = [
    v.Part(f"{NAME}_body.mesh", body, note="VehiclePart, Offset 0"),
    v.Part(f"{NAME}_wheel.mesh", wheel, instances=[(w["hub"], w["mirrored"]) for w in wheels],
           note=f"WheelDefinition.Mesh; MeshSize = ({R}, {W}); Mirrored on the -x wheels"),
    v.Part(f"{NAME}_steer.mesh", steer,
           note=f"VehiclePart with PartMotion(Steer), Pivot {STEER_PIVOT}, Axis {STEER_AXIS}, modelled in place"),
]
layout = {
    "size": SIZE, "ground_y": GROUND, "wheel_radius": R, "wheel_width": W,
    "wheels": wheels, "wheel_mount_note": "mount = hub + 1.8 in y with the default Travel/Rest",
    "seats": SEATS, "steer": {"pivot": STEER_PIVOT, "axis": STEER_AXIS},
    "suggested_boxes": [], "medium": "ground",
}
v.run(NAME, parts, layout)
