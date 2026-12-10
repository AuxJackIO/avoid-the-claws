using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Data.State;
using AvoidClaws.code.dotnet.Extensions;
using AvoidClaws.code.dotnet.Glue.Managers;
using Godot;

namespace AvoidClaws.code.dotnet.Components.Core;

public partial class GroundMovementComponent : BaseComponent
{

#region EXPORTS

    [Export]
    private float _speed = 8f;
    
    [Export]
    private float _acceleration = 6f;
    
    [Export]
    private float _drag = 6f;

    [Export]
    private float _jumpForce = 7f;

    public float BuffSpeedMultiplier = 1f;
    public float BuffAccelerationMultiplier = 1f;
    public float BuffJumpMultiplier = 1f;

#endregion

    public override void ProcessInput(ControllerInputs inputs, uint tickToProcess)
    {
        if (LivingParentActor == null)
            return;

        Vector3 vel = LivingParentActor.Velocity;
        Vector3 moveDirection = (LivingParentActor.Transform.Basis * new Vector3(inputs.MoveInput.X, 0, inputs.MoveInput.Y)).Normalized();
        Vector3 moveVelocity;
        
        if (moveDirection.IsZeroApprox())
        {
            moveVelocity = vel.MoveToward(moveDirection * _speed, _drag * NetworkManager.TickDeltaTimeF);
        }
        else
        {
            moveVelocity = vel.MoveToward(moveDirection * _speed, _acceleration * NetworkManager.TickDeltaTimeF);
        }

        if (LivingParentActor.IsOnFloor())
        {
            if (inputs.ActionInputsPacked.GetBit(0))
            {
                vel -= LivingParentActor.GetGravity().Normalized() * _jumpForce;
            }
        }
        else
        {
            vel += LivingParentActor.GetGravity() * NetworkManager.TickDeltaTimeF;
        }

        vel.X = moveVelocity.X;
        vel.Z = moveVelocity.Z;

        LivingParentActor.Velocity = vel;
    }
}