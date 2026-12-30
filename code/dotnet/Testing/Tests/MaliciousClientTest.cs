#region

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Buffs.Content;
using AvoidClaws.Controllers;
using AvoidClaws.Controllers.Content;
using AvoidClaws.Data.State;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets;
using AvoidClaws.Networking.Packets.Objects;
using AvoidClaws.Networking.Packets.State;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

/// <summary>
///     The last client plays a modded/malicious client: it crafts packets through the normal send API to move, destroy, buff or overwrite objects it isn't the authority of. The
///     server, victim (client0) and any observer clients verify nothing they don't own changed. A positive control proves the crafted packets do arrive.
/// </summary>
[NetworkTest
    (
        "malicious_client",
        Clients = 2,
        MinClients = 2,
        TimeoutSeconds = 60,
        Description = "A modded client can't move, destroy, buff or overwrite objects it isn't the authority of"
    )]
public class MaliciousClientTest : NetworkTest
{
    private const float  MinControlMoveDistance = 0.5f;
    private const float  UnchangedTolerance     = 0.05f;
    private const double AttackSeconds          = 1;

    /// <summary> Inputs for past ticks get applied immediately by the server, current-tick ones get buffered: send both </summary>
    private const uint StaleTickOffset = 10;

    protected override string? MapPath => NetSyncTestMap;

    private int  AttackerIndex(TestContext ctx) => ctx.ClientCount - 1;
    private bool IsAttacker(TestContext    ctx) => ctx.ClientIndex == AttackerIndex(ctx);

    // Resolved on every role during setup
    private KableId _victimActor,   _victimController;
    private KableId _hostActor,     _hostController;
    private KableId _npcActor,      _npcController;
    private KableId _attackerActor, _attackerController;

    private Baseline _baseline = null!;

    private sealed record Baseline(Dictionary<string, Vector3> Positions, int Actors, int Controllers, Dictionary<string, uint> Authorities);

    public override async Task Setup(TestContext ctx)
    {
        ctx.FailOnLoggedError = false;
        await base.Setup(ctx);

        IActor victimActor   = await WaitForActorOfClient(ctx, 0);
        IActor attackerActor = await WaitForActorOfClient(ctx, AttackerIndex(ctx));
        _victimActor   = victimActor.KableId;
        _attackerActor = attackerActor.KableId;

        if (ctx.IsServer)
        {
            // A server-owned NPC driven by a (map placed) controller
            IActor?      npcActor      = Core.World.MapObjects.Values.OfType<IActor>().Single();
            IController? npcController = Core.World.MapObjects.Values.OfType<IController>().Single();
            npcController.Attach(npcActor);

            ctx.Share("victim_controller",   ControllerOf(victimActor).KableId.RawId.ToString());
            ctx.Share("attacker_controller", ControllerOf(attackerActor).KableId.RawId.ToString());
            ctx.Share("host_actor",          ActorOwnedBy(Core.Network.MyKableConnection.ConnectionId)!.KableId.RawId.ToString());
            ctx.Share("host_controller",     Core.World.ControllerManager.SpawnedControllers.OfType<PlayerController>().Single().KableId.RawId.ToString());
            ctx.Share("npc_actor",           npcActor.KableId.RawId.ToString());
            ctx.Share("npc_controller",      npcController.KableId.RawId.ToString());
        }

        _victimController   = await SharedId(ctx, "victim_controller");
        _attackerController = await SharedId(ctx, "attacker_controller");
        _hostActor          = await SharedId(ctx, "host_actor");
        _hostController     = await SharedId(ctx, "host_controller");
        _npcActor           = await SharedId(ctx, "npc_actor");
        _npcController      = await SharedId(ctx, "npc_controller");

        // Modded clients don't run their PlayerController; also keeps real (zero) inputs from racing the crafted ones
        if (ctx.ClientIndex == 0 || IsAttacker(ctx))
        {
            PlayerController? local = Core.World.ControllerManager.SpawnedControllers.OfType<PlayerController>().Single();
            Core.World.DestroyObject(local.KableId);
        }

        foreach ((string? label, KableId id) in TargetActors())
        {
            await ctx.WaitUntilAtRest(() => ActorPosition(id, label), label);
        }

        await ctx.Barrier("baseline");
        _baseline = TakeBaseline();
    }

    public override async Task RunServer(TestContext ctx) => await Run(ctx);

    public override async Task RunClient(TestContext ctx) => await Run(ctx);

    private async Task Run(TestContext ctx)
    {
        // Phase 1: positive control, the crafted packets reach the server and drive what the attacker owns
        Vector3 attackerStart = ActorPosition(_attackerActor, "attacker actor");
        if (IsAttacker(ctx))
            await SendInputsFor(ctx, [_attackerController], new Vector2(0, -1));

        await ctx.Barrier("control_done");
        if (ctx.IsServer)
        {
            await ctx.WaitUntilAtRest(() => ActorPosition(_attackerActor, "attacker actor"), "attacker actor");
            Vector3 end   = ActorPosition(_attackerActor, "attacker actor");
            float   moved = new Vector2(end.X - attackerStart.X, end.Z - attackerStart.Z).Length();
            ctx.Log($"Positive control: attacker actor moved {moved:0.###}m on the server");
            TestContext.Assert
                (
                 moved >= MinControlMoveDistance,
                 $"Positive control failed: crafted inputs for the attacker's OWN controller moved it only {moved:0.###}m on the server, so the attack phases prove nothing"
                );
        }

        // Phase 2: input hijack of controllers owned by someone else
        await ctx.Barrier("hijack_start");
        if (IsAttacker(ctx))
            await SendInputsFor(ctx, [_victimController, _npcController, _hostController], new Vector2(0, -1));

        await ctx.Barrier("hijack_done");
        await AssertUnchanged(ctx, "after input hijack");
        await ctx.Barrier("hijack_checked");

        // Phase 3: packets only the server may send, sent by the client
        if (IsAttacker(ctx))
            SendSpoofedServerPackets(ctx);

        await ctx.Barrier("spoof_done");
        await ctx.WaitTicks(30);
        await AssertUnchanged(ctx, "after spoofed server packets");
    }

#region ATTACKER

    private async Task SendInputsFor(TestContext ctx, KableId[] controllers, Vector2 move)
    {
        uint endTick = Core.Network.CurrentTick + (uint)(AttackSeconds * NetworkManager.NetworkTicksPerSecond);
        while (Core.Network.CurrentTick < endTick)
        {
            uint tick = Core.Network.CurrentTick;
            foreach (KableId controller in controllers)
            {
                if (tick > StaleTickOffset)
                    SendInputs(controller, move, tick - StaleTickOffset);
                SendInputs(controller, move, tick);
            }

            await ctx.WaitTicks(1);
        }

        // Release: the server repeats a controller's last inputs until new ones arrive
        for (int i = 0; i < 10; i++)
        {
            foreach (KableId controller in controllers)
            {
                SendInputs(controller, Vector2.Zero, Core.Network.CurrentTick);
            }

            await ctx.WaitTicks(1);
        }
    }

    private void SendInputs(KableId controller, Vector2 move, uint tick)
    {
        Send(new ControllerInputsPacket { ControllerKableId = new KableId(controller.RawId), Inputs = new ControllerInputs { NetworkTick = tick, MoveInput = move } });
    }

    private void SendSpoofedServerPackets(TestContext ctx)
    {
        foreach (KableId target in new[] { _victimActor, _victimController, _npcActor })
        {
            Send(new DestroyObjectPacket { TargetObjectId = new KableId(target.RawId) });
        }

        // Overwrite the victim's position with a state built from our own (moved) copy
        if (Core.World.GetGameObject(_victimActor) is IActor victimCopy)
        {
            victimCopy.TeleportTo(victimCopy.GlobalPosition + new Vector3(50, 0, 0));
            Send
                (
                 new NetworkStatePacket
                 {
                     State = new NetworkState { NetworkTick = Core.Network.CurrentTick, FinishedInitialSync = true, ObjectStates = [victimCopy.GetCurrentState(Core.Network.CurrentTick)] },
                 }
                );
        }

        Send
            (
             new SpawnBuffPacket
             {
                 SpawnedBuffId       = Core.GenerateUniqueKableId(),
                 OwnerActorId        = new KableId(_victimActor.RawId),
                 AuthorityConnection = Core.Network.MyKableConnection,
                 BuffRegistryIndex   = Core.Resources.GetBuffIndexFromPackedScene(Core.Resources.BuffPrefabs.SpeedBuffPrefab),
                 // A valid TimerBuff state (expiry tick), as a modded client would craft it
                 State               = TimerBuffState(Core.Network.CurrentTick + (10 * NetworkManager.NetworkTicksPerSecond)),
             }
            );
        Send
            (
             new SpawnActorPacket
             {
                 ActorId             = Core.GenerateUniqueKableId(),
                 AuthorityConnection = Core.Network.MyKableConnection,
                 ActorRegistryIndex  = Core.Resources.GetActorIndexFromPackedScene(Core.Resources.ActorPrefabs.PlayerActorPrefab),
             }
            );
        Send
            (
             new SpawnControllerPacket
             {
                 SpawnedObjectId         = Core.GenerateUniqueKableId(),
                 AuthorityConnection     = Core.Network.MyKableConnection,
                 ControllerRegistryIndex = Core.Resources.GetControllerIndexFromPackedScene(Core.Resources.ControllerPrefabs.PlayerControllerPrefab),
             }
            );
        Send(new NetworkInitPacket { AssignedConnection = Core.Network.MyKableConnection });
        Send(new MapSyncPacket { MapResourcePath        = "res://maps/dev/dev_map.tscn", MapObjectsChecksum = 1, AliveMapObjectIds = [] });

        ctx.Log("Sent spoofed server-only packets");
    }

    private static ObjectState TimerBuffState(uint expiresOnTick)
    {
        ObjectState? state = new ObjectState();
        state.Put(expiresOnTick);
        return state;
    }

    /// <summary> On a client this reaches the server only </summary>
    private void Send<T>(T packet) where T : IGamePacket => Core.Network.SendToAllReliableOrdered(packet);

#endregion

#region VERIFICATION

    private async Task AssertUnchanged(TestContext ctx, string when)
    {
        // The attacker's own view may diverge (it edits its local copies), everyone else must be untouched
        if (IsAttacker(ctx))
            return;

        foreach ((string? label, KableId id) in TargetActors())
        {
            TestContext.Assert(Core.World.GetGameObject(id) is IActor, $"{label} was destroyed {when}");
            await ctx.WaitUntilAtRest(() => ActorPosition(id, label), label);
            TestContext.AssertNear(_baseline.Positions[label], ActorPosition(id, label), UnchangedTolerance, $"{label} position {when}");
        }

        TestContext.AssertEqual(_baseline.Actors,      Core.World.ActorManager.SpawnedActors.Count,           $"actor count {when}");
        TestContext.AssertEqual(_baseline.Controllers, Core.World.ControllerManager.SpawnedControllers.Count, $"controller count {when}");

        IActor? victim = (IActor)Core.World.GetGameObject(_victimActor)!;
        TestContext.Assert(!victim.GetBuffs().OfType<SpeedBuff>().Any(), $"victim actor got a SpeedBuff {when}");

        foreach ((string? label, uint authority) in TakeAuthorities())
        {
            TestContext.AssertEqual(_baseline.Authorities[label], authority, $"{label} authority {when}");
        }

        ctx.Log($"Nothing changed {when}");
    }

    private IEnumerable<(string Label, KableId Id)> TargetActors()
    {
        yield return ("victim actor", _victimActor);
        yield return ("host actor", _hostActor);
        yield return ("npc actor", _npcActor);
    }

    private Baseline TakeBaseline()
    {
        return new Baseline
            (
             TargetActors().ToDictionary(x => x.Label, x => ActorPosition(x.Id, x.Label)),
             Core.World.ActorManager.SpawnedActors.Count,
             Core.World.ControllerManager.SpawnedControllers.Count,
             TakeAuthorities()
            );
    }

    private Dictionary<string, uint> TakeAuthorities()
    {
        Dictionary<string, uint> result = new Dictionary<string, uint>();
        foreach ((string? label, KableId id) in TargetActors().Append(("npc controller", _npcController)))
        {
            if (Core.World.GetGameObject(id) is { } gameObject)
                result[label] = gameObject.AuthorityConnection.ConnectionId.Id;
        }

        // The victim's own client destroyed its local copy of its controller
        if (Core.World.GetGameObject(_victimController) is { } victimController)
            result["victim controller"] = victimController.AuthorityConnection.ConnectionId.Id;

        return result;
    }

#endregion

    private Vector3 ActorPosition(KableId id, string label)
    {
        if (Core.World.GetGameObject(id) is not IActor actor)
            throw new TestFailedException($"{label} ({id}) doesn't exist");
        return actor.GlobalPosition;
    }

    private IController ControllerOf(IActor actor)
    {
        return Core.World.ControllerManager.SpawnedControllers.Single(x => x.GetAttachments()?.Contains(actor) == true);
    }

    private static async Task<KableId> SharedId(TestContext ctx, string key) => new KableId(uint.Parse(await ctx.WaitForShared(key, TestContext.ServerRole)));
}