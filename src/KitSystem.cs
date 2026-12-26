using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Production;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouVehicles;

/// <summary>Player order: this character turns a chassis kit it carries into a bare runabout beside itself.</summary>
public sealed record AssembleKitCommand(CharacterId Who) : SimCommand;

/// <summary>
/// Player order: the first of these characters that can turns an empty runabout beside it back into its chassis kit and parts.
/// </summary>
public sealed record PackUpCommand(IReadOnlyList<CharacterId> Who, VehicleId Vehicle) : SimCommand;

/// <summary>
/// The one place the system and the menu meet: which player characters carry a chassis kit, and which vehicles are runabouts.
/// The framework also tells it when a vehicle comes or goes, so that the system looks the vehicles over only then.
/// </summary>
internal sealed class KitView : IVehicleListener
{
    public volatile FrozenSet<CharacterId> Holders = FrozenSet<CharacterId>.Empty;
    public volatile FrozenSet<VehicleId> Runabouts = FrozenSet<VehicleId>.Empty;

    /// <summary>Raised by one for every vehicle spawned or removed, in any world. Only says when to look again.</summary>
    public int Changes { get; private set; }

    void IVehicleListener.Spawned(World world, VehicleSystem vehicles, VehicleId vehicle) => Changes++;

    void IVehicleListener.Removed(World world, VehicleSystem vehicles, VehicleId vehicle) => Changes++;
}

/// <summary>
/// Kit assembly and packing up, on the serial phases. Nothing it keeps changes the simulation (nothing to save or hash): who
/// carries a kit and which vehicles stand are read from the world each time.
/// </summary>
internal sealed class KitSystem(KitView shared, Action<string> logError) : ITickSystem
{
    /// <summary>Clear space between the character and the new vehicle's body.</summary>
    private const float Gap = 6;

    /// <summary>How far the runabout reaches from its origin on the ground, whichever way it stands.</summary>
    private static readonly float RunaboutRadius = Runabout.Definition().Radius;

    private bool _faulted;

    /// <summary>Who has had a kit order carried out this tick: a second one, sent by a double click, is dropped.</summary>
    private readonly HashSet<CharacterId> _served = [];

    /// <summary>The vehicle numbers found so far, and the highest one looked at (see <see cref="Standing"/>).</summary>
    private readonly List<VehicleId> _found = [];
    private int _looked;

    /// <summary>Scratch for <see cref="Publish"/>, so that an unchanged tick publishes nothing new.</summary>
    private readonly HashSet<CharacterId> _holders = [];

    /// <summary>
    /// <see cref="KitView.Changes"/> and the vehicle count when the runabouts were last looked for. The count covers vehicles read
    /// from a save, which the framework does not announce.
    /// </summary>
    private (int Changes, int Count) _scanned = (-1, -1);

    public void Inputs(World world, IReadOnlyList<SimCommand> commands) => Guarded(() =>
    {
        _served.Clear();
        foreach (SimCommand command in commands)
        {
            if (command is AssembleKitCommand assemble) Assemble(world, assemble);
            else if (command is PackUpCommand pack) PackUp(world, pack);
        }
    });

    public void SlowWorld(World world) => Guarded(() => Publish(world));

    private void Guarded(Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            if (!_faulted) logError($"kit step failed (logged once): {e}");
            _faulted = true;
        }
    }

    private void Assemble(World world, AssembleKitCommand command)
    {
        CharacterTable table = world.Characters;
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        if (!table.TryResolveNext(command.Who, out int slot) || table.Cold(slot) is not { } cold) return;
        if (!_served.Add(command.Who)) return;

        ItemInstance? item = cold.Inventory?.Searched(carriedBags: true).FirstOrDefault(i => i.Record == Acquisition.Kit.Id);
        string? refusal = Unable(table, slot, cold) ?? (item is null ? "they carry no kit" : null);
        if (refusal is not null)
        {
            Refuse(world, cold, refusal);
            return;
        }

        // Spawned first and consumed only on success, in one serial step: a failure leaves the kit where it was. The empty
        // map is a bare chassis: no engine, no tyres.
        float yaw = table.Next[slot].Yaw;
        VehicleId id = Spot(world, vehicles, table.Next[slot].Position, yaw) is { } at
            ? vehicles.Spawn(world, Acquisition.Kit.Vehicle, at, yaw, new Dictionary<string, string>())
            : VehicleId.None;
        if (id.IsNone)
        {
            Refuse(world, cold, "no room here");
            return;
        }

        // No kit taken, no vehicle.
        if (!cold.Inventory!.RemoveOne(item!))
        {
            vehicles.Remove(world, id);
            Refuse(world, cold, "the kit could not be used up");
        }
    }

    // The framework's own "on its feet" rule (VF 0.5.1 VehicleHorns.OnItsFeet, VehicleHorns.cs:169-171): not seated, aboard another
    // mod's carrier, in a bed or cage, or carried; and no mod hold except the framework's horn pause, which holds a walker for a moment.
    private static readonly CarrierId HornPause = CarrierId.Of(VehicleFrameworkMod.Id + ".pause", 0);

    private static string? Unable(CharacterTable table, int slot, CharacterCold cold) =>
        !cold.IsPlayer || cold.Animal is not null || cold.Inventory is null || !table.Next[slot].Alive
            || cold.Medical is { Incapacitated: true } ? "that character cannot do it" :
        cold is not { Riding: null, Aboard: null, InSomething: HeldState.None } || !cold.CarriedBy.IsNone
            || (cold.ModHold is not null && cold.ModHold.By != HornPause) ? "they must be on their own feet" : null;

    private static void Refuse(World world, CharacterCold cold, string reason, string doing = "assemble") =>
        world.PostAbout(cold, $"Can't {doing} the runabout: {reason}.");

    /// <summary>
    /// The reverse of <see cref="Assemble"/>. The vehicle goes first, in the same serial step as its items are handed over, so a
    /// second order for it finds nothing and nothing can be got twice. What does not fit the character lies at its feet.
    /// </summary>
    private void PackUp(World world, PackUpCommand command)
    {
        CharacterTable table = world.Characters;
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        // Already packed up, or gone some other way: nothing to say.
        if (vehicles.View(world, command.Vehicle) is not { } view || view.Definition.Id != Runabout.Id) return;

        CharacterCold? first = null;
        string? firstReason = null;
        foreach (CharacterId who in command.Who)
        {
            if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { IsPlayer: true } cold) continue;

            string? unable = Unable(table, slot, cold);
            if (unable is null && Unfit(view) is { } reason)
            {
                // The vehicle's own state first: a wreck has no components view, so the reach test would wrongly say "too far".
                if (!_served.Add(who)) return;
                Refuse(world, cold, reason, "pack up");
                return;
            }
            unable ??= vehicles.Reaches(world, slot, view.ComponentsKey) ? null : "they are too far from it";
            if (unable is not null)
            {
                (first, firstReason) = (first ?? cold, firstReason ?? unable);
                continue;
            }

            if (!_served.Add(who)) return;
            Pack(world, vehicles, view, cold, table.Next[slot].Position, table.Next[slot].Yaw);
            return;
        }

        if (first is not null) Refuse(world, first, firstReason!, "pack up");
    }

    /// <summary>
    /// Why the vehicle itself may not be packed up, or null. Removing it destroys whatever is in it, so it must be empty; and a
    /// new one is whole, so a damaged one would be repaired for nothing.
    /// </summary>
    private static string? Unfit(VehicleSnapshot view) =>
        view.Destroyed ? "it is wrecked" :
        MathF.Abs(view.Speed) > 5 ? "it is still moving" :   // 5 units/s = VF's 0.5 m/s exit speed
        view.Riders.Any(r => !r.IsNone) || view.Aboard.Length > 0 ? "somebody is in it" :
        view.Items > 0 || view.AmmoItems > 0 ? "there are still items in it" :
        view.Broken || view.Health < 1 ? "it must be repaired first" : null;

    private static void Pack(World world, VehicleSystem vehicles, VehicleSnapshot view, CharacterCold cold, Vector3 feet, float yaw)
    {
        ItemFactory factory = world.SystemOf<ProductionSystem>()!.Items;
        ItemInstance? kit = factory.Create(Acquisition.Kit.Id);
        // The installed items themselves, so that whatever an item carries (a tank's fuel) goes with it.
        List<ItemInstance> parts = [.. vehicles.Container(world, view.ComponentsKey)?.Contents?.Items ?? []];
        if (kit is null || parts.Count != view.Definition.Installed.Count)
        {
            Refuse(world, cold, "its parts cannot be taken out", "pack up");
            return;
        }

        vehicles.Remove(world, view.Id);
        foreach (ItemInstance item in parts.Prepend(kit))
            if (!cold.Inventory!.Add(item))
                world.GroundItems.Place(item, feet, yaw, null, -1);
    }

    /// <summary>
    /// Walkable ground right, left, behind or in front of the character, clear of every vehicle: one spawned inside another is
    /// thrown over.
    /// </summary>
    private Vector3? Spot(World world, VehicleSystem vehicles, Vector3 from, float yaw)
    {
        List<(Vector2 At, float Radius)> others =
            [.. Standing(world, vehicles).Select(v => (new Vector2(v.Position.X, v.Position.Z), v.Definition.Radius))];
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

        for (int ring = 1; ring <= 3; ring++)
            foreach (Vector3 side in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitZ])
            {
                Vector3 p = from + Vector3.Transform(side * ((RunaboutRadius + Gap) * ring), turn);
                Vector2 flat = new(p.X, p.Z);
                if (world.Walkability.IsWalkable(p.X, p.Z, from.Y)
                    && others.All(o => Vector2.Distance(flat, o.At) >= RunaboutRadius + o.Radius))
                    return p with { Y = world.Walkability.GroundHeight(p.X, p.Z, from.Y) };
            }

        return null;
    }

    /// <summary>
    /// Every vehicle there is. The framework lists none publicly, but counts them and numbers them upwards without reusing a
    /// number. So the numbers found are kept, and the search goes on from the last one looked at until all the framework counts
    /// are there.
    /// </summary>
    private List<VehicleSnapshot> Standing(World world, VehicleSystem vehicles)
    {
        // Only so that a miscount could never hang the game.
        const int MostAtOnce = 1_000_000;
        var found = new List<VehicleSnapshot>();

        _found.RemoveAll(id =>
        {
            if (vehicles.View(world, id) is not { } view) return true;
            found.Add(view);
            return false;
        });

        for (int tries = 0; found.Count < vehicles.Count && tries < MostAtOnce; tries++)
        {
            var id = new VehicleId(++_looked);
            if (vehicles.View(world, id) is not { } view) continue;
            _found.Add(id);
            found.Add(view);
        }

        return found;
    }

    private void Publish(World world)
    {
        CharacterTable table = world.Characters;
        _holders.Clear();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Inventory: { } inventory }) continue;
            if (inventory.Searched(carriedBags: true).Any(i => i.Record == Acquisition.Kit.Id)) _holders.Add(table.IdOf(slot));
        }

        if (!shared.Holders.SetEquals(_holders)) shared.Holders = _holders.ToFrozenSet();

        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        // A vehicle's definition never changes, so the set only does when one comes or goes. Looking costs a search per vehicle
        // and a snapshot each, too much for every tick.
        (int Changes, int Count) now = (shared.Changes, vehicles.Count);
        if (now == _scanned) return;
        FrozenSet<VehicleId> runabouts =
            Standing(world, vehicles).Where(v => v.Definition.Id == Runabout.Id).Select(v => v.Id).ToFrozenSet();
        if (!shared.Runabouts.SetEquals(runabouts)) shared.Runabouts = runabouts;
        _scanned = now;
    }
}
