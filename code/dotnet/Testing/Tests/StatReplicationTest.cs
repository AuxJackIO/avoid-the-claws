#region

using System;
using System.Globalization;
using System.Threading.Tasks;
using AvoidClaws.Actors;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Testing.Tests;

/// <summary> Server changes client0's actor stats (instant damage, then a server-only drain rate); every peer converges on the server's values. </summary>
[NetworkTest("stat_replication", Clients = 2, TimeoutSeconds = 40, Description = "Stat changes made on the server reach every peer through actor state")]
public class StatReplicationTest
    : NetworkTest,
      IStatSource
{
    private const float Tolerance      = 0.05f;
    private const float DamageAmount   = 30f;
    private const float DrainPerSecond = -20f;

    /// <summary> Test is only a rate source, it registers no stats </summary>
    public void RegisterStats(ActorStatSet stats) { }

    /// <summary> Applies damage, then a temporary drain, sharing the expected values </summary>
    public override async Task RunServer(TestContext ctx)
    {
        IActor    target = await WaitForActorOfClient(ctx, 0);
        ActorStat health = target.Stats.Get(CoreStats.Health);
        TestContext.Assert(health.IsRegistered, "Health stat registered on server");
        await ctx.Barrier("ready");

        health.Subtract(DamageAmount);
        ShareFloat(ctx, "health_damaged", health.Current);
        await ExpectNear(ctx, () => health.Current, health.Current, "health after damage");
        await ctx.Barrier("damaged");

        StatRateModifier drain = target.Stats.AddRate(this, CoreStats.Health, DrainPerSecond);
        await ctx.WaitTicks(30);
        target.Stats.RemoveRate(drain);
        await ctx.WaitTicks(5);
        TestContext.Assert(health.Current < float.Parse(await ctx.WaitForShared("health_damaged", TestContext.ServerRole), CultureInfo.InvariantCulture), "Drain lowered health");
        ShareFloat(ctx, "health_drained", health.Current);
        await ctx.Barrier("drained");

        await ShareOptionalFood(ctx, target);
    }

    /// <summary> Waits for each server value to show up on the local copy of client0's actor </summary>
    public override async Task RunClient(TestContext ctx)
    {
        IActor    target = await WaitForActorOfClient(ctx, 0);
        ActorStat health = target.Stats.Get(CoreStats.Health);
        TestContext.Assert(health.IsRegistered, "Health stat registered on client");
        await ctx.Barrier("ready");

        await ExpectNear(ctx, () => health.Current, await ReadFloat(ctx, "health_damaged"), "health after damage");
        await ctx.Barrier("damaged");

        await ExpectNear(ctx, () => health.Current, await ReadFloat(ctx, "health_drained"), "health after drain");
        await ctx.Barrier("drained");

        await ShareOptionalFood(ctx, target);
    }

    /// <summary> If the actor has a food stat, compares it with the server's (it drains on every peer) </summary>
    private static async Task ShareOptionalFood(TestContext ctx, IActor target)
    {
        ActorStat food = target.Stats.Get(CoreStats.Food);
        if (!food.IsRegistered)
        {
            ctx.Log("No food stat on the actor prefab, skipping food check");
            return;
        }

        if (ctx.IsServer)
        {
            ShareFloat(ctx, "food", food.Current);
            return;
        }

        float serverFood = await ReadFloat(ctx, "food");
        TestContext.Assert(Math.Abs(serverFood - food.Current) < 0.5f, $"Food {food.Current} vs server {serverFood}");
    }

    /// <summary> Waits until the value is within tolerance of the expected one </summary>
    private static async Task ExpectNear(TestContext ctx, Func<float> value, float expected, string what)
    {
        await ctx.WaitUntil(() => Math.Abs(value() - expected) < Tolerance, $"{what} = {expected} (have {value()})");
    }

    /// <summary> Shares a float in invariant culture </summary>
    private static void ShareFloat(TestContext ctx, string key, float value)
    {
        ctx.Share(key, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary> Reads a float the server shared </summary>
    private static async Task<float> ReadFloat(TestContext ctx, string key) => float.Parse(await ctx.WaitForShared(key, TestContext.ServerRole), CultureInfo.InvariantCulture);
}