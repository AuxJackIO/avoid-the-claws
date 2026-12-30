#region

using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Util.Exceptions;
using Godot;

#endregion

namespace AvoidClaws.Components.Content;

public partial class BuffPickupComponent : BaseComponent
{
    [Export]
    private PackedScene? BuffToApply { get; set; }

    private void OnBodyEntered(Node3D body)
    {
        if (BuffToApply is null)
            return;
        
        if (ParentGameActor is null)
            return;
        if (body is not PhysicsBody3D physicsBody)
            return;

        GameActor targetGameActor = Core.World.ActorManager.GetActorByPhysicsBody(physicsBody);
        if (targetGameActor is null)
            return;

        Buff spawned = Core.World.SpawnPrefab<Buff>(BuffToApply);

        targetGameActor.ApplyBuff(spawned);

        ParentGameActor.Kill();
    }
}