using AvoidClaws.code.dotnet.Attributes;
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

#endregion

    private ActorAttribute _speedAttribute = null!;
    private ActorAttribute _accelerationAttribute = null!;
    private ActorAttribute _dragAttribute = null!;
    private ActorAttribute _jumpForceAttribute = null!;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        _speedAttribute = attributes.Register(this, CoreAttributes.MoveSpeed, _speed, min: 0f);
        _accelerationAttribute = attributes.Register(this, CoreAttributes.MoveAcceleration, _acceleration, min: 0f);
        _dragAttribute = attributes.Register(this, CoreAttributes.MoveDrag, _drag, min: 0f);
        _jumpForceAttribute = attributes.Register(this, CoreAttributes.JumpForce, _jumpForce, min: 0f);
    }

    public override void ProcessInput(ControllerInputs inputs, uint tickToProcess)
    {
        if (LivingParentActor == null)
            return;

        Vector3 vel = LivingParentActor.Velocity;
        Vector3 moveDirection = (LivingParentActor.Transform.Basis * new Vector3(inputs.MoveInput.X, 0, inputs.MoveInput.Y)).Normalized();
        Vector3 moveVelocity;
        
        if (moveDirection.IsZeroApprox())
        {
            moveVelocity = vel.MoveToward(moveDirection * _speedAttribute.Value, _dragAttribute.Value * NetworkManager.TickDeltaTimeF);
        }
        else
        {
            moveVelocity = vel.MoveToward(moveDirection * _speedAttribute.Value, _accelerationAttribute.Value * NetworkManager.TickDeltaTimeF);
        }

        if (LivingParentActor.IsOnFloor())
        {
            if (inputs.ActionInputsPacked.GetBit(0))
            {
                vel -= LivingParentActor.GetGravity().Normalized() * _jumpForceAttribute.Value;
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