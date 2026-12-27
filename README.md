# Meitou-Vehicles

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

Low-poly vehicles for Kenshi on Meitou, driven by the Vehicle Framework (VF) Workshop mod. The **open runabout** is a playable mod (`meitou-vehicles`, needs Meitou 0.53.0 or later and VF 0.5.1 or a later 0.5; built and checked headlessly against Meitou 0.53.0 and VF 0.5.2; **not yet tried in game**). The other four vehicles are blockouts only. Nothing has textures of its own.

## About this project: AI made

All of the code in this repository was written by AI, and it's heavily vibe coded. Most of the ideas, design and
balancing are mine.

It's 100% open source. Anyone, human or otherwise, is free to use it, change it and build on it under the terms in
[LICENSE](LICENSE).

Two favors I'd ask, though they aren't conditions:

- **Credit me** with a link to this repository if you use my ideas.
- **Show me what you make.** Open an issue here with a link, so I can follow your progress.

If you can do what the AI and I are doing, but 10x better, please do. I'd love to see it.

## The runabout

A chassis (450 kg) with five slots:

| Slot | Id | Stock | Parts that fit |
|---|---|---|---|
| Engine (required) | `mv-engine` | scrap | `mv-engine-scrap` (10 kW, 28 km/h, more drag, less pull, loud), `mv-engine-tuned` (22 kW, 55 km/h) |
| Tyres (required) | `mv-tyres` | road | `mv-tyres-road`, `mv-tyres-sand` |
| Rear bay | `mv-bay` | bench | `mv-bay-bench` (2 seats), `mv-bay-cargo` (10 x 10 storage) |
| Rear module | `mv-module` | empty | `mv-module-cargo` (10 x 10 storage), `mv-module-passenger` (3 rear-facing seats) |
| Gun mount | `mv-gun` | empty | `mv-gun-crossbow` (the game's mounted crossbow, worked by the front passenger) |

The crossbow shoots the game's heavy bolts from the vehicle's ammo store. `vehicle-spawn mv-runabout:raider` comes with some.

A rear module is bolted rigidly to the tail, with two wheels of its own. It takes 20% off the top speed and adds weight and drag.

Whatever is fitted, the drive takes the runabout backwards at 3 m/s at most, as it did before VF 0.5.1. Left to VF 0.5.1's default, the tuned engine would back at 3.8 m/s when steered with the right button held (3.1 m/s with a rear module). The mod holds 3 m/s through VF's `BackShare` setting, which is new in VF 0.5.1: that is why it needs that version.

Two things VF 0.5.1 changed about steering with the right button held apply either way, and no setting restores them. The speed follows how far away the point is, so a near point backs slower than before. At full power nothing brakes, so the runabout can roll faster than 3 m/s down a slope.

The cargo box and the cargo module each give one storage grid. With both fitted there are two grids, and they are positions, not parts: taking off **either** one removes the second grid. Its items move into the first grid where they fit, and the rest drop on the ground beside the vehicle.

**Known limit, trailer seats as jobs:** a trailer seat chosen with **Shift** held in the seat picker may not be reached. VF sends such a walker out to the starboard side, which for this row is beyond its boarding reach if the walk ends about 10 units short. The headless walks all got there, so it is a risk on paper only so far. An ordinary boarding order is not affected.

Templates: `bare`, `stock`, `raider` (tuned engine, sand tyres, bench, passenger module, crossbow) and `hauler` (cargo box and cargo module).

### Getting it in play

The **Runabout chassis kit** (`mv-kit-runabout`, 5 x 4, value 3500) is an item. A character who carries one has **Assemble runabout** on their menu, which makes a bare runabout beside them: no engine and no tyres. Fit parts through the vehicle window.

| Research (Crafting) | Needs | Costs | Opens |
|---|---|---|---|
| Vehicle frames (L2) | Iron Plates | 4 Book | **Vehicle frame bench** (Engineering), kit, scrap engine, road tyres, bench seat, cargo box |
| Off-road fittings (L3) | Vehicle frames | 6 Book, 1 Ancient Science Book | sand tyres, cargo module |
| Tuned drivetrains (L4) | Off-road fittings, Robotics | 4 Ancient Science Book, 1 Engineering Research | **Vehicle engine bench** (Robotics), tuned engine, passenger module, crossbow mount |

Tool and mechanical shops sell the first tier. Hi tech junk and three robot workshops sell the first two (the kit is not in Hi tech junk). The parts of the last two tiers also have blueprints in the Scraphouse's rare blueprints; a blueprint needs only the research tier below its part's own, and opens the bench too. No loot tables are added yet, but Hi tech junk also fills some ruins and camps, so a few parts can turn up there.

Ids, recipes, prices and shop weights are in one table, `src/Acquisition.cs`. The game prices a crafted item from its materials, not its `value`, so each recipe gets a `profitability` that brings the price up to the value. It cannot bring one down: keep the materials cheaper than the value.

**Pack up runabout**, on the vehicle's own menu with a character selected within 10 m, turns it back into the kit and its installed parts. What does not fit the character lies on the ground. It refuses while somebody is in it, while its storage or ammo store holds anything, and until it is repaired.

Not built yet: loot, fuel, and a towed trailer.

### Build, check and install

Copy `Local.props.example` to `Local.props` (gitignored) and set `MeitouGameDir` in it first.

```sh
git -C ../Meitou-Harness/upstream/VehicleFramework fetch --tags origin   # once: the clone needs the v0.5.1 tag
tools/build-vf.sh                                    # VF v0.5.1 into upstream-build/, for compile and test references
dotnet build MeitouVehicles.csproj -c Release        # out/MeitouVehicles/
dotnet test tests/MeitouVehicles.Tests.csproj -c Release
tools/fixture/run.sh <empty work folder> <save folder>...   # headless; the saves are copied (FIXTURE_TICKS, default 7000)
```

Nothing is installed by the build.

> **Warning:** try the mod on a copy of a save. If you remove the mod, every runabout, with whatever is stored in it, is dropped when the save is next loaded and is gone at the next save. Empty the runabouts' storage and ammo stores before you uninstall.

To try it:

1. Close the game. Back up your saves and `continue-mods.cfg` in the Meitou install folder.
2. Copy `out/MeitouVehicles` into the Kenshi `mods/` folder.
3. In the launcher, enable **VehicleFramework** and, below it, **MeitouVehicles**.
4. In game, type `vehicle-spawn mv-runabout` in the console (also `:bare`, `:stock`, `:raider`, `:hauler`).

To undo, remove the `MeitouVehicles` folder from `mods/`. A save made with the mod keeps working, but what the mod added is gone from it or inert: any `mv-*` blueprint left over can't be learned.

### In-game checklist

- [ ] The meshes are drawn, with wheels on the ground and turning, and the steering wheel turns the right way.
- [ ] Riders sit on the seats, in front and in the module, without sticking through the body.
- [ ] With sand tyres, see how far the wider wheels stick out past the fenders and into the body.
- [ ] With the passenger module, order seven characters to board from behind, from the side and from ahead, then order them out. VF seats a walker only near the vehicle's middle, which is why the module has one row of seats.
- [ ] Shift-click each trailer seat in the seat picker, from behind, ahead and either side, and see whether the character gets there.
- [ ] Roll the vehicle over with riders in the trailer: they are thrown from inside the module's solid box. See where they end up.
- [ ] The middle trailer rider gets out to port, a step behind the others: check for clipping.
- [ ] Drive up a slope and turn tightly with each rear module. The route planner knows only the chassis' 3.6 m box, so watch the tail near walls and gates.
- [ ] Look at the crossbow's size and whether it clips the riders; have the passenger shoot.
- [ ] The vehicle window's Parts tab: move a part in and out. `give "mv-engine-tuned"` puts one in your hand.
- [ ] Save and load with each template.
- [ ] The build menu shows both benches after their research, and the meshes sit and are worked properly.
- [ ] The research tab shows the three researches; the kit and part icons look right.
- [ ] **Assemble runabout** is on a kit carrier's menu.
- [ ] **Pack up runabout** is on the runabout's right-click menu.
- [ ] The scrap engine sounds rough and climbs well enough.
- [ ] Buy a part blueprint in the Scraphouse and learn it.

## Licence

AGPL-3.0 (`LICENSE`), because the mod links VF. No VF or Mad Beep code, meshes or textures are copied.

## Attribution

- Meitou Vehicle Framework and Mad Beep by deseven (Ivan Novohatski, https://d7.wtf/), AGPL-3.0. VF is used unmodified, built from
  source or taken from the Workshop, and referenced only. VF's own third-party notices are in its `mod/THIRD_PARTY_NOTICES.md`.
- [Meitou Client](https://github.com/VlcekM/MeitouClient) (the engine) by VlcekM, GPL-3.0.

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
