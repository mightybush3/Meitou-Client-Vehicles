using Meitou.Modding;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>Entry point: registers the vehicles and their components with the Vehicle Framework.</summary>
public sealed class VehiclesMod : IMod, IModDataPhase
{
    public void EditData(ModDataContext context) => VehicleComponents.AddRecords(context, RunaboutParts.All);

    public void Initialize(ModContext context)
    {
        // Registration failures are left to throw, so the engine reports this mod as failed with the framework's reason.
        // Nothing is taken back: what was registered before the failure stays with the framework.
        var framework = context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)
            ?? throw new InvalidOperationException("Vehicle Framework is not loaded");
        foreach (ComponentDefinition part in RunaboutParts.All) framework.AddComponent(part with { Translate = context.Tr });
        framework.AddVehicle(Runabout.Definition() with { Translate = context.Tr });
        VehicleComponents.AddPickerCategories(context, RunaboutParts.All);
        context.Log($"meitou-vehicles initialized: {Runabout.Id}, {RunaboutParts.All.Count} components");
    }
}
