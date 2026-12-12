namespace AvoidClaws.code.dotnet.Attributes;

/// <summary>
///     Attribute ids shared between the core components and buffs
/// </summary>
public static class CoreAttributes
{
    public static readonly AttributeId MoveSpeed = new("move_speed");
    public static readonly AttributeId MoveAcceleration = new("move_acceleration");
    public static readonly AttributeId MoveDrag = new("move_drag");
    public static readonly AttributeId JumpForce = new("jump_force");
    public static readonly AttributeId MaxHealth = new("max_health");
}
