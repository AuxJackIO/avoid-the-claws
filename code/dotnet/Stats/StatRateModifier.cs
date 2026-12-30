#region

using AvoidClaws.Attributes;

#endregion

namespace AvoidClaws.Stats;

/// <summary>
///     Changes a stat by a rate every tick (regen when positive, drain when negative). Either a constant rate, or an attribute's value times 'PerSecond'. Changing 'PerSecond' takes
///     effect next tick.
/// </summary>
public sealed class StatRateModifier
{
    public ActorStat   Stat   { get; internal init; } = null!;
    public IStatSource Source { get; internal init; } = null!;

    /// <summary> Attribute providing the rate, null for a constant rate </summary>
    public AttributeId? Attribute { get; internal init; }

    /// <summary> Rate per second, or the multiplier of 'Attribute' when bound to one </summary>
    public float PerSecond { get; set; }

    /// <summary> Effective rate per second </summary>
    internal float Resolve(ActorAttributeSet attributes) => Attribute is { } id ? attributes.GetValue(id) * PerSecond : PerSecond;
}