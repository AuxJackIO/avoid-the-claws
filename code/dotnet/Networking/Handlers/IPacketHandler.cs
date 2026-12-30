#region

using System;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Handlers;

/// <summary>
///     Represents a registered packet handler. Automatically found and registered by <see cref="PacketHandlersManager" />, and then the matching packets <see cref="ProcessPacket" />
///     method is called automatically by the networking system(s) as needed.
/// </summary>
public interface IPacketHandler
{
    Type PacketType { get; }

    void ProcessPacket(NetDataReader reader, uint tick, KableConnection source);
}