#region

using AvoidClaws.Buffs;

#endregion

namespace AvoidClaws.Events.Lifecycle;

public record BuffSpawnedEvent : GameEvent
{
    public IBuff? Buff { get; set; }
}