using System.Numerics;
using VehicleFramework.Vehicles;
using Xunit;

namespace MeitouVehicles.Tests;

public class RunaboutTests
{
    private static readonly VehicleDefinition Bare = Runabout.Definition();

    private static VehicleDefinition Fitted(string template) => Bare.WithInstalled(Bare.Template(template)!);

    private static float KmH(VehicleDefinition d) => d.TopSpeed * 0.36f;

    public static TheoryData<string> Templates => ["bare", "stock", "raider", "hauler"];

    public static TheoryData<string> Modules => [RunaboutParts.CargoModule.Id, RunaboutParts.PassengerModule.Id];

    private static ComponentDefinition Part(string id) => RunaboutParts.All.Single(p => p.Id == id);

    [Fact]
    public void TheFrameworkAcceptsTheDefinition() => Assert.Null(Bare.Problem());

    [Fact]
    public void TheTemplatesAreTheBuiltInOnesAndOurs() => Assert.Equal(["bare", "stock", "raider", "hauler"], Bare.TemplateNames);

    [Fact]
    public void EveryPartIsValidAndPrefixed()
    {
        Assert.All(RunaboutParts.All, p =>
        {
            Assert.Null(p.Problem());
            Assert.StartsWith("mv-", p.Id);
            Assert.StartsWith("mv-", p.Kind);
            Assert.StartsWith("mv_", p.Mesh);
        });
        Assert.Equal(RunaboutParts.All.Count, RunaboutParts.All.Select(p => p.Id).Distinct().Count());
        Assert.StartsWith("mv-", Bare.Id);
        Assert.All(Bare.Slots, s => Assert.StartsWith("mv-", s.Id));
    }

    [Fact]
    public void EveryPartFitsExactlyOneSlot() =>
        Assert.All(RunaboutParts.All, p => Assert.Single(Bare.Slots, s => s.Takes(p)));

    [Fact]
    public void EveryMeshNamedIsBuilt()
    {
        string meshes = Path.Combine(RepoRoot(), "out", "meshes");
        IEnumerable<string> named = RunaboutParts.All.Select(p => p.Mesh!)
            .Concat(Bare.Parts.Select(p => p.Mesh))
            .Concat(Bare.Wheels.Select(w => w.Mesh!));
        Assert.All(named, m => Assert.True(File.Exists(Path.Combine(meshes, m)), m));
    }

    [Fact]
    public void EngineAndTyresAreRequiredAndTheRestOptional()
    {
        Assert.Equal([Runabout.EngineSlot, Runabout.TyreSlot], Bare.Slots.Where(s => s.Required).Select(s => s.Id));
        Assert.Null(Bare.Slots.Single(s => s.Id == Runabout.GunSlot).Stock);
        Assert.Null(Bare.Slots.Single(s => s.Id == Runabout.ModuleSlot).Stock);
    }

    [Fact]
    public void BareDoesNotDriveAndHasNoWheels()
    {
        VehicleDefinition d = Fitted("bare");
        Assert.False(d.Operable);
        Assert.Empty(d.Wheels);
        Assert.Equal(2, d.Seats.Count);
    }

    [Fact]
    public void StockIsAFourSeaterAtScrapPace()
    {
        VehicleDefinition d = Bare.Stocked;
        Assert.True(d.Operable);
        Assert.Equal(4, d.Seats.Count);
        Assert.Equal(4, d.Wheels.Count);
        Assert.InRange(KmH(d), 25, 30);
        Assert.InRange(d.Mass, 550, 700);
        Assert.Equal(10000, d.Power.Watts);
        Assert.Null(d.Inventory);
    }

    [Fact]
    public void StockSeatsStandWhereTheBlockoutHasThem() =>
        Assert.Equal(
            [new Vector3(-3.3f, -2, -2), new Vector3(3.3f, -2, -2), new Vector3(-3.3f, -2, -11), new Vector3(3.3f, -2, -11)],
            Bare.Stocked.Seats.Select(s => s.Position));

    [Theory]
    [MemberData(nameof(Templates))]
    public void EverySeatIsNamedAndOneDrivesAndEachHasAWayOutBesideTheBody(string template)
    {
        VehicleDefinition d = Fitted(template);
        Assert.Single(d.Seats, s => s.Driver);
        Assert.Equal(d.Seats.Count, d.Seats.Select(s => s.Name).Distinct().Count());
        Assert.All(d.Seats, s =>
        {
            Assert.NotNull(s.Exit);
            Assert.True(MathF.Abs(s.Exit.Value.X) > d.Size.X / 2);
            Assert.InRange(s.Position.Z - s.Exit.Value.Z, 0, 7);
        });
        Assert.Equal(d.Seats.Count, d.Seats.Select(s => s.Exit).Distinct().Count());
    }

    /// <summary>
    /// The framework's two walking rules (0.4.3). A boarding order (VehicleOrders) sends a walker to (Side * (width / 2 + 5),
    /// 0, seat z); a seat given as a job (VehicleSeatJobs) does the same but takes a middle seat's Side 0 as -1. Either way the
    /// walker sits only inside Radius + 12 of the middle, and walks were measured to end up to about 10 units short.
    /// The trailer's row passes the first with 1.2 units to spare and, at that shortfall, fails the second; no Side passes
    /// both (see the README). The fixture's walks as jobs did get there.
    /// </summary>
    [Theory]
    [MemberData(nameof(Templates))]
    public void EverySeatCanBeWalkedToFromAnySide(string template)
    {
        VehicleDefinition d = Fitted(template);
        const float Short = 10;
        float reach = d.Radius + 12;
        float Walk(int side, SeatDefinition s) => new Vector2(side * (d.Size.X / 2 + 5), s.Position.Z).Length() + Short;

        Assert.All(d.Seats, s =>
        {
            Assert.True(Walk(s.Side, s) < reach, $"{s.Name}, boarding: {Walk(s.Side, s)} against {reach}");
            float job = Walk(s.Side == 0 ? -1 : s.Side, s);
            Assert.True(s.Side == 0 ? job >= reach : job < reach, $"{s.Name}, as a job: {job} against {reach}");
        });
    }

    [Fact]
    public void TheTunedEngineIsFasterAndStronger()
    {
        VehicleDefinition tuned = Bare.Stocked.With(Runabout.EngineSlot, RunaboutParts.TunedEngine);
        Assert.True(tuned.Power.Watts > 2 * Bare.Stocked.Power.Watts);
        Assert.InRange(KmH(tuned), 45, 60);
    }

    [Fact]
    public void TheScrapEngineDragsAndPullsPoorly()
    {
        ComponentDefinition clean = RunaboutParts.ScrapEngine with { Apply = null };
        VehicleDefinition scrap = Bare.Stocked, without = scrap.With(Runabout.EngineSlot, clean);
        Assert.True(scrap.Resistance > without.Resistance * 1.2f);
        Assert.True(scrap.Gearing!.PullSpeed > RunaboutParts.TunedEngine.Gearing!.PullSpeed);
        // Neither engine needs fuel: the chassis has no tank to feed a burning one.
        Assert.False(scrap.Fuelled);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void TheScrapEngineStillMovesEveryLoad(string id) =>
        Assert.True(KmH(Bare.Stocked.With(Runabout.ModuleSlot, Part(id))) > 15);

    [Fact]
    public void SandTyresAreWiderWheelsThatRollEasierOnSand()
    {
        VehicleDefinition sand = Bare.Stocked.With(Runabout.TyreSlot, RunaboutParts.SandTyres);
        Assert.All(sand.Wheels, w =>
        {
            Assert.Equal(RunaboutParts.SandTyres.Mesh, w.Mesh);
            Assert.Equal(RunaboutParts.SandTyreWidth, w.TreadWidth);
        });
        Assert.True(sand.Ground![Meitou.Data.World.GroundType.Sand].Rolling < GroundResponse.Default[Meitou.Data.World.GroundType.Sand].Rolling);
        Assert.True(sand.Ground[Meitou.Data.World.GroundType.Concrete].Rolling > GroundResponse.Default[Meitou.Data.World.GroundType.Concrete].Rolling);
        Assert.True(sand.MaxSteer < Bare.Stocked.MaxSteer);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void ARearModuleCostsSpeedAndAccelerationAndIsSolidOnItsOwnWheels(string id)
    {
        VehicleDefinition stock = Bare.Stocked, towing = stock.With(Runabout.ModuleSlot, Part(id));

        Assert.True(towing.Operable);
        Assert.True(KmH(towing) < KmH(stock) - 5, $"{KmH(towing)} against {KmH(stock)}");
        Assert.True(towing.Mass > stock.Mass + 100);
        Assert.True(towing.Resistance > stock.Resistance);
        Assert.Equal(stock.Power.Watts, towing.Power.Watts);
        Assert.Equal(6, towing.Wheels.Count);
        Assert.All(towing.Wheels, w => Assert.Equal(RunaboutParts.RoadTyres.Mesh, w.Mesh));
        // The box covers the module's mesh to its tail.
        BodyBox box = Assert.Single(towing.Boxes);
        Assert.True(box.Centre.Z - box.Size.Z / 2 <= -37 && box.Centre.Z + box.Size.Z / 2 >= -towing.Size.Z / 2);
        Assert.Equal(stock.Size, towing.Size);
    }

    [Fact]
    public void TheModulesWheelsGetTheTyresToo()
    {
        VehicleDefinition raider = Fitted("raider");
        Assert.Equal(6, raider.Wheels.Count);
        Assert.All(raider.Wheels, w => Assert.Equal(RunaboutParts.SandTyres.Mesh, w.Mesh));
    }

    [Fact]
    public void ThePassengerModuleSeatsThreeMoreBehindTheChassis()
    {
        VehicleDefinition d = Bare.Stocked.With(Runabout.ModuleSlot, RunaboutParts.PassengerModule);
        Assert.Equal(7, d.Seats.Count);
        Assert.All(d.Seats.Skip(4), s => Assert.True(s.Position.Z < -d.Size.Z / 2));
    }

    [Fact]
    public void TheCargoBoxAndTheCargoModuleEachBringAGrid()
    {
        VehicleDefinition box = Bare.Stocked.With(Runabout.BaySlot, RunaboutParts.CargoBox);
        Assert.Equal((10, 10, 1), (box.Inventory!.Width, box.Inventory.Height, box.Inventory.Count));

        VehicleDefinition module = Bare.Stocked.With(Runabout.ModuleSlot, RunaboutParts.CargoModule);
        Assert.Equal((10, 10, 1), (module.Inventory!.Width, module.Inventory.Height, module.Inventory.Count));

        Assert.Equal(2, Fitted("hauler").Inventory!.Count);
        Assert.Equal(2, Fitted("hauler").Seats.Count);
    }

    [Fact]
    public void TheCrossbowStandsOnTheStationThePassengerWorks()
    {
        VehicleDefinition d = Fitted("raider");
        var station = Assert.Single(d.Stations);
        Assert.Equal(1, station.Seat);
        Assert.Single(station.Weapons);
        Assert.Empty(Assert.Single(Bare.Stocked.Stations).Weapons);
    }

    [Fact]
    public void TheCrossbowNeedsBoltsAndTheRaiderCarriesSomeInItsStore()
    {
        Assert.Equal([TurretWeapon.HeavyBolts], RunaboutParts.Crossbow.Weapon!.Ammo);
        Assert.NotNull(Fitted("raider").AmmoGrid);
        Assert.True(Bare.TemplateCargo("raider")[TurretWeapon.HeavyBolts] > 0);
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MeitouVehicles.csproj"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
