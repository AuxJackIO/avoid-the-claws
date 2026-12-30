#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Buffs;

/// <summary> Buffs are for any changes you want to make to an actors stats/abilities during gameplay events(speed buff, power-up, etc.) </summary>
public abstract partial class Buff
    : GameObjectNode,
      IBuff
{
    public IActor? ParentActor { get; private set; }

    private bool _isDirty = false;
    public  bool IsDirty => _isDirty || IsQueuedForDeletion();

    public void OnAttachedHandler(IActor parentActor, uint tick)
    {
        ParentActor = parentActor;
        OnAttachedCustom(tick);
    }

    public void OnDetachedHandler(uint tick)
    {
        ParentActor = null;
        _isDirty    = true;
        OnDetachedCustom(tick);
    }

#region OVERRIDABLE EMPTY METHODS

    protected virtual void OnAttachedCustom(uint                tick)                       { }
    protected virtual void OnDetachedCustom(uint                tick)                       { }
    public virtual    void RegisterAttributes(ActorAttributeSet attributes)                 { }
    public virtual    void RegisterStats(ActorStatSet           stats)                      { }
    public virtual    void ProcessInput(ControllerInputs        inputs, uint tickToProcess) { }

#endregion
}