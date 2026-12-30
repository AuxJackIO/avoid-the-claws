#region

using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Controllers;
using AvoidClaws.Controllers.Content;
using AvoidClaws.Data.State;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("movement_replication", Clients = 2, Description = "client0 walks forward; every peer agrees on where it ended up")]
public class MovementReplicationTest : NetworkTest
{
    private const float MinMoveDistance                = 0.5f;
    private const float PositionTolerance              = 0.25f;
    private const int   MaxReconciliationsWhileWalking = 10;
    private const int   MinRemoteInputUpdatesPerSecond = 30;

    public override async Task RunServer(TestContext ctx) => await Run(ctx);

    public override async Task RunClient(TestContext ctx) => await Run(ctx);

    private async Task Run(TestContext ctx)
    {
        IActor? mover = await WaitForActorOfClient(ctx, 0);

        // Only sample at rest: an actor still falling (from spawn, or off an obstacle) is at a different height
        // on every process at any given moment
        await ctx.WaitUntilAtRest(() => mover.GlobalPosition, "client0 actor (after spawning)");
        await ctx.Barrier("settled");
        Vector3 start             = mover.GlobalPosition;
        int     clockResetsBefore = Core.Network.ClockResetCount;

        if (ctx.ClientIndex == 0)
        {
            PlayerController? controller = Core.World.ControllerManager.SpawnedControllers.OfType<PlayerController>().FirstOrDefault();
            TestContext.Assert(controller != null, "no local PlayerController");
            TestContext.Assert(controller!.IsLogicAuthority(), $"local PlayerController isn't logic authority (authority {controller.AuthorityConnection}, me {Core.Network.MyKableConnection})");
            TestContext.Assert(controller.GetAttachments()?.Contains(mover) == true, "local PlayerController isn't attached to own actor");

            string action                = ActionName.MoveForward.ToActionString();
            int    reconciliationsBefore = Core.Network.ReconciliationCount;
            Input.ActionPress(action);
            TestContext.Assert(Input.IsActionPressed(action), "simulated input not registered");
            await ctx.WaitSeconds(1);
            Input.ActionRelease(action);
            int reconciliations = Core.Network.ReconciliationCount - reconciliationsBefore;
            ctx.Log($"Reconciliations while walking: {reconciliations}");
            // Server applies our inputs on the ticks we predicted them for, so predictions should rarely be wrong
            TestContext.Assert
                (
                 reconciliations <= MaxReconciliationsWhileWalking,
                 $"{reconciliations} reconciliations while walking (max {MaxReconciliationsWhileWalking}), client-side prediction keeps disagreeing with the server"
                );
        }
        else
            await AssertRemoteInputsKeepUpdating(ctx, mover);

        TestContext.AssertEqual(clockResetsBefore, Core.Network.ClockResetCount, "clock hard resets while walking");

        await ctx.Barrier("moved");
        await ctx.WaitUntilAtRest(() => mover.GlobalPosition, "client0 actor (after walking)");
        await ctx.Barrier("stopped");

        Vector3 end   = mover.GlobalPosition;
        // Horizontal only, walking can also change height (slopes, obstacles)
        float   moved = new Vector2(end.X - start.X, end.Z - start.Z).Length();
        ctx.Log($"client0 actor moved {start} -> {end}");
        TestContext.Assert(moved >= MinMoveDistance, $"client0 actor only moved {moved:0.###} horizontally (start {start}, end {end})");

        ctx.Share("end", end);
        await ctx.Barrier("shared");

        foreach (string role in ctx.AllRoles)
        {
            Vector3 other = await ctx.WaitForSharedVector3("end", role);
            TestContext.AssertNear(other, end, PositionTolerance, $"client0 actor position here vs on '{role}'");
        }
    }

    /// <summary> Asserts mover's inputs arrive continuously, not just with periodic state broadcasts </summary>
    private async Task AssertRemoteInputsKeepUpdating(TestContext ctx, IActor mover)
    {
        BlankController? controller = Core.World.ControllerManager.SpawnedControllers.OfType<BlankController>().FirstOrDefault(x => x.AuthorityConnection == mover.AuthorityConnection);
        TestContext.Assert(controller != null, "no controller for client0");

        int       updates  = 0;
        uint      lastTick = controller!.LatestRemoteInputTick;
        Stopwatch elapsed  = Stopwatch.StartNew();
        while (elapsed.Elapsed.TotalSeconds < 1d)
        {
            await ctx.NextFrame();
            if (controller.LatestRemoteInputTick == lastTick)
                continue;
            lastTick = controller.LatestRemoteInputTick;
            updates++;
        }

        ctx.Log($"Remote input updates in 1s: {updates}");
        TestContext.Assert(updates >= MinRemoteInputUpdatesPerSecond, $"only {updates} remote input updates in 1s (min {MinRemoteInputUpdatesPerSecond})");
    }
}