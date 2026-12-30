#region

using AvoidClaws.Actors;
using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Components.Content;

public partial class DeathboxComponent : BaseComponent
{
    [Inject]
    private ILogger Log { get; set; }

    private void OnBodyEntered(Node3D body)
    {
        if (body is not PhysicsBody3D physicsBody)
            return;

        GameActor? targetGameActor = Core.World.ActorManager.GetActorByPhysicsBody(physicsBody);
        if (targetGameActor is null)
            return;

        HealthComponent? healthComponent = targetGameActor.GetComponent<HealthComponent>();
        RespawnerComponent? respawnerComponent = targetGameActor.GetComponent<RespawnerComponent>();
        if (healthComponent is not null && respawnerComponent is not null)
        {
            // If killed, it'll respawn, so do that
            targetGameActor.Kill();
            return;
        }

        targetGameActor.TeleportTo(CoreWorld.FindRandomSpawnPosition());
    }
}