"""The runabout's components: engines, sand tyre, rear bay loads, rear modules and the gun mount (blockout).

Run:  "$BLENDER_EXE" --background --factory-startup --python build_runabout_parts.py -- <out dir>
Writes <out>/meshes/mv_runabout_{engine_scrap,engine_tuned,wheel_sand,bay_bench,bay_cargo,module_cargo,module_passenger,
gunmount}.mesh, their summary and a preview of them side by side. The road tyre is the chassis script's mv_runabout_wheel.mesh.
Space: VF vehicle space, each mesh round its slot's mount (MeitouVehicles src/Runabout.cs).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vkit as v  # noqa: E402

NAME = "mv_runabout_parts"
R, SAND_W = 3.4, 3.6                # the road wheel's radius; the sand tyre is half as wide again

v.start()
B, rod, cyl = v.box, v.rod, v.cylinder

# Engines: the origin is at the bonnet line, so what is under y = 0 hides in the bonnet.
scrap = [B("s_block", (-2.0, -1.4, -2.6), (2.0, 0.8, 2.6), "dark"),
         B("s_head", (-1.3, 0.8, -2.2), (1.3, 1.5, 2.2), "rust")]
for i, z in enumerate((-1.2, 1.2)):
    scrap.append(cyl(f"s_jug{i}", (0, 1.9, z), 0.8, 0.9, axis=(0, 1, 0), seg=8, role="metal"))
scrap.append(cyl("s_filter", (-1.9, 1.3, 1.4), 0.7, 0.8, seg=8, role="rust"))
scrap.append(rod("s_pipe", (2.0, 0.4, -1.8), (3.2, 1.0, -3.6), 0.35, 6, "rust"))

tuned = [B("t_block", (-2.6, -1.4, -3.2), (2.6, 0.7, 3.2), "dark")]
for s in (1, -1):
    tuned.append(v.hull(f"t_bank{s}", [(s * x, y, z) for z in (-2.8, 2.8) for (x, y) in
                                       ((0.6, 0.7), (2.4, 0.7), (1.5, 2.1), (3.0, 1.5))], "metal"))
    for i, z in enumerate((-2.1, -0.7, 0.7, 2.1)):
        tuned.append(rod(f"t_header{s}_{i}", (s * 2.6, 1.0, z), (s * 3.6, 0.4, z - 0.5), 0.3, 4, "rust"))
    tuned.append(rod(f"t_stack{s}", (s * 3.6, 0.4, -2.6), (s * 3.8, 2.8, -3.8), 0.45, 6, "rust"))
tuned.append(B("t_intake", (-1.2, 0.7, -1.8), (1.2, 2.4, 1.8), "rust"))
tuned.append(v.hull("t_scoop", [(x, y, z) for x in (-1.5, 1.5) for (y, z) in ((2.4, -1.6), (2.4, 2.4), (3.6, -0.6), (3.6, 2.4))], "paint"))

# Sand tyre: a wide wheel with paddles across the tread.
sand = v.wheel("sand", R, SAND_W, seg=14)
for i in range(10):
    a = 2 * math.pi * i / 10
    c, s = math.cos(a), math.sin(a)
    pts = [(x, c * r - s * t, s * r + c * t) for x in (-1.5, 1.5) for r in (R - 0.25, R + 0.3) for t in (-0.25, 0.25)]
    sand.append(v.hull(f"paddle{i}", pts, "rubber"))

# The rear bay's loads, round the middle of the bay's floor. The bench is the blockout's own: feet at z = 0.
bench = [B("b_cushion", (-5.8, 3.4, -1.0), (5.8, 4.5, 4.0), "hide"),
         B("b_base", (-5.8, 0.0, -1.0), (5.8, 3.4, 2.5), "dark"),
         B("b_back", (-5.8, 4.5, -2.8), (5.8, 9.5, -1.9), "hide")]
for s in (1, -1):
    bench.append(rod(f"b_strut{s}", (s * 5.4, 0.0, -2.4), (s * 5.4, 9.0, -2.4), 0.3, 4, "dark"))

cargo = [B("c_floor", (-5.4, 0.0, -2.6), (5.4, 0.5, 4.4), "wood"),
         B("c_back", (-5.4, 0.5, -2.6), (5.4, 5.0, -2.1), "wood"),
         B("c_front", (-5.4, 0.5, 3.9), (5.4, 5.0, 4.4), "wood")]
for s in (1, -1):
    cargo.append(B(f"c_side{s}", (s * 4.9, 0.5, -2.1), (s * 5.4, 5.0, 3.9), "wood"))
    for i, z in enumerate((-2.6, 4.0)):
        cargo.append(B(f"c_iron{s}_{i}", (s * 5.2, 0.0, z), (s * 5.6, 5.4, z + 0.5), "rust"))
cargo.append(B("c_crate", (-4.4, 0.5, -1.6), (-0.6, 4.2, 2.0), "metal"))
cargo.append(v.hull("c_sack", [(x, y, z) for (y, hx, hz) in ((0.5, 1.9, 2.4), (3.4, 2.1, 2.6), (6.0, 1.0, 1.4))
                               for x in (2.2 - hx, 2.2 + hx) for z in (0.8 - hz, 0.8 + hz)], "canvas"))


# Rear modules: a rigid trailer-like box behind the chassis, round its floor's middle (vehicle z = -29). The drawbar
# reaches the chassis' tail at z = +11. The wheels are real ones of the definition, so only fenders are modelled.
def trailer(tag):
    objs = [B(f"{tag}_floor", (-5.6, -0.8, -8.0), (5.6, 0.0, 8.5), "metal"),
            B(f"{tag}_tail", (-5.6, 0.0, -8.0), (5.6, 3.6, -7.4), "paint")]
    for s in (1, -1):
        objs.append(B(f"{tag}_side{s}", (s * 5.0, 0.0, -7.4), (s * 5.6, 3.6, 8.5), "paint"))
        objs.append(B(f"{tag}_fender{s}", (s * 5.6, 2.6, -4.4), (s * 8.4, 3.1, 4.4), "rust"))
        objs.append(rod(f"{tag}_drawbar{s}", (s * 4.0, -1.0, 7.5), (s * 0.5, -1.0, 11.0), 0.45, 6, "dark"))
    objs.append(rod(f"{tag}_axle", (-6.0, -1.2, 0.0), (6.0, -1.2, 0.0), 0.45, 6, "dark"))
    return objs


mcargo = trailer("mc") + [B("mc_front", (-5.6, 0.0, 7.9), (5.6, 3.6, 8.5), "paint"),
                          B("mc_crate1", (-4.6, 0.0, -6.6), (-0.4, 4.8, -1.6), "wood"),
                          B("mc_crate2", (0.4, 0.0, -5.8), (4.4, 3.8, -1.0), "metal")]
mcargo.append(v.hull("mc_tarp", [(x, y, z) for (y, hx, z0, z1) in ((0.0, 4.8, 0.4, 7.6), (4.0, 4.6, 0.8, 7.2), (5.8, 2.0, 2.4, 5.6))
                                 for x in (-hx, hx) for z in (z0, z1)], "canvas"))

# Three abreast facing back, feet at z = +8.5 (src/RunaboutParts.cs); luggage rides behind their legs.
mpass = trailer("mp")
mpass += [B("mp_cushion", (-5.0, 3.4, 5.5), (5.0, 4.5, 9.0), "hide"),
          B("mp_base", (-5.0, 0.0, 6.5), (5.0, 3.4, 8.5), "dark"),
          B("mp_back", (-5.0, 4.5, 8.8), (5.0, 9.0, 9.7), "hide"),
          rod("mp_bedroll", (-4.4, 1.3, -5.6), (4.4, 1.3, -5.6), 1.3, 8, "canvas"),
          B("mp_trunk", (-3.6, 0.0, -3.8), (1.2, 2.4, -1.2), "wood")]
for s in (1, -1):
    mpass.append(rod(f"mp_rail{s}", (s * 5.3, 6.0, -7.6), (s * 5.3, 6.0, 7.6), 0.35, 6, "dark"))
    for i, z in enumerate((-7.6, 7.6)):
        mpass.append(rod(f"mp_post{s}_{i}", (s * 5.3, 3.4, z), (s * 5.3, 6.0, z), 0.35, 6, "dark"))

# Gun mount: a clamp on the roll bar's top tube with a short post; the game's turret stands on its plate.
mount = [B("m_clamp", (-1.8, -0.7, -0.8), (1.8, 0.4, 0.8), "rust"),
         cyl("m_post", (0, 0.7, 0), 0.6, 0.8, axis=(0, 1, 0), seg=8, role="dark"),
         cyl("m_plate", (0, 1.0, 0), 1.6, 0.25, axis=(0, 1, 0), seg=10, role="metal")]


def shown(file, objs, x, note):
    return v.Part(file, objs, instances=[((x, 0, 0), False)], note=note)


parts = [
    shown("mv_runabout_engine_scrap.mesh", scrap, 52, "scrap engine; origin on the bonnet line"),
    shown("mv_runabout_engine_tuned.mesh", tuned, 41, "tuned engine; origin on the bonnet line"),
    shown("mv_runabout_wheel_sand.mesh", sand, 30, f"sand tyre; MeshSize = ({R}, {SAND_W}), axle along x"),
    shown("mv_runabout_bay_bench.mesh", bench, 18, "bench; origin at the bay floor's middle, seat feet at x -3.3 and 3.3"),
    shown("mv_runabout_bay_cargo.mesh", cargo, 4, "cargo box; origin at the bay floor's middle"),
    shown("mv_runabout_module_cargo.mesh", mcargo, -14, "cargo trailer module; origin at its floor's middle"),
    shown("mv_runabout_module_passenger.mesh", mpass, -34, "passenger trailer module; origin at its floor's middle"),
    shown("mv_runabout_gunmount.mesh", mount, -48, "gun mount; origin on the roll bar's top tube"),
]
v.run(NAME, parts, {"ground_y": -4.6, "seats": [], "medium": "ground"})
