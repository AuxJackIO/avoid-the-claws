#region

using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Handlers;
using AvoidClaws.Networking.Packets;
using AvoidClaws.Services;
using AvoidClaws.Util;
using LiteNetLib;
using LiteNetLib.Utils;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Glue.Managers;

/// <summary>
///     Manages all PacketHandlers. At startup, it automatically finds and registers all
///     classes that implement <see cref="IPacketHandler"/>
/// </summary>
public class PacketHandlersManager
{
    [Inject]
    protected DependencyManager Dependencies { get; } = null!;

    [Inject]
    private ILogger<PacketHandlersManager> Log { get; } = null!;

    private readonly Dictionary<ulong, IPacketHandler> _registeredHandlers = new();

    /// <summary>
    ///     Must be called after this object has been registered with the <see cref="DependencyManager" />
    /// </summary>
    public void DiscoverPacketHandlers(Assembly assembly)
    {
        foreach (Type type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition || !typeof(IPacketHandler).IsAssignableFrom(type))
                continue;

            IPacketHandler handler = (IPacketHandler)Activator.CreateInstance(type)!;
            Dependencies.RegisterInjectable(handler);

            if (!_registeredHandlers.TryAdd(HashHelper.FastHash(handler.PacketType), handler))
                throw new DuplicateNameException("Duplicate packet handler for " + handler.PacketType.Name);
        }
    }

    internal void ProcessRawPacket(NetPacketReader reader, uint tick, KableConnection source)
    {
        ulong hash = reader.GetULong();
        if (!_registeredHandlers.TryGetValue(hash, out IPacketHandler handler))
        {
            Log.LogWarning("Dropped incoming packet with an unknown packet type hash: {Hash}", hash);
            return;
        }

        handler.ProcessPacket(reader, tick, source);
    }

    internal void SerializePacket(NetDataWriter writer, IGamePacket packet)
    {
        ulong hash = HashHelper.FastHash(packet.GetType());
        writer.Put(hash);
        packet.Serialize(writer);
    }
}