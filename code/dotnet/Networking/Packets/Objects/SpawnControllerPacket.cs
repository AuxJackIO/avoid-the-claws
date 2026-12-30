#region

using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.Objects;

public record SpawnControllerPacket : IGamePacket
{
    public KableId         SpawnedObjectId         { get; set; }
    public KableConnection AuthorityConnection     { get; set; } = KableConnection.Server;
    public int             ControllerRegistryIndex { get; set; } = 0;

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(SpawnedObjectId);
        writer.Put(AuthorityConnection.ConnectionId);
        writer.Put((ushort)(ControllerRegistryIndex < 0 ? 0 : ControllerRegistryIndex));
    }

    public void Deserialize(NetDataReader reader)
    {
        SpawnedObjectId         = new KableId(reader.GetUInt());
        AuthorityConnection     = KableConnection.ResolveReference(reader.GetUInt(), AuthorityConnection);
        ControllerRegistryIndex = (int)reader.GetUShort();
    }
}