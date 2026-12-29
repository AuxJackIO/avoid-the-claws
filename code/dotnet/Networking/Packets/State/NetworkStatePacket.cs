#region

using AvoidClaws.Networking.Data;
using LiteNetLib.Utils;

#endregion

namespace AvoidClaws.Networking.Packets.State;

public record NetworkStatePacket : IGamePacket
{
    public NetworkState State { get; set; }

    public void Serialize(NetDataWriter writer)
    {
        writer.Put(State);
    }

    public void Deserialize(NetDataReader reader)
    {
        NetworkState state = State;
        state.Deserialize(reader);
        State = state;
    }
}