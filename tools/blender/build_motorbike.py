"""Motorbike: a one-rider scrap motorbike with a flat-twin engine and a rack (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_motorbike.py -- <out dir>
Writes <out>/meshes/mv_motorbike_{body,fork,wheel}.mesh, the summary JSON and the preview PNG.
Space: VF vehicle space (units of 10 cm, +x left, y up, z forward, origin at the physics box's middle).
The fork (with the front fender, handlebars and lamp) is its own mesh, turned by PartMotion(Steer)
about the steering head; the front wheel itself is steered by VF.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_motorbike"
SIZE = (6, 7, 20)                          # physics box: 0.6 x 0.7 x 2.0 m
R, W = 3.3, 1.3
HY, HF, HR = -3.2, 7.4, -7.0
GROUND = HY - R                            # -6.5
HEAD = (0.0, 3.6, 4.8)                     # steering head (top of the fork's axis)
_ax = (0.0, HEAD[1] - HY, HEAD[2] - HF)
_n = math.hypot(_ax[1], _ax[2])
STEER_AXIS = (0.0, round(_ax[1] / _n, 3), round(_ax[2] / _n, 3))
SEATS = [{"name": "Rider", "feet": (0.0, -3.0, -2.0), "driver": True, "side": 1, "secured": False, "pose": "ride"}]

v.start()
B, H, rod = v.box, v.hull, v.rod
body = []
# Engine: crankcase with two cylinders sticking out sideways, a gearbox behind it.
body.append(B("crankcase", (-1.5, -4.4, -2.0), (1.5, -0.8, 3.0), "dark"))
for s in (1, -1):
    body.append(v.cylinder(f"cyl{s}", (s * 2.4, -2.2, 1.6), 1.0, 1.8, axis=(1, 0, 0), seg=8, role="metal"))
    body.append(B(f"head{s}", (s * 3.2 - 0.3, -3.0, 0.8), (s * 3.2 + 0.3, -1.4, 2.4), "dark"))
    body.append(rod(f"peg{s}", (s * 1.4, -3.6, 0.2), (s * 3.0, -3.6, 0.2), 0.3, 4, "dark"))
body.append(B("gearbox", (-1.2, -3.8, -4.0), (1.2, -1.2, -2.0), "dark"))
# Tank: tapered hull over the frame; scrap patch on top.
body.append(H("tank", [(x * s, y, z) for s in (1, -1) for (x, y, z) in
                       ((1.7, 0.4, 1.0), (1.5, 3.4, 1.4), (1.2, 0.6, 5.0), (1.0, 3.6, 4.6))], "paint"))
body.append(B("tank_patch", (-1.0, 3.5, 2.0), (0.9, 3.8, 3.6), "rust"))
# Frame tubes: backbone, down tubes, seat rails, swingarm.
body.append(rod("backbone", HEAD, (0.0, 1.0, -5.0), 0.4, 6, "dark"))
for s in (1, -1):
    body.append(rod(f"down{s}", (s * 0.4, 3.2, 4.6), (s * 1.0, -4.4, 3.0), 0.35, 6, "dark"))
    body.append(rod(f"cradle{s}", (s * 1.0, -4.4, 3.0), (s * 1.0, -4.0, -3.6), 0.35, 6, "dark"))
    body.append(rod(f"seatrail{s}", (s * 1.0, -1.0, -3.0), (s * 1.0, 1.0, -9.0), 0.3, 6, "dark"))
    body.append(rod(f"swingarm{s}", (s * 1.0, -2.6, -2.4), (s * 1.0, HY, HR), 0.35, 6, "metal"))
    body.append(rod(f"shock{s}", (s * 1.0, HY + 0.4, HR + 1.0), (s * 1.0, 1.0, -5.4), 0.3, 4, "rust"))
# Seat, rear fender, rack with a bag, exhaust on the right.
body.append(B("seat", (-1.8, 0.6, -5.2), (1.8, 1.6, 1.2), "hide"))
body += v.strip("fender_r", [(0.6, -4.4), (0.9, -7.0), (0.3, -9.6), (-1.6, -10.8)], 1.2, 0.35)
body.append(B("rack", (-1.9, 1.2, -10.2), (1.9, 1.5, -5.6), "dark"))
body.append(B("bag", (-1.7, 1.5, -9.8), (1.7, 3.8, -6.2), "canvas"))
body.append(rod("exhaust", (-1.8, -3.4, 2.4), (-2.3, -2.0, -10.0), 0.45, 6, "dark"))
body.append(v.cylinder("taillamp", (0.0, 1.0, -10.4), 0.5, 0.5, axis=(0, 0, 1), seg=6, role="glass"))

# Fork: two legs on the steering axis, clamps, bars, front fender, lamp and a scrap fly screen.
fork = []
for s in (1, -1):
    fork.append(rod(f"leg{s}", (s * 1.1, HY, HF), (s * 1.0, HEAD[1] + 0.6, HEAD[2] - 0.2), 0.38, 6, "metal"))
    fork.append(rod(f"riser{s}", (s * 1.0, HEAD[1] + 0.6, HEAD[2] - 0.2), (s * 1.4, 5.2, 3.6), 0.3, 4, "dark"))
    fork.append(B(f"grip{s}", (s * 2.6 - 0.7, 4.9, 3.3), (s * 2.6 + 0.7, 5.5, 3.9), "rubber"))
fork.append(B("clamp", (-1.5, HEAD[1] + 0.2, HEAD[2] - 0.8), (1.5, HEAD[1] + 0.9, HEAD[2] + 0.4), "dark"))
fork.append(rod("bar", (-3.3, 5.2, 3.6), (3.3, 5.2, 3.6), 0.3, 6, "dark"))
fork += v.strip("fender_f", [(-0.2, 4.6), (0.6, 7.4), (-0.4, 9.8)], 0.9, 0.35)
fork.append(v.cylinder("lamp", (0.0, 2.6, 6.4), 1.0, 1.0, axis=(0, 0.1, 1), seg=8, role="glass"))
fork.append(H("screen", [(x, y, z) for x in (-1.6, 1.6) for (y, z) in ((3.6, 6.4), (6.6, 5.6), (3.6, 6.1), (6.6, 5.3))], "metal"))

wheel = v.wheel("wheel", R, W, seg=14)
wheels = [{"hub": (0.0, HY, HF), "mirrored": False, "steers": True, "driven": False},
          {"hub": (0.0, HY, HR), "mirrored": False, "steers": False, "driven": True}]
parts = [
    v.Part(f"{NAME}_body.mesh", body, note="VehiclePart, Offset 0"),
    v.Part(f"{NAME}_fork.mesh", fork,
           note=f"VehiclePart with PartMotion(Steer), Pivot {HEAD}, Axis {STEER_AXIS} (the rake), modelled in place"),
    v.Part(f"{NAME}_wheel.mesh", wheel, instances=[(w["hub"], w["mirrored"]) for w in wheels],
           note=f"WheelDefinition.Mesh; MeshSize = ({R}, {W}); both wheels share it"),
]
layout = {
    "size": SIZE, "ground_y": GROUND, "wheel_radius": R, "wheel_width": W, "wheels": wheels,
    "wheel_mount_note": "mount = hub + 1.8 in y with the default Travel/Rest; VF's motorcycle example uses Travel 2.5",
    "seats": SEATS, "steer": {"pivot": HEAD, "axis": STEER_AXIS},
    "balance": "needs Balance = new BalanceDefinition() (two wheels in line); lean is VF's own",
    "suggested_mass_size": None, "medium": "ground",
}
v.run(NAME, parts, layout)
