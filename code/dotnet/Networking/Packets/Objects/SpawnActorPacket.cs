#region

using AvoidClaws.Data.State;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.Objects;

public record SpawnActorPacket : IGamePacket
{
    public KableId ActorId { get; set; } = new(0);
    public KableConnectionId AuthorityConnectionId { get; set; } = new(0);
    public int ActorRegistryIndex { get; set; } = 0;

    public ObjectState State { get; set; } = new();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ActorId);
        writer.Put(AuthorityConnectionId);
        writer.Put((ushort)(ActorRegistryIndex < 0 ? 0 : ActorRegistryIndex));
        writer.Put(State);
    }

    public void Deserialize(NetDataReader reader)
    {
        ActorId.SetKableId(reader.GetUInt());
        AuthorityConnectionId.SetKableConnectionId(reader.GetUInt());
        ActorRegistryIndex = (int)reader.GetUShort();
        State.Deserialize(reader);
    }
}