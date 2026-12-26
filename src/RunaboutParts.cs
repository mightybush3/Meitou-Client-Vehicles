using System.Numerics;
using Meitou.Data.World;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>
/// The runabout's components: real items with their own records. Lengths are in units (10 a metre), y up, z forward, +x left.
/// What a part does on any vehicle is in its <c>Apply</c>; where it sits on the runabout is in <see cref="Runabout"/>.
/// </summary>
public static class RunaboutParts
{
    public const string EngineKindId = "mv-engine", TyreKindId = "mv-tyres", BayKindId = "mv-bay", ModuleKindId = "mv-module",
        GunKindId = "mv-gun";

    public const float WheelRadius = 3.4f, RoadTyreWidth = 2.4f, SandTyreWidth = 3.6f;

    /// <summary>The trailer bench, from the module's mount: 20.5 units behind the vehicle's middle.</summary>
    private const float TrailerSeatZ = 8.5f;

    /// <summary>The game's mounted crossbow (a turret building).</summary>
    private const string MountedCrossbow = "2881-gamedata.base";

    private const string Category = "Meitou Vehicles";

    private const float KmH = 1 / 0.36f;

    public static readonly ComponentDefinition ScrapEngine = new("mv-engine-scrap")
    {
        Name = "Scrap engine",
        Description = "A coughing two-stroke cobbled together from scrap. Loud, weak off the line, and good for 28 km/h at best.",
        Kind = EngineKindId, Width = 4, Height = 4, Weight = 80, Value = 2500, Mesh = "mv_runabout_engine_scrap.mesh",
        Watts = 10000,
        // A low redline, and a drive that stops pulling harder at a higher speed: less pull from rest and on a slope.
        Gearing = new Gearing { TopSpeed = 28 * KmH, PullSpeed = 28 },
        Sound = new EngineSoundDefinition(1400, 6000) { Kind = EngineKind.TwoStrokeTwin, VolumeDb = 4, Reach = 1400 },
        // A badly fitted drive drags.
        Apply = d => d with { Resistance = d.Resistance * 1.3f },
        PickerCategory = Category,
    };

    public static readonly ComponentDefinition TunedEngine = new("mv-engine-tuned")
    {
        Name = "Tuned engine", Description = "Rebuilt with care: more than twice the power. Good for 55 km/h.",
        Kind = EngineKindId, Width = 4, Height = 4, Weight = 110, Value = 9000, Mesh = "mv_runabout_engine_tuned.mesh",
        Watts = 22000,
        Gearing = new Gearing { TopSpeed = 55 * KmH, PullSpeed = 20 },
        Sound = new EngineSoundDefinition(800, 6000) { Kind = EngineKind.Inline4 },
        PickerCategory = Category,
    };

    public static readonly ComponentDefinition RoadTyres = new("mv-tyres-road")
    {
        Name = "Road tyres", Description = "A set of four. Fine on rock and dirt, poor in sand.",
        Kind = TyreKindId, Width = 4, Height = 4, Weight = 60, Value = 800, Mesh = "mv_runabout_wheel.mesh",
        PickerCategory = Category,
    };

    public static readonly ComponentDefinition SandTyres = new("mv-tyres-sand")
    {
        Name = "Sand tyres", Description = "Wide paddle tyres. They float over sand and drag on hard ground.",
        Kind = TyreKindId, Width = 4, Height = 4, Weight = 80, Value = 2200, Mesh = "mv_runabout_wheel_sand.mesh",
        PickerCategory = Category,
        Apply = d => d with { MaxSteer = d.MaxSteer * 0.9f, Ground = OnPaddles(d.Ground ?? GroundResponse.Default) },
    };

    public static readonly ComponentDefinition Bench = new("mv-bay-bench")
    {
        Name = "Bench seat", Description = "Two more seats in the rear bay.",
        Kind = BayKindId, Width = 6, Height = 4, Weight = 35, Value = 400, Mesh = "mv_runabout_bay_bench.mesh",
        Seats = [Passenger("Rear right", new Vector3(-3.3f, 0, 0)), Passenger("Rear left", new Vector3(3.3f, 0, 0))],
        PickerCategory = Category,
    };

    public static readonly ComponentDefinition CargoBox = new("mv-bay-cargo")
    {
        Name = "Cargo box", Description = "A plank box for the rear bay.",
        Kind = BayKindId, Width = 6, Height = 4, Weight = 30, Value = 600, Mesh = "mv_runabout_bay_cargo.mesh",
        Inventory = new InventoryDefinition(10, 10),
        PickerCategory = Category,
    };

    public static readonly ComponentDefinition CargoModule = new("mv-module-cargo")
    {
        Name = "Cargo trailer module",
        Description = "A two-wheeled box bolted rigidly to the tail. Much more storage, at the price of speed.",
        Kind = ModuleKindId, Width = 6, Height = 6, Weight = 120, Value = 1500, Mesh = "mv_runabout_module_cargo.mesh",
        Details = [new ComponentDetail("Adds storage", "10 x 10")],
        PickerCategory = Category,
        // Not the component's own Inventory: a vehicle takes only the first one it finds, and the cargo box may be there too.
        // So this adds a grid of the same size by position. The grids do not belong to a part: with box and module both on,
        // taking either off removes the second grid. Its items move to the first where they fit, the rest to the ground.
        Apply = d => Towed(d) with
        {
            Inventory = d.Inventory is { } held ? held with { Count = held.Count + 1 } : new InventoryDefinition(10, 10),
        },
    };

    public static readonly ComponentDefinition PassengerModule = new("mv-module-passenger")
    {
        Name = "Passenger trailer module",
        Description = "A two-wheeled box with a rear-facing bench bolted rigidly to the tail. Three more seats, at the price of speed.",
        Kind = ModuleKindId, Width = 6, Height = 6, Weight = 140, Value = 2200, Mesh = "mv_runabout_module_passenger.mesh",
        // One row, as near the chassis as it goes: the framework seats a walker only within Radius + 12 of the vehicle's middle,
        // which a part cannot widen, and drops the order of one still short of that. A second row further back was never boarded
        // from behind. Side 0 sends the walker to the middle line, not out beside the body, which is the nearer point: with
        // walks measured to end up to about 10 units short, this row is inside the reach by only 1.2. A seat given as a job
        // takes Side 0 as -1 and goes out to starboard, past that reach if it ends that short (see the README).
        Seats = [.. new[] { ("Trailer right", -4f), ("Trailer middle", 0f), ("Trailer left", 4f) }
            .Select(s => Passenger(s.Item1, new Vector3(s.Item2, 0, TrailerSeatZ)) with { Side = 0, Yaw = MathF.PI })],
        PickerCategory = Category,
        Apply = Towed,
    };

    public static readonly ComponentDefinition Crossbow = new("mv-gun-crossbow")
    {
        Name = "Roll bar crossbow", Description = "A clamp that carries a mounted crossbow over the riders' heads.",
        Kind = GunKindId, Width = 4, Height = 3, Weight = 45, Value = 4000, Mesh = "mv_runabout_gunmount.mesh",
        Weapon = TurretWeapon.Of(MountedCrossbow) with { Ammo = [TurretWeapon.HeavyBolts] },
        PickerCategory = Category,
    };

    /// <summary>Every component, for its record and its registration.</summary>
    public static readonly IReadOnlyList<ComponentDefinition> All =
        [ScrapEngine, TunedEngine, RoadTyres, SandTyres, Bench, CargoBox, CargoModule, PassengerModule, Crossbow];

    private static SeatDefinition Passenger(string name, Vector3 feet) =>
        new(feet) { Name = name, Secured = false, Side = feet.X > 0 ? 1 : -1 };

    /// <summary>
    /// What any rear module costs besides its weight: more drag, a lower redline (the engine's gearing is set before this
    /// runs) and springs set for what it carries.
    /// </summary>
    private static VehicleDefinition Towed(VehicleDefinition d) => d with
    {
        Resistance = d.Resistance * 1.25f,
        Gearing = d.Gearing is { } g ? g with { TopSpeed = g.TopSpeed * 0.8f } : null,
        DesignLoad = d.DesignLoad + 150,
    };

    private static GroundResponse OnPaddles(GroundResponse ground) => new(
    [
        .. Enumerable.Range(0, GroundResponse.Count).Select(i => (GroundType)i).Select(type => type switch
        {
            GroundType.Sand => new GroundGrip(0.07f, 0.75f),
            GroundType.Mud or GroundType.Snow => new GroundGrip(0.06f, 0.7f),
            GroundType.Concrete or GroundType.Metal or GroundType.Wood =>
                ground[type] with { Rolling = ground[type].Rolling + 0.03f, Grip = ground[type].Grip * 0.85f },
            GroundType.Dirt => ground[type] with { Rolling = ground[type].Rolling + 0.01f },
            _ => ground[type],
        }),
    ]);
}
