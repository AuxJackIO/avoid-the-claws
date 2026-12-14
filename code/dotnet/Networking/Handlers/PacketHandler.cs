#region

using System;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets;
using AvoidClaws.code.dotnet.Services;
using LiteNetLib.Utils;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers;

public abstract class PacketHandler<TPacketType> : IPacketHandler where TPacketType : IGamePacket, new()
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    protected ILogger Log { get; } = null!;

    protected bool IsServer => Core.Network.IsServer;
    protected bool IsClient => Core.Network.IsClient;

    public Type PacketType => typeof(TPacketType);

    public void ProcessPacket(NetDataReader reader, uint tick, KableConnection source)
    {
        // Not reused between packets, handlers hand the packet's (mutable) ids over to spawned objects
        TPacketType packet = new();
        packet.Deserialize(reader);
        Handle(packet, tick, source);
    }

    protected virtual void Handle(TPacketType packet, uint tick, KableConnection source)
    {
    }
}
