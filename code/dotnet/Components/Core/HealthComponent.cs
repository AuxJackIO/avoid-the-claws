#region

using System;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Stats;
using Godot;

#endregion

namespace AvoidClaws.Components.Core;

public partial class HealthComponent : BaseComponent
{
    [Export]
    private float _maxHealth = 100;

    [Export]
    private float _healthRegenPerSecond = 0f;

    [Signal]
    public delegate void HealthChangedEventHandler(HealthUpdateInfo healthUpdateInfo);

    [Signal]
    public delegate void DiedEventHandler();

    [Signal]
    public delegate void RevivedEventHandler();

    public float CurrentHealth => _health?.Current ?? 0f;

    public float MaxHealth => _maxHealthAttribute?.Value ?? _maxHealth;

    public float CurrentHealthPercent => MaxHealth > 0 ? CurrentHealth / MaxHealth : 0f;
    public bool HasHealthRemaining => CurrentHealth > 0f;
    public bool IsDamaged => CurrentHealth < MaxHealth;
    public bool IsDead { get; private set; }

    private readonly HealthUpdateInfo _healthUpdateInfoReusable = new();

    private ActorAttribute? _maxHealthAttribute;
    private ActorStat? _health;
    private bool _suppressSoundEffect;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        _maxHealthAttribute = attributes.Register(this, CoreAttributes.MaxHealth, _maxHealth, min: 1f);
        _maxHealthAttribute.Changed += HandleMaxHealthChanged;
        attributes.Register(this, CoreAttributes.HealthRegen, _healthRegenPerSecond);
    }

    public override void RegisterStats(ActorStatSet stats)
    {
        base.RegisterStats(stats);

        _health = stats.Register(this, CoreStats.Health, MaxHealth, 0f, StatBound.FromAttribute(CoreAttributes.MaxHealth, _maxHealth));
        _health.Changed += HandleHealthStatChanged;
        stats.AddRate(this, CoreStats.Health, CoreAttributes.HealthRegen);
    }

    /// <summary>Notifies listeners of the new max. Clamping current health is handled by the health stat.</summary>
    private void HandleMaxHealthChanged(float oldMaxHealth, float newMaxHealth)
    {
        EmitHealthChanged(CurrentHealth, CurrentHealth, true);
    }

    /// <summary>Forwards every health change as a signal and dies on reaching zero</summary>
    private void HandleHealthStatChanged(float oldHealth, float newHealth)
    {
        EmitHealthChanged(oldHealth, newHealth, _suppressSoundEffect || (_health?.IsApplyingState ?? false));

        if (!IsDead && newHealth <= 0f)
            Die();
    }

    public override void Start(uint tick)
    {
        base.Start(tick);
        Revive();
    }


    protected override void GetCurrentStateCustom(in ObjectState state)
    {
        // Base value only, each side applies its own modifiers on top
        state.Put(_maxHealthAttribute?.BaseValue ?? _maxHealth);
        state.Put(IsDead ? (byte)1 : (byte)0);
    }
    protected override void SetCurrentStateCustom(in ObjectState state)
    {
        _maxHealth = state.ReadFloat();
        if (_maxHealthAttribute?.IsRegistered == true)
            _maxHealthAttribute.BaseValue = _maxHealth;

        bool oldIsDead = IsDead;
        bool newIsDead = state.ReadByte() == 1;

        if (oldIsDead != newIsDead)
        {
            if (newIsDead)
                Die();
            else
                Revive();
        }
    }

    public void TakeDamage(float amount, bool suppressSoundEffect = false)
    {
        _suppressSoundEffect = suppressSoundEffect;
        try
        {
            _health?.Subtract(Math.Max(amount, 0f));
        }
        finally
        {
            _suppressSoundEffect = false;
        }
    }

    public void TakeHeal(float amount, bool suppressSoundEffect = false)
    {
        _suppressSoundEffect = suppressSoundEffect;
        try
        {
            _health?.Add(Math.Max(amount, 0f));
        }
        finally
        {
            _suppressSoundEffect = false;
        }
    }

    public void Die()
    {
        if (IsDead)
            return;

        IsDead = true;
        EmitHealthChanged(0f, 0f, true);

        EmitSignalDied();
    }

    public void Revive()
    {
        IsDead = false;

        _suppressSoundEffect = true;
        try
        {
            _health?.Fill();
        }
        finally
        {
            _suppressSoundEffect = false;
        }

        EmitHealthChanged(0f, CurrentHealth, true);

        EmitSignalRevived();
    }

    /// <summary>Fills the reusable info and emits <see cref="HealthChanged" /></summary>
    private void EmitHealthChanged(float oldHealth, float newHealth, bool suppressSoundEffect)
    {
        _healthUpdateInfoReusable.OldHealth = oldHealth;
        _healthUpdateInfoReusable.NewHealth = newHealth;
        _healthUpdateInfoReusable.MaxHealth = MaxHealth;
        _healthUpdateInfoReusable.SuppressSoundEffect = suppressSoundEffect;
        EmitSignalHealthChanged(_healthUpdateInfoReusable);
    }


    public partial class HealthUpdateInfo : GodotObject
    {
        public float MaxHealth;
        public float OldHealth;
        public float NewHealth;
        public bool SuppressSoundEffect;

        public float NewHealthPercent => MaxHealth > 0 ? NewHealth / MaxHealth : 0f;
        public float OldHealthPercent => MaxHealth > 0 ? OldHealth / MaxHealth : 0f;
    }
}
