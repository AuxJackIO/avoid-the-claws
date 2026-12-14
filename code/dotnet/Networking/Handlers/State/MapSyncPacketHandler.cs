#region

using System.Collections.Generic;
using System.Linq;
using AvoidClaws.code.dotnet.Networking.Data;
using AvoidClaws.code.dotnet.Networking.Packets.State;
using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Networking.Handlers.State;

public class MapSyncPacketHandler : PacketHandler<MapSyncPacket>
{
    protected override void Handle(MapSyncPacket packet, uint tick, KableConnection source)
    {
        if (IsServer)
            return;

        PackedScene? map = ResourceLoader.Exists(packet.MapResourcePath) ? GD.Load<PackedScene>(packet.MapResourcePath) : null;
        if (map == null)
        {
            FailAndDisconnect($"Host is running map '{packet.MapResourcePath}', which this client doesn't have.");
            return;
        }

        Core.World.ChangeMapTo(map);

        if (Core.World.MapObjectsChecksum != packet.MapObjectsChecksum)
        {
            FailAndDisconnect($"Map mismatch with host for '{packet.MapResourcePath}'. Make sure both run the same game version.");
            return;
        }

        // Pre-placed objects the server destroyed before we joined
        HashSet<uint> alive = [..packet.AliveMapObjectIds];
        foreach (uint id in Core.World.MapObjects.Keys.Where(id => !alive.Contains(id)).ToList())
            Core.World.DestroyObject(new KableId(id));
    }

    private void FailAndDisconnect(string message)
    {
        // Deferred: we're inside the network manager's event polling here
        Callable.From
        (
            () =>
            {
                Core.Network.DisconnectNetwork(message);
                Core.DisplayErrorMessage(message);
            }
        ).CallDeferred();
    }
}
