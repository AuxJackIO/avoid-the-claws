#region

using System;
using System.Linq;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Glue.Managers;
using Godot;

#endregion

namespace AvoidClaws.Testing.Tests;

[NetworkTest("rigid_body_smoothing", Clients = 2, Description = "Server kicks a rigid body; clients follow it without its model snapping")]
public class RigidBodySmoothingTest : NetworkTest
{
    private const float  KickSpeed            = 3f;
    private const float  MinCorrection        = 0.1f;
    private const float  MaxExtraSnapFraction = 0.1f;
    private const float  ExpectedFadeRate     = 10f;
    private const float  PositionTolerance    = 0.15f;
    private const int    Kicks                = 6;
    private const double SecondsPerKick       = 0.6d;
    private const double FreeRollSeconds      = 1.5d;

    public override async Task RunServer(TestContext ctx)
    {
        GameActor ball = await WaitForRigidBody(ctx);
        await ctx.Barrier("settled");

        for (int i = 0; i < Kicks; i++)
        {
            ball.Velocity = new Vector3(i % 2 == 0 ? KickSpeed : -KickSpeed, 0f, 0f);
            await ctx.WaitSeconds(SecondsPerKick);
        }

        await ctx.Barrier("kicked");
        await ctx.WaitSeconds(FreeRollSeconds);
        await ctx.Barrier("rolled");

        ball.Velocity        = Vector3.Zero;
        ball.AngularVelocity = Vector3.Zero;
        await ctx.WaitUntilAtRest(() => ball.GlobalPosition, "ball");
        ctx.Share("ball_pos", ball.GlobalPosition);
        await ctx.Barrier("compared");
    }

    public override async Task RunClient(TestContext ctx)
    {
        GameActor ball = await WaitForRigidBody(ctx);
        await ctx.Barrier("settled");
        await AssertModelNeverSnaps(ctx, ball);
        await ctx.Barrier("kicked");

        int reconciliationsBefore = Core.Network.ReconciliationCount;
        await ctx.WaitSeconds(FreeRollSeconds);
        ctx.Log($"Reconciliations while rolling freely for {FreeRollSeconds}s: {Core.Network.ReconciliationCount - reconciliationsBefore}");
        await ctx.Barrier("rolled");

        Vector3 serverPosition = await ctx.WaitForSharedVector3("ball_pos", TestContext.ServerRole);
        await ctx.WaitUntilAtRest(() => ball.GlobalPosition, "ball");
        TestContext.AssertNear(serverPosition, ball.GlobalPosition, PositionTolerance, "ball position vs server");
        await ctx.Barrier("compared");
    }

    private async Task<GameActor> WaitForRigidBody(TestContext ctx)
    {
        GameActor? ball = null;
        await ctx.WaitUntil(() => (ball = Core.World.ActorManager.SpawnedActors.OfType<GameActor>().FirstOrDefault(x => x.RigidBody is not null)) != null, "rigid body actor exists");
        await ctx.WaitUntilAtRest(() => ball!.GlobalPosition, "ball (after spawning)");
        return ball!;
    }

    /// <summary>
    ///     Samples model each frame, asserts corrections are spread over frames instead of shown at once. Relative to correction size (grows with state broadcast interval) and frame
    ///     time. Model renders one frame after the tick it shows, so it's compared to previous frame's ticks.
    /// </summary>
    private async Task AssertModelNeverSnaps(TestContext ctx, GameActor ball)
    {
        Node3D? model = ball.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<Node3D>().FirstOrDefault(x => x.TopLevel);
        TestContext.Assert(model != null, "no top level model on ball");

        float   maxModelSnap          = 0f;
        float   maxModelSnapFraction  = 0f;
        float   worstFrameSeconds     = 0f;
        float   previousFrameSeconds  = 0f;
        float   maxActorSnap          = 0f;
        float   previousAllowed       = 0f;
        Vector3 lastModel             = model!.GlobalPosition;
        Vector3 lastActor             = ball.GlobalPosition;
        uint    lastTick              = Core.Network.CurrentTick;
        int     reconciliationsBefore = Core.Network.ReconciliationCount;
        ulong   endMsec               = Time.GetTicksMsec() + (ulong)(Kicks * SecondsPerKick * 1000d);

        while (Time.GetTicksMsec() < endMsec)
        {
            await ctx.NextFrame();
            uint  tick         = Core.Network.CurrentTick;
            float allowed      = KickSpeed * Math.Max(0L, (long)tick - lastTick) * NetworkManager.TickDeltaTimeF;
            float frameSeconds = (float)ball.GetProcessDeltaTime();
            float modelSnap    = lastModel.DistanceTo(model.GlobalPosition) - previousAllowed;
            float fadeFraction = 1f                                         - Mathf.Exp(-ExpectedFadeRate * Math.Max(frameSeconds, previousFrameSeconds));
            maxModelSnapFraction = Math.Max(maxModelSnapFraction, (modelSnap / Math.Max(maxActorSnap, MinCorrection)) - fadeFraction);
            if (modelSnap > maxModelSnap)
            {
                maxModelSnap      = modelSnap;
                worstFrameSeconds = Math.Max(frameSeconds, previousFrameSeconds);
            }

            previousFrameSeconds = frameSeconds;
            maxActorSnap         = Math.Max(maxActorSnap, lastActor.DistanceTo(ball.GlobalPosition) - allowed);
            lastModel            = model.GlobalPosition;
            lastActor            = ball.GlobalPosition;
            lastTick             = tick;
            previousAllowed      = allowed;
        }

        ctx.Log
            (
             $"Max ball snap: model {maxModelSnap:0.###}, actor {maxActorSnap:0.###}, worst frame {worstFrameSeconds * 1000f:0.#}ms, fraction beyond fade {maxModelSnapFraction:0.###}, reconciliations {Core.Network.ReconciliationCount - reconciliationsBefore}"
            );
        TestContext.Assert(maxActorSnap > MinCorrection, $"ball was never corrected noticeably (max {maxActorSnap:0.###})");
        TestContext.Assert
            (
             maxModelSnapFraction <= MaxExtraSnapFraction,
             $"ball model snapped {maxModelSnap:0.###} in one frame, correction was {maxActorSnap:0.###} (fraction beyond fade {maxModelSnapFraction:0.###}, max {MaxExtraSnapFraction})"
            );
    }
}