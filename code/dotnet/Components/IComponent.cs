#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Components;

/// <summary>
///     Represents a Component; effectively "addons" that can be added to a GameActor inside the Godot Editor
///     to allow creating unique actors via composition of their prefabs.
/// </summary>
public interface IComponent : IGameObject, IAttributeSource, IStatSource
{
    /// <summary>
    ///     Reference to the <see cref="IActor"/> this component is applied to
    /// </summary>
    public GameActor? ParentGameActor { get; }
    
    /// <summary>
    ///     Called every network tick. Allows component to react to <see cref="ControllerInputs"/> on their <see cref="ParentGameActor"/>
    /// </summary>
    public void ProcessInput(ControllerInputs inputs, uint currentTick);
}