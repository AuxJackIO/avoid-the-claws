#region

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Buffs.Content;
using AvoidClaws.Controllers;
using AvoidClaws.Networking.Data;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest
    (
        "map_object_late_join",
        Clients = 2,
        MinClients = 2,
        Description = "Map objects changed before a client joins (destroyed, moved, buffed) arrive in that state for the late client"
    )]
public class MapObjectLateJoinTest : NetworkTest
{
    private const           float   PositionTolerance = 0.25f;
    private static readonly Vector3 TeleportTarget    = new Vector3(-6f, 1.5f, 8f);

    private int LateIndex(TestContext ctx) => ctx.ClientCount - 1;

    public override async Task Setup(TestContext ctx)
    {
        bool isLate = ctx.ClientIndex == LateIndex(ctx);

        if (ctx.IsServer)
            await ctx.HostAndWaitForClients(ctx.ClientCount - 1, NetSyncTestMap);
        else if (!isLate)
            await ctx.JoinServer();

        await ctx.Barrier("early_joined");

        if (ctx.IsServer)
        {
            await ctx.WaitTicks(3);

            IController? mapController = Core.World.MapObjects.Values.OfType<IController>().Single();
            IActor?      mapActor      = Core.World.MapObjects.Values.OfType<IActor>().Single();
            ctx.Share("map_controller", mapController.KableId.RawId.ToString());
            ctx.Share("map_actor",      mapActor.KableId.RawId.ToString());

            Core.World.DestroyObject(mapController.KableId);
            mapActor.TeleportTo(TeleportTarget);

            IBuff? buff = Core.World.SpawnPrefab<IBuff>(Core.Resources.BuffPrefabs.SpeedBuffPrefab);
            mapActor.ApplyBuff(buff, Core.Network.CurrentTick);
        }

        await ctx.Barrier("map_changed");

        if (isLate)
            await ctx.JoinServer();

        await ctx.Barrier("all_joined");
    }

    public override async Task RunServer(TestContext ctx) => await Check(ctx);

    public override async Task RunClient(TestContext ctx) => await Check(ctx);

    private async Task Check(TestContext ctx)
    {
        KableId controllerId = new KableId(uint.Parse(await ctx.WaitForShared("map_controller", TestContext.ServerRole)));
        KableId actorId      = new KableId(uint.Parse(await ctx.WaitForShared("map_actor",      TestContext.ServerRole)));

        await ctx.WaitUntil(() => Core.World.FindGameObjectIncludingQueued(controllerId) == null, "destroyed map controller is gone", 3);

        IActor? mapActor = null;
        await ctx.WaitUntil(() => (mapActor = Core.World.GetGameObject(actorId) as IActor) != null, "map actor exists under the server's KableId", 3);
        await ctx.WaitUntil(() => mapActor!.GetBuffs().OfType<SpeedBuff>().Any(),                   "SpeedBuff on map actor",                      3);

        // Must be the instance that came with the map, not a copy re-spawned from its prefab by a spawn packet
        TestContext.Assert(Core.World.MapObjects.GetValueOrDefault(actorId) == mapActor, "Map actor isn't the map's pre-placed instance");

        await ctx.WaitUntilAtRest(() => mapActor!.GlobalPosition, "map actor");
        await ctx.Barrier("settled");

        // Destroyed map objects are gone everywhere, the rest kept the same ids
        await AssertMapObjectsMatchServer(ctx, "map_objects_after_changes");

        Vector3 position = mapActor!.GlobalPosition;
        TestContext.AssertNear(TeleportTarget with { Y = position.Y }, position, 1f, "Map actor near its teleport target");
        ctx.Share("map_actor_pos", position);
        Vector3 serverPosition = await ctx.WaitForSharedVector3("map_actor_pos", TestContext.ServerRole);
        TestContext.AssertNear(serverPosition, position, PositionTolerance, "Map actor position vs server");
    }
}