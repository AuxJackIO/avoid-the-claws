#region

using AvoidClaws.Actors;
using AvoidClaws.Attributes;
using AvoidClaws.Data.State;
using AvoidClaws.Glue;

#endregion

namespace AvoidClaws.Components;

public interface IComponent : IGameObject, IAttributeSource
{
    public IActor? ParentActor { get; }

    public void ProcessInput(ControllerInputs inputs, uint processingTick);
}