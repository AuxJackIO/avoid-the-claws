using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Buffs.Content;

namespace AvoidClaws.code.dotnet.Testing.Tests;

[NetworkTest("late_join", Clients = 2, MinClients = 2, Description = "Last client joins after a buff was applied; it receives the existing world + buff")]
public class LateJoinTest : NetworkTest
{
    private int LateIndex(TestContext ctx) => ctx.ClientCount - 1;

    public override async Task Setup(TestContext ctx)
    {
        bool isLate = ctx.ClientIndex == LateIndex(ctx);

        if (ctx.IsServer)
        {
            await ctx.HostAndWaitForClients(ctx.ClientCount - 1);
        }
        else if (!isLate)
        {
            await ctx.JoinServer();
        }

        await ctx.Barrier("early_joined");

        if (ctx.IsServer)
        {
            var target = await WaitForActorOfClient(ctx, 0);
            var buff = Core.World.SpawnPrefab<IBuff>(Core.Resources.BuffPrefabs.SpeedBuffPrefab);
            target.ApplyBuff(buff, Core.Network.CurrentTick);
        }

        await ctx.Barrier("buff_applied");

        if (isLate)
            await ctx.JoinServer();

        await ctx.Barrier("all_joined");
    }

    public override async Task RunServer(TestContext ctx) => await Check(ctx);

    public override async Task RunClient(TestContext ctx) => await Check(ctx);

    private async Task Check(TestContext ctx)
    {
        int expected = ctx.ClientCount + 1;
        await ctx.WaitUntil(() => Core.World.Actors.SpawnedActors.Count == expected, $"{expected} actors");

        var target = await WaitForActorOfClient(ctx, 0);
        await ctx.WaitUntil(() => target.GetBuffs().OfType<SpeedBuff>().Any(), "SpeedBuff present on client0 actor", 3);
    }
}
