#region

using AvoidClaws.Glue;

#endregion

namespace AvoidClaws.Events.Lifecycle;

public record GameObjectDespawnedEvent : GameEvent
{
    public IGameObject? GameObject { get; set; }
}