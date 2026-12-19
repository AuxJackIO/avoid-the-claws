using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Services;
using AvoidClaws.Util.Exceptions;
using Godot;
using Microsoft.Extensions.Logging;

namespace AvoidClaws.Components.Content;

public partial class BuffPickupComponent : BaseComponent
{
    [Export]
    private PackedScene? BuffToApply {get; set;}
    
    private void OnBodyEntered(Node3D body)
    {
        if (ParentGameActor is null)
            return;
        
        if (body is not PhysicsBody3D)
            return;

        GameActor targetGameActor = body.GetParentOrNull<GameActor>();
        if (targetGameActor is null)
            return;
        
        BaseBuff? spawned = Core.World.SpawnPrefab<BaseBuff?>(BuffToApply);
        if (spawned is null)
            throw new InvalidPrefabException();
        
        targetGameActor.ApplyBuff(spawned);

        ParentGameActor.Kill();
    }
}