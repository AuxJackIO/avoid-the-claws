namespace AvoidClaws.Attributes;

/// <summary>
///     Attributes that are 'common' in the CoreGame components and buffs
/// </summary>
public static class CoreAttributes
{
    public static readonly AttributeId MoveSpeed = new("move_speed");
    public static readonly AttributeId MoveAcceleration = new("move_acceleration");
    public static readonly AttributeId MoveDrag = new("move_drag");
    public static readonly AttributeId MoveAirControl = new("move_air_control");
    public static readonly AttributeId JumpForce = new("jump_force");
    public static readonly AttributeId MaxHealth = new("max_health");
    public static readonly AttributeId HealthRegen = new("health_regen");
    public static readonly AttributeId MaxStamina = new("max_stamina");
    public static readonly AttributeId StaminaRegen = new("stamina_regen");
    public static readonly AttributeId MaxFood = new("max_food");
    public static readonly AttributeId FoodDrain = new("food_drain");
    public static readonly AttributeId StarvationDamage = new("starvation_damage");
}
