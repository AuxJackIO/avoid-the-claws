using System;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

namespace AvoidClaws.Networking.Handlers;

public interface IPacketHandler
{
    public Type PacketType { get; }

    public void ProcessPacket(NetDataReader reader, uint tick, KableConnection source);
}
