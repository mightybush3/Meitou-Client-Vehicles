using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Simulation;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>
/// The "Assemble runabout" row on the menu of a player character that carries a chassis kit, and "Pack up runabout" on a
/// runabout's own menu.
/// </summary>
internal sealed class KitMenu(KitView shared, Func<string, string> translate) : IUiExtension
{
    public string Id => "meitou-vehicles-kits";

    /// <summary>How the framework names a vehicle as a menu's target: this and its number.</summary>
    private const string VehicleObject = "vehicle ";

    public void Register(UiRegistration registration)
    {
        registration.AddCharacterMenuVerbs(Rows);
        registration.AddMenuVerbs(VehicleRows);
    }

    private IEnumerable<UiMenuVerb> Rows(UiMenuContext context)
    {
        try
        {
            var who = context.Target.Id;
            if (!shared.Holders.Contains(who)) return [];
            return
            [
                new UiMenuVerb(translate("Assemble runabout"),
                    () => context.Enqueue(new AssembleKitCommand(who) { Tick = context.Tick })),
            ];
        }
        catch
        {
            return []; // A menu row must never throw into the interface.
        }
    }

    private IEnumerable<UiMenuVerb> VehicleRows(UiMenuTargetContext context)
    {
        try
        {
            if (context.Target is not { Kind: UiMenuTargetKind.ModObject, Record: VehicleFrameworkMod.Id, Id: { } id }
                || !id.StartsWith(VehicleObject, StringComparison.Ordinal)
                || !int.TryParse(id.AsSpan(VehicleObject.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                return [];

            var vehicle = new VehicleId(number);
            IReadOnlyList<CharacterId> who = [.. context.Selected];
            if (who.Count == 0 || !shared.Runabouts.Contains(vehicle)) return [];

            return
            [
                new UiMenuVerb(translate("Pack up runabout"),
                    () => context.Enqueue(new PackUpCommand(who, vehicle) { Tick = context.Tick })),
            ];
        }
        catch
        {
            return [];
        }
    }
}
