using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.Gameplay.Economy;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using MeitouVehicles;
using VehicleFramework.Vehicles;

namespace VehiclesFixture;

/// <summary>
/// The acquisition scenario, after <see cref="Script"/> is done with the crew: the records and their links, a kit assembled
/// into a bare runabout, road tyres crafted at a frame bench once the research is forced, blueprints learned and a crossbow
/// mount crafted at an engine bench, and the runabout packed up and assembled again.
/// </summary>
internal sealed class AcquisitionScript(Action<string> info, Action<string> error) : ITickSystem
{
    private const int Pause = 5, CraftDeadline = 1200, Settled = 100;

    private int _step, _start = -1;
    private bool _failed, _done;
    private int _engineStart = -1, _packStart = -1;
    private VehicleId _packed;
    private CharacterId _who;
    private int _vehicles;
    private string? _bench;
    private HashSet<string> _machinesBefore = [];

    /// <summary>The first script is done with the crew: how long it takes is its own business.</summary>
    public void CrewIsFree() => _start = _step + Pause;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try
        {
            Run(world, ++_step);
        }
        catch (Exception e)
        {
            _failed = true;
            error($"FAIL acquisition script stopped at step {_step}: {e}");
        }
    }

    private void Run(World world, int step)
    {
        if (step == 3) Records(world);
        if (_engineStart >= 0 && step >= _engineStart) Engine(world, step - _engineStart);
        if (_packStart >= 0 && step >= _packStart) Packing(world, step - _packStart);
        if (_start < 0 || step < _start || _done) return;

        var vehicles = world.SystemOf<VehicleSystem>()!;
        var production = world.SystemOf<ProductionSystem>()!;
        CharacterTable table = world.Characters;
        switch (step - _start)
        {
            case 0:
                var squad = world.Squads.Find(world.Player.Squad)!;
                _who = squad.Members.OrderBy(m => m.Slot).First(m => table.TryResolveNext(m, out int s) && table.Next[s].Alive
                    && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Riding: null, Inventory: not null,
                        Medical: not { Incapacitated: true } });
                Give(world, Acquisition.Kit.Id);
                Check("a character takes the kit into their inventory", Carries(world, Acquisition.Kit.Id));
                _vehicles = vehicles.Count;
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case 5:
                Check($"assembling adds one vehicle ({_vehicles} to {vehicles.Count})", vehicles.Count == _vehicles + 1);
                Check("the kit is used up", !Carries(world, Acquisition.Kit.Id));
                var built = Newest(world, vehicles);
                Check($"it is a bare runabout: '{built.Definition.Name}', {built.Definition.Installed.Count} parts, "
                    + $"{built.Wheels.Length} wheels, operable={built.Operable}",
                    built.Definition.Id == Runabout.Id && built.Definition.Installed.Count == 0 && built.Wheels.Length == 0
                    && !built.Operable);
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case 10:
                Check("without a kit nothing is assembled", vehicles.Count == _vehicles + 1);
                Give(world, Acquisition.Kit.Id);
                Check("the character rides", vehicles.Seat(world, Newest(world, vehicles).Id, _who, 0));
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case 15:
                Check("a rider assembles nothing and keeps the kit",
                    vehicles.Count == _vehicles + 1 && Carries(world, Acquisition.Kit.Id));
                vehicles.Unseat(world, _who);
                Check("the frame recipes are locked before the research",
                    !world.Research.UnlockedCrafts.Contains((CraftKind.Item, Acquisition.Kit.Id)));
                Check("before the frames research no blueprint is learned",
                    !production.Learn(world, Recipe(RunaboutParts.SandTyres.Id).BlueprintId)
                    && !production.Learn(world, Recipe(RunaboutParts.Crossbow.Id).BlueprintId)
                    && !world.Research.UnlockedCrafts.Contains((CraftKind.Item, RunaboutParts.SandTyres.Id)));
                world.Commands.Enqueue(new DebugResearch(DebugResearchAction.Unlock, Acquisition.FramesResearch) { Tick = world.Tick });
                break;
            case 20:
                Check("frames research opens its tier and no other", Acquisition.Supplies.All(s =>
                    world.Research.UnlockedCrafts.Contains((CraftKind.Item, s.Id)) == (s.Tier == Tier.Frames)));
                table.TryResolveNext(_who, out int slot);
                Vector3 at = table.Next[slot].Position + new Vector3(-40, 0, -40);
                at.Y = world.Walkability.GroundHeight(at.X, at.Z, at.Y);
                _machinesBefore = [.. world.Machines.All.Select(m => m.Site)];
                world.Commands.Enqueue(new DebugPlacePlayerBuildings(
                    [new PlannedBuilding(Acquisition.FrameBench, at, Quaternion.Identity)]) { Tick = world.Tick });
                break;
            case 40:
                var machine = world.Machines.All.FirstOrDefault(m => !_machinesBefore.Contains(m.Site) && m.Craft is not null)
                    ?? throw new InvalidOperationException("no new crafting bench");
                _bench = machine.Site;
                var bench = machine.Data.Craft!;
                Check($"the frame bench stands with {bench.Options.Count} recipes and {machine.Inputs.Length} input sections",
                    bench.Options.Count == Acquisition.Supplies.Count(s => s.Bench == Bench.Frame) && machine.Inputs.Length == 2);
                Check("it offers the frame tier and not sand tyres",
                    bench.Options.All(o => production.CanCraft(world, bench, o)
                        == Acquisition.Supplies.Any(s => s.Id == o.Item && s.Tier == Tier.Frames)));
                world.Commands.Enqueue(new QueueCraft(_bench, RunaboutParts.RoadTyres.Id) { Tick = world.Tick });
                world.Commands.Enqueue(new DebugFastCraft(true) { Tick = world.Tick });
                break;
            case 43:
                machine = world.Machines.Find(_bench!)!;
                Check($"the craft is queued ({machine.Craft!.Queue.Count}), drawing "
                    + string.Join(" + ", machine.Inputs.Select(i => $"{i.Rate:F0} x {i.Item}")),
                    machine.Craft.Queue.Count == 1 && machine.Inputs.Select(i => i.Item).SequenceEqual(
                        [Recipe(RunaboutParts.RoadTyres.Id).First.Item, Recipe(RunaboutParts.RoadTyres.Id).Second.Item]));
                foreach (var input in machine.Inputs) input.Count = 5;
                world.Commands.Enqueue(new OperateOrder([_who], _bench!) { Tick = world.Tick });
                break;
            case > 43:
                machine = world.Machines.Find(_bench!)!;
                if (machine.Craft!.Queue.Count == 0)
                {
                    _done = true;
                    var made = machine.Craft.Done;
                    Check($"road tyres were crafted: {made.Count} in the bench's output ({made.FirstOrDefault()?.Name}) after "
                        + $"{step - _start - 43} ticks, drawing {string.Join(" and ", machine.Inputs.Select(i => 5 - i.Count))}",
                        made is [{ Record: var record }] && record == RunaboutParts.RoadTyres.Id && machine.Inputs.All(i => i.Count == 4));
                    AfterAll(world);
                }
                else if (step - _start > CraftDeadline)
                {
                    _done = true;
                    Check($"road tyres were crafted (status {machine.Status}, progress {machine.Craft.Queue[0].Progress:F2})", false);
                }

                break;
        }
    }

    private void AfterAll(World world) => _engineStart = _step + 5;

    private void Engine(World world, int t)
    {
        var production = world.SystemOf<ProductionSystem>()!;
        CharacterTable table = world.Characters;
        Supply tyres = Recipe(RunaboutParts.SandTyres.Id), crossbow = Recipe(RunaboutParts.Crossbow.Id);
        if (t == 0)
        {
            Check("after the frames research the sand tyres blueprint is learned, and opens them", production.Learn(world, tyres.BlueprintId)
                && world.Research.UnlockedCrafts.Contains((CraftKind.Item, tyres.Id)));
            Check("a second read is refused as already known", !production.Learn(world, tyres.BlueprintId));
            Check("the crossbow blueprint still wants the tier below, and the engine bench is locked",
                !production.Learn(world, crossbow.BlueprintId) && !world.Research.Unlocked.Contains(Acquisition.EngineBench));
            world.Commands.Enqueue(new DebugResearch(DebugResearchAction.Unlock, Acquisition.EnginesResearch) { Tick = world.Tick });
        }
        else if (t == 5)
        {
            Check("then it is learned, and opens the part and the engine bench", production.Learn(world, crossbow.BlueprintId)
                && world.Research.UnlockedCrafts.Contains((CraftKind.Item, crossbow.Id))
                && world.Research.Unlocked.Contains(Acquisition.EngineBench)
                && !world.Research.UnlockedCrafts.Contains((CraftKind.Item, RunaboutParts.TunedEngine.Id)));
            table.TryResolveNext(_who, out int slot);
            _machinesBefore = [.. world.Machines.All.Select(m => m.Site)];
            // The engine bench draws power: a fuel generator beside it (the wind may not be blowing).
            world.Commands.Enqueue(new DebugPlacePlayerBuildings(
                [.. new (string Record, float X, float Z)[]
                {
                    (Acquisition.EngineBench, -40, 40), (SmallGenerator, -120, 40),
                }.Select(p =>
                {
                    Vector3 at = table.Next[slot].Position + new Vector3(p.X, 0, p.Z);
                    at.Y = world.Walkability.GroundHeight(at.X, at.Z, at.Y);
                    return new PlannedBuilding(p.Record, at, Quaternion.Identity);
                })]) { Tick = world.Tick });
        }
        else if (t == 40)
        {
            foreach (var input in world.Machines.All.Where(m => !_machinesBefore.Contains(m.Site) && m.Data.IsGenerator)
                .SelectMany(m => m.Inputs))
                input.Count = 10;
        }
        else if (t == 60)
        {
            var machine = world.Machines.All.FirstOrDefault(m => !_machinesBefore.Contains(m.Site) && m.Craft is not null)
                ?? throw new InvalidOperationException("no engine bench");
            _bench = machine.Site;
            var bench = machine.Data.Craft!;
            Check($"the engine bench stands with {bench.Options.Count} recipes, powered={machine.HasPower}",
                bench.Options.Count == Acquisition.Supplies.Count(s => s.Bench == Bench.Engine) && machine.HasPower);
            world.Commands.Enqueue(new QueueCraft(_bench, crossbow.Id) { Tick = world.Tick });
        }
        else if (t == 63)
        {
            foreach (var input in world.Machines.Find(_bench!)!.Inputs) input.Count = 10;
            world.Commands.Enqueue(new OperateOrder([_who], _bench!) { Tick = world.Tick });
        }
        else if (t > 63)
        {
            var machine = world.Machines.Find(_bench!)!;
            bool made = machine.Craft!.Queue.Count == 0;
            if (!made && t < CraftDeadline) return;

            _engineStart = -1;
            Check($"a crossbow mount is crafted at the engine bench (status {machine.Status}, powered={machine.HasPower}, {t - 63} ticks)",
                made && machine.Craft.Done is [{ Record: var record }] && record == crossbow.Id);
            _packStart = _step + 5;
        }
    }

    private const string SmallGenerator = "1976-gamedata.base", MediumBackpack = "635-gamedata.base";

    private void Packing(World world, int t)
    {
        var vehicles = world.SystemOf<VehicleSystem>()!;
        CharacterTable table = world.Characters;
        switch (t)
        {
            case 0:
                _vehicles = vehicles.Count;
                RemoveKits(world);
                ItemFactory items = world.SystemOf<ProductionSystem>()!.Items;
                ItemInstance bag = items.Create(MediumBackpack)!;
                Check("two kits go into a backpack", bag.Contents!.Add(items.Create(Acquisition.Kit.Id)!)
                    && bag.Contents.Add(items.Create(Acquisition.Kit.Id)!));
                Check("the backpack is carried", Cold(world).Inventory!.Add(bag));
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case 5:
                _packed = Newest(world, vehicles).Id;
                Check($"two orders in one tick assemble once ({vehicles.Count - _vehicles})", vehicles.Count == _vehicles + 1);
                Check($"one kit in the carried backpack was used and the other kept ({AllBags(world, Acquisition.Kit.Id)} left)",
                    AllBags(world, Acquisition.Kit.Id) == 1);
                RemoveKits(world);
                break;
            case Settled:
                // The new vehicle drops onto its spot: nothing can be fitted while it is still moving.
                Install(world, Runabout.EngineSlot, RunaboutParts.ScrapEngine.Id);
                break;
            case Settled + 10:
                Install(world, Runabout.TyreSlot, RunaboutParts.RoadTyres.Id);
                break;
            case Settled + 15:
                Install(world, Runabout.BaySlot, RunaboutParts.CargoBox.Id);
                break;
            case Settled + 20:
                var view = vehicles.View(world, _packed)!;
                Check($"parts fitted: {view.Definition.Installed.Count}", view.Definition.Installed.Count == 3);
                Give(world, IronPlates);
                world.Commands.Enqueue(new StowVehicleItems(_packed, IronPlates, 1) { Tick = world.Tick });
                break;
            case Settled + 25:
                Check($"an item is in its storage ({vehicles.View(world, _packed)!.Items})", vehicles.View(world, _packed)!.Items > 0);
                PackUp(world);
                break;
            case Settled + 30:
                Check("with items aboard it is not packed up", Intact(world, vehicles) && !Carries(world, Acquisition.Kit.Id));
                var box = vehicles.Container(world, VehicleInventories.Key(_packed))!.Contents!;
                foreach (ItemInstance item in box.Items.ToArray()) box.Remove(item);
                // One on foot: the first script leaves its gunner seated.
                var other = world.Squads.Find(world.Player.Squad)!.Members.First(m => m != _who
                    && table.TryResolveNext(m, out int s) && table.Cold(s) is { Animal: null, Riding: null });
                Check("a second character gets in", vehicles.Seat(world, _packed, other, 0));
                PackUp(world);
                break;
            case Settled + 35:
                Check("with a rider it is not packed up", Intact(world, vehicles));
                vehicles.Unseat(world, vehicles.View(world, _packed)!.Riders[0]);
                break;
            case Settled + 40:
                // Twice in one tick: the second finds nothing.
                PackUp(world);
                PackUp(world);
                break;
            case Settled + 45:
                Check($"empty, it is packed up ({vehicles.Count} vehicles, {_vehicles} before assembling)",
                    vehicles.View(world, _packed) is null && vehicles.Count == _vehicles);
                string[] back = [Acquisition.Kit.Id, .. Fitted];
                Check("exactly one kit and each fitted part came back: "
                    + string.Join(", ", back.Select(r => $"{Held(world, r)} carried + {Lying(world, r)} on the ground")),
                    back.All(r => Held(world, r) + Lying(world, r) == 1));
                Check("the kit is in their inventory", Held(world, Acquisition.Kit.Id) == 1);
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case Settled + 50:
                view = Newest(world, vehicles);
                _packed = view.Id;
                Check("the returned kit assembles a bare runabout again",
                    vehicles.Count == _vehicles + 1 && view.Definition.Installed.Count == 0 && !Carries(world, Acquisition.Kit.Id));
                // Full up: nothing more may fit, so what comes back has to lie on the ground.
                ItemFactory factory = world.SystemOf<ProductionSystem>()!.Items;
                foreach (string filler in (string[])[IronPlates, "1515-gamedata.base", "16855-nodes_otto1.mod", "97090-rebirth.mod"])
                    while (Cold(world).Inventory!.Add(factory.Create(filler)!)) { }
                _onGround = Lying(world, Acquisition.Kit.Id);
                PackUp(world);
                break;
            case Settled + 55:
                Check($"with a full inventory the kit lies on the ground ({_onGround} to {Lying(world, Acquisition.Kit.Id)})",
                    vehicles.View(world, _packed) is null && !Carries(world, Acquisition.Kit.Id)
                    && Lying(world, Acquisition.Kit.Id) == _onGround + 1);
                var inventory = Cold(world).Inventory!;
                foreach (ItemInstance item in inventory.Items.ToArray()) inventory.Remove(item);
                Give(world, Acquisition.Kit.Id);
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case Settled + 60:
                _packed = Newest(world, vehicles).Id;
                world.Commands.Enqueue(new DamageVehicle(_packed, 10) { Tick = world.Tick });
                break;
            case Settled + 65:
                PackUp(world);
                break;
            case Settled + 70:
                Check($"a damaged one is not packed up (health {vehicles.View(world, _packed)?.Health:F2})",
                    vehicles.View(world, _packed) is { Health: < 1 } && !Carries(world, Acquisition.Kit.Id));
                vehicles.Remove(world, _packed);
                _vehicles = vehicles.Count;
                Give(world, Acquisition.Kit.Id);
                world.Commands.Enqueue(new AssembleKitCommand(_who) { Tick = world.Tick });
                break;
            case Settled + 75:
                _packed = Newest(world, vehicles).Id;
                Check("another runabout is assembled for the ammo check",
                    vehicles.Count == _vehicles + 1 && !Carries(world, Acquisition.Kit.Id));
                break;
            case 2 * Settled + 80:
                Install(world, Runabout.GunSlot, RunaboutParts.Crossbow.Id);
                break;
            case 2 * Settled + 85:
                world.Commands.Enqueue(new StowVehicleItems(_packed, HeavyBolts, 1) { Tick = world.Tick });
                break;
            case 2 * Settled + 90:
                PackUp(world);
                break;
            case 2 * Settled + 95:
                view = vehicles.View(world, _packed)!;
                Check($"with bolts in its ammo store it is not packed up ({view?.AmmoItems} item(s), {view?.Items} in storage)",
                    view is { AmmoItems: > 0, Items: 0 } && !Carries(world, Acquisition.Kit.Id));
                info("mv-acquisition done");
                break;
        }
    }

    private const string IronPlates = "42159-gamedata.base", HeavyBolts = "95872-Newwworld.mod";

    private void RemoveKits(World world)
    {
        var inventory = Cold(world).Inventory!;
        foreach (ItemInstance kit in inventory.Searched(carriedBags: true).Where(i => i.Record == Acquisition.Kit.Id).ToArray())
            inventory.Remove(kit);
    }

    private int AllBags(World world, string record) =>
        Cold(world).Inventory!.Searched(carriedBags: true).Count(i => i.Record == record);

    private static readonly string[] Fitted =
        [RunaboutParts.ScrapEngine.Id, RunaboutParts.RoadTyres.Id, RunaboutParts.CargoBox.Id];

    private int _onGround;

    private void Install(World world, string slot, string part)
    {
        Give(world, part);
        world.Commands.Enqueue(new InstallComponent(_packed, slot) { Character = _who, Item = part, Tick = world.Tick });
    }

    private void PackUp(World world) => world.Commands.Enqueue(new PackUpCommand([_who], _packed) { Tick = world.Tick });

    private bool Intact(World world, VehicleSystem vehicles) =>
        vehicles.View(world, _packed) is { } v && v.Definition.Installed.Count == 3;

    private int Held(World world, string record) =>
        Cold(world).Inventory!.Searched(carriedBags: false).Count(i => i.Record == record);

    private static int Lying(World world, string record) => world.GroundItems.All.Count(g => g.Item.Record == record);

    private void Records(World world)
    {
        var db = (world.SystemOf<PopulationSystem>() ?? throw new InvalidOperationException("no PopulationSystem")).Data.Db;
        var research = Acquisition.Researches.ToDictionary(r => r.Tier, r => db.Find(r.Id));

        Check("the kit is an item with its recipe", db.Find(Acquisition.Kit.Id) is { } kit && kit.GetReferences("ingredients").Count == 2);
        Check($"all {Acquisition.Supplies.Count} supplies have 2 ingredients that exist and a production time",
            Acquisition.Supplies.All(s => db.Find(s.Id) is { } r && r.GetInt("production time") == s.Hours
                && r.GetReferences("ingredients").Count(i => db.Find(i.TargetStringId) is not null) == 2));

        foreach (Bench bench in Enum.GetValues<Bench>())
        {
            var building = db.Find(Acquisition.BenchId(bench));
            var function = building?.FirstTarget("functionality") is { } f ? db.Find(f) : null;
            var craft = function is null ? null : CraftBench.From(db, function);
            Check($"{building?.Name}: stat {function?.GetInt("stat used")}, {craft?.Options.Count} recipes, its mesh and materials exist",
                craft is not null && function!.GetInt("stat used") == (bench == Bench.Frame ? 5 : 6)
                && craft.Options.Select(o => o.Item).SequenceEqual(Acquisition.Supplies.Where(s => s.Bench == bench).Select(s => s.Id))
                && Exist(db, building!, "parts") && Exist(db, building!, "construction")
                && Acquisition.Researches.Any(r => Lists(db, r.Id, "enable buildings", Acquisition.BenchId(bench))));
        }

        Check("each tier's research enables its supplies", Acquisition.Supplies.All(s =>
            Lists(db, research[s.Tier]!.StringId, "enable item", s.Id)));
        Check("research requirements and costs exist", research.Values.All(r => r is not null && Exist(db, r, "requirements")
            && Exist(db, r, "cost")));

        var rare = VendorList.From(db, db.Find(Acquisition.RareBlueprintList)!);
        var blueprinted = Acquisition.Supplies.Where(s => s.BlueprintPrice > 0).ToList();
        Check($"rare blueprints sells the {blueprinted.Count} blueprints", blueprinted.All(s =>
            db.Find(s.BlueprintId) is { } b && b.GetBool("blueprint only") && b.GetInt("money") == s.BlueprintPrice
            && Lists(db, s.BlueprintId, "enable item", s.Id) && Exist(db, b, "blueprint item")
            && rare.Entries.Any(e => e.Id == s.BlueprintId)));

        Prices(db);
        ListCounts(db);
        Sells(db, Acquisition.ToolShopList, s => s.ToolShop);
        Sells(db, Acquisition.TechJunkList, s => s.TechJunk);
        Sells(db, Acquisition.WorkshopList, s => s.Workshop);
        Check("the robot workshops link our list and keep theirs", Acquisition.Workshops.All(w =>
            Lists(db, w.Squad, "vendors", Acquisition.WorkshopList) && db.Find(w.Squad)!.GetReferences("vendors").Count > 1));
    }

    private void Sells(GameDatabase db, string listId, Func<Shops, int> weight)
    {
        var list = VendorList.From(db, db.Find(listId)!);
        var ours = Acquisition.Supplies.Where(s => weight(s.Shops) > 0).ToList();
        Check($"'{list.Name}' sells {ours.Count} of ours among {list.Entries.Count} entries",
            ours.All(s => list.Entries.Any(e => e.Id == s.Id && e.Weight == weight(s.Shops))));
    }

    /// <summary>What a shop asks, as the game works it out, against what each item is meant to be worth.</summary>
    private void Prices(GameDatabase db)
    {
        PriceConstants prices = PriceConstants.FromDatabase(db);
        foreach (Supply supply in Acquisition.Supplies)
        {
            int design = Acquisition.DesignValue(supply.Id);
            int market = ItemValue.Of(db, db.Find(supply.Id)!, 0, true, prices);
            Check($"{supply.Id} is priced {market} against {design}", MathF.Abs(market - design) <= design * 0.05f && market <= 10_000);
        }
    }

    private void ListCounts(GameDatabase db)
    {
        var before = (Environment.GetEnvironmentVariable("MV_LISTS_BEFORE") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=')).ToDictionary(p => p[0], p => int.Parse(p[1]));
        foreach (var (id, ours) in new[]
        {
            (Acquisition.ToolShopList, Acquisition.Supplies.Count(s => s.Shops.ToolShop > 0)),
            (Acquisition.TechJunkList, Acquisition.Supplies.Count(s => s.Shops.TechJunk > 0)),
            (Acquisition.RareBlueprintList, Acquisition.Supplies.Count(s => s.BlueprintPrice > 0)),
        })
        {
            var list = VendorList.From(db, db.Find(id)!);
            Check($"'{list.Name}' has the {before.GetValueOrDefault(id)} entries it loaded with and {ours} of ours ({list.Entries.Count})",
                before.TryGetValue(id, out int count) && count > 0 && list.Entries.Count == count + ours);
        }
    }

    private static bool Lists(GameDatabase db, string record, string list, string target) =>
        db.Find(record)?.GetReferences(list).Any(r => r.TargetStringId == target) == true;

    private static bool Exist(GameDatabase db, GameRecord record, string list) =>
        record.ReferenceCount(list) > 0 && record.GetReferences(list).All(r => db.Find(r.TargetStringId) is not null);

    private static Supply Recipe(string id) => Acquisition.Supplies.Single(s => s.Id == id);

    private void Give(World world, string record)
    {
        ItemInstance item = world.SystemOf<ProductionSystem>()!.Items.Create(record) ?? throw new InvalidOperationException("no item " + record);
        if (!Cold(world).Inventory!.Add(item)) throw new InvalidOperationException("no room for " + record);
    }

    private bool Carries(World world, string record) =>
        Cold(world).Inventory!.Searched(carriedBags: false).Any(i => i.Record == record);

    private CharacterCold Cold(World world) =>
        world.Characters.TryResolveNext(_who, out int slot) ? world.Characters.Cold(slot)! : throw new InvalidOperationException("character gone");

    /// <summary>The vehicle with the highest number: the framework numbers upwards.</summary>
    private static VehicleSnapshot Newest(World world, VehicleSystem vehicles)
    {
        VehicleSnapshot? newest = null;
        for (int i = 1, found = 0; found < vehicles.Count && i < 10_000; i++)
        {
            if (vehicles.View(world, new VehicleId(i)) is not { } view) continue;
            newest = view;
            found++;
        }

        return newest ?? throw new InvalidOperationException("no vehicle");
    }

    private void Check(string what, bool ok) => info($"{(ok ? "PASS" : "FAIL")} {what}");
}
