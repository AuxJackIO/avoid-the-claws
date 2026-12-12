#region

using AvoidClaws.code.dotnet.Data.State;
using AvoidClaws.code.dotnet.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Packets.Objects;

public record SpawnBuffPacket : IGamePacket
{
    public KableId SpawnedBuffId { get; set; } = new(0);
    public KableId OwnerActorId { get; set; } = new(0);
    public KableConnectionId AuthorityConnectionId { get; set; } = new(0);
    public CoreGame.BuffTypesEnum BuffTypesEnum { get; set; }

    public ObjectState State { get; set; } = new();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(SpawnedBuffId);
        writer.Put(OwnerActorId);
        writer.Put(AuthorityConnectionId);
        writer.Put((byte)BuffTypesEnum);
        writer.Put(State);
    }

    public void Deserialize(NetDataReader reader)
    {
        SpawnedBuffId.SetKableId(reader.GetUInt());
        OwnerActorId.SetKableId(reader.GetUInt());
        AuthorityConnectionId.SetKableConnectionId(reader.GetUInt());
        BuffTypesEnum = (CoreGame.BuffTypesEnum)reader.GetByte();
        State.Deserialize(reader);
    }
}