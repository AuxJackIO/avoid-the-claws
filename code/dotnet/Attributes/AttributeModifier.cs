namespace AvoidClaws.code.dotnet.Attributes;

public enum ModifierOperation
{
    /// <summary>Added to the base value, before any multipliers</summary>
    Add,

    /// <summary>Multiplies the sum of the base value and all 'Add' modifiers</summary>
    Multiply
}

/// <summary>
///     A live modifier on an attribute. Changing 'Value' immediately updates the attribute.
/// </summary>
public sealed class AttributeModifier
{
    private float _value;

    public ActorAttribute Attribute { get; }
    public IAttributeSource Source { get; }
    public ModifierOperation Operation { get; }

    public float Value
    {
        get => _value;
        set
        {
            _value = value;
            Attribute.Recalculate();
        }
    }

    internal AttributeModifier(ActorAttribute attribute, IAttributeSource source, ModifierOperation operation, float value)
    {
        Attribute = attribute;
        _value = value;
        Source = source;
        Operation = operation;
    }
}
