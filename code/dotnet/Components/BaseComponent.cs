#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Services;
using AvoidClaws.Stats;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Components;

/// <summary>
///     Represents a Component; effectively "addons" that can be added to a GameActor inside the Godot Editor to allow creating unique actors via composition of their prefabs.
/// </summary>
public abstract partial class BaseComponent
    : GameObjectNode,
      IComponent
{
    [Inject]
    private ILogger Log { get; set; }

    public GameActor? ParentGameActor { get; private set; } = null!;

    public override void Start(uint tick)
    {
        base.Start(tick);
        ParentGameActor = FindAncestorActor()!;
        if (ParentGameActor is null)
            Log.LogCritical("Component couldn't find a ParentGameActor.");
    }

    /// <summary> Nearest actor above, component may be nested deep inside its body </summary>
    private GameActor? FindAncestorActor()
    {
        Node? current = GetParent();
        while (current is not null and not GameActor)
        {
            current = current.GetParent();
        }

        return current as GameActor;
    }

#region OVERRIDABLE EMPTY METHODS

    public virtual void RegisterAttributes(ActorAttributeSet attributes)                 { }
    public virtual void RegisterStats(ActorStatSet           stats)                      { }
    public virtual void ProcessInput(ControllerInputs        inputs, uint tickToProcess) { }

#endregion
}