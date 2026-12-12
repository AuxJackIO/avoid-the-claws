using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.code.dotnet.Controllers.Content;
using AvoidClaws.code.dotnet.Data.State;
using Godot;

namespace AvoidClaws.code.dotnet.Testing.Tests;

[NetworkTest("movement_replication", Clients = 2, Description = "client0 walks forward; every peer agrees on where it ended up")]
public class MovementReplicationTest : NetworkTest
{
    private const float MinMoveDistance = 0.5f;
    private const float PositionTolerance = 0.25f;
    private const int MaxReconciliationsWhileWalking = 10;

    public override async Task RunServer(TestContext ctx) => await Run(ctx);

    public override async Task RunClient(TestContext ctx) => await Run(ctx);

    private async Task Run(TestContext ctx)
    {
        var mover = await WaitForActorOfClient(ctx, 0);

        // Only sample at rest: an actor still falling (from spawn, or off an obstacle) is at a different height
        // on every process at any given moment
        await ctx.WaitUntilAtRest(() => mover.GlobalPosition, "client0 actor (after spawning)");
        await ctx.Barrier("settled");
        Vector3 start = mover.GlobalPosition;

        if (ctx.ClientIndex == 0)
        {
            var controller = Core.World.Controllers.SpawnedControllers.OfType<PlayerController>().FirstOrDefault();
            TestContext.Assert(controller != null, "no local PlayerController");
            TestContext.Assert(controller!.IsLogicAuthority(), $"local PlayerController isn't logic authority (authority {controller.AuthorityConnectionId}, me {Core.Network.MyConnectionId})");
            TestContext.Assert(controller.GetAttachments()?.Contains(mover) == true, "local PlayerController isn't attached to own actor");

            string action = ActionName.MoveForward.ToActionString();
            int reconciliationsBefore = Core.Network.ReconciliationCount;
            Input.ActionPress(action);
            TestContext.Assert(Input.IsActionPressed(action), "simulated input not registered");
            await ctx.WaitSeconds(1);
            Input.ActionRelease(action);
            int reconciliations = Core.Network.ReconciliationCount - reconciliationsBefore;
            ctx.Log($"Reconciliations while walking: {reconciliations}");
            // Server applies our inputs on the ticks we predicted them for, so predictions should rarely be wrong
            TestContext.Assert(reconciliations <= MaxReconciliationsWhileWalking, $"{reconciliations} reconciliations while walking (max {MaxReconciliationsWhileWalking}), client-side prediction keeps disagreeing with the server");
        }

        await ctx.Barrier("moved");
        await ctx.WaitUntilAtRest(() => mover.GlobalPosition, "client0 actor (after walking)");
        await ctx.Barrier("stopped");

        Vector3 end = mover.GlobalPosition;
        // Horizontal only, walking can also change height (slopes, obstacles)
        float moved = new Vector2(end.X - start.X, end.Z - start.Z).Length();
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
}
