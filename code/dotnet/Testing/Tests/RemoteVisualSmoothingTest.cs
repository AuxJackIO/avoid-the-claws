#region

using System;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Data.State;
using AvoidClaws.Glue.Managers;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("remote_visual_smoothing", Clients = 2, Description = "client0 reverses direction repeatedly; its model never snaps on client1")]
public class RemoteVisualSmoothingTest : NetworkTest
{
    private const float  MaxMoveSpeed        = 8f;
    private const float  MaxModelSnap        = 0.1f;
    private const int    Reversals           = 6;
    private const double SecondsPerDirection = 0.6d;

    public override async Task RunServer(TestContext ctx)
    {
        await WaitForActorOfClient(ctx, 0);
        await ctx.Barrier("settled");
        await ctx.Barrier("moved");
    }

    public override async Task RunClient(TestContext ctx)
    {
        IActor mover = await WaitForActorOfClient(ctx, 0);
        await ctx.WaitUntilAtRest(() => mover.GlobalPosition, "client0 actor (after spawning)");
        await ctx.Barrier("settled");

        if (ctx.ClientIndex == 0)
            await WalkBackAndForth(ctx);
        else
            await AssertModelNeverSnaps(ctx, mover);

        await ctx.Barrier("moved");
    }

    /// <summary> Strafes left/right, flipping direction instantly </summary>
    private static async Task WalkBackAndForth(TestContext ctx)
    {
        string left  = ActionName.MoveLeft.ToActionString();
        string right = ActionName.MoveRight.ToActionString();
        for (int i = 0; i <= Reversals; i++)
        {
            Input.ActionRelease(i % 2 == 0 ? right : left);
            Input.ActionPress(i   % 2 == 0 ? left : right);
            await ctx.WaitSeconds(SecondsPerDirection);
        }

        Input.ActionRelease(left);
        Input.ActionRelease(right);
    }

    /// <summary>
    ///     Samples model each frame, asserts it never moves notably further than walking speed allows. Model renders one frame after the tick it shows, so it's compared to previous
    ///     frame's ticks.
    /// </summary>
    private async Task AssertModelNeverSnaps(TestContext ctx, IActor mover)
    {
        Node3D? model = ((Node)mover).FindChildren("*", nameof(MeshInstance3D), true, false).OfType<Node3D>().FirstOrDefault(x => x.TopLevel);
        TestContext.Assert(model != null, "no top level model on client0 actor");

        float   maxModelSnap          = 0f;
        float   maxActorSnap          = 0f;
        Vector3 lastModel             = model!.GlobalPosition;
        Vector3 lastActor             = mover.GlobalPosition;
        uint    lastTick              = Core.Network.CurrentTick;
        float   previousAllowed       = 0f;
        int     reconciliationsBefore = Core.Network.ReconciliationCount;
        ulong   endMsec               = Time.GetTicksMsec() + (ulong)((Reversals + 1) * SecondsPerDirection * 1000d);

        while (Time.GetTicksMsec() < endMsec)
        {
            await ctx.NextFrame();
            uint  tick    = Core.Network.CurrentTick;
            float allowed = MaxMoveSpeed * Math.Max(0L, (long)tick - lastTick) * NetworkManager.TickDeltaTimeF;
            maxModelSnap    = Math.Max(maxModelSnap, HorizontalDistance(lastModel, model.GlobalPosition) - previousAllowed);
            maxActorSnap    = Math.Max(maxActorSnap, HorizontalDistance(lastActor, mover.GlobalPosition) - allowed);
            lastModel       = model.GlobalPosition;
            lastActor       = mover.GlobalPosition;
            lastTick        = tick;
            previousAllowed = allowed;
        }

        ctx.Log($"Max snap: model {maxModelSnap:0.###}, actor {maxActorSnap:0.###}, reconciliations {Core.Network.ReconciliationCount - reconciliationsBefore}");
        TestContext.Assert(maxActorSnap > MaxModelSnap,  $"actor was never corrected noticeably (max {maxActorSnap:0.###}), test proves nothing");
        TestContext.Assert(maxModelSnap <= MaxModelSnap, $"model snapped {maxModelSnap:0.###} beyond walking speed in one frame (max {MaxModelSnap})");
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
}