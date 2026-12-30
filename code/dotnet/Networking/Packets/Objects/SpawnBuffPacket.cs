#region

using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.Objects;

public record SpawnBuffPacket : IGamePacket
{
    public KableId         SpawnedBuffId       { get; set; }
    public KableId         OwnerActorId        { get; set; }
    public KableConnection AuthorityConnection { get; set; } = KableConnection.Server;
    public int             BuffRegistryIndex   { get; set; } = 0;

    public ObjectState State { get; set; } = new ObjectState();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(SpawnedBuffId);
        writer.Put(OwnerActorId);
        writer.Put(AuthorityConnection.ConnectionId);
        writer.Put((ushort)(BuffRegistryIndex < 0 ? 0 : BuffRegistryIndex));
        writer.Put(State);
    }

    public void Deserialize(NetDataReader reader)
    {
        SpawnedBuffId       = new KableId(reader.GetUInt());
        OwnerActorId        = new KableId(reader.GetUInt());
        AuthorityConnection = KableConnection.ResolveReference(reader.GetUInt(), AuthorityConnection);
        BuffRegistryIndex   = (int)reader.GetUShort();
        State.Deserialize(reader);
    }
}