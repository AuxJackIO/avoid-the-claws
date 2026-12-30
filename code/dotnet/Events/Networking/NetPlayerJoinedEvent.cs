#region

using AvoidClaws.Networking.Data;

#endregion

namespace AvoidClaws.Events.Networking;

public record NetPlayerJoinedEvent : GameEvent
{
    public uint            JoinedNetTick   { get; set; } = 0;
    public KableConnection KableConnection { get; set; } = KableConnection.Server;
}