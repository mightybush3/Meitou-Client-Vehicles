namespace MeitouVehicles;

/// <summary>When a part is opened up: each tier has its own research (<see cref="Acquisition.Researches"/>).</summary>
public enum Tier { Frames = 1, Engines = 2, Performance = 3 }

/// <summary>The two benches: frame work is Engineering, drive work Robotics.</summary>
public enum Bench { Frame, Engine }

/// <summary>A material and how many a craft takes.</summary>
public sealed record Ingredient(string Item, int Count);

/// <summary>A weight in each shop list; 0 is not sold there.</summary>
public sealed record Shops(int ToolShop = 0, int TechJunk = 0, int Workshop = 0);

/// <summary>
/// How one craftable item is come by. A recipe has exactly two materials: a bench charges no more. A blueprint price of 0 is no
/// blueprint.
/// </summary>
public sealed record Supply(string Id, Tier Tier, Bench Bench, int Hours, Ingredient First, Ingredient Second, Shops Shops,
    int BlueprintPrice = 0)
{
    public string BlueprintId => Id + "-blueprint";
}

/// <summary>The chassis kit item: carried, and assembled into a bare runabout.</summary>
public sealed record ChassisKit(string Id, string Name, string Vehicle, int Value, float Weight, int Width, int Height,
    string Description);

/// <summary>One research: what opens it and what it costs. What it enables is every <see cref="Supply"/> of its tier.</summary>
public sealed record TierResearch(string Id, Tier Tier, string Name, string Description, int Level, int Hours,
    IReadOnlyList<string> Requires, IReadOnlyList<Ingredient> Cost);

/// <summary>
/// Every id and number of how the runabout and its parts are got: research, benches, recipes and shops. Parts are named through
/// <see cref="RunaboutParts"/>, so a renamed component needs no change here.
/// </summary>
public static class Acquisition
{
    public const string FrameBench = "mv-bench-frame", EngineBench = "mv-bench-engine";

    /// <summary>Our own shop list, linked into the robot workshops.</summary>
    public const string WorkshopList = "mv-vendor-parts";

    public const string FramesResearch = "mv-research-frames", EnginesResearch = "mv-research-engines",
        PerformanceResearch = "mv-research-performance";

    // Vanilla records.
    public const string ToolShopList = "1502-gamedata.base", TechJunkList = "49375-rebirth.mod",
        RareBlueprintList = "56149-rebirth.mod";

    /// <summary>The robot workshops and each one's share of its stock for our list, beside its own lists' shares.</summary>
    public static readonly IReadOnlyList<(string Squad, int Share)> Workshops =
    [
        ("64665-rebirth.mod", 300), // mini robot workshop expensive (its own lists sum to 2310)
        ("95790-rebirth.mod", 60), // mini robot workshop adv (620)
        ("95828-__december17.mod", 10), // Robotics shop, Black Desert (100)
    ];

    private const string IronPlates = "42159-gamedata.base", BuildingMaterial = "580-gamedata.base",
        Leather = "2292-gamedata.base", Fabrics = "584-gamedata.base", Electrical = "42164-gamedata.base",
        SteelBars = "579-gamedata.base", RoboticsComponents = "583-gamedata.base", CrossbowParts = "97089-rebirth.mod";

    private const string Book = "16855-nodes_otto1.mod", AncientBook = "43953-rebirth.mod",
        EngineeringResearch = "43951-rebirth.mod";

    private const string IronPlatesResearch = "42185-rebirth.mod", Robotics = "43924-rebirth.mod";

    public static readonly ChassisKit Kit = new("mv-kit-runabout", "Runabout chassis kit", Runabout.Id, 3500, 40, 5, 4,
        "A frame, axles and steering for an open runabout. Assemble it beside you, then fit an engine and tyres.");

    /// <summary>The materials of a bench's own construction.</summary>
    public static IReadOnlyList<Ingredient> Construction(Bench bench) => bench == Bench.Frame
        ? [new(IronPlates, 8)]
        : [new(IronPlates, 6), new(Electrical, 6)];

    public static readonly IReadOnlyList<Supply> Supplies =
    [
        new(Kit.Id, Tier.Frames, Bench.Frame, 24, new(IronPlates, 8), new(BuildingMaterial, 6), new(ToolShop: 20, Workshop: 10)),
        new(RunaboutParts.RoadTyres.Id, Tier.Frames, Bench.Frame, 8, new(Leather, 1), new(IronPlates, 1), new(40, 15, 30)),
        new(RunaboutParts.Bench.Id, Tier.Frames, Bench.Frame, 6, new(IronPlates, 1), new(BuildingMaterial, 1), new(30, 10, 20)),
        new(RunaboutParts.CargoBox.Id, Tier.Frames, Bench.Frame, 6, new(BuildingMaterial, 2), new(IronPlates, 1), new(30, 10, 20)),
        // Frame work, though an engine: it has to be buildable with the first research.
        new(RunaboutParts.ScrapEngine.Id, Tier.Frames, Bench.Frame, 16, new(IronPlates, 6), new(BuildingMaterial, 2),
            new(30, 15, 40)),

        new(RunaboutParts.SandTyres.Id, Tier.Engines, Bench.Frame, 10, new(Leather, 3), new(IronPlates, 2),
            new(TechJunk: 15, Workshop: 30), 3000),
        new(RunaboutParts.CargoModule.Id, Tier.Engines, Bench.Frame, 16, new(IronPlates, 3), new(BuildingMaterial, 4),
            new(TechJunk: 10, Workshop: 20), 2500),

        new(RunaboutParts.TunedEngine.Id, Tier.Performance, Bench.Engine, 32, new(RoboticsComponents, 2), new(SteelBars, 4),
            new(), 9000),
        new(RunaboutParts.PassengerModule.Id, Tier.Performance, Bench.Frame, 24, new(SteelBars, 2), new(Fabrics, 4),
            new(), 6000),
        new(RunaboutParts.Crossbow.Id, Tier.Performance, Bench.Engine, 20, new(SteelBars, 4), new(CrossbowParts, 3),
            new(), 8000),
    ];

    public static readonly IReadOnlyList<TierResearch> Researches =
    [
        new(FramesResearch, Tier.Frames, "Vehicle frames",
            "Axles, wheels, a frame to hang them on and an engine from scrap: a bench for building a runabout.",
            2, 8, [IronPlatesResearch], [new(Book, 4)]),
        new(EnginesResearch, Tier.Engines, "Off-road fittings",
            "Wide tyres for the sand, and a trailer to carry more.",
            3, 16, [FramesResearch], [new(Book, 6), new(AncientBook, 1)]),
        new(PerformanceResearch, Tier.Performance, "Tuned drivetrains",
            "An engine bench, a rebuilt engine, a passenger trailer and a crossbow over the riders' heads.",
            4, 24, [EnginesResearch, Robotics], [new(AncientBook, 4), new(EngineeringResearch, 1)]),
    ];

    /// <summary>
    /// What a part's blueprint asks to have been researched: the tier below its own, so that buying it saves the books and the
    /// time, not the whole tree.
    /// </summary>
    public static string BlueprintRequires(Tier tier) => tier == Tier.Performance ? EnginesResearch : FramesResearch;

    public static string BenchId(Bench bench) => bench == Bench.Frame ? FrameBench : EngineBench;

    public static string FunctionId(Bench bench) => BenchId(bench) + "-function";

    /// <summary>What an item is meant to be worth: the kit's value, or the component's.</summary>
    public static int DesignValue(string id) => id == Kit.Id ? Kit.Value : RunaboutParts.All.Single(p => p.Id == id).Value;

    /// <summary>
    /// The <c>profitability</c> that prices a crafted item at <paramref name="value"/>. The game ignores the <c>value</c> of an
    /// item with ingredients: it is worth their price times (1 + profitability). Never below 0, so never under its materials.
    /// </summary>
    public static float Profitability(int value, int materials) => materials > 0 ? MathF.Max(0, (float)value / materials - 1) : 0;
}
