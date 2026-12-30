#region

using AvoidClaws.Attributes;
using AvoidClaws.Stats;
using Godot;

#endregion

namespace AvoidClaws.Components.Content;

/// <summary> Provides the stamina stat: regenerates over time, spent by actions through <see cref="TrySpend" /> </summary>
public partial class StaminaComponent : BaseComponent
{
    [Export]
    private float _maxStamina = 100f;

    [Export]
    private float _regenPerSecond = 15f;

    [Signal]
    public delegate void StaminaChangedEventHandler(float oldStamina, float newStamina, float maxStamina);

    private ActorStat? _stamina;

    public float CurrentStamina        => _stamina?.Current ?? 0f;
    public float MaxStamina            => _stamina?.Max     ?? _maxStamina;
    public float CurrentStaminaPercent => _stamina?.Percent ?? 0f;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        attributes.Register(this, CoreAttributes.MaxStamina,   _maxStamina, 0f);
        attributes.Register(this, CoreAttributes.StaminaRegen, _regenPerSecond);
    }

    public override void RegisterStats(ActorStatSet stats)
    {
        base.RegisterStats(stats);

        _stamina = stats.Register
            (
             this,
             CoreStats.Stamina,
             _maxStamina,
             0f,
             StatBound.FromAttribute(CoreAttributes.MaxStamina, _maxStamina),
             StatMaxChangeMode.KeepRatio
            );
        _stamina.Changed += HandleStaminaChanged;
        stats.AddRate(this, CoreStats.Stamina, CoreAttributes.StaminaRegen);
    }

    public override void Start(uint tick)
    {
        base.Start(tick);
        _stamina?.Fill();
    }

    /// <summary> Spends the amount if enough stamina is left. Returns false (spending nothing) otherwise. </summary>
    public bool TrySpend(float amount)
    {
        if (_stamina == null || amount < 0f || _stamina.Current < amount)
            return false;

        _stamina.Subtract(amount);
        return true;
    }

    /// <summary> Adds stamina, up to the max </summary>
    public void Restore(float amount)
    {
        _stamina?.Add(amount);
    }

    /// <summary> Forwards stat changes as a signal </summary>
    private void HandleStaminaChanged(float oldStamina, float newStamina)
    {
        EmitSignalStaminaChanged(oldStamina, newStamina, MaxStamina);
    }
}