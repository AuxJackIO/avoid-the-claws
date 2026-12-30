#region

using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Buffs.Content;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("buff_replication", Clients = 2, TimeoutSeconds = 40, Description = "Server applies a SpeedBuff to client0's actor; all peers see it applied and expire")]
public class BuffReplicationTest : NetworkTest
{
    public override async Task RunServer(TestContext ctx)
    {
        IActor? target = await WaitForActorOfClient(ctx, 0);
        await ctx.Barrier("ready");

        IBuff? buff = Core.World.SpawnPrefab<IBuff>(Core.Resources.GetPrefabByPath(TestPrefabResources.SpeedBuffPrefabResourcePath));
        target.ApplyBuff(buff, Core.Network.CurrentTick);

        await ExpectBuffLifecycle(ctx, target);
    }

    public override async Task RunClient(TestContext ctx)
    {
        IActor? target = await WaitForActorOfClient(ctx, 0);
        await ctx.Barrier("ready");

        await ExpectBuffLifecycle(ctx, target);
    }

    private static async Task ExpectBuffLifecycle(TestContext ctx, IActor target)
    {
        await ctx.WaitUntil(() => target.GetBuffs().OfType<SpeedBuff>().Any(), "SpeedBuff applied to client0 actor");
        await ctx.WaitUntil(() => !target.GetBuffs().OfType<SpeedBuff>().Any(), "SpeedBuff expired on client0 actor", 15);
    }
}