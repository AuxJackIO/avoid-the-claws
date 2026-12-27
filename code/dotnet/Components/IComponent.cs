#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;
using AvoidClaws.Stats;

#endregion

namespace AvoidClaws.Components;

public interface IComponent : IGameObject, IAttributeSource, IStatSource
{
    public GameActor? ParentGameActor { get; }

    public void ProcessInput(ControllerInputs inputs, uint processingTick);
}