#region

using AvoidClaws.Actors;
using AvoidClaws.Buffs;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.Objects;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Networking.Handlers.Objects;

public class SpawnBuffPacketHandler : PacketHandler<SpawnBuffPacket>
{
    protected override void Handle(SpawnBuffPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (!packet.SpawnedBuffId.IsValid || Core.World.BuffManager.CheckExists(packet.SpawnedBuffId))
            return;

        IActor?      owner  = Core.World.FindActorIncludingQueued(packet.OwnerActorId);
        PackedScene? prefab = Core.Resources.GetBuffPrefabByIndex(packet.BuffRegistryIndex);
        if (owner == null || prefab == null)
        {
            Log.LogWarning("Dropped buff with registry index '{BuffRegistryIndex}' for actor '{OwnerActorId}': unknown actor or buff type", packet.BuffRegistryIndex, packet.OwnerActorId);
            return;
        }

        IBuff buff = Core.World.SpawnPrefab<IBuff>(prefab, packet.SpawnedBuffId);
        buff.SetAuthorityConnection(packet.AuthorityConnection);

        // Before applying, so the buff attaches with the server's values
        buff.SetCurrentState(packet.State);
        owner.ApplyBuff(buff, tick);
    }
}