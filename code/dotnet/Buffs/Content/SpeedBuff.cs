#region

using AvoidClaws.Attributes;
using Godot;

#endregion

namespace AvoidClaws.Buffs.Content;

public partial class SpeedBuff : TimerBuff
{
    [Export]
    private float _speedBuffMultiplier = 2f;

    [Export]
    private float _accelerationMultiplier = 2f;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        attributes.AddModifier(this, CoreAttributes.MoveSpeed,        ModifierOperation.Multiply, _speedBuffMultiplier);
        attributes.AddModifier(this, CoreAttributes.MoveAcceleration, ModifierOperation.Multiply, _accelerationMultiplier);
    }
}