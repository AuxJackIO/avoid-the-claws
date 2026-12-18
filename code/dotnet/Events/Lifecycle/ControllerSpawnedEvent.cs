#region

using AvoidClaws.Controllers;

#endregion

namespace AvoidClaws.Events.Lifecycle;

public record ControllerSpawnedEvent : GameEvent
{
    public IController? Controller { get; set; }
}