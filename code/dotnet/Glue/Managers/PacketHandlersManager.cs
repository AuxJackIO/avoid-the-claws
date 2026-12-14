#region

using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Handlers;
using AvoidClaws.code.dotnet.Networking.Packets;
using AvoidClaws.code.dotnet.Services;
using AvoidClaws.code.dotnet.Util;
using Godot;
using LiteNetLib;
using LiteNetLib.Utils;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.code.dotnet.Glue.Managers;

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
        var hash = reader.GetULong();
        if (!_registeredHandlers.TryGetValue(hash, out var handler))
        {
            Log.LogWarning("Dropped incoming packet with an unknown packet type hash: {Hash}", hash);
            return;
        }

        handler.ProcessPacket(reader, tick, source);
    }

    internal void SerializePacket(NetDataWriter writer, IGamePacket packet)
    {
        var hash = HashHelper.FastHash(packet.GetType());
        writer.Put(hash);
        packet.Serialize(writer);
    }
}