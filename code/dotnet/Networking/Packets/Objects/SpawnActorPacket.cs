#region

using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.Objects;

public record SpawnActorPacket : IGamePacket
{
    public KableId         ActorId             { get; set; }
    public KableConnection AuthorityConnection { get; set; } = KableConnection.Empty;
    public int             ActorRegistryIndex  { get; set; } = 0;

    public ObjectState State { get; set; } = new ObjectState();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ActorId);
        writer.Put(AuthorityConnection.ConnectionId);
        writer.Put((ushort)(ActorRegistryIndex < 0 ? 0 : ActorRegistryIndex));
        writer.Put(State);
    }

    public void Deserialize(NetDataReader reader)
    {
        ActorId             = new KableId(reader.GetUInt());
        AuthorityConnection = KableConnection.ResolveReference(reader.GetUInt(), AuthorityConnection);
        ActorRegistryIndex  = (int)reader.GetUShort();
        State.Deserialize(reader);
    }
}