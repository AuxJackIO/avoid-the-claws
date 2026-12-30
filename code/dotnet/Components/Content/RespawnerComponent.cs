#region

using AvoidClaws.Actors;
using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Components.Content;

public partial class RespawnerComponent : BaseComponent
{
    [Signal]
    public delegate void RespawnTimerChangedEventHandler(GameActor gameActor, float respawnTime);

    [Export]
    private float _respawnTimeSeconds = 10f;

    [Export]
    private bool _doRespawnOnFirstStart = true;

    [Export]
    private CollisionShape3D? _actorPhysicsCollisionShape;

    [Inject]
    private ILogger Log { get; } = null!;

    private float _respawnTimer;

    public override void Start(uint tick)
    {
        base.Start(tick);
        if (ParentGameActor is null)
            return;

        if (ParentGameActor?.GetComponent<HealthComponent>() is null)
        {
            Log.LogError("This component is attached to an actor that has no HealthComponent attached. This component cannot function without it.");
            return;
        }

        ParentGameActor.GetComponent<HealthComponent>().Died += HandleDiedEvent;
        ParentGameActor.GetComponent<HealthComponent>().Revived += HandleRevivedEvent;

        if (_doRespawnOnFirstStart)
            DoRespawn();
    }

    public override void Stop(uint tick)
    {
        base.Stop(tick);


        if (ParentGameActor?.GetComponent<HealthComponent>() is null)
            return;

        ParentGameActor.GetComponent<HealthComponent>().Died -= HandleDiedEvent;
        ParentGameActor.GetComponent<HealthComponent>().Revived -= HandleRevivedEvent;
    }

    public override void HandleNetTick(uint tick)
    {
        base.HandleNetTick(tick);

        if (ParentGameActor?.GetComponent<HealthComponent>() is null)
            return;

        if (_respawnTimer > 0d && ParentGameActor.GetComponent<HealthComponent>().IsDead)
        {
            _respawnTimer -= TickDeltaTimeF;
            EmitSignalRespawnTimerChanged(ParentGameActor, _respawnTimer);
            if (_respawnTimer <= 0f)
                DoRespawn();
        }
    }


    public void DoRespawn()
    {
        ParentGameActor?.Velocity = Vector3.Zero;

        if (IsClient)
            return;
        if (ParentGameActor?.GetComponent<HealthComponent>() is null)
            return;

        if (!CoreWorld.TryFindRandomSpawnPosition(out Vector3 result))
            result = new Vector3(0f, 10f, 0f);
        // Move the spawnPosition Y up by our collider's Y size.
        result.Y += ParentGameActor.TotalColliderAabb.Size.Y;

        Vector3 spawnRot = new Vector3(0f, Core.Random.NextSingle() * 360f, 0f);
        ParentGameActor.TeleportTo(result, spawnRot);


        ParentGameActor.GetComponent<HealthComponent>()?.Revive();
    }

    private void HandleDiedEvent()
    {
        if (_respawnTimeSeconds > 0f)
            _respawnTimer = _respawnTimeSeconds;
    }


    private void HandleRevivedEvent()
    {
        _respawnTimer = 0f;
    }
}