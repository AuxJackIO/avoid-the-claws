#region

using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;

#endregion

namespace AvoidClaws.Networking.Handlers.Objects;

public class DestroyObjectPacketHandler : PacketHandler<DestroyObjectPacket>
{
    protected override void Handle(DestroyObjectPacket packet, uint tick, KableConnection source)
    {
        if (Core.Network.IsServer)
            return;

        Core.World.DestroyObject(packet.TargetObjectId);
    }
}