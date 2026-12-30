#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Components;

/// <summary>
///     API for <see cref="BaseComponent"/>
/// </summary>
public interface IComponent
    : IGameObject,
      IAttributeSource,
      IStatSource
{
    /// <summary> Reference to the <see cref="IActor" /> this component is applied to </summary>
    GameActor? ParentGameActor { get; }

    /// <summary> Called every network tick. Allows component to react to <see cref="ControllerInputs" /> on their <see cref="ParentGameActor" /> </summary>
    void ProcessInput(ControllerInputs inputs, uint currentTick);
}