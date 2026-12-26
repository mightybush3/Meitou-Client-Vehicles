using Meitou.Modding;
using Meitou.Simulation;

namespace VehiclesFixture;

public sealed class FixtureMod : IMod
{
    public void Initialize(ModContext context) =>
        // mod-check builds several worlds: each gets a script of its own.
        context.AddSystem("mv-fixture", _ => new Script(context.Log, context.LogError), SystemAnchor.End);
}
