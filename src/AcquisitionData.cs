using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Economy;
using Meitou.Modding;

namespace MeitouVehicles;

/// <summary>
/// The records behind <see cref="Acquisition"/>, made in the data phase after the components' own items: the kit, recipes, two
/// benches, researches, blueprints and shop entries. Vanilla records only gain references of ours. Prices are set after every
/// mod's data, in the late pass (<see cref="Price"/>).
/// </summary>
internal static class AcquisitionData
{
    // Vanilla records copied or pointed at.
    private const string RoboticsBench = "43881-Newwworld.mod", MachineBenchPart = "43879-Newwworld.mod",
        LimbBenchPart = "96366-Newwworld.mod", UseAnimation = "43871-rebirth.mod", BlueprintItem = "BLUEPRINT_ITEM_GEAR";

    private const string IronPlates = "42159-gamedata.base";

    public static void Add(ModDataContext data)
    {
        AddKit(data, Acquisition.Kit);
        foreach (Supply supply in Acquisition.Supplies) AddRecipe(data, supply);
        AddBench(data, Bench.Frame, "Vehicle frame bench", "Frames, wheels and bodies for vehicles.", MachineBenchPart, 5, power: 0);
        AddBench(data, Bench.Engine, "Vehicle engine bench", "Engines and drive gear for vehicles.", LimbBenchPart, 6, power: -10);
        foreach (TierResearch research in Acquisition.Researches) AddResearch(data, research);
        foreach (Supply supply in Acquisition.Supplies.Where(s => s.BlueprintPrice > 0)) AddBlueprint(data, supply);
        AddShops(data);
    }

    private static void AddKit(ModDataContext data, ChassisKit kit)
    {
        FcsRecord record = data.Add(kit.Id, FcsRecordType.Item, kit.Name);
        record.Strings["description"] = kit.Description;
        record.Ints["value"] = kit.Value;
        record.Ints["inventory footprint width"] = kit.Width;
        record.Ints["inventory footprint height"] = kit.Height;
        record.Ints["stackable"] = 1;
        record.Ints["slot"] = 7;
        record.Floats["weight kg"] = kit.Weight;
        record.Floats["icon zoom"] = 2.7f;
        record.Floats["icon offset yaw"] = 90;
        record.Bools["auto icon image"] = true;
        // The vanilla iron plate bundle stands in for a kit's own mesh.
        record.Filenames["mesh"] = record.Filenames["ground mesh"] = @".\data\items\meshes\Item_Armor_Plating.mesh";
        record.Filenames["physics file"] = @".\data\items\meshes\Item_Generic.xml";
    }

    /// <summary>What a bench takes to make an item; the amounts are hundredths in the data.</summary>
    private static void AddRecipe(ModDataContext data, Supply supply)
    {
        // Apply, not Edit: the item was added earlier in this same pass.
        var change = new FcsRecord { StringId = supply.Id, RecordType = FcsRecordType.Item, Flags = 1 };
        change.Ints["production time"] = supply.Hours;
        change.Bools["trade item"] = true;
        change.References["ingredients"] = [Counted(supply.First, 100), Counted(supply.Second, 100)];
        data.Apply(change);
    }

    /// <summary>
    /// Sets each item's margin so that the game asks its design value for it: a crafted item is priced from its ingredients and
    /// <c>profitability</c>, not its <c>value</c>. Called in the late pass, so that other mods' changes to the recipes, the
    /// materials and the price multipliers are counted.
    /// </summary>
    public static void Price(ModDataContext data)
    {
        PriceConstants prices = PriceConstants.FromDatabase(data.Data);
        foreach (Supply supply in Acquisition.Supplies)
        {
            if (data.Data.Find(supply.Id) is not { } record)
            {
                data.Log($"no record {supply.Id}: it is not priced");
                continue;
            }

            // The merged recipe, not the table's: the amounts are hundredths in the data.
            float materials = record.GetReferences("ingredients").Sum(i => data.Data.Find(i.TargetStringId) is { } material
                ? ItemValue.Of(data.Data, material, 0, true, prices) * (i.Values.Value0 / 100f)
                : 0);
            var change = new FcsRecord { StringId = supply.Id, RecordType = FcsRecordType.Item, Flags = 1 };
            change.Floats["profitability"] = Acquisition.Profitability(Acquisition.DesignValue(supply.Id), materials);
            data.Apply(change);
        }
    }

    /// <summary>A crafting bench: the vanilla Robotics Bench's building fields with a mesh, recipes and skill of our own.</summary>
    private static void AddBench(ModDataContext data, Bench bench, string name, string description, string part, int stat, int power)
    {
        if (data.Data.Find(RoboticsBench) is not { } template)
        {
            data.Log($"no record {RoboticsBench}: the {name.ToLowerInvariant()} is not added");
            return;
        }

        string id = Acquisition.BenchId(bench), functionId = Acquisition.FunctionId(bench);

        FcsRecord function = data.Add(functionId, FcsRecordType.BuildingFunctionality, name.ToLowerInvariant());
        function.Ints["function"] = 10; // crafting
        function.Ints["stat used"] = stat;
        function.Ints["tech level"] = 100;
        function.Ints["max operators"] = 1;
        function.Floats["production mult"] = 1;
        function.Floats["hunger rate"] = 1;
        function.Floats["use range"] = 20;
        function.References["animation"] = [new(UseAnimation, 0, 0, 0)];
        // The input sections' capacity and rate; the items' own ingredients are what a craft draws.
        function.References["consumes"] = [new(IronPlates, 10, 100, 0)];
        function.References["item crafts"] =
            [.. Acquisition.Supplies.Where(s => s.Bench == bench).Select(s => new FcsReference(s.Id, 1, 0, 0))];

        FcsRecord building = data.Add(id, FcsRecordType.Building, name);
        CopyFields(template, building);
        building.Strings["Description"] = description;
        building.Ints["power output"] = power;
        building.References["parts"] = [new(part, 0, 100, 0)];
        building.References["functionality"] = [new(functionId, 0, 0, 0)];
        building.References["construction"] = [.. Acquisition.Construction(bench).Select(i => Counted(i, 1))];
        building.References["sounds"] =
            [.. template.GetReferences("sounds").Select(s => new FcsReference(s.TargetStringId, 0, 0, 0))];
    }

    private static void CopyFields(GameRecord from, FcsRecord to)
    {
        foreach (var (key, value) in from.Bools) to.Bools[key] = value;
        foreach (var (key, value) in from.Ints) to.Ints[key] = value;
        foreach (var (key, value) in from.Floats) to.Floats[key] = value;
        foreach (var (key, value) in from.Strings) to.Strings[key] = value;
        foreach (var (key, value) in from.Filenames) to.Filenames[key] = value;
        foreach (var (key, value) in from.Vector3S) to.Vector3S[key] = value;
        foreach (var (key, value) in from.Vector4S) to.Vector4S[key] = value;
    }

    private static void AddResearch(ModDataContext data, TierResearch research)
    {
        FcsRecord record = NewResearch(data, research.Id, research.Name, research.Description, research.Level, research.Hours);
        record.References["requirements"] = [.. research.Requires.Select(r => new FcsReference(r, 0, 0, 0))];
        record.References["cost"] = [.. research.Cost.Select(c => Counted(c, 1))];
        record.References["enable item"] =
            [.. Acquisition.Supplies.Where(s => s.Tier == research.Tier).Select(s => new FcsReference(s.Id, 0, 0, 0))];
        // The first tier of each bench builds it.
        record.References["enable buildings"] =
        [
            .. Enum.GetValues<Bench>()
                .Where(b => Acquisition.Supplies.Where(s => s.Bench == b).Min(s => s.Tier) == research.Tier)
                .Select(b => new FcsReference(Acquisition.BenchId(b), 0, 0, 0)),
        ];
    }

    /// <summary>
    /// The one way to a part without its research: hidden from the research list, sold as a blueprint. It opens the part's bench
    /// too, so that a bought engine blueprint can be used before the engine research.
    /// </summary>
    private static void AddBlueprint(ModDataContext data, Supply supply)
    {
        string name = RunaboutParts.All.Single(p => p.Id == supply.Id).Name;
        FcsRecord record = NewResearch(data, supply.BlueprintId, name, $"Enables the crafting of the {name.ToLowerInvariant()}.",
            level: supply.Tier == Tier.Performance ? 4 : 3, hours: 2);
        record.Bools["blueprint only"] = true;
        record.Ints["money"] = supply.BlueprintPrice;
        record.References["blueprint item"] = [new(BlueprintItem, 0, 0, 0)];
        record.References["requirements"] = [new(Acquisition.BlueprintRequires(supply.Tier), 0, 0, 0)];
        record.References["enable item"] = [new(supply.Id, 0, 0, 0)];
        record.References["enable buildings"] = [new(Acquisition.BenchId(supply.Bench), 0, 0, 0)];
    }

    private static FcsRecord NewResearch(ModDataContext data, string id, string name, string description, int level, int hours)
    {
        FcsRecord record = data.Add(id, FcsRecordType.Research, name);
        record.Strings["category"] = "Crafting";
        record.Strings["description"] = description;
        record.Ints["level"] = level;
        record.Ints["time"] = hours;
        record.Floats["production mult"] = 1;
        record.Floats["repeat mult"] = 1;
        return record;
    }

    private static void AddShops(ModDataContext data)
    {
        // A list reference's first value is its weight.
        static FcsReference[] Weighted(Func<Shops, int> weight) =>
        [
            .. Acquisition.Supplies.Where(s => weight(s.Shops) > 0).Select(s => new FcsReference(s.Id, weight(s.Shops), 0, 0)),
        ];

        Append(data, Acquisition.ToolShopList, "items", Weighted(s => s.ToolShop));
        Append(data, Acquisition.TechJunkList, "items", Weighted(s => s.TechJunk));
        Append(data, Acquisition.RareBlueprintList, "blueprints",
            [.. Acquisition.Supplies.Where(s => s.BlueprintPrice > 0).Select(s => new FcsReference(s.BlueprintId, 60, 0, 0))]);

        FcsRecord list = data.Add(Acquisition.WorkshopList, FcsRecordType.VendorList, "vehicle parts");
        list.Ints["items count"] = 40;
        list.References["items"] = [.. Weighted(s => s.Workshop)];
        foreach (var (squad, share) in Acquisition.Workshops)
            Append(data, squad, "vendors", [new FcsReference(Acquisition.WorkshopList, share, 0, 0)]);
    }

    private static FcsReference Counted(Ingredient ingredient, int scale) => new(ingredient.Item, ingredient.Count * scale, 0, 0);

    private static void Append(ModDataContext data, string record, string list, FcsReference[] references)
    {
        // A total conversion may have dropped the vanilla record; the rest of the mod still works.
        if (data.Data.Find(record) is null)
        {
            data.Log($"no record {record}: nothing added to its '{list}'");
            return;
        }

        data.Edit(record).References[list] = [.. references];
    }
}
