#region

using AvoidClaws.Glue;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using Godot;

#endregion

namespace AvoidClaws.Networking.Handlers.Objects;

public class SpawnControllerPacketHandler : PacketHandler<SpawnControllerPacket>
{
    protected override void Handle(SpawnControllerPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (packet.SpawnedObjectId.RawId == 0)
            return;

        // Already here, e.g. placed in the map (possibly not started yet)
        if (Core.World.FindGameObjectIncludingQueued(packet.SpawnedObjectId) is { } existing)
        {
            existing.SetAuthorityConnection(packet.AuthorityConnection);
            return;
        }

        PackedScene? targetPrefab = Core.Resources.GetControllerPrefabByIndex(packet.ControllerRegistryIndex);

        IGameObject? controller = Core.World.SpawnPrefab(targetPrefab, packet.SpawnedObjectId);
        // After SpawnPrefab, which defaults authority to the server
        controller.SetAuthorityConnection(packet.AuthorityConnection);
    }
}