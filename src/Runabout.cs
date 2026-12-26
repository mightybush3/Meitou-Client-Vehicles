using System.Numerics;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>
/// The open runabout: a chassis with slots for an engine, tyres, a rear bay load, a rear module and a gun. The sizes, hubs and
/// seat feet are the meshes' own (tools/blender/build_runabout.py and build_runabout_parts.py).
/// </summary>
public static class Runabout
{
    public const string Id = "mv-runabout";

    public const string EngineSlot = "mv-engine", TyreSlot = "mv-tyres", BaySlot = "mv-bay", ModuleSlot = "mv-module",
        GunSlot = "mv-gun", GunStation = "mv-gun-station";

    private const float Ground = -6.6f, Floor = -2, HubY = -3.2f, FrontZ = 11.5f, RearZ = -11, ModuleZ = -29;

    private const float MiddleExitBack = 7;

    /// <summary>A hub at rest hangs (1 - Rest) * Travel under its mount.</summary>
    private const float MountY = HubY + 1.8f;

    /// <summary>The side a middle seat gets out on: it has none of its own.</summary>
    private const float Port = 1;

    /// <summary>Half the distance between the wheels' middles, by tyre: the wide ones stand further out.</summary>
    private const float RoadTrack = 6.9f, SandTrack = 7.5f;

    /// <summary>The fastest the drive takes it backwards, whatever is fitted (units per second: 3 m/s).</summary>
    public const float ReverseSpeed = 30;

    public static VehicleDefinition Definition() => new(Id)
    {
        Name = "Open runabout",
        Size = new Vector3(16, 6, 36),
        Mass = 450,
        DesignLoad = 300,
        Health = 350,
        CentreOfMass = new Vector3(0, -2, 0),
        // The chassis has no power of its own: it all comes from the engine slot.
        Power = VehiclePower.Engine(0),
        Resistance = 0.1f,
        MaxSteer = 0.55f,
        Impacts = new CharacterImpacts(),
        Parts =
        [
            new VehiclePart("mv_runabout_body.mesh"),
            new VehiclePart("mv_runabout_steer.mesh")
            {
                // The axis points back at the driver, so a turn to the right (input above 0) is a negative one about it.
                Motion = new PartMotion(PartInput.Steer)
                {
                    Pivot = new Vector3(-3.3f, 6, 3.6f), Axis = new Vector3(0, 0.8f, -0.6f), Turn = -1.5f,
                },
            },
        ],
        Wheels =
        [
            Wheel(RoadTrack, FrontZ) with { Steers = true },
            Wheel(-RoadTrack, FrontZ) with { Steers = true },
            Wheel(RoadTrack, RearZ),
            Wheel(-RoadTrack, RearZ),
        ],
        Seats =
        [
            Front("Driver", -3.3f) with { Driver = true },
            Front("Passenger", 3.3f),
        ],
        Weapons = [WeaponStationDefinition.Mount(GunStation, GunSlot, new Vector3(0, 11.6f, -5), 0, WeaponOperator.Seat(1))],
        // The order matters: the module adds its wheels before the tyres slot dresses every wheel. The tyres slot's Fit is also the
        // last hook the framework runs here (the gun slot has none, the crossbow no Apply), so it sets the reverse (Backing).
        Slots =
        [
            new SlotDefinition(EngineSlot)
            {
                Name = "Engine", Kind = RunaboutParts.EngineKindId, Width = 4, Height = 4, Required = true,
                Stock = RunaboutParts.ScrapEngine, Mount = new Vector3(0, 2, 11.5f),
            },
            new SlotDefinition(BaySlot)
            {
                Name = "Rear bay", Kind = RunaboutParts.BayKindId, Width = 6, Height = 4, Stock = RunaboutParts.Bench,
                Mount = new Vector3(0, Floor, RearZ),
                Adapt = part => WithExits(part, new Vector3(0, Floor, RearZ)),
            },
            new SlotDefinition(ModuleSlot)
            {
                Name = "Rear module", Kind = RunaboutParts.ModuleKindId, Width = 6, Height = 6,
                Mount = new Vector3(0, Floor, ModuleZ),
                Adapt = part => WithExits(part, new Vector3(0, Floor, ModuleZ)),
                Fit = (d, _) => Lengthened(d),
            },
            new SlotDefinition(TyreSlot)
            {
                Name = "Tyres", Kind = RunaboutParts.TyreKindId, Width = 4, Height = 4, Required = true,
                Stock = RunaboutParts.RoadTyres,
                // Shown as the wheels instead.
                Draws = false,
                Empty = SlotDefinition.NoWheels,
                Fit = (d, tyres) => Backing(Shod(d, tyres)),
            },
            new SlotDefinition(GunSlot)
            {
                Name = "Gun mount", Kind = RunaboutParts.GunKindId, Width = 4, Height = 3, Mount = new Vector3(0, 10.5f, -5),
            },
        ],
        Templates =
        [
            // With bolts, so that a spawned one can shoot.
            Template("raider", RunaboutParts.TunedEngine, RunaboutParts.SandTyres, RunaboutParts.Bench,
                RunaboutParts.PassengerModule, RunaboutParts.Crossbow) with
            {
                Cargo = new Dictionary<string, int> { [TurretWeapon.HeavyBolts] = 2 },
            },
            Template("hauler", RunaboutParts.ScrapEngine, RunaboutParts.RoadTyres, RunaboutParts.CargoBox,
                RunaboutParts.CargoModule),
        ],
    };

    private static VehicleTemplate Template(string name, params ComponentDefinition[] parts) => new(name)
    {
        // Each part's kind is the id of the one slot that takes it.
        Components = parts.ToDictionary(p => p.Kind),
    };

    private static WheelDefinition Wheel(float x, float z) => new(new Vector3(x, MountY, z), RunaboutParts.WheelRadius)
    {
        Driven = true,
        Width = RunaboutParts.RoadTyreWidth,
        Mesh = RunaboutParts.RoadTyres.Mesh,
        MeshSize = new Vector2(RunaboutParts.WheelRadius, RunaboutParts.RoadTyreWidth),
        // The mesh's hub detail is on its +x face.
        Mirrored = x < 0,
    };

    private static SeatDefinition Front(string name, float x) => new(new Vector3(x, Floor, -2))
    {
        Name = name,
        Secured = false,
        Side = x > 0 ? 1 : -1,
        Exit = Beside(x, -2),
    };

    /// <summary>The ground beside the vehicle, on the side of <paramref name="x"/>.</summary>
    private static Vector3 Beside(float x, float z) => new(MathF.CopySign(12, x), Ground, z);

    /// <summary>A component's seats with their way out on this chassis, in the slot's own space.</summary>
    private static ComponentDefinition WithExits(ComponentDefinition part, Vector3 mount) => part with
    {
        // A middle seat gets out a step further back than its neighbour, so that the two do not land on one spot.
        Seats =
        [
            .. part.Seats.Select(s => s with
            {
                Exit = s.Position.X == 0
                    ? Beside(Port, mount.Z + s.Position.Z - MiddleExitBack) - mount
                    : Beside(s.Position.X, mount.Z + s.Position.Z) - mount,
            }),
        ],
    };

    /// <summary>
    /// The runabout with a rear module: two more wheels under it, its box solid, and the mass spread further back. The wheels
    /// are real so that they carry the overhang; with drawn ones only, a loaded module would sit the vehicle on its tail.
    /// </summary>
    private static VehicleDefinition Lengthened(VehicleDefinition d)
    {
        // Not driven or steered, a small share of the weight, and less grip so that they do not fight the turn.
        WheelDefinition Trailing(float x) => Wheel(x, ModuleZ) with { Driven = false, Share = 0.45f, Grip = 0.6f };

        return d with
        {
            Wheels = [.. d.Wheels, Trailing(RoadTrack), Trailing(-RoadTrack)],
            // From the chassis' tail (z -18) to the module's end (z -37). The framework lets no part change Size.
            Boxes = [.. d.Boxes, new BodyBox(new Vector3(0, 0, -27.5f), new Vector3(14, 6, 19))],
            MassSize = new Vector3(16, 6, 55),
            CentreOfMass = d.CentreOfMass with { Z = -5 },
        };
    }

    private static VehicleDefinition Shod(VehicleDefinition d, ComponentDefinition tyres)
    {
        bool sand = tyres.Id == RunaboutParts.SandTyres.Id;
        float width = sand ? RunaboutParts.SandTyreWidth : RunaboutParts.RoadTyreWidth;
        float track = sand ? SandTrack : RoadTrack;
        return d with
        {
            Wheels =
            [
                .. d.Wheels.Select(w => w with
                {
                    Mount = w.Mount with { X = MathF.CopySign(track, w.Mount.X) },
                    Width = width,
                    Mesh = tyres.Mesh,
                    MeshSize = new Vector2(w.Radius, width),
                }),
            ],
        };
    }

    /// <summary>
    /// The runabout as fitted, held to <see cref="ReverseSpeed"/> backwards. Up to framework 0.5.0 no driver backed a wheeled vehicle
    /// faster, the player's direct control included. From 0.5.1 the drive's own limit backwards is a share of the top speed
    /// (<see cref="VehicleDefinition.BackShare"/>; unset, a quarter of it and no less than 3 m/s), which the player reaches under
    /// direct control: 3.8 m/s with the tuned engine. The share is of the top speed as fitted, so it is worked out here, after
    /// everything that sets that speed: the engine's gearing, a rear module's lower redline and drag, the weights, the tyres' ground.
    /// </summary>
    private static VehicleDefinition Backing(VehicleDefinition d)
    {
        float top = TopSpeeds.Of(d);
        return top > ReverseSpeed ? d with { BackShare = ReverseSpeed / top } : d;
    }
}
