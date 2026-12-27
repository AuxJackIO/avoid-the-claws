#region

using AvoidClaws.Controllers;
using AvoidClaws.Controllers.Content;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;

#endregion

namespace AvoidClaws.Networking.Handlers.State;

public class ControllerInputsPacketHandler : PacketHandler<ControllerInputsPacket>
{
    protected override void Handle(ControllerInputsPacket packet, uint tick, KableConnection source)
    {
        // Confusing wording due to the 'is not'. Essentially ensures it's a valid controller reference, but is *NOT* a PlayerController
        if (Core.World.Controllers.GetById(packet.ControllerKableId) is not (BlankController controller and not PlayerController)) 
            return;
        
        // Only the logical authority can drive controllers
        if (controller.AuthorityConnectionId != source.ConnectionId && source.ConnectionId != Core.Network.GetServerConnectionId())
            return;
        if (controller.AuthorityConnectionId == Core.Network.MyConnectionId)
            return;

        controller.ReceiveRemoteInputs(packet.Inputs);
    }
}
