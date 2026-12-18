#region

using AvoidClaws.Actors;

#endregion

namespace AvoidClaws.Events.Lifecycle;

public record ActorSpawnedEvent : GameEvent
{
    public IActor? Actor { get; set; }
}