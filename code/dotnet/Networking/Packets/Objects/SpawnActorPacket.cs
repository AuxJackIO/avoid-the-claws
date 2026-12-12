#region

using AvoidClaws.code.dotnet.Data.State;
using AvoidClaws.code.dotnet.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Packets.Objects;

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
        writer.Put(ActorRegistryIndex < 0 ? 0 : (ushort)ActorRegistryIndex);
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