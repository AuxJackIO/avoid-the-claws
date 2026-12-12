#region

using AvoidClaws.code.dotnet.Actors;
using AvoidClaws.code.dotnet.Buffs;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.Objects;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers.Objects;

public class SpawnBuffPacketHandler : PacketHandler<SpawnBuffPacket>
{
    protected override void Handle(SpawnBuffPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        if (!packet.SpawnedBuffId.IsValid || Core.World.Buffs.CheckExists(packet.SpawnedBuffId))
            return;

        IActor? owner = Core.World.FindActorIncludingQueued(packet.OwnerActorId);
        PackedScene? prefab = Core.Resources.GetBuffPrefabByIndex(packet.BuffRegistryIndex);
        if (owner == null || prefab == null)
        {
            GD.PushWarning($"Dropped buff with registry index '{packet.BuffRegistryIndex}' for actor '{packet.OwnerActorId}': unknown actor or buff type");
            return;
        }

        IBuff buff = Core.World.SpawnPrefab<IBuff>(prefab, packet.SpawnedBuffId);
        buff.SetKableAuthority(packet.AuthorityConnectionId);

        // Before applying, so the buff attaches with the server's values
        buff.SetCurrentState(packet.State);
        owner.ApplyBuff(buff, tick);
    }
}
