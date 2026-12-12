#region

using AvoidClaws.code.dotnet.Controllers;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.State;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers.State;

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
