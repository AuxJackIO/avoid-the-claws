using System;
using AvoidClaws.code.dotnet.Networking.Data;
using LiteNetLib.Utils;

namespace AvoidClaws.code.dotnet.Networking.Handlers;

public interface IPacketHandler
{
    public Type PacketType { get; }

    public void ProcessPacket(NetDataReader reader, uint tick, KableConnection source);
}
