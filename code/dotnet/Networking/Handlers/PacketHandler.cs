#region

using System;
using AvoidClaws.Glue.Managers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets;
using AvoidClaws.Services;
using Godot;
using LiteNetLib.Utils;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Networking.Handlers;

/// <summary>
///     Represents a registered packet handler. Automatically found and registered by <see cref="PacketHandlersManager"/>, and
///     then the matching packets <see cref="ProcessPacket"/> method is called automatically by the networking system(s) as needed.
///     The packet is reused: never keep it, its states or its lists after <see cref="Handle"/> returns, copy instead.
/// </summary>
public abstract class PacketHandler<TPacketType> : IPacketHandler where TPacketType : IGamePacket, new()
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Inject]
    protected ILogger Log { get; } = null!;

    protected bool IsServer => Core.Network.IsServer;
    protected bool IsClient => Core.Network.IsClient;

    public Type PacketType => typeof(TPacketType);

    private readonly TPacketType _reusablePacket = new();

    public void ProcessPacket(NetDataReader reader, uint tick, KableConnection source)
    {
        _reusablePacket.Deserialize(reader);
        Handle(_reusablePacket, tick, source);
    }

    protected virtual void Handle(TPacketType packet, uint tick, KableConnection source)
    {
    }
}
