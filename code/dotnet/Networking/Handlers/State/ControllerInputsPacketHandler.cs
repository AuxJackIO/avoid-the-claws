#region

using AvoidClaws.Controllers;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;

#endregion

namespace AvoidClaws.Networking.Handlers.State;

public class ControllerInputsPacketHandler : PacketHandler<ControllerInputsPacket>
{
    protected override void Handle(ControllerInputsPacket packet, uint tick, KableConnection source)
    {
        if (!IsServer)
            return;

        if (Core.World.Controllers.GetById(packet.ControllerKableId) is not BlankController controller)
            return;

        // Clients may only drive their own controllers
        if (controller.AuthorityConnectionId != source.ConnectionId)
            return;

        controller.ReceiveRemoteInputs(packet.Inputs);
    }
}
