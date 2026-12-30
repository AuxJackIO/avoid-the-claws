#region

using AvoidClaws.Actors;
using Godot;

#endregion

namespace AvoidClaws.Components.Content;

public partial class PhysicsImpulseComponent : BaseComponent
{
    [Export]
    private Vector3 _impulseDirection = new Vector3(0f, 1f, -0.75f);

    [Export]
    private float _impulseForce = 30f;

    public override void Start(uint tick)
    {
        base.Start(tick);
        _impulseDirection = _impulseDirection.Normalized();
    }

    private void OnBodyEntered(Node3D body)
    {
        if (ParentGameActor is null)
            return;
        if (body is not PhysicsBody3D physicsBody)
            return;

        GameActor targetGameActor = Core.World.ActorManager.GetActorByPhysicsBody(physicsBody);
        // The fallback 'PhysicsBody' check should be impossible because of where we got the 'targetGameActor' reference from, but just to be sure:
        if (targetGameActor?.PhysicsBody is null)
            return;

        Vector3 moveDirection = (_impulseDirection.X * ParentGameActor.Transform.Basis.X)
                              + (_impulseDirection.Y * ParentGameActor.Transform.Basis.Y)
                              + (_impulseDirection.Z * ParentGameActor.Transform.Basis.Z);

        targetGameActor.Velocity += moveDirection * _impulseForce;
    }
}