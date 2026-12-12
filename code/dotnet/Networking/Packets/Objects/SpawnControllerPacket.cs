#region

using System;
using AvoidClaws.code.dotnet.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Packets.Objects;

public record SpawnControllerPacket : IGamePacket
{
    public KableId SpawnedObjectId { get; set; } = new(0);
    public KableConnectionId AuthorityConnectionId { get; set; } = new(0);
    public int ControllerRegistryIndex { get; set; } = 0;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(SpawnedObjectId);
        writer.Put(AuthorityConnectionId);
        writer.Put(ControllerRegistryIndex < 0 ? 0 : (ushort)ControllerRegistryIndex);
    }

    public void Deserialize(NetDataReader reader)
    {
        SpawnedObjectId.SetKableId(reader.GetUInt());
        AuthorityConnectionId.SetKableConnectionId(reader.GetUInt());
        ControllerRegistryIndex = (int)reader.GetUShort();
    }
}