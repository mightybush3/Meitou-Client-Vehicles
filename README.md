# Meitou-Vehicles

Low-poly vehicles for Kenshi on Meitou, driven by the Vehicle Framework (VF) Workshop mod. The **open runabout** is a playable mod (`meitou-vehicles`, built and checked headlessly against Meitou 0.49.1 and VF 0.4.3; **not yet tried in game**). The other four vehicles are blockouts only. Nothing has textures of its own.

## The runabout

A chassis (450 kg) with five slots:

| Slot | Id | Stock | Parts that fit |
|---|---|---|---|
| Engine (required) | `mv-engine` | scrap | `mv-engine-scrap` (10 kW, 35 km/h), `mv-engine-tuned` (22 kW, 55 km/h) |
| Tyres (required) | `mv-tyres` | road | `mv-tyres-road`, `mv-tyres-sand` |
| Rear bay | `mv-bay` | bench | `mv-bay-bench` (2 seats), `mv-bay-cargo` (10 x 10 storage) |
| Rear module | `mv-module` | empty | `mv-module-cargo` (10 x 10 storage), `mv-module-passenger` (3 rear-facing seats) |
| Gun mount | `mv-gun` | empty | `mv-gun-crossbow` (the game's mounted crossbow, worked by the front passenger) |

The crossbow shoots the game's heavy bolts from the vehicle's ammo store. `vehicle-spawn mv-runabout:raider` comes with some.

A rear module is bolted rigidly to the tail, with two wheels of its own. It takes 20% off the top speed and adds weight and drag.

The cargo box and the cargo module each give one storage grid. With both fitted there are two grids, and they are positions, not parts: taking off **either** one removes the second grid. Its items move into the first grid where they fit, and the rest drop on the ground beside the vehicle.

Templates: `bare`, `stock`, `raider` (tuned engine, sand tyres, bench, passenger module, crossbow) and `hauler` (cargo box and cargo module).

Not built yet: shops, crafting, research, a workbench, fuel, and a towed trailer. Component ids are listed in `src/RunaboutParts.cs` (`RunaboutParts.All`) for those to use.

### Build, check and install

Copy `Local.props.example` to `Local.props` (gitignored) and set `MeitouGameDir` in it first.

```sh
tools/build-vf.sh                                    # VF v0.4.3 into upstream-build/, for compile and test references
dotnet build MeitouVehicles.csproj -c Release        # out/MeitouVehicles/
dotnet test tests/MeitouVehicles.Tests.csproj -c Release
tools/fixture/run.sh <empty work folder> <save folder>...   # headless; the saves are copied
```

Nothing is installed by the build.

> **Warning:** try the mod on a copy of a save. If you remove the mod, every runabout, with whatever is stored in it, is dropped when the save is next loaded and is gone at the next save. Empty the runabouts' storage and ammo stores before you uninstall.

To try it:

1. Close the game. Back up your saves and `continue-mods.cfg` in the Meitou install folder.
2. Copy `out/MeitouVehicles` into the Kenshi `mods/` folder.
3. In the launcher, enable **VehicleFramework** and, below it, **MeitouVehicles**.
4. In game, type `vehicle-spawn mv-runabout` in the console (also `:bare`, `:stock`, `:raider`, `:hauler`).

To undo, remove the `MeitouVehicles` folder from `mods/`.

### In-game checklist

- [ ] The meshes are drawn, with wheels on the ground and turning, and the steering wheel turns the right way.
- [ ] Riders sit on the seats, in front and in the module, without sticking through the body.
- [ ] With sand tyres, see how far the wider wheels stick out past the fenders and into the body.
- [ ] With the passenger module, order seven characters to board from behind, from the side and from ahead, then order them out. VF seats a walker only near the vehicle's middle, which is why the module has one row of seats.
- [ ] Drive up a slope and turn tightly with each rear module. The route planner knows only the chassis' 3.6 m box, so watch the tail near walls and gates.
- [ ] Look at the crossbow's size and whether it clips the riders; have the passenger shoot.
- [ ] The vehicle window's Parts tab: move a part in and out. `give "mv-engine-tuned"` puts one in your hand.
- [ ] Save and load with each template.

## Licence

AGPL-3.0 (`LICENSE`), because the mod links VF. No VF or Mad Beep code, meshes or textures are copied.

## Attribution

- Meitou Vehicle Framework and Mad Beep by deseven (Ivan Novohatski, https://d7.wtf/), AGPL-3.0. VF is used unmodified, built from
  source or taken from the Workshop, and referenced only. VF's own third-party notices are in its `mod/THIRD_PARTY_NOTICES.md`.
- Meitou Client (the engine) by VlcekM, GPL-3.0.

## The blockouts

| Vehicle | Id prefix | Seats | Preview |
|---|---|---|---|
| Light utility truck | `mv_utiltruck` | 4 + roof gunner | `out/previews/mv_utiltruck.png` |
| Open runabout | `mv_runabout` | 4 | `out/previews/mv_runabout.png` |
| Motorbike | `mv_motorbike` | 1 | `out/previews/mv_motorbike.png` |
| Armoured carrier | `mv_carrier` | 8 | `out/previews/mv_carrier.png`, `mv_carrier_cutaway.png` |
| River skiff | `mv_skiff` | 4 | `out/previews/mv_skiff.png` |

Each vehicle writes several meshes (body, wheel, steering part, turret, ramp, hatch, motor...) to `out/meshes/`, and a `<vehicle>.summary.json` there. The summary holds the re-import check (triangles, materials, bounds) and the layout numbers a VF definition needs: physics box, wheel hubs, seat feet, steering pivot, deck and ramp.

## Layout

| Path | What |
|---|---|
| `tools/blender/vkit.py` | Shared helpers: VF-space primitives, export, preview render, re-import check |
| `tools/blender/build_<name>.py` | One script per vehicle (and `build_runabout_parts.py` for its components); the numbers at the top are the layout |
| `src/`, `tests/`, `meitou.json`, `data/` | The mod and its tests |
| `tools/fixture/`, `tools/runner/` | Headless checks |
| `tools/build_all.sh` | Rebuilds every vehicle and reports `BUILD OK` or the traceback |
| `out/meshes/` | Exported `.mesh` files and summaries (build output, committed) |
| `out/previews/` | Orthographic three-quarter renders with a human-sized box (orange, 1.8 m) and seated figures (cyan) |
| `docs/vf-vehicle-requirements.md` | What VF needs from a model, and the carrier's mobile-base allowance |

## Conventions

- **Space:** VF vehicle space. Units of 10 cm, +x is the vehicle's left, y up, z forward, origin at the middle of the physics box. In Blender this is (x, −z, y). `vkit.g()` does the conversion; nothing else does.
- **Material:** every part uses the vanilla Kenshi material name `StaticObject`, read from a scratch copy of vanilla `crate1.mesh`. A real look needs a `.material` and textures of our own (`mv_` prefix).
- **Wheels:** axle along x, hub detail on the +x face. Set `Mirrored` on the −x wheels, and `MeshSize` to the radius and width in the summary.
- **Never hand-edit an exported `.mesh`.** Change the build script and rebuild.

## Rebuild the models

**Before you begin:** you need portable Blender 3.6 with the Kenshi_IO_Continued add-on, and the `kenshi-blender` skill's `kenshi_bridge.py` at `~/.claude/skills/kenshi-blender/scripts` (or set `KENSHI_BLENDER_SCRIPTS` to its folder). Set `BLENDER_EXE` to Blender's `blender.exe`, and `KENSHI_CRATE` to vanilla `crate1.mesh` in your Kenshi folder (`data/buildings/furniture/new_furniture01/crate1.mesh`). The scripts copy it to a temp folder first.

1. Open Git Bash in the repo folder.
2. Run `bash tools/build_all.sh`.
3. Check that every vehicle prints `BUILD OK`. Blender exits 0 even when a script fails, so the script checks its log for you.

To rebuild one vehicle:

```
"$BLENDER_EXE" --background --factory-startup --python tools/blender/build_carrier.py -- out
```

## Status

These are blockouts. Headless checks prove that each file is valid and re-imports with the right size and material, and for the runabout that it spawns and drives. Whether a model looks right in game is still unchecked.
