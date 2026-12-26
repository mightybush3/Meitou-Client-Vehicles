using Meitou.Modding;
using Meitou.Simulation;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>
/// Entry point: makes the records, registers the vehicles and their components with the Vehicle Framework, and adds the kit's
/// assembly.
/// </summary>
public sealed class VehiclesMod : IMod, IModDataPhase
{
    public void EditData(ModDataContext context)
    {
        VehicleComponents.AddRecords(context, RunaboutParts.All);
        AcquisitionData.Add(context);
    }

    public void EditLateData(ModDataContext context) => AcquisitionData.Price(context);

    public void Initialize(ModContext context)
    {
        // Registration failures are left to throw, so the engine reports this mod as failed with the framework's reason.
        // Nothing is taken back: what was registered before the failure stays with the framework.
        var framework = context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)
            ?? throw new InvalidOperationException("Vehicle Framework is not loaded");
        foreach (ComponentDefinition part in RunaboutParts.All) framework.AddComponent(part with { Translate = context.Tr });
        framework.AddVehicle(Runabout.Definition() with { Translate = context.Tr });
        VehicleComponents.AddPickerCategories(context, RunaboutParts.All);
        context.AddItemPickerCategory(Acquisition.Kit.Id, "Meitou Vehicles", "");

        var kits = new KitView();
        framework.AddListener(kits);
        context.AddSystem("mv-kits", _ => new KitSystem(kits, context.LogError), SystemAnchor.End);
        context.AddUi(new KitMenu(kits, context.Tr));
        context.Log($"meitou-vehicles initialized: {Runabout.Id}, {RunaboutParts.All.Count} components");
    }
}
