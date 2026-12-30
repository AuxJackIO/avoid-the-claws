#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Stats;
using Godot;

#endregion

namespace AvoidClaws.Components;

public abstract partial class BaseComponent : GameObjectNode, IComponent
{
    public GameActor? ParentGameActor { get; private set; }
    public bool ReconciliationMode => ParentGameActor?.ReconciliationMode ?? false;

    public override void Start(uint tick)
    {
        base.Start(tick);
        ParentGameActor = FindAncestorActor();
    }

    /// <summary>
    /// Nearest actor above, component may be nested deep inside its body
    /// </summary>
    private GameActor? FindAncestorActor()
    {
        Node? current = GetParent();
        while (current is not null and not GameActor)
            current = current.GetParent();
        return current as GameActor;
    }
    
    #region OVERRIDABLE EMPTY METHODS
    
    public virtual void RegisterAttributes(ActorAttributeSet attributes) { }
    public virtual void RegisterStats(ActorStatSet stats) { }
    public virtual void ProcessInput(ControllerInputs inputs, uint tickToProcess) { }

#endregion


}