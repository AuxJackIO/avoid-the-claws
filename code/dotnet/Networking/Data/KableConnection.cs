#region

using System;
using AvoidClaws.Glue.Managers;
using LiteNetLib;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Data;

/// <summary>
///     Represents a network connection to a remote device. Instances with equal ids are equal. <see cref="NetPeer" /> is null when this machine has no direct link to that connection.
///     This happens for client-side identification of other clients.
/// </summary>
public class KableConnection(NetPeer? netPeer, uint connectionId) : IEquatable<KableConnection>
{
    public static readonly KableConnection   Empty  = new KableConnection(null, 0);
    public static readonly KableConnection   Server = new KableConnection(null, 1);
    public                 int?              LastLatency  { get; internal set; }
    public                 NetPeer?          NetPeer      { get; private set; } = netPeer;
    public                 KableConnectionId ConnectionId { get; }              = new KableConnectionId(connectionId);
    public                 bool              IsValid      => ConnectionId.IsValid;

    /// <summary> Returns a connection with the given id. Only allocates if it's neither well-known nor the provided 'current' one. </summary>
    public static KableConnection ResolveReference(uint connectionId, KableConnection current)
    {
        if (connectionId == Empty.ConnectionId.Id)
            return Empty;
        if (connectionId == Server.ConnectionId.Id)
            return Server;

        return current.ConnectionId.Id == connectionId ? current : new KableConnection(null, connectionId);
    }

    internal void SetNetPeer(NetPeer? peer)
    {
        NetPeer = peer;
    }

    /// <summary>
    ///     <para> [!] INTERNAL SYSTEMS USE ONLY [!] </para>
    ///     Does nothing without a <see cref="NetPeer" /> reference. Always send through <see cref="NetworkManager" /> methods instead, as it always finds the proper reference.
    /// </summary>
    internal void SendPacket(NetDataWriter writer, DeliveryMethod deliveryMethod)
    {
        NetPeer?.Send(writer, deliveryMethod);
    }

    public bool Equals(KableConnection? other) => other is not null && ConnectionId.Id == other.ConnectionId.Id;

    public override bool Equals(object? obj) => Equals(obj as KableConnection);

    public override int GetHashCode() => ConnectionId.Id.GetHashCode();

    public static bool operator ==(KableConnection? left, KableConnection? right) => left?.Equals(right) ?? right is null;

    public static bool operator !=(KableConnection? left, KableConnection? right) => !(left == right);

    public override string ToString() => ConnectionId.ToString();
}