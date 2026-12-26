using Xunit;

namespace MeitouVehicles.Tests;

public class AcquisitionTests
{
    private static Supply Of(string id) => Acquisition.Supplies.Single(s => s.Id == id);

    [Fact]
    public void TheKitAndEveryPartHaveExactlyOneSupplyRow() =>
        Assert.Equal(
            RunaboutParts.All.Select(p => p.Id).Append(Acquisition.Kit.Id).Order(),
            Acquisition.Supplies.Select(s => s.Id).Order());

    [Fact]
    public void TheTiersAreAsDesigned()
    {
        string[] Ids(Tier tier) => [.. Acquisition.Supplies.Where(s => s.Tier == tier).Select(s => s.Id).Order()];

        Assert.Equal(
            new[]
            {
                Acquisition.Kit.Id, RunaboutParts.RoadTyres.Id, RunaboutParts.Bench.Id, RunaboutParts.CargoBox.Id,
                RunaboutParts.ScrapEngine.Id,
            }.Order(),
            Ids(Tier.Frames));
        Assert.Equal(new[] { RunaboutParts.SandTyres.Id, RunaboutParts.CargoModule.Id }.Order(), Ids(Tier.Engines));
        Assert.Equal(
            new[] { RunaboutParts.TunedEngine.Id, RunaboutParts.PassengerModule.Id, RunaboutParts.Crossbow.Id }.Order(),
            Ids(Tier.Performance));
    }

    [Fact]
    public void TheTunedEngineAndTheGunMountAreDriveWorkAndTheRestFrameWork()
    {
        string[] drive = [RunaboutParts.TunedEngine.Id, RunaboutParts.Crossbow.Id];
        Assert.All(Acquisition.Supplies, s => Assert.Equal(drive.Contains(s.Id) ? Bench.Engine : Bench.Frame, s.Bench));
    }

    [Fact]
    public void EveryRecipeHasTwoDifferentMaterialsThatFitABenchSection() =>
        Assert.All(Acquisition.Supplies, s =>
        {
            Assert.True(s.Hours > 0);
            Assert.NotEqual(s.First.Item, s.Second.Item);
            // The benches' input sections hold 10.
            Assert.InRange(s.First.Count, 1, 10);
            Assert.InRange(s.Second.Count, 1, 10);
        });

    [Fact]
    public void OnlyTheUpperTiersHaveBlueprintsAndOnlyTheLowerOnesAreSoldWhole() =>
        Assert.All(Acquisition.Supplies, s =>
        {
            Assert.Equal(s.Tier != Tier.Frames, s.BlueprintPrice > 0);
            Assert.Equal(s.Tier != Tier.Performance, s.Shops != new Shops());
            if (s.Tier == Tier.Engines) Assert.Equal(0, s.Shops.ToolShop);
        });

    [Fact]
    public void TheFirstTierIsEnoughToDrive()
    {
        string[] frames = [.. Acquisition.Supplies.Where(s => s.Tier == Tier.Frames).Select(s => s.Id)];
        Assert.All(Runabout.Definition().Slots.Where(s => s.Required), s => Assert.Contains(s.Stock!.Id, frames));
        Assert.True(Of(RunaboutParts.ScrapEngine.Id).Shops.ToolShop > 0);
    }

    /// <summary>
    /// Workshops' artifact ranges end at 10000: above it a part could never be their loot. These are the values aimed at; what
    /// the game then prices is checked against them headless, where the materials' records are (tools/fixture).
    /// </summary>
    [Fact]
    public void ValuesStayWithinWhatLootCanLaterHold()
    {
        Assert.All(Acquisition.Supplies, s =>
        {
            Assert.InRange(Acquisition.DesignValue(s.Id), 100, 10_000);
            Assert.InRange(s.BlueprintPrice, 0, 10_000);
        });
    }

    [Theory]
    [InlineData(2500, 1000, 1.5f)]
    [InlineData(400, 400, 0)]
    [InlineData(400, 900, 0)]
    [InlineData(400, 0, 0)]
    public void ProfitabilityMakesUpTheDifferenceToTheValueAndIsNeverNegative(int value, int materials, float expected) =>
        Assert.Equal(expected, Acquisition.Profitability(value, materials), 3);

    [Fact]
    public void TheKitFitsAnInventoryAndBecomesTheRunabout()
    {
        Assert.InRange(Acquisition.Kit.Width, 1, 6);
        Assert.InRange(Acquisition.Kit.Height, 1, 5);
        Assert.Equal(Runabout.Id, Acquisition.Kit.Vehicle);
    }

    [Fact]
    public void EachResearchNeedsTheOneBeforeIt()
    {
        Assert.Equal(Enum.GetValues<Tier>(), Acquisition.Researches.Select(r => r.Tier));
        for (int i = 1; i < Acquisition.Researches.Count; i++)
        {
            Assert.Contains(Acquisition.Researches[i - 1].Id, Acquisition.Researches[i].Requires);
            Assert.True(Acquisition.Researches[i].Level > Acquisition.Researches[i - 1].Level);
        }
    }

    [Fact]
    public void ABlueprintAsksForTheTierBelow()
    {
        Assert.Equal(Acquisition.FramesResearch, Acquisition.BlueprintRequires(Of(RunaboutParts.SandTyres.Id).Tier));
        Assert.Equal(Acquisition.EnginesResearch, Acquisition.BlueprintRequires(Of(RunaboutParts.Crossbow.Id).Tier));
    }

    [Fact]
    public void EveryNewIdIsPrefixedAndUnique()
    {
        string[] ids =
        [
            Acquisition.Kit.Id, Acquisition.FrameBench, Acquisition.EngineBench, Acquisition.WorkshopList,
            .. Acquisition.Researches.Select(r => r.Id),
            .. Acquisition.Supplies.Where(s => s.BlueprintPrice > 0).Select(s => s.BlueprintId),
            .. RunaboutParts.All.Select(p => p.Id),
            .. Enum.GetValues<Bench>().Select(Acquisition.FunctionId),
        ];
        Assert.All(ids, id => Assert.StartsWith("mv-", id));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}
