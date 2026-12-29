#region

using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.Objects;

public record DestroyObjectPacket : IGamePacket
{
    public KableId TargetObjectId { get; set; }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(TargetObjectId);
    }

    public void Deserialize(NetDataReader reader)
    {
        TargetObjectId = new KableId(reader.GetUInt());
    }
}