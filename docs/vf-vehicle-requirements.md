# What a Vehicle Framework vehicle needs from its model

Research for the Meitou-Vehicles blockouts, done 2026-12-25. It covers what Vehicle Framework (VF) expects from a vehicle's meshes, and what the armoured carrier must allow for so it can become a mobile base later.

**Sources (read only, nothing copied):**
- the VF clone at `Meitou-Harness/upstream/VehicleFramework` (commit c2fabd5): `README.md`, `USING_FRAMEWORK.md`, `ROADMAP.md`, `docs/*.md`, and `src/VehicleFramework/Vehicles/VehicleDefinition.cs`. GitHub `main` was checked on 2026-12-25. Its docs and mesh-related API match the clone; the differences are fuel wording and the motorcycle `FallTilt` (50 to 65 degrees).
- the installed Workshop items: VF 3851326722 (manifest 0.4.3) and Mad Beep 3851326964 (0.4.3). I looked at their file layout, and at the Mad Beep source clone (`upstream/MadBeep`) to see how its vehicles are *defined*.
- I copied some Mad Beep meshes into a scratch folder and measured them, to get the scale and triangle reference figures below. None of them are in this repo.
- draft PR deseven/MeitouVehicleFramework#2, "Decks with several levels" (open, draft, created 2026-12-06).

VF and Mad Beep are AGPL-3.0. This repo copies no code, meshes or textures from either. It uses their numbers only as facts about the API.

## 1. Space, units and origin

| Fact | Value | Where |
|---|---|---|
| Units | 10 to a metre (Kenshi's) | USING_FRAMEWORK "Good to know" |
| Axes | x across, **+x is the vehicle's left**, y up, z forward | USING_FRAMEWORK; Mad Beep AGENTS.md. Some doc comments in `VehicleDefinition.cs` say "x right", but the seat `Side` values (-1 right, 1 left) and every Mad Beep vehicle put the driver at -x with `Side = -1`. Treat +x as left. |
| Origin | the middle of the physics box (`Size`) | `VehicleDefinition` summary |
| Blender mapping | game (x, y, z) = Blender (x, -z, y) with the Kenshi_IO_Continued exporter, so the vehicle's nose points to Blender -Y | `OgreExport.py` writes Ogre (Bx, Bz, -By); `tools/blender/vkit.py` `g()` |

The body mesh is a `VehiclePart(mesh)`. Its origin sits at `Offset` (default 0), so a body modelled around the vehicle origin needs no offset.

## 2. Separate parts and their origins

Each moving or swappable piece is its own `.mesh`. A vehicle mod ships `.mesh` files plus a `.material` (and textures). Mad Beep keeps them in `meshes/`, `materials/` and `textures/` under its mod folder.

| Piece | VF field | Mesh origin and axes |
|---|---|---|
| Body, cab, fixed kit | `Parts = [new VehiclePart("x.mesh")]` | anywhere; placed at `Offset`, turned by `Rotation`, scaled by `Scale` |
| Wheel | `WheelDefinition.Mesh` | axle along the mesh's **x**, centred on its bounds. `MeshSize = (radius, width)` it was modelled at lets one mesh serve any wheel size. `Mirrored` flips it across x for the other side. |
| Steering wheel, fork, pedal, fan | `VehiclePart` + `PartMotion(Steer/Throttle/Engine/...)` | **modelled where it sits** in vehicle space. `Pivot` (vehicle-space point) and `Axis` (vector) say what it turns about. `Slide` moves it instead. |
| Ramp | `RampDefinition.Mesh` | origin on the **middle of the hinge line**, plate lying along **-z** when flat, `Length` long. A sliding extension's origin is on its hinge-side end, top surface. A gate's origin is its bottom middle, standing up y. |
| Turret / gun | weapon component: `CarriageDefinition` with `Fixed`, `Turning` and `Tilting` parts; `Mounts` for player-built turrets | it turns at its `Pivot`, then tilts at its `Elbow`. The gun's own mesh has +z along its barrel. |
| Outboard, rudder, screw | `VehiclePart` + `PartMotion(Rudder)` / `PartMotion(Screw)` with `Rpm` and `Blades`, and `Then` to stack a swing | origin where you place it, `Pivot`/`Axis` as above |
| Anchor | `AnchorGear.Mesh` | origin at the shackle, shank along -y. A chain link's origin is its middle, length along z. |
| Track link, sprocket | `TrackDefinition` | a link's origin is on the belt line, outer face toward y, length along z. A sprocket's axle is along x. |
| Deck-level part (PR #2) | `VehiclePart.Level` | tag a level's floor, walls and roof so they are cut away while the player looks at someone on a lower level |

**Wheels move by themselves.** VF turns, steers and springs them. Do not model them into the body. At rest a hub hangs `(1 - Rest) * Travel` under its mount, which is 1.8 units with the defaults. Place the body over the ground with that in mind.

## 3. Seats, drivers and decks

- `SeatDefinition.Position` is where the rider's **feet** go. With the game's chair pose, the cushion top is **4.5 units over the feet**. Mad Beep's art puts the cushion's middle 1.5 units ahead of the feet, in the direction the seat faces.
- Exactly one seat has `Driver = true`. Give every seat a `Name`; the seat picker shows it.
- `Yaw` turns a rider: a side bench facing inward is ±π/2. Mad Beep's right-side (-x) bench seats use +π/2.
- `Secured` (closed cabin, the default) or open. An open seat can be thrown, struck and washed off. A secured rider fights only with a crossbow.
- `Exit` is the spot to get out at, when the side of the body is no place for it (a tall bed, a boat's wheelhouse).
- `Walks = true` is for pushed carts. `Balance` is for two wheels in line.
- **Deck:** `DeckDefinition(Min xz, Max xz, Height)`. In the docs' example the deck is the **top of the physics box**. VF fences it round except for ramp gaps. Body boxes standing on it are kept clear, so a cabin over a deck must be built from thin wall and roof boxes, not one solid box.
- **Ramp:** `RampDefinition(Hinge, Width, Length)`, `Side` Back/Front/Port/Starboard. Make it the widest vehicle it should take plus about 0.5 m each side, and keep the way in clear of body boxes. A lowered ramp must reach the ground: PR #2 adds a log warning when it can't.

## 4. Collision

- `Size` is the main physics box. `Boxes` (`BodyBox(centre, size)`) add solid volume for a cabin or anything else that stands out of it. Without them those parts pass through what they hit.
- `MassSize` is needed when the body is wider than its box (a motorbike with a sidecar).
- Hulls float the body box by default. `HullForm` shapes it (`Deadrise`, `Entrance`, `BowRise`, `Transom`, `Sheer`), or a **closed mesh of the mod's own** (vertices plus triangles) replaces the made shape. That hull mesh is physics data, not the visual `.mesh`.
- None of this is read from the visual mesh. Collision is authored in the definition.

## 5. Boats and ships

- `Medium = VehicleMedium.Water`, a `Hull = new WaterHull { ... }`, and no wheels.
- `Draft` is how deep the box's bottom floats at `DesignLoad`. It must be less than the box's height.
- **Buoyancy rule from the docs:** (width × length × draft in metres) × 0.4 for a fine hull, up to 0.8 for a barge, gives the tonnes that `Mass + DesignLoad` should add up to.
- A screw is `Screw`, `ScrewDiameter` and `ScrewPitch`. An outboard is a `PartMotion(Rudder)` part, with its screw `Then` swinging with it.
- Open small boats roll and can capsize. Mad Beep's skiff keeps its floor (y 0) over the water.
- Anchors are optional and need their own meshes (see section 2).
- Buoyancy, waves, planing and leaning motorcycles are **already in VF**. They are not gaps.

## 6. Triangles and size: reference figures

Measured from scratch copies of Mad Beep meshes, finished and textured:

| Mesh | Triangles | Size (units) |
|---|---|---|
| Light pickup body (Puma) | ~21,000 | 21 × 15 × 47 |
| Bus/truck body (Mule) | ~19,800 | 26 × 20 × 80 |
| Half-track body (Hog) | ~18,000 | 28 × 23 × 66 |
| Motorcycle body (Foxhound) + fork | ~10,000 + ~2,800 | 7 × 9 × 17 |
| Skiff body (Goby) | ~12,000 | 19 × 11 × 57 |
| Shared tyre (radius 1, width 1) | ~3,500 | 1 × 2 × 2 |

VF sets no triangle limit. The finished vehicles above are well past the 2k–8k blockout budget, so there is room for detail later. Their meshes write one submesh per material, 10–18 materials each, in Ogre `v1.8` format (Mad Beep writes its own meshes). This repo writes `v1.40`, which the kenshi-blender skill records as loading in Meitou.

Physics boxes for scale: Puma `(19, 8, 48)`, Mule `(24, 10, 78)`, Hog `(24, 10, 62)`, motorcycle `(6, 7, 20)`, skiff `(18, 6, 55)`.

## 7. What references the meshes

- **Vehicles are code, not game records.** A mod registers a `VehicleDefinition` with `context.Dependency<VehicleFrameworkMod>(...).AddVehicle(...)` in `Initialize`. Mesh file names are plain strings in that definition. No FCS record points at a vehicle mesh.
- **Components** (engines, tyres, benches, turrets) become real game items. VF's `VehicleComponents.AddRecords` makes their ITEM records in the data phase (`EditData`). Each has its own `Mesh`, and optionally `icons/<component id>.png`.
- **Poses:** custom seat clips need `ANIMATION_FILE` and `ANIMATION` records, plus the file linked to every human race in `EditLateData`.
- **Vehicle window:** `Picture` is an optional top-down PNG (transparent, light lines, origin in the middle) for the Parts tab.
- **Names:** prefix every id, mesh, material and texture. They share one namespace with the game and every mod. This repo uses `mv_`. Never rename a vehicle id once saves exist.
- **Getting one in game today:** only through the dev tools (`vehicle-spawn <id>`, Ctrl+Shift+D). The roadmap's Phase III is buying and building them.

## 8. Multi-level decks (PR #2) and the carrier as a mobile base

PR #2 is a draft. It waits on two MeitouClient engine hooks: moving world items with a vehicle, and building footprints for placement. Its cutaway hook may still change. It **renames the meaning of `DeckLevel`**: today a `DeckLevel` is a sloped raised floor; in the PR it is `DeckLevel(Number, Height) { Areas }`, joined by `DeckStairs`. So nothing should be hard-coded against either shape yet.

**Constraints in the PR** (`DeckDefinition` constants):

| Rule | Value |
|---|---|
| Headroom over every level | 19 units (navmesh agent height 18, plus 1) |
| Floor thickness | 2 |
| Least height between two levels (`LevelGap`) | **21** |
| Stairs | straight, along or across the vehicle, at most 45° (rise ≤ run), at least **9** wide (default 10), no ladders |
| Landing at each end of the stairs | **8** deep, on its own level |
| Way past a stairwell | at least a person's width (8) on every level, so the level stays one floor |
| Who boards where | everyone boards on the main deck (level 0) by its ramp. Mounts and cargo are on the main deck only. |
| Cutaway | `VehiclePart.Level` hides the parts of the levels above the one the player looks at |
| Not yet possible | furniture can't be used while the deck is closed (moving or flying); only storage and turrets work |

**What the carrier allows for** (built into `tools/blender/build_carrier.py`):
- **Main deck (level 0):** the troop floor, y 3.5 = top of the physics box. Rectangle x −11..11, z −39..9, entered by a back ramp 16 wide and 20 long (about 30° to the ground).
- **Roof as level 1:** its walking surface is at y 24.5 = 3.5 + 21, so the compartment has exactly 19 headroom under a 2-unit roof slab. The roof area is about x −11..11 (12.6 to the outer edge), z −40..10. The roof is its **own mesh** (`mv_carrier_roof.mesh`), ready to be tagged `Level = 1`; so is the turret.
- **Stairs:** room for one stair inside along +x: `DeckStairs(0, (6, −30), 1, (6, −9)) { Width = 10 }`. That is a 21 run for a 21 rise (45°), with landings at z −38..−30 and −9..−1. The roof hatch (`mv_carrier_hatch.mesh`, 10 × 8) sits over its head.
- **Trade-off:** with stairs, the +x bench must come out and the −x bench must fold. Otherwise the way past the stairwell is about 6 units, under the 8 required. That suits a "mobile base" variant made with `with { ... }` under a new id, with the benches as components.
- **Later options:** a hold *below* the deck would need another 21 units under the floor, which is impractical on wheels. Growing outward with `Pockets` (side bays) or a longer hull with a cab-roof level (cab roof at y 18 is only 14.5 over the deck, so it cannot be a level as built) means rebuilding the hull.

## 9. Gaps: what VF cannot do yet that these vehicles might want

- **Usable furniture on a moving deck** (PR #2 limitation): beds and benches built on the carrier only work with the ramp down.
- **Multi-level decks are unmerged.** The roof level and stairs are a plan, not something to register today.
- **Animated hatches and doors:** `PartInput` has Steer, Throttle, Brake, Ramp, Travel, Engine, Screw and Rudder; there is no input for a door or hatch. The carrier's hatch can only open with the ramp (`PartMotion(Ramp)`) or stay shut.
- **Standing gunner pose in a roof ring:** seats default to the chair pose. A standing clip must come from the mod's own `ANIMATION` records (Mad Beep's `Poses.cs` shows the steps).
- **Sitting or holding poses while walking beside a vehicle** need engine support (roadmap "Later").
- **Amphibious vehicles** (a carrier that swims) are on the roadmap's "Later, not planned" list.
- **Own exhaust and wake particles** are not supported yet; explosions are.
- Not gaps: motorcycle lean and fall (`Balance`), boat buoyancy, waves, planing, rudders and anchors are all in VF now.
