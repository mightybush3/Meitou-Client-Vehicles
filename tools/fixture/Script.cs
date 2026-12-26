using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using MeitouVehicles;
using VehicleFramework.Vehicles;

namespace VehiclesFixture;

/// <summary>
/// The scripted scenario, one step per tick on the serial inputs phase: records, one vehicle per template, a timed drive of
/// each, boarding every seat, fitting parts by the player's own commands, boarding and leaving by the player's own orders, seats
/// given as jobs, and the crossbow with and without bolts.
/// </summary>
internal sealed class Script(Action<string> info, Action<string> error) : ITickSystem
{
    private const int DriveTicks = 300, StillTicks = 30, WalkTicks = 400, Pass = WalkTicks + 30, Raiders = 7, Passes = 3;
    private const string IronPlates = "42159-gamedata.base";
    private static readonly string[] Fits = ["stock", "raider", "hauler", "bare"];

    private readonly Dictionary<string, VehicleId> _vehicles = [];
    private readonly List<CharacterId> _crew = [];
    private int _step;
    private bool _failed;
    private Vector3 _from;
    private float _fastest, _turned;
    private VehicleDefinition? _unladen;
    private int _platesBefore, _rounds;
    private int _shots;
    private CharacterId _target;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try
        {
            VehicleSystem vehicles = world.SystemOf<VehicleSystem>() ?? throw new InvalidOperationException("no VehicleSystem");
            Run(world, vehicles, ++_step);
        }
        catch (Exception e)
        {
            _failed = true;
            error($"FAIL script stopped at step {_step}: {e}");
        }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        const int Drives = 100, Each = DriveTicks + StillTicks, After = Drives + 4 * Each, Walks = After + 120, Jobs = Walks + Passes * Pass, Gun = Jobs + Passes * Pass;
        if (step == 3) Records(world);
        else if (step == 5) Spawn(world, vehicles);
        else if (step == 40) Laden(world, vehicles);
        else if (step == 60) Standing(world, vehicles);
        else if (step >= Drives && step < After) DrivePhase(world, vehicles, (step - Drives) / Each, (step - Drives) % Each);
        else if (step == After) Board(world, vehicles);
        else if (step == After + 10) Alight(world, vehicles);
        else if (step >= After + 20 && step < Walks) Fitting(world, vehicles, step - (After + 20));
        else if (step >= Walks && step < Jobs) Ordered(world, vehicles, (step - Walks) / Pass, (step - Walks) % Pass);
        else if (step >= Jobs && step < Gun) Jobbed(world, vehicles, (step - Jobs) / Pass, (step - Jobs) % Pass);
        else if (step >= Gun) Shooting(world, vehicles, step - Gun);
    }

    private void Records(World world)
    {
        var items = world.SystemOf<ProductionSystem>()!.Items;
        Check($"all {RunaboutParts.All.Count} components are items", RunaboutParts.All.All(p => items.Create(p.Id) is { } i
            && i.Width == p.Width && i.Height == p.Height));
    }

    private void Spawn(World world, VehicleSystem vehicles)
    {
        Check($"'{Runabout.Id}' is registered with the framework", vehicles.Definitions.ContainsKey(Runabout.Id));
        CharacterTable table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad) ?? throw new InvalidOperationException("no player squad");
        _crew.AddRange(squad.Members.OrderBy(m => m.Slot).Where(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Inventory: not null, Medical: not { Incapacitated: true } }));
        if (_crew.Count == 0) throw new InvalidOperationException("no free player character");

        table.TryResolveNext(squad.Leader, out int leader);
        Vector3 at = table.Next[leader].Position;
        // Enough people for every seat of the raider.
        string record = Cold(world, _crew[0]).RecordId;
        while (_crew.Count < Raiders)
        {
            CharacterId extra = world.SystemOf<PopulationSystem>()!.SpawnIntoPlayerSquad(world, squad.Id, record, new Vector2(at.X - 20, at.Z));
            if (extra.IsNone) throw new InvalidOperationException("could not spawn a squad member");
            _crew.Add(extra);
        }
        VehicleDefinition registered = vehicles.Definitions[Runabout.Id];
        for (int i = 0; i < Fits.Length; i++)
        {
            var components = registered.Template(Fits[i])!.ToDictionary(c => c.Key, c => c.Value.Id);
            VehicleId id = vehicles.Spawn(world, Runabout.Id, at + new Vector3(80 * (i + 1), 0, 0), 0, components);
            Check($"spawned {Runabout.Id}:{Fits[i]}", !id.IsNone);
            _vehicles[Fits[i]] = id;
        }

        // One more raider as the console's vehicle-spawn makes it, with its template's cargo.
        world.Commands.Enqueue(new SpawnVehicle(Runabout.Id, at + new Vector3(80 * (Fits.Length + 1), 0, 0), 0)
        {
            Components = registered.Template("raider")!.ToDictionary(c => c.Key, c => c.Value.Id),
            Cargo = registered.TemplateCargo("raider"),
            Tick = world.Tick,
        });
    }

    private void Laden(World world, VehicleSystem vehicles)
    {
        // The framework numbers upwards: the next one after those spawned above.
        VehicleSnapshot? v = vehicles.View(world, new VehicleId(_vehicles.Values.Max(id => id.Value) + 1));
        Check($"a raider spawned with its cargo has bolts in its store ({v?.AmmoRounds} rounds)", v is { AmmoRounds: > 0 });
    }

    private void Standing(World world, VehicleSystem vehicles)
    {
        foreach (string fit in Fits)
        {
            VehicleSnapshot v = View(world, vehicles, _vehicles[fit]);
            VehicleDefinition d = v.Definition;
            float up = Vector3.Transform(Vector3.UnitY, v.Rotation).Y;
            float pitch = MathF.Asin(Vector3.Transform(Vector3.UnitZ, v.Rotation).Y) * 180 / MathF.PI;
            float height = v.Position.Y - world.Walkability.GroundHeight(v.Position.X, v.Position.Z, v.Position.Y);
            // Against the slope it stands on, measured between the chassis' own axles.
            float Under(float z)
            {
                Vector3 p = InWorld(v, new Vector3(0, 0, z));
                return world.Walkability.GroundHeight(p.X, p.Z, v.Position.Y);
            }

            float slope = MathF.Atan2(Under(11.5f) - Under(-11), 22.5f) * 180 / MathF.PI;
            Check($"{fit} stands level with its ground: up {up:F2}, nose {pitch:F1} deg on a {slope:F1} deg slope, origin {height:F1} over the ground, {v.Wheels.Length} wheels, "
                + $"{v.Wheels.Count(w => w.Grounded)} down; {d.Mass:F0} kg, {d.Power.Watts:F0} W, top {d.TopSpeed * 0.36f:F0} km/h, "
                + $"{d.Seats.Count} seats, operable={v.Operable}", up > 0.98f && (fit == "bare" || MathF.Abs(pitch - slope) < 3));
        }
    }

    private void DrivePhase(World world, VehicleSystem vehicles, int which, int tick)
    {
        string fit = Fits[which];
        VehicleId id = _vehicles[fit];
        CharacterId driver = _crew[0];
        VehicleSnapshot v = View(world, vehicles, id);
        if (tick == 0)
        {
            Check($"{fit}: the driver takes the seat", vehicles.Seat(world, id, driver, 0));
        }
        else if (tick == 5)
        {
            (_from, _fastest, _turned) = (v.Position, 0, 0);
            // Ahead and to one side, so the wheels have to steer.
            var goal = v.Position + new Vector3(250, 0, 700);
            goal.Y = world.Walkability.TerrainHeight(goal.X, goal.Z);
            world.Commands.Enqueue(new MoveOrder([driver], goal) { Tick = world.Tick });
        }
        else if (tick > 5 && tick < DriveTicks)
        {
            _fastest = MathF.Max(_fastest, MathF.Abs(v.Speed));
            _turned = MathF.Max(_turned, MathF.Abs(v.Steer));
        }
        else if (tick == DriveTicks)
        {
            float moved = Vector2.Distance(new(_from.X, _from.Z), new(v.Position.X, v.Position.Z));
            bool upright = Vector3.Transform(Vector3.UnitY, v.Rotation).Y > 0.9f;
            bool ok = upright && (fit == "bare" ? moved < 10 : moved > 100 && _turned > 0);
            Check($"{fit} {(fit == "bare" ? "stays put" : "drives and steers")}: moved {moved:F0}, fastest {_fastest * 0.36f:F0} km/h, "
                + $"most steer {_turned:F2}, upright={upright}", ok);
            vehicles.DriveTo(id, null);
        }
        else if (tick == DriveTicks + StillTicks - 1)
        {
            vehicles.Unseat(world, driver);
        }
    }

    private void Board(World world, VehicleSystem vehicles)
    {
        VehicleId id = _vehicles["raider"];
        int seats = View(world, vehicles, id).Definition.Seats.Count;
        int taking = Math.Min(seats, _crew.Count);
        // From the back, so that a small squad still fills the module's seats.
        bool all = true;
        for (int i = 0; i < taking; i++) all &= vehicles.Seat(world, id, _crew[i], seats - 1 - i);
        Check($"raider: {taking} of {seats} seats taken from the back (squad of {_crew.Count})", all);
    }

    private void Alight(World world, VehicleSystem vehicles)
    {
        VehicleSnapshot v = View(world, vehicles, _vehicles["raider"]);
        var station = v.Stations.Single();
        Check($"raider: the crossbow's station is worked by the passenger (worked={station.Worked})", station.Worked && station.Operator == v.Riders[1]);
        foreach (CharacterId who in _crew.Where(c => v.Riders.Contains(c)).ToList())
        {
            vehicles.Unseat(world, who);
            Check($"slot {who.Slot} gets out", Cold(world, who).Riding is null);
        }
    }

    private void Fitting(World world, VehicleSystem vehicles, int step)
    {
        VehicleId bare = _vehicles["bare"], stock = _vehicles["stock"];
        switch (step)
        {
            case 0: Fit(world, bare, Runabout.EngineSlot, RunaboutParts.ScrapEngine.Id); break;
            case 3: Fit(world, bare, Runabout.TyreSlot, RunaboutParts.SandTyres.Id); break;
            case 6:
                var v = View(world, vehicles, bare);
                Check($"bare + engine + sand tyres by command: operable={v.Operable}, {v.Wheels.Length} wheels", v.Operable && v.Wheels.Length == 4);
                _unladen = View(world, vehicles, stock).Definition;
                Fit(world, stock, Runabout.ModuleSlot, RunaboutParts.CargoModule.Id);
                break;
            case 20:
                Enqueue(world, new StowVehicleItems(stock, IronPlates, 6) { Tick = world.Tick });
                break;
            case 50:
                v = View(world, vehicles, stock);
                Check($"stock + cargo module by command: {v.Wheels.Length} wheels, {v.Definition.Mass:F0} kg, storage {v.Definition.Inventory?.Count}, "
                    + $"{v.Items} items in it, up {Vector3.Transform(Vector3.UnitY, v.Rotation).Y:F2}",
                    v.Wheels.Length == 6 && v.Definition.Inventory is { Count: 1 } && v.Items > 0 && Vector3.Transform(Vector3.UnitY, v.Rotation).Y > 0.98f);
                _platesBefore = PlatesBeside(world, v);
                _rounds = v.Items;
                Check($"the plates are in the module's grid ({_rounds} stack(s))", _rounds > 0);
                Enqueue(world, new RemoveComponent(stock, Runabout.ModuleSlot) { Character = _crew[0], Tick = world.Tick });
                break;
            case 60:
                v = View(world, vehicles, stock);
                int dropped = PlatesBeside(world, v) - _platesBefore;
                Check($"the module comes off: {v.Wheels.Length} wheels, storage {(v.Definition.Inventory is null ? "gone" : "still there")}, "
                    + $"{v.Items} items aboard, {dropped} of {_rounds} on the ground beside it, {v.Definition.Mass:F0} kg, resistance {v.Definition.Resistance:F3}",
                    v.Wheels.Length == 4 && v.Definition.Boxes.Count == 0 && v.Definition.Inventory is null && v.Items == 0 && dropped == _rounds
                    && v.Definition.Mass == _unladen!.Mass && v.Definition.Resistance == _unladen.Resistance);
                break;
        }
    }

    private static int PlatesBeside(World world, VehicleSnapshot v) => world.GroundItems.All
        .Count(i => i.Item.Record == IronPlates && Flat(i.Position, v.Position) < 40);

    /// <summary>
    /// The player's own orders, as the game gives them: everyone starts some metres behind, ahead of or beside the raider
    /// (one pass each), is ordered to a seat each, walks up, and is later ordered out.
    /// </summary>
    private void Ordered(World world, VehicleSystem vehicles, int pass, int tick)
    {
        VehicleId id = _vehicles["raider"];
        VehicleSnapshot v = View(world, vehicles, id);
        string side = Side(pass);
        if (tick == 0) Scatter(world, v, pass);
        else if (tick == 2)
        {
            for (int i = 0; i < Raiders; i++) Enqueue(world, new BoardOrder([_crew[i]], id) { SeatIndex = i, Tick = world.Tick });
        }
        else if (tick == WalkTicks)
        {
            for (int i = 0; i < Raiders; i++)
            {
                int? seat = Cold(world, _crew[i]).Riding is { } r && r.Vehicle == id ? r.Seat : null;
                Vector3 local = Vector3.Transform(Position(world, _crew[i]) - v.Position, Quaternion.Conjugate(v.Rotation));
                Check($"from {side}: BoardOrder seats character {i} in seat {i} '{v.Definition.Seats[i].Name}' "
                    + $"(got {seat?.ToString() ?? $"none, standing at {local.X:F0}, {local.Z:F0}"})", seat == i);
            }

            Enqueue(world, new LeaveVehicleOrder([.. _crew.Take(Raiders)]) { Tick = world.Tick });
        }
        else if (tick == WalkTicks + 3)
        {
            for (int i = 0; i < Raiders; i++)
            {
                if (v.Definition.Seats[i].Exit is not { } exit) throw new InvalidOperationException("a seat has no exit");
                float off = Flat(Position(world, _crew[i]), InWorld(v, exit));
                Check($"from {side}: LeaveVehicleOrder puts character {i} out by its seat's exit ({off:F1} off)",
                    Cold(world, _crew[i]).Riding is null && off < 6);
            }
        }
    }

    private static string Side(int pass) => pass switch { 0 => "behind", 1 => "ahead", _ => "the side" };

    private void Scatter(World world, VehicleSnapshot v, int pass)
    {
        for (int i = 0; i < Raiders; i++)
        {
            float along = (i - (Raiders - 1) / 2f) * 6;
            Vector3 p = InWorld(v, pass switch { 0 => new(along, 0, -100), 1 => new(along, 0, 80), _ => new(90, 0, along - 20) });
            Place(world, _crew[i], p with { Y = world.Walkability.GroundHeight(p.X, p.Z, v.Position.Y) });
        }
    }

    /// <summary>
    /// The same with each seat given as a job (Shift in the seat picker), for which the framework sends a walker to a middle
    /// seat out to the starboard side.
    /// </summary>
    private void Jobbed(World world, VehicleSystem vehicles, int pass, int tick)
    {
        VehicleId id = _vehicles["raider"];
        VehicleSnapshot v = View(world, vehicles, id);
        if (tick == 0) Scatter(world, v, pass);
        else if (tick == 2)
        {
            for (int i = 0; i < Raiders; i++) Enqueue(world, new SeatJobOrder([_crew[i]], id, i) { Tick = world.Tick });
        }
        else if (tick == WalkTicks)
        {
            for (int i = 0; i < Raiders; i++)
            {
                SeatDefinition place = v.Definition.Seats[i];
                bool seated = Cold(world, _crew[i]).Riding is { } r && r.Vehicle == id && r.Seat == i;
                string what = $"from {Side(pass)}: SeatJobOrder seats character {i} in seat {i} '{place.Name}'";
                Check(what, seated);
                // Or they would walk back to their seats in the next pass.
                Cold(world, _crew[i]).Jobs.Clear();
            }

            Enqueue(world, new LeaveVehicleOrder([.. _crew.Take(Raiders)]) { Tick = world.Tick });
        }
    }

    /// <summary>The passenger shoots at a stranger ahead: nothing without bolts, and one bolt a shot with them.</summary>
    private void Shooting(World world, VehicleSystem vehicles, int step)
    {
        VehicleId id = _vehicles["raider"];
        VehicleSnapshot v = View(world, vehicles, id);
        CharacterId gunner = _crew[1];
        if (step == 0)
        {
            CharacterTable table = world.Characters;
            for (int slot = 0; slot < table.HighWater && _target.IsNone; slot++)
                if (table.Next[slot].Alive && table.Cold(slot) is { IsPlayer: false, Animal: null }) _target = table.IdOf(slot);
            if (_target.IsNone) throw new InvalidOperationException("no stranger to shoot at");
            Check("the gunner takes seat 1", vehicles.Seat(world, id, gunner, 1));
        }

        // Kept in front of the gun, within its reach, and re-ordered as a player would if it lost the order.
        if (step % 150 == 5)
        {
            Vector3 p = InWorld(v, new Vector3(0, 0, 200));
            Place(world, _target, p with { Y = world.Walkability.GroundHeight(p.X, p.Z, v.Position.Y) });
            Enqueue(world, new ShootAtOrder([gunner], _target) { Tick = world.Tick });
        }

        int fired = v.Stations.Single().Shots.Sum();
        if (step == 300)
        {
            Check($"no bolts, no shots: {fired} fired, {v.AmmoRounds} rounds in the store", fired == 0 && v.AmmoRounds == 0);
            Enqueue(world, new StowVehicleItems(id, TurretWeapon.HeavyBolts, 1) { Tick = world.Tick });
        }
        else if (step == 303)
        {
            _rounds = v.AmmoRounds;
            _shots = fired;
            Check($"the ammo store takes the bolts: {v.AmmoRounds} rounds in {v.AmmoItems} item(s)", v.AmmoRounds > 0);
        }
        else if (step == 900)
        {
            int shot = fired - _shots;
            Check($"the crossbow shoots its own bolts: {shot} shot(s), store {_rounds} -> {v.AmmoRounds}",
                shot > 0 && _rounds - v.AmmoRounds == shot);
            info("mv-fixture done");
        }
    }

    /// <summary>The player's own path: the part from a character's inventory into the slot.</summary>
    private void Fit(World world, VehicleId vehicle, string slot, string part)
    {
        ItemInstance item = world.SystemOf<ProductionSystem>()!.Items.Create(part) ?? throw new InvalidOperationException("no item " + part);
        CharacterId who = _crew.FirstOrDefault(c => Cold(world, c).Inventory!.Add(item), CharacterId.None);
        if (who.IsNone) throw new InvalidOperationException("no one has room for " + part);
        world.Commands.Enqueue(new InstallComponent(vehicle, slot) { Character = who, Item = part, Tick = world.Tick });
    }

    private void Check(string what, bool ok) => info($"{(ok ? "PASS" : "FAIL")} {what}");

    private static Vector3 InWorld(VehicleSnapshot v, Vector3 local) => v.Position + Vector3.Transform(local, v.Rotation);

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static Vector3 Position(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Next[slot].Position : throw new InvalidOperationException("character gone");

    private static void Place(World world, CharacterId id, Vector3 at)
    {
        CharacterTable table = world.Characters;
        if (!table.TryResolveNext(id, out int slot)) throw new InvalidOperationException("character gone");
        table.Place(slot, at, table.Next[slot].Yaw, (CharacterTask)table.Next[slot].Task);
    }

    private static void Enqueue(World world, SimCommand command) => world.Commands.Enqueue(command);

    private static CharacterCold Cold(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Cold(slot)! : throw new InvalidOperationException("character gone");

    private static VehicleSnapshot View(World world, VehicleSystem vehicles, VehicleId vehicle) =>
        vehicles.View(world, vehicle) ?? throw new InvalidOperationException("the vehicle is gone");
}
