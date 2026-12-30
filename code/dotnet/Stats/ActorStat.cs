#region

using System;
using System.Collections.Generic;
using AvoidClaws.Attributes;

#endregion

namespace AvoidClaws.Stats;

/// <summary>
///     A single stat: a value that changes during gameplay (health, stamina, food...), kept within [Min, Max]. Bounds are constants or follow attributes. Rate modifiers change it
///     every tick.
/// </summary>
public sealed class ActorStat
{
    private sealed class Registration
    {
        public required IStatSource       Source        { get; init; }
        public required StatBound         Min           { get; init; }
        public required StatBound         Max           { get; init; }
        public required StatMaxChangeMode MaxChangeMode { get; init; }
    }

    private readonly List<Registration>     _registrations = new List<Registration>();
    private readonly List<StatRateModifier> _rates         = new List<StatRateModifier>();

    private ActorAttribute? _boundMinAttribute;
    private ActorAttribute? _boundMaxAttribute;

    public StatId Id { get; internal init; }

    /// <summary> The owning actor's attributes, which bounds and rates read from </summary>
    internal ActorAttributeSet AttributeSet { get; init; } = null!;

    /// <summary> False while the stat has rates or readers but nothing has registered it </summary>
    public bool IsRegistered => _registrations.Count > 0;

    public float Current { get; private set; }

    public float Min => IsRegistered ? _registrations[0].Min.Resolve(AttributeSet, 0f) : 0f;

    public float Max => IsRegistered ? Math.Max(Min, _registrations[0].Max.Resolve(AttributeSet, float.PositiveInfinity)) : 0f;

    /// <summary> Current within [Min, Max] as 0..1, or 0 when the range is empty or unbounded </summary>
    public float Percent
    {
        get
        {
            float range = Max                                        - Min;
            return range > 0f && !float.IsInfinity(range) ? (Current - Min) / range : 0f;
        }
    }

    public bool IsEmpty => Current <= Min;
    public bool IsFull  => Current >= Max;

    /// <summary> True while the value is being set from a network/rewind state, so listeners can skip effects like sounds </summary>
    public bool IsApplyingState { get; private set; }

    public IReadOnlyList<StatRateModifier> RateModifiers => _rates;

    /// <summary> Sum of all rate modifiers, per second </summary>
    public float RatePerSecond
    {
        get
        {
            float sum = 0f;
            foreach (StatRateModifier rate in _rates)
            {
                sum += rate.Resolve(AttributeSet);
            }

            return sum;
        }
    }

    /// <summary> Invoked with (oldValue, newValue) whenever 'Current' changes </summary>
    public event Action<float, float>? Changed;

    /// <summary> Sets the value, clamped to [Min, Max]. Returns the applied change. </summary>
    public float Set(float value)
    {
        if (!IsRegistered || float.IsNaN(value))
            return 0f;

        float clamped  = Math.Clamp(value, Min, Max);
        float oldValue = Current;
        if (clamped.Equals(oldValue))
            return 0f;

        Current = clamped;
        Changed?.Invoke(oldValue, clamped);
        return clamped - oldValue;
    }

    /// <summary> Adds to the value. Returns the amount actually added. </summary>
    public float Add(float amount) => Set(Current + amount);

    /// <summary> Removes from the value. Returns the amount actually removed. </summary>
    public float Subtract(float amount) => -Set(Current - amount);

    /// <summary> Sets the value to Max, if Max is finite </summary>
    public void Fill()
    {
        if (!float.IsInfinity(Max))
            Set(Max);
    }

    /// <summary> Sets the value to Min, if Min is finite </summary>
    public void Empty()
    {
        if (!float.IsInfinity(Min))
            Set(Min);
    }

    internal void Register(IStatSource source, float initialValue, StatBound min, StatBound max, StatMaxChangeMode maxChangeMode)
    {
        if (_registrations.Exists(x => ReferenceEquals(x.Source, source)))
            throw new InvalidOperationException($"Stat '{Id}' was registered twice by the same source");

        _registrations.Add(new Registration { Source = source, Min = min, Max = max, MaxChangeMode = maxChangeMode });

        if (_registrations.Count == 1)
        {
            Rebind();
            Set(initialValue);
        }
    }

    internal StatRateModifier AddRate(IStatSource source, AttributeId? attribute, float perSecond)
    {
        StatRateModifier modifier = new StatRateModifier { Stat = this, Source = source, Attribute = attribute, PerSecond = perSecond };
        _rates.Add(modifier);
        return modifier;
    }

    internal void RemoveRate(StatRateModifier modifier)
    {
        _rates.Remove(modifier);
    }

    internal void RemoveSource(IStatSource source)
    {
        bool wasActive = IsRegistered && ReferenceEquals(_registrations[0].Source, source);

        _registrations.RemoveAll(x => ReferenceEquals(x.Source, source));
        _rates.RemoveAll(x => ReferenceEquals(x.Source,         source));

        if (!wasActive)
            return;

        Rebind();
        Set(Current);
    }

    /// <summary> Applies all rate modifiers over the given time </summary>
    internal void Tick(float delta)
    {
        if (!IsRegistered || _rates.Count == 0)
            return;

        float rate = RatePerSecond;
        if (rate != 0f)
            Add(rate * delta);
    }

    /// <summary> Sets the value from a network/rewind state </summary>
    internal void ApplyState(float value)
    {
        IsApplyingState = true;
        try
        {
            Set(value);
        }
        finally
        {
            IsApplyingState = false;
        }
    }

    /// <summary> Re-subscribes to the attributes the active registration's bounds follow </summary>
    private void Rebind()
    {
        if (_boundMinAttribute != null)
            _boundMinAttribute.Changed -= HandleMinChanged;
        if (_boundMaxAttribute != null)
            _boundMaxAttribute.Changed -= HandleMaxChanged;

        _boundMinAttribute = null;
        _boundMaxAttribute = null;

        if (!IsRegistered)
            return;

        if (_registrations[0].Min.Attribute is { } minId)
        {
            _boundMinAttribute         =  AttributeSet.Get(minId);
            _boundMinAttribute.Changed += HandleMinChanged;
        }

        if (_registrations[0].Max.Attribute is { } maxId)
        {
            _boundMaxAttribute         =  AttributeSet.Get(maxId);
            _boundMaxAttribute.Changed += HandleMaxChanged;
        }
    }

    /// <summary> Keeps the value within the new min </summary>
    private void HandleMinChanged(float oldMin, float newMin)
    {
        Set(Current);
    }

    /// <summary> Clamps, or rescales when the stat keeps its ratio </summary>
    private void HandleMaxChanged(float oldMax, float newMax)
    {
        if (!IsRegistered)
            return;

        if (_registrations[0].MaxChangeMode == StatMaxChangeMode.KeepRatio)
        {
            float min      = Min;
            float oldRange = oldMax - min;
            if (oldRange > 0f && !float.IsInfinity(oldRange))
            {
                Set(min + (((Current - min) / oldRange) * (Max - min)));
                return;
            }
        }

        Set(Current);
    }
}