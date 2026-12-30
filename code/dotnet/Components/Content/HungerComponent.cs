#region

using AvoidClaws.Attributes;
using AvoidClaws.Stats;
using Godot;

#endregion

namespace AvoidClaws.Components.Content;

/// <summary> Provides the food stat: drains over time, refilled by <see cref="Eat" />. While empty, the actor starves and loses health. </summary>
public partial class HungerComponent : BaseComponent
{
    [Export]
    private float _maxFood = 100f;

    [Export]
    private float _drainPerSecond = 0.5f;

    [Export]
    private float _starvationDamagePerSecond = 2f;

    [Signal]
    public delegate void FoodChangedEventHandler(float oldFood, float newFood, float maxFood);

    [Signal]
    public delegate void StarvingChangedEventHandler(bool isStarving);

    private ActorStatSet?     _stats;
    private ActorStat?        _food;
    private StatRateModifier? _starvationRate;

    public float CurrentFood => _food?.Current ?? 0f;
    public float MaxFood     => _food?.Max     ?? _maxFood;
    public bool  IsStarving  => _starvationRate != null;

    public override void RegisterAttributes(ActorAttributeSet attributes)
    {
        base.RegisterAttributes(attributes);

        attributes.Register(this, CoreAttributes.MaxFood,          _maxFood,                   0f);
        attributes.Register(this, CoreAttributes.FoodDrain,        _drainPerSecond,            0f);
        attributes.Register(this, CoreAttributes.StarvationDamage, _starvationDamagePerSecond, 0f);
    }

    public override void RegisterStats(ActorStatSet stats)
    {
        base.RegisterStats(stats);

        _stats        =  stats;
        _food         =  stats.Register(this, CoreStats.Food, _maxFood, 0f, StatBound.FromAttribute(CoreAttributes.MaxFood, _maxFood));
        _food.Changed += HandleFoodChanged;
        stats.AddRate(this, CoreStats.Food, CoreAttributes.FoodDrain, -1f);
    }

    public override void Start(uint tick)
    {
        base.Start(tick);
        _food?.Fill();
        UpdateStarvation();
    }

    /// <summary> Adds food, up to the max </summary>
    public void Eat(float amount)
    {
        _food?.Add(amount);
    }

    /// <summary> Forwards stat changes as a signal and starts/stops starving </summary>
    private void HandleFoodChanged(float oldFood, float newFood)
    {
        EmitSignalFoodChanged(oldFood, newFood, MaxFood);
        UpdateStarvation();
    }

    /// <summary> Drains health by the starvation damage attribute while food is empty </summary>
    private void UpdateStarvation()
    {
        if (_stats == null || _food == null)
            return;

        bool starving = _food.IsRegistered && _food.IsEmpty;
        if (starving == IsStarving)
            return;

        if (starving)
            _starvationRate = _stats.AddRate(this, CoreStats.Health, CoreAttributes.StarvationDamage, -1f);
        else
        {
            _stats.RemoveRate(_starvationRate!);
            _starvationRate = null;
        }

        EmitSignalStarvingChanged(starving);
    }
}