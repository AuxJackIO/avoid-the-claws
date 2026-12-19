using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using AvoidClaws.Glue.Managers;
using Godot;

namespace AvoidClaws.Components.Content;

public partial class GroundMovementComponent : BaseComponent
{

#region EXPORTS
    [Export]
    private float _speed = 8f;
    
    [Export]
    private float _acceleration = 32f;
    
    [Export]
    private float _drag = 24f;

    [Export]
    private float _jumpForce = 7f;
    
    [Export(PropertyHint.Range, "0,100,1")]
    private float _airControlMultiplier = 0.5f;

#endregion

    private ActorAttribute _speedAttribute = null!;
    private ActorAttribute _accelerationAttribute = null!;
    private ActorAttribute _dragAttribute = null!;
    private ActorAttribute _jumpForceAttribute = null!;
    private ActorAttribute _airControlAttribute = null!;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        _speedAttribute = attributes.Register(this, CoreAttributes.MoveSpeed, _speed, min: 0f);
        _accelerationAttribute = attributes.Register(this, CoreAttributes.MoveAcceleration, _acceleration, min: 0f);
        _dragAttribute = attributes.Register(this, CoreAttributes.MoveDrag, _drag, min: 0f);
        _jumpForceAttribute = attributes.Register(this, CoreAttributes.JumpForce, _jumpForce, min: 0f);
        _airControlAttribute = attributes.Register(this, CoreAttributes.MoveAirControl, _airControlMultiplier, min: 0.0f, max: 1.0f);
    }

    public override void ProcessInput(ControllerInputs inputs, uint tickToProcess)
    {
        if (ParentGameActor?.CharacterBody is null)
            return;

        Vector3 vel = ParentGameActor.CharacterBody.Velocity;
        Vector3 moveDirection = (ParentGameActor.Transform.Basis * new Vector3(inputs.MoveInput.X, 0, inputs.MoveInput.Y)).Normalized();
        Vector3 moveVelocity;
        
        float controlMultiplier = ParentGameActor.CharacterBody.IsOnFloor() ? 1f : _airControlAttribute.Value;
        
        if (moveDirection.IsZeroApprox())
        {
            moveVelocity = vel.MoveToward(Vector3.Zero, _dragAttribute.Value * controlMultiplier * NetworkManager.TickDeltaTimeF);
        }
        else
        {
            moveVelocity = vel.MoveToward(moveDirection * _speedAttribute.Value, _accelerationAttribute.Value * controlMultiplier * NetworkManager.TickDeltaTimeF);
        }

        if (ParentGameActor.CharacterBody.IsOnFloor())
        {
            if (inputs.ActionInputsPacked.GetBit(0))
            {
                vel -= ParentGameActor.CharacterBody.GetGravity().Normalized() * _jumpForceAttribute.Value;
            }
        }
        else
        {
            vel += ParentGameActor.CharacterBody.GetGravity() * NetworkManager.TickDeltaTimeF;
        }

        vel.X = moveVelocity.X;
        vel.Z = moveVelocity.Z;

        ParentGameActor.CharacterBody.Velocity = vel;
    }
}