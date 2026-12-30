#region

using AvoidClaws.Data.State;
using AvoidClaws.Extensions;
using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

public record ControllerInputsPacket : IGamePacket
{
    public KableId          ControllerKableId { get; set; }
    public ControllerInputs Inputs            { get; set; } = new ControllerInputs();

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(ControllerKableId);
        writer.Put(Inputs);
    }

    public void Deserialize(NetDataReader reader)
    {
        ControllerKableId = new KableId(reader.GetUInt());
        Inputs            = reader.Get<ControllerInputs>();
    }
}