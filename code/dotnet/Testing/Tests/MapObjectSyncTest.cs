#region

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Controllers;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("map_object_sync", Clients = 2, Description = "Objects placed in the map get the same KableIds on every peer and sync like spawned ones")]
public class MapObjectSyncTest : NetworkTest
{
    private const float PositionTolerance = 0.25f;

    protected override string? MapPath => NetSyncTestMap;

    public override async Task RunServer(TestContext ctx) => await Run(ctx);

    public override async Task RunClient(TestContext ctx) => await Run(ctx);

    private async Task Run(TestContext ctx)
    {
        await ctx.WaitTicks(3);

        List<IActor>? mapActors = Core.World.MapObjects.Values.OfType<IActor>().ToList();
        TestContext.AssertEqual(1, mapActors.Count,                                            "map-placed actors");
        TestContext.AssertEqual(1, Core.World.MapObjects.Values.OfType<IController>().Count(), "map-placed controllers");
        IActor mapActor = mapActors[0];

        await AssertMapObjectsMatchServer(ctx, "map_objects");

        // Spawn packets for it must not create a second copy
        int expectedActors = ctx.ClientCount + 1 + 1;
        await ctx.WaitUntil(() => Core.World.ActorManager.SpawnedActors.Count == expectedActors, $"{expectedActors} actors (players + map actor)");
        TestContext.Assert(Core.World.GetGameObject(mapActor.KableId) == mapActor, "Map actor isn't registered under its KableId");

        // Its state syncs like any spawned actor's: same resting position everywhere
        await ctx.WaitUntilAtRest(() => mapActor.GlobalPosition, "map actor");
        await ctx.Barrier("settled");

        Vector3 position = mapActor.GlobalPosition;
        ctx.Share("map_actor_pos", position);
        Vector3 serverPosition = await ctx.WaitForSharedVector3("map_actor_pos", TestContext.ServerRole);
        TestContext.AssertNear(serverPosition, position, PositionTolerance, "Map actor position vs server");
    }
}