#region

using AvoidClaws.Glue;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using Godot;

#endregion

namespace AvoidClaws.Networking.Handlers.Objects;

public class SpawnActorPacketHandler : PacketHandler<SpawnActorPacket>
{
    protected override void Handle(SpawnActorPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (packet.ActorId.RawId == 0)
            return;

        // Already here, e.g. placed in the map (possibly not started yet)
        if (Core.World.FindGameObjectIncludingQueued(packet.ActorId) is { } existing)
        {
            existing.SetAuthorityConnection(packet.AuthorityConnection);
            return;
        }

        PackedScene? targetPrefab = Core.Resources.GetActorPrefabByIndex(packet.ActorRegistryIndex);

        IGameObject? actor = Core.World.SpawnPrefab(targetPrefab, packet.ActorId);
        // After SpawnPrefab, which defaults authority to the server
        actor.SetAuthorityConnection(packet.AuthorityConnection);
    }
}