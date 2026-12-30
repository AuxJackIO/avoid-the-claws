#region

using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;

#endregion

namespace AvoidClaws.Testing;

/// <summary>
///     A test executed simultaneously by one headless server process and N headless client processes. Every process runs <see cref="Setup" />, then <see cref="RunServer" /> or
///     <see cref="RunClient" />. Cross-process coordination goes through <see cref="TestContext.Barrier" /> and <see cref="TestContext.Share" />. Throw (or use the TestContext
///     asserts) to fail.
/// </summary>
public abstract class NetworkTest
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    /// <summary> Default: server hosts and waits for every client, clients connect and finish initial sync, then all roles meet at a barrier. </summary>
    /// <summary> Map the server hosts in the default <see cref="Setup" />, null for the dev map </summary>
    protected virtual string? MapPath => null;

    public virtual async Task Setup(TestContext ctx)
    {
        if (ctx.IsServer)
            await ctx.HostAndWaitForClients(mapPath: MapPath);
        else
            await ctx.JoinServer();

        await ctx.Barrier("__setup");
    }

    public virtual Task RunServer(TestContext ctx) => Task.CompletedTask;

    public virtual Task RunClient(TestContext ctx) => Task.CompletedTask;

    public const string NetSyncTestMap = "res://maps/tests/net_sync_test_map.tscn";

    /// <summary> All map objects (ids + types) as one comparable string </summary>
    protected string DescribeMapObjects()
    {
        return string.Join(",", Core.World.MapObjects.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value.GetType().Name}"));
    }

    /// <summary> Asserts this peer's map object ids equal the server's </summary>
    protected async Task AssertMapObjectsMatchServer(TestContext ctx, string key)
    {
        string mine = DescribeMapObjects();
        ctx.Share(key, mine);
        string server = await ctx.WaitForShared(key, TestContext.ServerRole);
        TestContext.Assert(mine == server, $"Map object ids differ from server.\n  here:   {mine}\n  server: {server}");
    }

    /// <summary> Actors spawned at runtime (e.g. players), excludes map-placed ones </summary>
    protected int RuntimeActorCount()
    {
        return Core.World.ActorManager.SpawnedActors.Count(x => x.IsRuntimeSpawned);
    }

    /// <summary> Controllers spawned at runtime, excludes map-placed ones </summary>
    protected int RuntimeControllerCount()
    {
        return Core.World.ControllerManager.SpawnedControllers.Count(x => x.IsRuntimeSpawned);
    }

    protected IActor? ActorOwnedBy(KableConnectionId connectionId)
    {
        return Core.World.ActorManager.SpawnedActors.FirstOrDefault(x => x.AuthorityConnection.ConnectionId == connectionId);
    }

    /// <summary>
    ///     Actor owned by the given client process, as seen by this process. The server resolves it by authority and shares its KableId, so lookup doesn't depend on client-side authority
    ///     replication.
    /// </summary>
    protected async Task<IActor> WaitForActorOfClient(TestContext ctx, int clientIndex)
    {
        IActor? actor = null;
        string  key   = $"__actor{clientIndex}";

        if (ctx.IsServer)
        {
            KableConnectionId connectionId = await ctx.GetClientConnectionId(clientIndex);
            await ctx.WaitUntil(() => (actor = ActorOwnedBy(connectionId)) != null, $"actor of client{clientIndex} exists");
            ctx.Share(key, actor!.KableId.RawId.ToString());
            return actor!;
        }

        uint actorId = uint.Parse(await ctx.WaitForShared(key, TestContext.ServerRole));
        await ctx.WaitUntil(() => (actor = Core.World.ActorManager.GetActorById(actorId)) != null, $"actor of client{clientIndex} ({actorId}) exists");
        return actor!;
    }
}