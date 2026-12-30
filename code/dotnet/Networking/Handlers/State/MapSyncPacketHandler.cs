#region

using System.Collections.Generic;
using System.Linq;
using AvoidClaws.Networking.Data;
using AvoidClaws.Networking.Packets.State;
using Godot;

#endregion

namespace AvoidClaws.Networking.Handlers.State;

public class MapSyncPacketHandler : PacketHandler<MapSyncPacket>
{
    protected override void Handle(MapSyncPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        PackedScene? map = ResourceLoader.Exists(packet.MapResourcePath) ? GD.Load<PackedScene>(packet.MapResourcePath) : null;
        if (map == null)
        {
            Core.Network.DisconnectNetwork($"Host is running map '{packet.MapResourcePath}', which this client doesn't have.");
            return;
        }

        Core.World.ChangeMapTo(map);

        if (Core.World.MapObjectsChecksum != packet.MapObjectsChecksum)
        {
            Core.Network.DisconnectNetwork($"Map mismatch with host for '{packet.MapResourcePath}'. Make sure both run the same game version.");
            return;
        }

        // Pre-placed objects the server destroyed before we joined
        HashSet<uint> alive = [.. packet.AliveMapObjectIds];
        foreach (KableId kableId in Core.World.MapObjects.Keys.Where(x => !alive.Contains(x.RawId)).ToList())
        {
            Core.World.DestroyObject(kableId);
        }
    }
}