#region

using System.Linq;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.Objects;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers.Objects;

public class SpawnActorPacketHandler : PacketHandler<SpawnActorPacket>
{
    protected override void Handle(SpawnActorPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (packet.ActorId.Id == 0)
            return;

        // Already here, e.g. placed in the map (possibly not started yet)
        if (Core.World.FindGameObjectIncludingQueued(packet.ActorId) is { } existing)
        {
            existing.SetKableAuthority(packet.AuthorityConnectionId);
            return;
        }

        PackedScene? targetPrefab = null;
        switch (packet.TypesEnum)
        {
            case CoreGame.ActorTypesEnum.Player:
                targetPrefab = Core.Resources.ActorPrefabs.PlayerActorPrefab;
                break;
        }

        var actor = Core.World.SpawnPrefab(targetPrefab, packet.ActorId);
        // After SpawnPrefab, which defaults authority to the server
        actor.SetKableAuthority(packet.AuthorityConnectionId);
    }
}