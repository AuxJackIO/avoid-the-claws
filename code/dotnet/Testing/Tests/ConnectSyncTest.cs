using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.code.dotnet.Controllers.Content;

namespace AvoidClaws.code.dotnet.Testing.Tests;

[NetworkTest("connect_sync", Clients = 2, Description = "All peers connect and see one player actor + controller per peer")]
public class ConnectSyncTest : NetworkTest
{
    public override async Task RunServer(TestContext ctx)
    {
        await WaitForWorldPopulated(ctx);

        for (int i = 0; i < ctx.ClientCount; i++)
            await WaitForActorOfClient(ctx, i);
    }

    public override async Task RunClient(TestContext ctx)
    {
        await WaitForWorldPopulated(ctx);

        var ownActor = await WaitForActorOfClient(ctx, ctx.ClientIndex);
        TestContext.AssertEqual(Core.Network.MyConnectionId, ownActor.AuthorityConnectionId, "own actor AuthorityConnectionId");

        int localControllers = Core.World.Controllers.SpawnedControllers.Count(x => x is PlayerController);
        TestContext.AssertEqual(1, localControllers, "local PlayerController count");
    }

    private async Task WaitForWorldPopulated(TestContext ctx)
    {
        int expected = ctx.ClientCount + 1;
        await ctx.WaitUntil
        (
            () => Core.World.Actors.SpawnedActors.Count == expected && Core.World.Controllers.SpawnedControllers.Count == expected,
            $"{expected} actors + controllers (have {Core.World.Actors.SpawnedActors.Count} + {Core.World.Controllers.SpawnedControllers.Count})"
        );
    }
}
