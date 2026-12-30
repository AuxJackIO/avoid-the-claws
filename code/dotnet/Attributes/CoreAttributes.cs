namespace AvoidClaws.Attributes;

/// <summary> Attributes that are 'common' in the CoreGame components and buffs </summary>
public static class CoreAttributes
{
    public static readonly AttributeId MoveSpeed        = new AttributeId("move_speed");
    public static readonly AttributeId MoveAcceleration = new AttributeId("move_acceleration");
    public static readonly AttributeId MoveDrag         = new AttributeId("move_drag");
    public static readonly AttributeId MoveAirControl   = new AttributeId("move_air_control");
    public static readonly AttributeId JumpForce        = new AttributeId("jump_force");
    public static readonly AttributeId MaxHealth        = new AttributeId("max_health");
    public static readonly AttributeId HealthRegen      = new AttributeId("health_regen");
    public static readonly AttributeId MaxStamina       = new AttributeId("max_stamina");
    public static readonly AttributeId StaminaRegen     = new AttributeId("stamina_regen");
    public static readonly AttributeId MaxFood          = new AttributeId("max_food");
    public static readonly AttributeId FoodDrain        = new AttributeId("food_drain");
    public static readonly AttributeId StarvationDamage = new AttributeId("starvation_damage");
}