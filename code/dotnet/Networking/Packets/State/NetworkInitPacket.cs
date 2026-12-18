#region

using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

public record NetworkInitPacket : IGamePacket
{
    public KableConnectionId AssignedConnectionId { get; set; } = new(0);
    public KableConnectionId ServerConnectionId { get; set; } = new(0);

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(AssignedConnectionId);
        writer.Put(ServerConnectionId);
    }

    public void Deserialize(NetDataReader reader)
    {
        AssignedConnectionId.SetKableConnectionId(reader.GetUInt());
        ServerConnectionId.SetKableConnectionId(reader.GetUInt());
    }
}