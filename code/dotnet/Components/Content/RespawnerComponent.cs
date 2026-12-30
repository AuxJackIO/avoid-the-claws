#region

using AvoidClaws.Actors;
using AvoidClaws.Services;
using Godot;
using Godot.Collections;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Components.Content;

public partial class RespawnerComponent : BaseComponent
{
    [Signal]
    public delegate void RespawnTimerChangedEventHandler(GameActor gameActor, float respawnTime);

    [Export]
    private float _respawnTimeSeconds = 5f;

    [Inject]
    private ILogger Log { get; }

    private float _respawnTimer;

    private HealthComponent? _healthComponentRef;

    public override void Start(uint tick)
    {
        base.Start(tick);
        if (ParentGameActor is null)
            return;

        if (_healthComponentRef is not null)
        {
            _healthComponentRef?.Died    -= HandleDiedEvent;
            _healthComponentRef?.Revived -= HandleRevivedEvent;
            _healthComponentRef          =  null;
        }

        _healthComponentRef = ParentGameActor.GetComponent<HealthComponent>();

        if (_healthComponentRef is null)
            Log.LogError("This component is attached to an actor that has no HealthComponent attached. This component cannot function without it.");

        _healthComponentRef?.Died    += HandleDiedEvent;
        _healthComponentRef?.Revived += HandleRevivedEvent;
    }

    public override void Stop(uint tick)
    {
        base.Stop(tick);
        _healthComponentRef?.Died    -= HandleDiedEvent;
        _healthComponentRef?.Revived -= HandleRevivedEvent;
        _healthComponentRef          =  null;
    }

    public override void HandleNetTick(uint tick)
    {
        base.HandleNetTick(tick);

        if (_healthComponentRef is null)
            return;

        if (ParentGameActor is null)
            return;

        if (_respawnTimer > 0d && _healthComponentRef.IsDead)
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
        if (ParentGameActor is null)
            return;

        // TODO: Add real respawn position calculation system; this is just a quick placeholder for now.
        // Calculate a random position X and Y. Then raycast downwards from that position at Y=50 to find the highest terrain point below it.
        // Once found, set spawn to slightly higher than that position(to prevent falling through due to collision rounding errors).
        Vector3                      spawnPos   = GetRandomPos(50, 30f);
        float                        rayLength  = 75f;
        Vector3                      rayEndPos  = spawnPos + (Vector3.Down * rayLength);
        PhysicsDirectSpaceState3D    spaceState = GetWorld3D().DirectSpaceState;
        PhysicsRayQueryParameters3D? rayQuery   = PhysicsRayQueryParameters3D.Create(spawnPos, rayEndPos, (uint)(LayerNames.Physics3D.Terrain | LayerNames.Physics3D.MapObjects));
        Dictionary                   resultData = spaceState.IntersectRay(rayQuery);
        if (resultData.Count > 0)
        {
            Vector3 hitPos  = (Vector3)resultData["position"];
            Node    hitNode = (Node)resultData["collider"];
            if (hitNode is PhysicsBody3D body3D)
            {
                GameActor? hitActor = Core.World.ActorManager.GetActorByPhysicsBody(body3D);
                if (hitActor is not null && Core.World.IsMapObject(hitActor))
                {
                    // We hit a MapObject. Get a new position and try again until we hit terrain.
                    // TODO: Get a new random pos and keep trying until this is true
                }
            }

            // TODO: add logic to check if hitNode is a MapObject, and if it is then get a new spawn point and retry.
            spawnPos   =  hitPos;
            spawnPos.Y += 0.1f;
        }
        else
        {
            // If nothing was hit, just set the Y position to 20 and hope for the best. This should never happen, so log it as well
            spawnPos.Y = 20f;
            Log.LogWarning("DoRespawn() downward raycast at {spawnPos} hit nothing.", spawnPos.ToString());
        }

        // Move the spawnPosition Y up by half of our collider's size.
        spawnPos.Y += ParentGameActor.TotalColliderAabb.Size.Y * Scale.Y * 0.5f;

        Vector3 spawnRot = new Vector3(0f, Core.Random.NextSingle() * 360f, 0f);
        ParentGameActor.TeleportTo(spawnPos, spawnRot);
    }

    private Vector3 GetRandomPos(float range, float? yValOverride = null)
    {
        yValOverride ??= -range + (Core.Random.NextSingle() * range);
        return new Vector3(-range + (Core.Random.NextSingle() * range), yValOverride.Value, -range + (Core.Random.NextSingle() * range));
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