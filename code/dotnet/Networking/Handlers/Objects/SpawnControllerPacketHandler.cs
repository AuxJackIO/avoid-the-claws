#region

using System.Linq;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.Objects;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers.Objects;

public class SpawnControllerPacketHandler : PacketHandler<SpawnControllerPacket>
{
    protected override void Handle(SpawnControllerPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (packet.SpawnedObjectId.Id == 0)
            return;

        // Already here, e.g. placed in the map (possibly not started yet)
        if (Core.World.FindGameObjectIncludingQueued(packet.SpawnedObjectId) is { } existing)
        {
            existing.SetKableAuthority(packet.AuthorityConnectionId);
            return;
        }

        PackedScene? targetPrefab = Core.Resources.GetControllerPrefabByIndex(packet.ControllerRegistryIndex);

        var controller = Core.World.SpawnPrefab(targetPrefab, packet.SpawnedObjectId);
        // After SpawnPrefab, which defaults authority to the server
        controller.SetKableAuthority(packet.AuthorityConnectionId);
    }
}