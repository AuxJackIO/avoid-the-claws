#region

using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

public record NetworkInitPacket : IGamePacket
{
    public KableConnection AssignedConnection { get; set; } = KableConnection.Empty;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(AssignedConnection.ConnectionId);
    }

    public void Deserialize(NetDataReader reader)
    {
        AssignedConnection = KableConnection.ResolveReference(reader.GetUInt(), AssignedConnection);
    }
}