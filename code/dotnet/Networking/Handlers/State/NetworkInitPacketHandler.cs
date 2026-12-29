#region

using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;

#endregion

namespace AvoidClaws.Networking.Handlers.State;

public class NetworkInitPacketHandler : PacketHandler<NetworkInitPacket>
{
    protected override void Handle(NetworkInitPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        Core.Network.MyKableConnection = packet.AssignedConnection;
        Core.Network.RegisterKableConnection(source);
    }
}