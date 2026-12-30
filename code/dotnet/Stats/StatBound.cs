#region

using AvoidClaws.Attributes;

#endregion

namespace AvoidClaws.Stats;

/// <summary> Min or max of a stat: a constant, or the live value of an attribute (with an optional fallback while it is unregistered) </summary>
public readonly record struct StatBound(AttributeId? Attribute, float? Value)
{
    /// <summary> Fixed bound </summary>
    public static StatBound Constant(float value) => new StatBound(null, value);

    /// <summary> Bound that follows an attribute's final value </summary>
    public static StatBound FromAttribute(AttributeId attribute, float? fallback = null) => new StatBound(attribute, fallback);

    public static implicit operator StatBound(float value) => Constant(value);

    public static implicit operator StatBound(AttributeId attribute) => FromAttribute(attribute);

    /// <summary> Current bound value, or the fallback / default if nothing provides one </summary>
    internal float Resolve(ActorAttributeSet attributes, float defaultValue)
    {
        if (Attribute is { } id)
            return attributes.GetValue(id, Value ?? defaultValue);

        return Value ?? defaultValue;
    }
}