#region

using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Networking.Data;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("client_disconnect", Clients = 2, MinClients = 2, Description = "Last client leaves; server + remaining clients remove its objects")]
public class ClientDisconnectTest : NetworkTest
{
    public override async Task RunServer(TestContext ctx)
    {
        IActor? leaverActor = await WaitForActorOfClient(ctx, ctx.ClientCount - 1);
        await ctx.Barrier("ready");

        await ctx.WaitUntil(() => Core.Network.ConnectedPeersCount == ctx.ClientCount - 1, "leaver to disconnect");
        await ExpectLeaverGone(ctx, leaverActor.KableId);
    }

    public override async Task RunClient(TestContext ctx)
    {
        int     leaverIndex = ctx.ClientCount - 1;
        IActor? leaverActor = await WaitForActorOfClient(ctx, leaverIndex);
        await ctx.Barrier("ready");

        if (ctx.ClientIndex == leaverIndex)
        {
            Core.Network.DisconnectNetwork();
            return;
        }

        await ExpectLeaverGone(ctx, leaverActor.KableId);
    }

    private async Task ExpectLeaverGone(TestContext ctx, KableId leaverActorId)
    {
        await ctx.WaitUntil(() => Core.World.ActorManager.GetActorById(leaverActorId) == null, "leaver's actor removed");

        int expected = ctx.ClientCount;
        await ctx.WaitUntil
            (
             () => RuntimeActorCount() == expected && RuntimeControllerCount() == expected,
             $"{expected} spawned actors + controllers left"
            );
    }
}