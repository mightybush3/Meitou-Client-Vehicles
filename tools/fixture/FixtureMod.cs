using Meitou.Modding;
using Meitou.Simulation;

namespace VehiclesFixture;

public sealed class FixtureMod : IMod
{
    public void Initialize(ModContext context)
    {
        // mod-check builds several worlds: each gets scripts of its own.
        context.AddSystem("mv-fixture", _ => new Scripts(context), SystemAnchor.End);
    }

    /// <summary>The two scenarios of one world, one after the other: they share its crew.</summary>
    private sealed class Scripts : ITickSystem
    {
        private readonly Script _vehicles;
        private readonly AcquisitionScript _acquisition;

        public Scripts(ModContext context)
        {
            _acquisition = new AcquisitionScript(context.Log, context.LogError);
            _vehicles = new Script(message =>
            {
                context.Log(message);
                if (message == "mv-fixture done") _acquisition.CrewIsFree();
            }, context.LogError);
        }

        public void Inputs(World world, IReadOnlyList<SimCommand> commands)
        {
            _vehicles.Inputs(world, commands);
            _acquisition.Inputs(world, commands);
        }
    }
}
