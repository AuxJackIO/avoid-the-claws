using AvoidClaws.Buffs;

namespace AvoidClaws.Events.Lifecycle;

public record BuffSpawnedEvent : GameEvent
{
    public IBuff? Buff { get; set; }
}