#region

using System;
using System.Collections.Generic;

#endregion

namespace AvoidClaws.Attributes;

/// <summary> A single attribute. Value = clamp((base + all 'Add') * all 'Multiply') </summary>
public sealed class ActorAttribute
{
    private sealed class Registration
    {
        public required IAttributeSource Source    { get; init; }
        public required float            Min       { get; init; }
        public required float            Max       { get; init; }
        public required float            BaseValue { get; set; }
    }

    // First entry is the active one. The rest take over, in order, if it is removed.
    private readonly List<Registration>      _registrations = new List<Registration>();
    private readonly List<AttributeModifier> _modifiers     = new List<AttributeModifier>();

    public AttributeId Id { get; }

    /// <summary> False while the attribute has modifiers or readers but nothing has provided a base value </summary>
    public bool IsRegistered => _registrations.Count > 0;

    /// <summary> Final value with all modifiers applied </summary>
    public float Value { get; private set; }

    /// <summary> Value before modifiers </summary>
    public float BaseValue
    {
        get => IsRegistered ? _registrations[0].BaseValue : 0f;
        set
        {
            if (!IsRegistered)
                throw new InvalidOperationException($"Tried to set base value of unregistered attribute '{Id}'");

            _registrations[0].BaseValue = value;
            Recalculate();
        }
    }

    /// <summary> Invoked with (oldValue, newValue) whenever 'Value' changes </summary>
    public event Action<float, float>? Changed;

    internal ActorAttribute(AttributeId id)
    {
        Id = id;
    }

    internal void Register(IAttributeSource source, float baseValue, float min, float max)
    {
        if (min > max)
            throw new ArgumentException($"Attribute '{Id}' has a min greater than its max");
        if (_registrations.Exists(x => ReferenceEquals(x.Source, source)))
            throw new InvalidOperationException($"Attribute '{Id}' was registered twice by the same source");

        _registrations.Add(new Registration { Source = source, BaseValue = baseValue, Min = min, Max = max });
        Recalculate();
    }

    internal AttributeModifier AddModifier(IAttributeSource source, ModifierOperation operation, float value)
    {
        AttributeModifier modifier = new AttributeModifier(this, source, operation, value);
        _modifiers.Add(modifier);
        Recalculate();
        return modifier;
    }

    internal void RemoveModifier(AttributeModifier modifier)
    {
        if (_modifiers.Remove(modifier))
            Recalculate();
    }

    internal void RemoveSource(IAttributeSource source)
    {
        int removed = _registrations.RemoveAll(x => ReferenceEquals(x.Source, source));
        removed += _modifiers.RemoveAll(x => ReferenceEquals(x.Source, source));

        if (removed > 0)
            Recalculate();
    }

    internal void Recalculate()
    {
        float sum        = BaseValue;
        float multiplier = 1f;

        // Always rebuilt from the base value so that removing modifiers never leaves float drift behind
        foreach (AttributeModifier modifier in _modifiers)
        {
            if (modifier.Operation == ModifierOperation.Add)
                sum += modifier.Value;
            else
                multiplier *= modifier.Value;
        }

        float newValue = sum * multiplier;
        if (IsRegistered)
            newValue = Math.Clamp(newValue, _registrations[0].Min, _registrations[0].Max);

        float oldValue = Value;
        if (newValue.Equals(oldValue))
            return;

        Value = newValue;
        Changed?.Invoke(oldValue, newValue);
    }
}