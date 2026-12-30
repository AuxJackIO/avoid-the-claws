#region

using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Controllers.Content;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("connect_sync", Clients = 2, Description = "All peers connect and see one player actor + controller per peer")]
public class ConnectSyncTest : NetworkTest
{
    public override async Task RunServer(TestContext ctx)
    {
        await WaitForWorldPopulated(ctx);

        for (int i = 0; i < ctx.ClientCount; i++)
        {
            await WaitForActorOfClient(ctx, i);
        }
    }

    public override async Task RunClient(TestContext ctx)
    {
        await WaitForWorldPopulated(ctx);

        IActor? ownActor = await WaitForActorOfClient(ctx, ctx.ClientIndex);
        TestContext.AssertEqual(Core.Network.MyKableConnection, ownActor.AuthorityConnection, "own actor AuthorityConnectionId");

        int localControllers = Core.World.ControllerManager.SpawnedControllers.Count(x => x is PlayerController);
        TestContext.AssertEqual(1, localControllers, "local PlayerController count");
    }

    private async Task WaitForWorldPopulated(TestContext ctx)
    {
        int expected = ctx.ClientCount + 1;
        await ctx.WaitUntil
            (
             () => RuntimeActorCount() == expected && RuntimeControllerCount() == expected,
             $"{expected} spawned actors + controllers"
            );
    }
}