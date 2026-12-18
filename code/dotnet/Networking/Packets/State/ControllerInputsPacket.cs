#region

using AvoidClaws.Data.State;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

public record ControllerInputsPacket : IGamePacket
{
    public KableId ControllerKableId { get; set; } = new(0);
    public ControllerInputs Inputs { get; set; } = new();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ControllerKableId);
        writer.Put(Inputs);
    }
    public void Deserialize(NetDataReader reader)
    {
        ControllerKableId.SetKableId(reader.GetUInt());
        Inputs = reader.Get<ControllerInputs>();
    }
}